using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Saga.Combat.Logic;
using UnityEngine;

namespace Saga.Combat.Modules;

internal sealed partial class EnemyRhythm : Module
{
    private const string CueRpc = "saga.fjord.combat.v1";
    private static EnemyRhythm current;
    internal static bool Showing => current?.Enabled?.Value == true;
    private readonly Dictionary<int, EnemyPattern> profiles = new();
    private readonly Dictionary<int, (GameObject Source, Animator Animator)> sources = new();
    private readonly Dictionary<Humanoid, Fighter> fighters = new();
    private readonly Dictionary<Attack, Fighter> attacks = new();
    private readonly Dictionary<Humanoid, Fighter> guards = new();
    private readonly ManualLogSource log;
    private readonly List<Fighter> busy = new();
    private readonly RaycastHit[] obstacles = new RaycastHit[8];
    private int wallMask;
    private ZNet world;
    private bool headless;

    internal EnemyRhythm(ManualLogSource log) => this.log = log;
    public override string Name => nameof(EnemyRhythm);

    public override void Init(Harmony harmony, ConfigFile file)
    {
        base.Init(harmony, file);
        foreach (var pattern in EnemyRhythmRules.Patterns) profiles.Add(pattern.Actor.GetStableHashCode(), pattern);
        wallMask = LayerMask.GetMask("terrain", "static_solid", "piece", "Default", "Default_small", "blocker", "vehicle");
        headless = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        current = this;
        harmony.PatchAll(typeof(EnemyRhythm));
        new Terminal.ConsoleCommand("saga_rhythm", "[семейство или ID противника] — приёмы ближнего боя в текущем мире", Command);
        log.LogInfo($"EnemyRhythm: профилей ближнего боя — {profiles.Count}.");
    }

    private sealed class Fighter
    {
        internal readonly Humanoid Actor;
        internal readonly EnemyPattern Pattern;
        internal readonly EnemyRhythmCycle Cycle;
        internal readonly RuntimeAnimatorController Controller;
        internal MonsterAI Ai;
        internal Player Target;
        internal ItemDrop.ItemData Weapon, Shield;
        internal Attack Swing;
        internal Vector3 Direction;
        internal long LastCue, LastSent;
        internal ushort OwnerRevision;
        internal Counts Stats;
        internal float BeganAt, OpenedAt, BlockedAt;
        internal bool SawObstacle;
        internal int Move;
        internal float ReportObstacleAfter;
        internal EnemyRhythmPose Pose;
        private GameObject weaponPrefab;
        private string weaponName;
        internal EnemyPickupOrigins<ItemDrop.ItemData> Origins;
        internal string WeaponName(ItemDrop.ItemData item, string animation)
        {
            var prefab = item.m_dropPrefab;
            if (!prefab) return Origins?.Resolve(item, animation);
            if (weaponPrefab != prefab)
            {
                weaponPrefab = prefab;
                weaponName = prefab.name;
            }
            return weaponName;
        }
        internal Fighter(Humanoid actor, EnemyPattern pattern)
        {
            Actor = actor;
            Pattern = pattern;
            Cycle = new EnemyRhythmCycle(pattern);
            Controller = actor.m_animator.runtimeAnimatorController;
            OwnerRevision = actor.m_nview.GetZDO().OwnerRevision;
        }
        internal bool SameOwner => Actor && Actor.m_nview && Actor.m_nview.IsValid() && Actor.m_nview.IsOwner()
            && Actor.m_nview.GetZDO().OwnerRevision == OwnerRevision;
        internal bool SameController => Actor && Actor.m_animator && Controller && Actor.m_animator.runtimeAnimatorController == Controller;
        internal bool CanFight => SameOwner && SameController
            && !Actor.IsDead() && !Actor.IsStaggering() && !Actor.IsTamed() && !Actor.IsBoss();
        internal bool HasShield => Actor.m_leftItem?.m_shared?.m_itemType == ItemDrop.ItemData.ItemType.Shield;
        internal bool SameShield => Shield != null && ReferenceEquals(Shield, Actor.m_leftItem) && HasShield;
        internal bool Ready => Target && !Target.IsDead() && !Target.InGhostMode() && !Target.InCutscene() &&
            !Target.IsTeleporting() && Ai && Ai.GetTargetCreature() == Target && BaseAI.IsEnemy(Actor, Target) &&
            Actor.GetCurrentWeapon() == Weapon && (Shield == null || SameShield);
        internal bool InRange(float range) => EnemyRhythmRules.WithinReach(
            (Actor.transform.position - Target.transform.position).sqrMagnitude, Target.GetRadius(), range);
        internal bool InReach => InRange(Weapon.m_shared.m_aiAttackRange);
        internal bool CanCounter => SameShield && InReach && Ai.IsAlerted() && Ai.CanSeeTarget(Target) &&
            Ai.IsLookingAt(Target.transform.position, Weapon.m_shared.m_aiAttackMaxAngle, Weapon.m_shared.m_aiInvertAngleCheck);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Character), nameof(Character.Awake))]
    private static void Register(Character __instance)
    {
        var module = current;
        if (module == null || __instance is not Humanoid actor || actor is Player ||
            !actor.m_nview || !actor.m_nview.IsValid() ||
            !module.profiles.TryGetValue(actor.m_nview.GetZDO().GetPrefab(), out var pattern) ||
            actor.IsBoss() || module.fighters.ContainsKey(actor) || !actor.m_animator || !ZNetScene.instance) return;
        // A modded instance with a substituted controller must keep its own animation and timing.
        int key = actor.m_nview.GetZDO().GetPrefab();
        var source = ZNetScene.instance.GetPrefab(key);
        if (!source) return;
        if (!module.sources.TryGetValue(key, out var cached) || cached.Source != source || !cached.Animator)
            module.sources[key] = cached = (source, source.GetComponentInChildren<Animator>(true));
        var animator = cached.Animator;
        if (!animator || !animator.runtimeAnimatorController ||
            actor.m_animator.runtimeAnimatorController != animator.runtimeAnimatorController) return;
        var fighter = new Fighter(actor, pattern);
        module.fighters.Add(actor, fighter);
        actor.m_nview.Register<int, long, float>(CueRpc,
            (sender, code, stamp, yaw) => module.Receive(fighter, sender, code, stamp, yaw));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.PickupPrefab))]
    private static void RememberPickup(Humanoid __instance, GameObject prefab, ItemDrop.ItemData __result)
    {
        if (__result == null || __result.m_dropPrefab || !prefab || current == null ||
            __instance is Player || !current.fighters.TryGetValue(__instance, out var fighter)) return;
        var clip = __result.m_shared?.m_attack?.m_attackAnimation;
        if (clip == null) return;
        fighter.Origins ??= new EnemyPickupOrigins<ItemDrop.ItemData>();
        fighter.Origins.Remember(fighter.Pattern, __result, prefab.name, clip);
    }

    // The local diagnostic probe uses the same lookup as the actual AI.
    internal static string WeaponSource(Humanoid actor, ItemDrop.ItemData item)
    {
        if (item == null) return null;
        if (item.m_dropPrefab) return item.m_dropPrefab.name;
        return current != null && actor && current.fighters.TryGetValue(actor, out var fighter)
            ? fighter.Origins?.Resolve(item, item.m_shared?.m_attack?.m_attackAnimation) : null;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.OnDestroy))]
    private static void Unregister(Character __instance)
    {
        if (__instance is Humanoid actor && current != null && current.fighters.TryGetValue(actor, out var fighter))
        {
            current.Release(fighter);
            current.busy.Remove(fighter);
            current.fighters.Remove(actor);
        }
    }

    private void Release(Fighter f)
    {
        if (f.Actor && f.Actor.m_nview) f.Actor.m_nview.Unregister(CueRpc);
        if (f.Pose) Object.Destroy(f.Pose);
        ClearAttack(f);
    }

    // Only steer native attempts against players. No replay, no extra hits and no modification of shared items.
    [HarmonyPrefix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.DoAttack))]
    private static bool Attempt(MonsterAI __instance, Character target, bool isFriend, out Fighter __state)
    {
        __state = null;
        var module = current;
        if (module == null || !module.Enabled.Value || __instance.m_character is not Humanoid actor ||
            !module.fighters.TryGetValue(actor, out var f)) return true;
        if (!f.SameOwner) module.ResetOwner(f);
        if (!f.CanFight) return true;
        var cycle = f.Cycle;
        // DoAttack can run before the next Tick. Give the fresh action its own checks
        // immediately, including a target or weapon outside this module's profiles.
        if (cycle.Phase == EnemyPhase.Prepare && cycle.LostFocus(isFriend, target == f.Target, f.Ready))
            module.End(f, true);
        if (cycle.Phase != EnemyPhase.Free)
        {
            if (!cycle.MayStart(Time.time) ||
                (cycle.Countering && !f.CanCounter) || !module.ClearLane(f)) return false;
            __state = f;
            module.guards.Remove(actor);
            return true;
        }
        if (isFriend || target is not Player player || !player || player.IsDead() || player.InGhostMode() ||
            player.InCutscene() || player.IsTeleporting() || __instance.GetTargetCreature() != player ||
            !BaseAI.IsEnemy(actor, player) || actor.InAttack() ||
            actor.InDodge() || actor.IsKnockedBack() || !actor.CanMove()) return true;
        var weapon = actor.GetCurrentWeapon();
        var attack = weapon?.m_shared?.m_attack;
        if (attack == null ||
            attack.m_attackType is not (Attack.AttackType.Horizontal or Attack.AttackType.Vertical)) return true;
        int move = f.Pattern.IndexOf(f.WeaponName(weapon, attack.m_attackAnimation), attack.m_attackAnimation);
        if (move < 0 || !__instance.CanUseAttack(weapon)) return true;

        f.Ai = __instance;
        f.Target = player;
        f.Weapon = weapon;
        f.Move = move;
        f.Stats = module.Counter(f.Pattern, f.Pattern.Moves[move].Weapon);
        f.BeganAt = Time.time;
        f.SawObstacle = false;
        f.Direction = Vector3.ProjectOnPlane(player.transform.position - actor.transform.position, Vector3.up).normalized;
        if (f.Direction.sqrMagnitude < .5f) f.Direction = actor.transform.forward;
        if (module.Blocked(f))
        {
            // Throttle the diagnostic only. A second target or an opening door can
            // clear the lane even before the next physics update.
            if (Time.time >= f.ReportObstacleAfter)
            {
                f.Stats.Blocked++;
                f.ReportObstacleAfter = Time.time + .2f;
            }
            f.Stats.Last = "blocked";
            module.ClearAttack(f);
            return false;
        }
        f.ReportObstacleAfter = 0f;
        cycle.Begin(Time.time, f.HasShield);
        f.Stats.Prepare++;
        f.Stats.Last = "prepare";
        if (cycle.Guarding)
        {
            f.Shield = actor.m_leftItem;
            f.Stats.Guard++;
            module.guards.Add(actor, f);
        }
        if (!module.busy.Contains(f)) module.busy.Add(f);
        __instance.StopMoving();
        module.Signal(f, cycle.Guarding ? 1 : 0);
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.DoAttack))]
    private static void Began(Fighter __state, bool __result)
    {
        var f = __state;
        if (f == null || current == null) return;
        var swing = f.Actor.m_currentAttack;
        if (!__result || swing == null || swing.m_weapon != f.Weapon ||
            ReferenceEquals(swing, f.Weapon.m_shared.m_attack) || ReferenceEquals(swing, f.Weapon.m_shared.m_secondaryAttack) ||
            swing.m_attackType is not (Attack.AttackType.Horizontal or Attack.AttackType.Vertical) ||
            swing.m_attackAnimation != f.Pattern.Moves[f.Move].Animation || !f.CanFight)
        {
            current.End(f, true);
            return;
        }
        // Humanoid.StartAttack clones the attack before assigning m_currentAttack.
        swing.m_hitThroughWalls = false;
        f.Swing = swing;
        f.Cycle.Started(Time.time);
        f.Stats.Start++;
        if (f.Cycle.Countering)
        {
            f.Stats.Counter++;
            f.Stats.BlockToStart = Time.time - f.BlockedAt;
        }
        f.Stats.Lead = Time.time - f.BeganAt;
        f.Stats.Last = "swing";
        current.attacks[swing] = f;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger))]
    private static bool Trigger(Attack __instance)
    {
        if (current == null || !current.attacks.TryGetValue(__instance, out var f)) return true;
        if (!f.SameController) { current.End(f, true); return true; }
        if (!f.CanFight || __instance.m_abortAttack) return false;
        if (!current.Enabled.Value) return true;
        if (!f.Cycle.Triggered) f.Stats.Impact = Time.time - f.BeganAt;
        f.Stats.Trigger++;
        f.Cycle.Triggered = true;
        if (!f.Target || f.Target.IsDead()) return false;
        // AI's narrow start tolerance (5° on these skeletons) must not replace the real blade's sweep.
        if (f.Cycle.Countering && (!f.Ready || !f.InRange(__instance.m_attackRange))) return false;
        return current.ClearLane(f, committed: true);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Attack), nameof(Attack.GetMeleeAttackDir))]
    private static void CommittedDirection(Attack __instance, ref Vector3 attackDir)
    {
        if (current == null || !current.attacks.TryGetValue(__instance, out var f) ||
            !EnemyRhythmRules.HoldsDirection(f.Pattern.Style) || !f.CanFight || !current.Enabled.Value) return;
        // Preserve pitch on inclines and the vector magnitude chosen by the game and combat mods.
        float horizontal = Mathf.Sqrt(attackDir.x * attackDir.x + attackDir.z * attackDir.z);
        attackDir.x = f.Direction.x * horizontal;
        attackDir.z = f.Direction.z * horizontal;
    }

    // For melee, the game has already filtered dodge invulnerability and populated the hit collider here.
    [HarmonyPostfix, HarmonyPatch(typeof(Attack), nameof(Attack.ModifyDamage))]
    private static void Contact(Attack __instance, HitData hitData)
    {
        if (current != null && current.attacks.TryGetValue(__instance, out var f) && hitData.m_hitCollider &&
            hitData.m_hitCollider.GetComponentInParent<Player>()) f.Cycle.Contact = true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Attack), nameof(Attack.Stop))]
    private static void Finished(Attack __instance)
    {
        if (current != null && current.attacks.TryGetValue(__instance, out var f))
            current.End(f, __instance.m_abortAttack || !f.CanFight || !current.Enabled.Value);
    }

    // The native blocker computes direction, parry, stagger, armour and the actual damage.
    [HarmonyPostfix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.IsBlocking))]
    private static void Guard(Humanoid __instance, ref bool __result)
    {
        if (__result || current == null || current.guards.Count == 0 ||
            !current.guards.TryGetValue(__instance, out var f)) return;
        if (current.Enabled.Value && f.Cycle.Guarding && Time.time < f.Cycle.Until &&
            f.CanFight && f.SameShield && !__instance.InAttack() && !__instance.InDodge()) __result = true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.BlockAttack))]
    private static void BeforeBlock(Humanoid __instance, HitData hit, out float __state)
    {
        __state = -1;
        if (current == null || !current.Enabled.Value || current.guards.Count == 0 ||
            !current.guards.TryGetValue(__instance, out var f) || !f.CanFight || !f.SameShield ||
            !f.Cycle.Guarding || Time.time >= f.Cycle.Until || hit == null || !hit.m_blockable) return;
        __state = hit.GetTotalBlockableDamage();
        f.Stats.Incoming++;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.BlockAttack))]
    private static void Riposte(Humanoid __instance, HitData hit, Character attacker, bool __result, float __state)
    {
        if (!__result || __state <= 0f || current == null || !current.guards.TryGetValue(__instance, out var f)) return;
        // BlockAttack returns true even if the hit broke the guard. Animator state may lag by one tick.
        bool held = EnemyRhythmRules.ShieldHeld(__instance.HaveStamina(), __instance.m_staggerDamage, __instance.GetStaggerTreshold());
        if (!current.Enabled.Value || !f.CanFight || !f.SameShield || !held)
        {
            if (!held) f.Stats.Broken++;
            current.End(f, true);
            return;
        }
        float remaining = hit.GetTotalBlockableDamage();
        if (!EnemyRhythmRules.ShieldAbsorbed(__result, __state, remaining, held)) return;
        f.Stats.Block++;
        f.Stats.Absorbed = __state - remaining;
        if (!f.Ready || !f.InReach || !f.Cycle.Parried(Time.time, attacker == f.Target, hit.m_ranged)) return;
        current.guards.Remove(__instance);
        f.Stats.CounterReady++;
        f.BlockedAt = Time.time;
        f.Stats.Last = "counter-ready";
        current.Signal(f, 4);
    }

    private bool ClearLane(Fighter f, bool committed = false)
    {
        if (EnemyRhythmRules.HoldsDirection(f.Pattern.Style))
        {
            var offset = Vector3.ProjectOnPlane(f.Target.transform.position - f.Actor.transform.position, Vector3.up);
            // After commitment, dodging leaves the swing in its original lane. The game's own
            // collision rays still stop at the wall and another player may be in that lane.
            if (!EnemyRhythmRules.InLane(f.Pattern.Style, offset.sqrMagnitude, Vector3.Dot(f.Direction, offset.normalized)))
                return committed;
        }
        if (!Blocked(f)) return true;
        if (!f.SawObstacle)
        {
            f.Stats.Blocked++;
            f.SawObstacle = true;
        }
        return false;
    }

    private bool Blocked(Fighter f)
    {
        var origin = f.Actor.GetCenterPoint();
        var delta = f.Target.GetCenterPoint() - origin;
        float length = delta.magnitude;
        if (length < .05f) return false;
        int n = Physics.RaycastNonAlloc(origin, delta / length, obstacles, length, wallMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var obj = obstacles[i].collider.transform;
            if (!obj.IsChildOf(f.Actor.transform) && !obj.IsChildOf(f.Target.transform)) return true;
        }
        return n == obstacles.Length;
    }

    private void ClearAttack(Fighter f)
    {
        if (f.Swing != null) attacks.Remove(f.Swing);
        guards.Remove(f.Actor);
        f.Swing = null;
        f.Weapon = null;
        f.Shield = null;
        f.Target = null;
    }

    private void ResetOwner(Fighter f)
    {
        End(f, true);
        f.Cycle.ResetOwner();
        f.ReportObstacleAfter = 0f;
        if (f.Actor && f.Actor.m_nview && f.Actor.m_nview.IsValid())
            f.OwnerRevision = f.Actor.m_nview.GetZDO().OwnerRevision;
        if (f.Pose) f.Pose.enabled = false;
    }

    private void End(Fighter f, bool cancelled)
    {
        if (cancelled && f.Cycle.ShowingPreparation(Time.time))
        {
            if (f.Pose) f.Pose.enabled = false;
            if (f.SameOwner && !f.Actor.IsDead()) Signal(f, EnemyRhythmRules.CancelCue);
        }
        bool attempt = f.Cycle.Phase is EnemyPhase.Prepare or EnemyPhase.Attack;
        bool connected = f.Cycle.Contact;
        if (f.Cycle.Countering)
        {
            if (f.Cycle.Phase == EnemyPhase.Prepare) f.Stats.CounterLost++;
            else if (connected) f.Stats.CounterContact++;
        }
        ClearAttack(f);
        float hold = f.Cycle.End(Time.time, cancelled);
        if (attempt)
        {
            f.Stats.Window = hold;
            if (connected) { f.Stats.Contact++; f.Stats.Last = "contact"; }
            else if (hold > 0) { f.Stats.Open++; f.Stats.Last = "miss"; }
            else { f.Stats.Cancel++; f.Stats.Last = "cancel"; }
            if (hold > f.Pattern.Opening) f.Stats.Tired++;
        }
        if (hold > 0)
        {
            f.OpenedAt = Time.time;
            Signal(f, hold > f.Pattern.Opening ? 3 : 2);
        }
    }

    public override void Tick()
    {
        if (!ReferenceEquals(world, ZNet.instance))
        {
            world = ZNet.instance;
            foreach (var f in busy) End(f, true);
            busy.Clear();
            counters.Clear();
            sources.Clear();
        }
        for (int i = busy.Count - 1; i >= 0; --i)
        {
            var f = busy[i];
            var cycle = f.Cycle;
            float now = Time.time;
            if (!f.SameOwner) ResetOwner(f);
            else if (!Enabled.Value || !f.Ai || !f.CanFight) End(f, true);
            else if (cycle.Phase == EnemyPhase.Prepare)
            {
                if (!f.Ready) End(f, true);
                else if (now > cycle.Deadline)
                {
                    // A missed AI update is not a dodge. Only award an opening for an escaped lane or cover.
                    bool timeout = f.InReach && ClearLane(f) && (!cycle.Countering || f.CanCounter);
                    if (timeout) f.Stats.Timeout++;
                    End(f, timeout);
                }
                else f.Ai.StopMoving();
            }
            else if (cycle.Phase == EnemyPhase.Open)
            {
                if (now >= cycle.Until)
                {
                    f.Stats.Recovered++;
                    f.Stats.Rest = now - f.OpenedAt;
                    End(f, true);
                }
                else f.Ai.StopMoving();
            }
            else if (cycle.Phase == EnemyPhase.Attack && (now > cycle.Until || f.Actor.m_currentAttack != f.Swing))
                End(f, true);
            if (cycle.Phase == EnemyPhase.Free) busy.RemoveAt(i);
        }
    }

    public override void Shutdown()
    {
        if (current == this) current = null;
        Terminal.commands.Remove("saga_rhythm");
        foreach (var f in fighters.Values) Release(f);
        fighters.Clear();
        profiles.Clear();
        sources.Clear();
        busy.Clear();
        attacks.Clear();
        guards.Clear();
        if (material) Object.Destroy(material);
    }
}
