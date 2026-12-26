using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using Saga.Combat.Modules;

namespace Saga.Combat;

[BepInPlugin(Guid, "Saga Combat", "0.1.0")]
[BepInDependency(Jotunn.Main.ModGuid)]
[NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "saga.fjord.combat";
    private readonly List<(Module module, Harmony patches)> running = new();
    private readonly Dictionary<Module, int> tickFailures = new();
    private readonly Dictionary<Module, float> nextTickErrorLog = new();
    private const int MaxTickFailures = 50;   // ~1 s of FixedUpdate failing in a row

    private void Awake()
    {
        Logger.LogInfo("Saga Combat | Неофициальный мод для Valheim / Unofficial Valheim mod");
        _ = SynchronizationManager.Instance;
        StartModule(new EnemyRhythm(Logger));
    }

    private void StartModule(Module module)
    {
        var harmony = new Harmony(Guid + "." + module.Name);
        try
        {
            module.Init(harmony, Config);
            running.Add((module, harmony));
        }
        catch (Exception e)
        {
            Logger.LogError($"{module.Name} disabled for this session after Init failed: {e}");
            StopModule(module, harmony);
        }
    }

    private void FixedUpdate()
    {
        for (int i = running.Count - 1; i >= 0; i--)
        {
            var (module, patches) = running[i];
            try
            {
                module.Tick();
                tickFailures.Remove(module);
            }
            catch (Exception e)
            {
                // A single failure (a save blocked by antivirus, a full disk) must not kill the module for the
                // whole server session; only a module that keeps failing every tick is stopped.
                int failures = tickFailures.TryGetValue(module, out int n) ? n + 1 : 1;
                tickFailures[module] = failures;
                if (failures < MaxTickFailures)
                {
                    // Failures that alternate with good ticks never reach the limit: log them at most every 10 s.
                    float now = UnityEngine.Time.realtimeSinceStartup;
                    if (now >= nextTickErrorLog.GetValueOrDefault(module))
                    {
                        nextTickErrorLog[module] = now + 10f;
                        Logger.LogError($"{module.Name} update failed, retrying: {e}");
                    }
                    continue;
                }
                running.RemoveAt(i);
                tickFailures.Remove(module);
                Logger.LogError($"{module.Name} disabled for this session after {failures} failed updates in a row: {e}");
                StopModule(module, patches);
            }
        }
    }

    internal static bool Quitting { get; private set; }
    private void OnApplicationQuit() => Quitting = true;

    private void OnDestroy()
    {
        for (int i = running.Count - 1; i >= 0; i--)
            StopModule(running[i].module, running[i].patches);
        running.Clear();
    }

    private void StopModule(Module module, Harmony harmony)
    {
        try { module.Shutdown(); }
        catch (Exception e) { Logger.LogError($"{module.Name} cleanup failed: {e}"); }
        try { harmony.UnpatchSelf(); }
        catch (Exception e) { Logger.LogError($"{module.Name} unpatch failed: {e}"); }
    }
}
