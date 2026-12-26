using Mono.Cecil;
using Mono.Cecil.Cil;

// Inspect metadata only. Unity and the game are never started or rewritten by this check.
if (args.Length != 2 || !File.Exists(args[0]))
    throw new ArgumentException("Expected a client assembly path followed by all, Combat or KeepOpen.");
if (args[1] is not ("KeepOpen" or "Combat" or "all"))
    throw new ArgumentException("Unknown module.");

using var file = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { ReadSymbols = false });
MethodDefinition Target(string type, string name)
{
    var definition = file.MainModule.GetType(type) ?? throw new InvalidDataException(type + " not found");
    var matches = definition.Methods.Where(m => m.Name == name).ToArray();
    if (matches.Length != 1 || !matches[0].HasBody)
        throw new InvalidDataException($"Expected one {type}.{name} method with a body, got {matches.Length}.");
    return matches[0];
}

if (args[1] != "Combat")
{
    var update = Target("InventoryGui", "Update");
    int Matches(string call, string returns) => update.Body.Instructions.Count(i =>
        i.OpCode == OpCodes.Ldstr && i.Operand as string == "Use" && i.Next?.OpCode == OpCodes.Call &&
        i.Next.Operand is MethodReference m && m.Name == call && m.DeclaringType.FullName == "ZInput" &&
        m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.String" &&
        m.ReturnType.FullName == returns);
    var use = Matches("GetButtonDown", "System.Boolean");
    var reset = Matches("ResetButtonStatus", "System.Void");
    if (use != 1 || reset != 1) throw new InvalidDataException($"Unexpected Use input pattern: down={use}, reset={reset}");
    Console.WriteLine("Keep Open: verified one Use read and one separate input reset.");
}

if (args[1] != "KeepOpen")
{
    (string type, string method)[] hooks =
    {
        ("Character","Awake"), ("Character","OnDestroy"), ("Humanoid","PickupPrefab"),
        ("MonsterAI","DoAttack"), ("Attack","OnAttackTrigger"), ("Attack","GetMeleeAttackDir"),
        ("Attack","ModifyDamage"), ("Attack","Stop"), ("Humanoid","IsBlocking"), ("Humanoid","BlockAttack")
    };
    foreach (var (type, method) in hooks) Target(type, method);
    Console.WriteLine($"Combat: verified {hooks.Length} distinct method targets.");
}
