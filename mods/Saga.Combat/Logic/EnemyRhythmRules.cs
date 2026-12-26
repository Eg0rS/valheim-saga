using System;

namespace Saga.Combat.Logic;

internal enum EnemyStyle { Maul, Stone, Guard, Hunter, Cleave, Branch, Rush, Thrust }
internal enum EnemyPhase { Free, Prepare, Attack, Open }

internal sealed class EnemyPattern
{
    internal readonly string Actor, Sound;
    internal readonly EnemyStyle Style;
    internal readonly float Prepare, Opening;
    internal readonly (string Weapon, string Animation)[] Moves;

    internal EnemyPattern(string actor, EnemyStyle style, float prepare, float opening, string sound,
        string weapon, string animation, params (string Weapon, string Animation)[] other)
    {
        (Actor, Style, Prepare, Opening, Sound) = (actor, style, prepare, opening, sound);
        Moves = new (string, string)[1 + other.Length];
        Moves[0] = (weapon, animation);
        Array.Copy(other, 0, Moves, 1, other.Length);
    }

    internal int IndexOf(string weapon, string animation)
    {
        for (int i = 0; i < Moves.Length; ++i)
            if (Moves[i].Weapon == weapon && Moves[i].Animation == animation) return i;
        return -1;
    }

    internal bool Matches(string weapon, string animation) => IndexOf(weapon, animation) >= 0;
}

internal static class EnemyRhythmRules
{
    // Exact actor + equipped item + trigger triples observed in the pack's ObjectDB and ZNetScene.
    internal static readonly EnemyPattern[] Patterns =
    {
        new("Troll", EnemyStyle.Maul, .62f, 1.30f, "sfx_troll_alerted", "troll_groundslam", "attack", ("troll_log_swing_v","swing_logv")),
        new("Troll_sleeping", EnemyStyle.Maul, .62f, 1.30f, "sfx_troll_alerted", "troll_groundslam", "attack", ("troll_log_swing_v","swing_logv")),
        new("BlacKForestTroll_RtD", EnemyStyle.Maul, .58f, 1.20f, "sfx_troll_alerted_RtD", "BlackForestMeleeTR3_RtD", "attack3"),
        new("StoneGolem", EnemyStyle.Stone, .72f, 1.45f, "sfx_stonegolem_second_start", "stonegolem_attack_doublesmash", "doublesmash", ("stonegolem_attack2_left_groundslam","attack2")),
        new("BlackForestGolem_RtD", EnemyStyle.Stone, .52f, 1.0f, "sfx_golem_alerted_RtD", "BlackForestGolemMelee2_RtD", "attack2"),
        new("Draugr_Elite", EnemyStyle.Guard, .38f, .85f, "sfx_metal_armor_block", "draugr_sword", "attack"),
        new("Draugr_Elite_sleeping", EnemyStyle.Guard, .38f, .85f, "sfx_metal_armor_block", "draugr_sword", "attack"),
        new("Skeleton_Poison", EnemyStyle.Guard, .40f, .80f, "sfx_skeleton_alerted", "skeleton_mace", "attack_mace"),
        new("SkeletonG_DoD", EnemyStyle.Guard, .40f, .80f, "sfx_metal_shield_block", "Sword_SkelG_DoD", "attack"),
        new("SkeletonR_DoD", EnemyStyle.Guard, .40f, .80f, "sfx_metal_shield_block", "Sword_SkelR_DoD", "attack"),
        new("Fenring", EnemyStyle.Hunter, .42f, .90f, "sfx_fenring_howl", "Fenring_attack_jump", "attack_jump"),
        new("DireWolf_DoD", EnemyStyle.Hunter, .34f, .70f, "sfx_wolf_alerted", "DireWolf_Attack3_DoD", "attack3"),
        new("CursedKnight_RtD", EnemyStyle.Cleave, .53f, 1.05f, "sfx_metal_armor_block", "CursedKnightMelee3_RtD", "attack4"),
        new("Berserker_RtD", EnemyStyle.Cleave, .48f, .96f, "sfx_metal_armor_block", "BerserkerAttack3_RtD", "attack3"),
        new("TreeEnt_DoD", EnemyStyle.Branch, .57f, 1.2f, "SFX_EntAlert_DoD", "Ent_Attack3Combo_DoD", "clawattack3combo", ("Ent_Attack2Combo_DoD","clawattack2combo")),
        new("BlacKForestTreeEnt_RtD", EnemyStyle.Branch, .61f, 1.25f, "SFX_EntAlert_DoD", "BlackForestMeleeTE3_RtD", "attack3"),
        new("Barka", EnemyStyle.Rush, .55f, 1.28f, "sfx_battering_ram_anticipation", "Barka_SlamDrive", "attack_slam_drive"),
        new("IceGolem_DoD", EnemyStyle.Stone, .68f, 1.35f, "sfx_icegolem_taunt", "icegolem_attack_doublesmash", "doublesmash", ("icegolem_attack2_left_groundslam", "attack2")),
        new("ObsidianGolem", EnemyStyle.Stone, .65f, 1.22f, "sfx_stonegolem_second_start", "stonegolem_attack_doublesmash", "doublesmash", ("stonegolem_attack2_left_groundslam", "attack2")),
        new("EarthElemental_DoD", EnemyStyle.Stone, .60f, 1.14f, "sfx_stonegolem_primary_start", "Element_AttackSmash_DoD", "attacksmash"),
        new("IceElemental_DoD", EnemyStyle.Stone, .65f, 1.20f, "sfx_icegolem_taunt", "IceElement_AttackSmash_DoD", "attacksmash"),
        new("FireElemental_DoD", EnemyStyle.Stone, .62f, 1.22f, "sfx_stonegolem_primary_start", "FireElement_AttackSmash_DoD", "attacksmash"),
        new("GoblinBrute", EnemyStyle.Maul, .56f, 1.18f, "sfx_goblinbrute_alerted", "GoblinBrute_RageAttack", "rageattack"),
        new("JotunWarrior", EnemyStyle.Cleave, .52f, .98f, "sfx_jotunwarrior_attack1", "JotunWarrior2HSword_attack_cleave", "attack_cleave", ("JotunWarrior2HAxe_attack_cleave", "attack_cleave")),
        new("ElakingLantern", EnemyStyle.Cleave, .42f, .85f, "sfx_elaking_alerted", "Elaking_AttackLantern", "attack_claws"),
        new("Charred_Melee", EnemyStyle.Thrust, .38f, .82f, "sfx_charred_melee_attack_lift", "charred_greatsword_thrust", "attack_thrust"),
        new("FallenValkyrie", EnemyStyle.Cleave, .46f, .92f, "sfx_fallenvalkyrie_alert", "fallenvalkyrie_claws", "attack_claws"),
        new("Moose", EnemyStyle.Rush, .47f, 1.04f, "sfx_moose_alert", "moose_horns", "attack_horn"),
        // The shipping morgen_animator declares attack_slam but no transition consumes it.
        // The bite enters attack_bite through AnyState and fires its own hit event.
        new("Morgen", EnemyStyle.Rush, .52f, 1.16f, "sfx_morgen_alert", "Morgen_bite", "attack_bite"),
        new("Morgen_NonSleeping", EnemyStyle.Rush, .52f, 1.16f, "sfx_morgen_alert", "Morgen_bite", "attack_bite"),
        new("NorthernTroll_RtD", EnemyStyle.Maul, .60f, 1.20f, "sfx_troll_alerted", "NorthernMelee2_RtD", "attack2"),
        new("Executioner_RtD", EnemyStyle.Cleave, .47f, .96f, "sfx_metal_armor_block", "ExecutionerMelee1_RtD", "attack1"),
        new("Asksvin", EnemyStyle.Rush, .48f, 1.08f, "sfx_asksvin_alert", "Asksvin_Pounce", "attack_pounce"),
        new("SeekerBrute", EnemyStyle.Rush, .48f, .92f, "sfx_battering_ram_anticipation", "SeekerBrute_ram", "attack_ram"),
        new("InfernalMinotaur", EnemyStyle.Cleave, .54f, 1.08f, "sfx_minotaur_alerted", "Minotaur_Attack3", "attack3"),
        new("Manticore_FC", EnemyStyle.Hunter, .46f, .92f, "sfx_manticora_chimera_alerted_RtD", "Manticore_Attack3_DoD", "attack3"),
        new("FaeWolfIce_RtD", EnemyStyle.Hunter, .40f, .78f, "sfx_wolf_alerted", "Wolf_Attack3frost_RtD", "attack3"),
        new("FaeWolfLightening_RtD", EnemyStyle.Hunter, .40f, .78f, "sfx_wolf_alerted", "Wolf_Attack3lightening_RtD", "attack3"),
        new("CrystalhideUrsar", EnemyStyle.Hunter, .47f, .88f, "sfx_bear_alerted", "Bear_Attack5", "Attack5"),
        new("MagmaSkarab", EnemyStyle.Thrust, .43f, .90f, "sfx_metal_armor_block", "Skarab_Attack1", "Stab Attack"),
        new("Demon_RtD", EnemyStyle.Rush, .56f, 1.05f, "sfx_demon_attack1_RtD", "DemonHornAttack_RtD", "attack1"),
        new("DragonBoar_RtD", EnemyStyle.Rush, .50f, .94f, "sfx_boar_alerted", "BoarAttck1_RtD", "attack1")
    };

    internal static bool HoldsDirection(EnemyStyle style) =>
        style is EnemyStyle.Hunter or EnemyStyle.Cleave or EnemyStyle.Maul or EnemyStyle.Stone
            or EnemyStyle.Rush or EnemyStyle.Thrust;

    // A non-positive threshold means the creature cannot be staggered by damage.
    internal static bool ShieldHeld(bool hasStamina, float stagger, float threshold) =>
        hasStamina && (threshold <= 0f || stagger < threshold);

    // MonsterAI tests distance to the target's near edge in 3D, even on stairs.
    internal static bool WithinReach(float separationSquared, float radius, float range) =>
        range > 0f && radius >= 0f && separationSquared >= 0f &&
        separationSquared < (range + radius) * (range + radius);

    internal static bool ShieldAbsorbed(bool processed, float before, float after, bool held) =>
        processed && held && before > 0f && after >= 0f && after < before;

    internal static bool InLane(EnemyStyle style, float separationSquared, float facingDot)
    {
        if (!HoldsDirection(style) || separationSquared <= .16f) return true;
        if (!(facingDot >= .80f)) return false;
        // A wide angular tolerance alone would require a 12 m sidestep on a 20 m approach.
        float sidewaysSquared = separationSquared * Math.Max(0, 1f - facingDot * facingDot);
        return style switch
        {
            EnemyStyle.Rush => sidewaysSquared <= 2f * 2f,
            EnemyStyle.Thrust => sidewaysSquared <= .82f * .82f,
            _ => true
        };
    }

    internal static bool AcceptSignal(long sender, long owner, long stamp, long last, double now, float duration) =>
        sender != 0 && sender == owner && stamp > last && stamp > 0 &&
        duration > 0f && stamp * .001 <= now + .15 && stamp * .001 + duration > now;

    // A target change can cancel one cue and start another on the same simulation tick.
    internal static long NextStamp(long now, long last) => Math.Max(now, last + 1);
    internal const int CancelCue = 5;
    internal static float CueDuration(EnemyPattern pattern, int code) => code switch
    {
        0 => pattern.Prepare,
        1 when pattern.Style == EnemyStyle.Guard => EnemyRhythmCycle.GuardDuration,
        2 => pattern.Opening,
        3 => pattern.Opening + EnemyRhythmCycle.Exhaustion,
        4 when pattern.Style == EnemyStyle.Guard => EnemyRhythmCycle.CounterLead,
        CancelCue => EnemyRhythmCycle.GuardDuration,
        _ => 0
    };

    // One seven-point streak per actor. Silhouettes remain distinguishable without colour or sound.
    internal static (float Side, float Lift, float Forward) Stroke(EnemyStyle style, int i, float weight, bool opening, bool counter = false)
    {
        float x = i / 3f - 1f, edge = Math.Abs(x), span = x * (.18f + .82f * weight);
        float arch = 1 - x * x;
        if (opening) return (.86f * span, -.12f - (.28f + .29f * arch) * weight, 1.03f);
        if (style == EnemyStyle.Guard && counter) return (.28f + .49f * span, .52f + .33f * span, 1.01f + .45f * arch * weight);
        return style switch
        {
            EnemyStyle.Maul => (span, .54f + .42f * weight + .34f * arch, .97f),
            EnemyStyle.Stone => (.87f * span, .26f + .73f * (1f - edge) + (i % 2) * .23f, 1.01f),
            EnemyStyle.Hunter => (.53f * span, -.23f, .92f + (1f - edge) * weight),
            EnemyStyle.Rush => (.78f * span, -.37f + .22f * edge, .72f + (1f - edge) * weight + .22f * weight),
            EnemyStyle.Thrust => (.12f * span, .19f + .36f * span, .87f + .85f * arch * weight),
            EnemyStyle.Guard => (-.32f + span * .32f - .15f * arch, .26f - .61f * span, 1.08f),
            EnemyStyle.Cleave => (span, .41f + .74f * span, 1.05f + .24f * arch),
            _ => (1.12f * span, .32f + (i % 2) * .24f, .75f + .53f * arch)
        };
    }

    internal static float Pose(float t, bool opening)
    {
        if (t <= 0f || t >= 1f || float.IsNaN(t)) return 0f;
        float peak = opening ? .23f : .72f;
        float u = t <= peak ? t / peak : (1f - t) / (1f - peak);
        return u * u * (3f - 2f * u);
    }

    internal static float CuePose(float t, int cue)
    {
        if (cue != 1) return Pose(t, cue is 2 or 3 or 4);
        if (!(t > 0f && t < 1f)) return 0f;
        // The elbow comes up promptly, stays over the chest, then releases the shield.
        float u = Math.Min(1f, Math.Min(t / .16f, (1f - t) / .16f));
        return u * u * (3f - 2f * u);
    }
}

// One state machine per eligible creature. A swing is always started by the game's own AI retry.
internal sealed class EnemyRhythmCycle
{
    internal EnemyPhase Phase { get; private set; }
    internal float Until { get; private set; }
    internal bool Guarding { get; private set; }
    internal bool Countering { get; private set; }
    internal bool Triggered, Contact;
    internal const float GuardDuration = .95f, CounterLead = .32f, CounterRetry = .45f, Exhaustion = .45f, Retry = .26f;
    internal float Deadline => Until + (Countering ? CounterRetry : Retry);
    private float guardReady, previousMiss = float.NegativeInfinity;
    private readonly EnemyPattern pattern;

    internal EnemyRhythmCycle(EnemyPattern pattern) => this.pattern = pattern;

    internal float Begin(float now, bool shield)
    {
        if (Phase != EnemyPhase.Free) return 0f;
        Guarding = pattern.Style == EnemyStyle.Guard && shield && now >= guardReady;
        if (Guarding) guardReady = now + 7f;
        Phase = EnemyPhase.Prepare;
        float delay = Guarding ? GuardDuration : pattern.Prepare;
        Until = now + delay;
        return delay;
    }

    internal bool Parried(float now, bool byTarget = true, bool ranged = false)
    {
        if (!Guarding || Phase != EnemyPhase.Prepare || now >= Until || !byTarget || ranged) return false;
        Guarding = false;
        Countering = true;
        // Even a block on the last frame grants the attacker the full reaction time.
        Until = now + CounterLead;
        return true;
    }

    internal bool MayStart(float now) => Phase == EnemyPhase.Prepare && now >= Until && now <= Deadline;
    internal bool LostFocus(bool friend, bool sameTarget, bool ready) =>
        Phase == EnemyPhase.Prepare && (friend || !sameTarget || !ready);
    internal bool ShowingPreparation(float now) => Phase == EnemyPhase.Prepare && now < Until;

    internal void ResetOwner()
    {
        Phase = EnemyPhase.Free;
        Guarding = Countering = Triggered = Contact = false;
        Until = guardReady = 0f;
        previousMiss = float.NegativeInfinity;
    }

    internal void Started(float now)
    {
        Phase = EnemyPhase.Attack;
        Guarding = false;
        Until = now + 8f;
    }

    internal float End(float now, bool cancelled)
    {
        bool miss = !cancelled && (Phase == EnemyPhase.Prepare || (Phase == EnemyPhase.Attack && Triggered && !Contact));
        if (Contact) previousMiss = float.NegativeInfinity;
        Guarding = Countering = Triggered = Contact = false;
        Phase = EnemyPhase.Free;
        if (!miss) return 0f;
        bool tired = now - previousMiss <= 10f;
        previousMiss = tired ? float.NegativeInfinity : now;
        float duration = pattern.Opening + (tired ? Exhaustion : 0f);
        if (tired) guardReady = Math.Max(guardReady, now + 7f);
        Phase = EnemyPhase.Open;
        Until = now + duration;
        return duration;
    }
}
