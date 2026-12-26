using System;
using System.Linq;
using Saga.Combat.Logic;
using Xunit;

namespace Saga.Combat.Tests;

public sealed class EnemyRhythmTests
{
    private static EnemyPattern Pattern(string actor) => EnemyRhythmRules.Patterns.Single(x => x.Actor == actor);

    [Theory]
    [InlineData("Morgen")]
    [InlineData("Morgen_NonSleeping")]
    public void MorgenSignalsTheReachableBiteOnly(string actor)
    {
        var profile = Pattern(actor);
        Assert.Equal(EnemyStyle.Rush,profile.Style);
        Assert.Equal(.52f,profile.Prepare);
        Assert.True(profile.Matches("Morgen_bite","attack_bite"));
        Assert.False(profile.Matches("Morgen_bodyslam","attack_slam"));
        Assert.False(profile.Matches("Morgen_bite","attack_slam"));
        Assert.False(profile.Matches("Morgen_bodyslam","attack_bite"));
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, false)]
    public void FreshActionCanReplaceAStalePreparationInTheSameTick(bool friend,bool sameTarget,bool ready,bool replace)
    {
        var cycle=new EnemyRhythmCycle(Pattern("SkeletonR_DoD"));
        Assert.False(cycle.LostFocus(friend,sameTarget,ready));
        cycle.Begin(10,true);
        Assert.True(cycle.ShowingPreparation(10.2f));
        Assert.Equal(replace,cycle.LostFocus(friend,sameTarget,ready));
        if(replace)
        {
            Assert.Equal(0f,cycle.End(10.2f,true));
            Assert.False(cycle.ShowingPreparation(10.2f));
            Assert.True(cycle.Begin(10.2f,false)>0);
        }
        Assert.False(cycle.ShowingPreparation(cycle.Until));
        cycle.Started(11);
        Assert.False(cycle.LostFocus(true,false,false));
    }

    [Fact]
    public void SameTickCancellationIsOrderedAndCannotEraseAReplacementCue()
    {
        var pattern=Pattern("Troll");
        long start=EnemyRhythmRules.NextStamp(3000,0);
        long cancel=EnemyRhythmRules.NextStamp(3000,start);
        long replace=EnemyRhythmRules.NextStamp(3000,cancel);
        float duration=EnemyRhythmRules.CueDuration(pattern,EnemyRhythmRules.CancelCue);
        Assert.True(EnemyRhythmRules.AcceptSignal(3,3,cancel,start,3.0,duration));
        Assert.True(EnemyRhythmRules.AcceptSignal(3,3,replace,cancel,3.0,pattern.Prepare));
        Assert.False(EnemyRhythmRules.AcceptSignal(3,3,cancel,replace,3.0,duration));
        Assert.False(EnemyRhythmRules.AcceptSignal(2,3,cancel,start,3.0,duration));
        Assert.False(EnemyRhythmRules.AcceptSignal(3,3,cancel,start,4.0,duration));
        Assert.Equal(0f,EnemyRhythmRules.CueDuration(pattern,4));
        Assert.Equal(0f,EnemyRhythmRules.CueDuration(pattern,6));
        Assert.Equal(EnemyRhythmCycle.CounterLead,EnemyRhythmRules.CueDuration(Pattern("SkeletonR_DoD"),4));
    }

    [Fact]
    public void RestrictedToEightFamiliesAndExactItemTriggerPairs()
    {
        var patterns = EnemyRhythmRules.Patterns;
        Assert.Equal(42, patterns.Select(x => x.Actor).Distinct().Count());
        Assert.Equal(8, patterns.Select(x => x.Style).Distinct().Count());
        Assert.Equal(49, patterns.Sum(x => x.Moves.Length));
        foreach (var actor in new[] { "FrozenKing", "FrozenKing_p2", "FrozenKing_p3", "RP_Poseidon_P1",
                     "RP_Poseidon_P2", "RP_Poseidon_P3", "RP_Hel_P1", "RP_Hel_P2", "Troll_Summoned",
                     "BMR_SummonTroll", "RP_Lost_Troll", "RP_DeadSentinel", "Skeleton_Friendly", "Player" })
            Assert.DoesNotContain(patterns, x => x.Actor == actor);
        Assert.True(Pattern("Troll").Matches("troll_groundslam", "attack"));
        Assert.False(Pattern("Troll").Matches("troll_punch", "punch"));
        Assert.False(Pattern("Troll").Matches("troll_throw", "throw"));
        Assert.False(Pattern("Troll").Matches("troll_groundslam", "throw"));
        Assert.False(Pattern("Troll").Matches("Troll_Groundslam", "attack"));
        Assert.False(Pattern("CursedKnight_RtD").Matches("CursedKnightSpell_RtD", "attack3"));
        Assert.False(Pattern("Fenring").Matches(null, "attack_jump"));
        Assert.True(Pattern("Barka").Matches("Barka_SlamDrive", "attack_slam_drive"));
        Assert.False(Pattern("Barka").Matches("Barka_Backslam", "attack_back_slam"));
        Assert.True(Pattern("Charred_Melee").Matches("charred_greatsword_thrust", "attack_thrust"));
        Assert.False(Pattern("Charred_Melee").Matches("charred_greatsword_thrustfeint", "attack_thrustfeint"));
        Assert.False(Pattern("MagmaSkarab").Matches("Skarab_Attack3", "Cast Spell"));
        Assert.False(Pattern("FallenValkyrie").Matches("fallenvalkyrie_taunt", "taunt"));
    }

    [Theory]
    [InlineData("Troll")]
    [InlineData("StoneGolem")]
    [InlineData("Draugr_Elite")]
    [InlineData("Fenring")]
    [InlineData("Berserker_RtD")]
    [InlineData("TreeEnt_DoD")]
    [InlineData("Barka")]
    [InlineData("Charred_Melee")]
    public void AStrikeHasOneNativeStartAndAnOpeningOnlyAfterAMiss(string actor)
    {
        var pattern = Pattern(actor);
        var cycle = new EnemyRhythmCycle(pattern);
        Assert.Equal(pattern.Prepare, cycle.Begin(0, false));
        Assert.False(cycle.MayStart(pattern.Prepare - .01f));
        Assert.True(cycle.MayStart(pattern.Prepare));
        Assert.False(cycle.MayStart(pattern.Prepare + EnemyRhythmCycle.Retry + .01f));
        cycle.Started(pattern.Prepare);
        Assert.False(cycle.MayStart(pattern.Prepare));
        cycle.Triggered = true;
        Assert.Equal(pattern.Opening, cycle.End(2f, false));
        Assert.Equal(EnemyPhase.Open, cycle.Phase);
        Assert.Equal(0f, cycle.Begin(2.01f, true));
        Assert.Equal(0f, cycle.End(cycle.Until, true));
        Assert.Equal(EnemyPhase.Free, cycle.Phase);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void AbortOwnerLossOrAnyPlayerContactCancelsTheOpening(bool cancelled, bool triggered, bool contact)
    {
        var s = new EnemyRhythmCycle(Pattern("TreeEnt_DoD"));
        s.Begin(5, false);
        s.Started(6);
        s.Triggered = triggered;
        s.Contact = contact;
        Assert.Equal(0, s.End(7, cancelled));
        Assert.Equal(EnemyPhase.Free, s.Phase);
        Assert.False(s.Contact || s.Triggered || s.Guarding);
    }

    [Fact]
    public void OnlyEquippedShieldCanRespondAndCounterIsBounded()
    {
        var guard = new EnemyRhythmCycle(Pattern("SkeletonG_DoD"));
        Assert.Equal(EnemyRhythmCycle.GuardDuration, guard.Begin(0, true));
        Assert.True(guard.Guarding);
        Assert.True(guard.Parried(.03f));
        Assert.False(guard.Parried(.04f));
        Assert.False(guard.MayStart(.34f));
        Assert.True(guard.MayStart(.36f));
        guard.Started(.36f);
        guard.End(1, true);
        guard.Begin(3, true);
        Assert.False(guard.Guarding);
        guard.End(4, true);
        guard.Begin(9, false);
        Assert.False(guard.Guarding);
        guard.End(10, true);
        guard.Begin(11, true);
        Assert.True(guard.Guarding);
        Assert.False(guard.Parried(12));
        var troll = new EnemyRhythmCycle(Pattern("Troll"));
        troll.Begin(0, true);
        Assert.False(troll.Guarding);
    }

    [Fact]
    public void BrokenShieldCannotCounterEvenBeforeAnimatorHasEnteredStagger()
    {
        Assert.False(EnemyRhythmRules.ShieldHeld(false, 0, 100));
        Assert.False(EnemyRhythmRules.ShieldHeld(true, 100, 100));
        Assert.False(EnemyRhythmRules.ShieldHeld(true, 101, 100));
        Assert.True(EnemyRhythmRules.ShieldHeld(true, 99.9f, 100));
        Assert.True(EnemyRhythmRules.ShieldHeld(true, 0, 0));
    }

    [Theory]
    [InlineData(true, 10, 4, true, true)]
    [InlineData(true, 10, 0, true, true)]
    [InlineData(true, 10, 4, false, false)]
    [InlineData(false, 10, 0, true, false)]
    [InlineData(true, 10, 10, true, false)]
    [InlineData(true, 0, 0, true, false)]
    [InlineData(true, 1, 2, true, false)]
    [InlineData(true, 1, -1, true, false)]
    public void GuardPostureAloneDoesNotCountAsAbsorbedDamage(bool result, float before, float after, bool held, bool block)
        => Assert.Equal(block, EnemyRhythmRules.ShieldAbsorbed(result, before, after, held));

    [Fact]
    public void LastFrameBlockStillGrantsFullLeadAndOnlyOneNativeStart()
    {
        var c = new EnemyRhythmCycle(Pattern("SkeletonR_DoD"));
        c.Begin(1, true);
        Assert.False(c.Parried(1.02f, byTarget: false));
        Assert.False(c.Parried(1.1f, ranged: true));
        Assert.True(c.Guarding);
        float blocked = c.Until - .001f;
        Assert.True(c.Parried(blocked));
        Assert.True(c.Countering);
        Assert.False(c.Guarding);
        Assert.False(c.Parried(blocked));
        Assert.Equal(blocked + .32f, c.Until);
        Assert.False(c.MayStart(c.Until - .001f));
        Assert.True(c.MayStart(c.Until));
        Assert.True(c.MayStart(c.Until + .44f));
        Assert.False(c.MayStart(c.Until + .46f));
        c.Started(c.Until);
        Assert.False(c.MayStart(c.Until));
        c.Triggered = c.Contact = true;
        Assert.Equal(0f, c.End(4, false));
        Assert.False(c.Countering);
    }

    [Fact]
    public void OwnershipTransferCancelsGuardAndForgetsStaleFatigue()
    {
        var p = Pattern("SkeletonR_DoD");
        var c = new EnemyRhythmCycle(p);
        c.Begin(0, false);
        c.End(1, false);
        c.End(2, true);
        c.Begin(3, true);
        Assert.True(c.Parried(3.2f));
        c.ResetOwner();
        Assert.False(c.MayStart(3.6f));
        Assert.False(c.Countering);
        Assert.False(c.Guarding);
        Assert.Equal(EnemyPhase.Free, c.Phase);
        c.Begin(3.7f, true);
        Assert.True(c.Guarding);
        Assert.Equal(p.Opening, c.End(5f, false));
        c.ResetOwner();
        Assert.Equal(EnemyPhase.Free, c.Phase);
    }

    [Fact]
    public void ReachMatchesNativeDistanceAndIncludesVerticalSeparation()
    {
        Assert.True(EnemyRhythmRules.WithinReach(1.8f * 1.8f, .4f, 1.6f));
        Assert.False(EnemyRhythmRules.WithinReach(2f * 2f, .4f, 1.6f));
        Assert.False(EnemyRhythmRules.WithinReach(1.8f * 1.8f + 1f, .4f, 1.6f));
        Assert.False(EnemyRhythmRules.WithinReach(0f, .4f, 0f));
        Assert.False(EnemyRhythmRules.WithinReach(float.NaN, .4f, 1.6f));
    }

    [Fact]
    public void GuardHoldsItsSilhouetteThenCounterSwitchesHandsWithoutRelyingOnColour()
    {
        foreach (float t in new[] { .18f, .5f, .81f }) Assert.Equal(1f, EnemyRhythmRules.CuePose(t, 1));
        foreach (int cue in new[] { 1, 4 })
        foreach (float t in new[] { 0f, 1f, float.NaN }) Assert.Equal(0f, EnemyRhythmRules.CuePose(t, cue));
        Assert.True(EnemyRhythmRules.Stroke(EnemyStyle.Guard, 3, 1, false).Side < 0);
        Assert.True(EnemyRhythmRules.Stroke(EnemyStyle.Guard, 3, 1, false, true).Side > 0);
        var blocking = EnemyRig.Motion(EnemyStyle.Guard, .3f, 1, 0);
        var answering = EnemyRig.Motion(EnemyStyle.Guard, .3f, 4, 0);
        Assert.True(blocking.Left < blocking.Right && answering.Right < answering.Left);
    }

    [Fact]
    public void TwoMissesCostExtraRecoveryAndAnImmediateShieldRefreshIsImpossible()
    {
        var fighter = Pattern("SkeletonR_DoD");
        var c = new EnemyRhythmCycle(fighter);
        c.Begin(1, true);
        Assert.Equal(fighter.Opening, c.End(2, false));
        c.End(3, true);
        c.Begin(7, false);
        Assert.Equal(fighter.Opening + EnemyRhythmCycle.Exhaustion, c.End(8, false));
        c.End(10, true);
        c.Begin(11, true);
        Assert.False(c.Guarding);
        Assert.Equal(fighter.Opening, c.End(12, false));
        c.End(13, true);
        c.Begin(23, true);
        Assert.True(c.Guarding);
        Assert.Equal(fighter.Opening, c.End(24, false));
    }

    [Fact]
    public void SideStepEscapesCommittedLungesButDoesNotTurnEveryMeleeIntoALunge()
    {
        Assert.True(EnemyRhythmRules.InLane(EnemyStyle.Hunter, 16, .95f));
        Assert.False(EnemyRhythmRules.InLane(EnemyStyle.Hunter, 16, .25f));
        Assert.False(EnemyRhythmRules.InLane(EnemyStyle.Stone, 16, -.25f));
        Assert.False(EnemyRhythmRules.InLane(EnemyStyle.Cleave, 1, 0));
        Assert.False(EnemyRhythmRules.InLane(EnemyStyle.Maul, 1, .79f));
        Assert.True(EnemyRhythmRules.InLane(EnemyStyle.Guard, 2, .5f));
        Assert.True(EnemyRhythmRules.InLane(EnemyStyle.Hunter, .01f, 0));
    }

    [Theory]
    [InlineData(20, 1.8f, true)]
    [InlineData(20, 2.2f, false)]
    [InlineData(6, -2.2f, false)]
    [InlineData(6, -1.8f, true)]
    [InlineData(-6, 0, false)]
    public void RushDirectionStaysDodgeableOnLongApproaches(float forward, float side, bool inLane)
    {
        float square = forward * forward + side * side;
        Assert.Equal(inLane, EnemyRhythmRules.InLane(EnemyStyle.Rush, square, forward / MathF.Sqrt(square)));
        Assert.False(EnemyRhythmRules.InLane(EnemyStyle.Thrust, 5f, 2f / MathF.Sqrt(5f)));
        Assert.True(EnemyRhythmRules.InLane(EnemyStyle.Thrust, 4f, 1f));
    }

    [Fact]
    public void ShapesAreReadableWithoutColourAndReturnToOneRecoveryShape()
    {
        var styles = Enum.GetValues<EnemyStyle>();
        var silhouettes = styles.Select(s => Enumerable.Range(0, 7).Select(i =>
            EnemyRhythmRules.Stroke(s, i, 1, false)).ToArray()).ToArray();
        for (int i = 0; i < styles.Length; ++i)
        {
            for (int j = i + 1; j < styles.Length; ++j)
                Assert.False(silhouettes[i].SequenceEqual(silhouettes[j]));
            for (int k = 0; k < 7; ++k)
            {
                var vertex = silhouettes[i][k];
                Assert.InRange(vertex.Side, -1.2f, 1.2f);
                Assert.InRange(vertex.Forward, 0, 2);
                Assert.InRange(vertex.Lift, -1f, 1.5f);
                Assert.Equal(EnemyRhythmRules.Stroke(EnemyStyle.Guard, k, 1, true),
                    EnemyRhythmRules.Stroke(styles[i], k, 1, true));
            }
        }
    }

    [Fact]
    public void ExactRigNamesIncludeConditionalSleepingVariantsWithoutMatchingBossesOrClones()
    {
        foreach (var actor in EnemyRhythmRules.Patterns)
        {
            var rig = EnemyRig.For(actor.Actor);
            Assert.StartsWith("Visual/", rig.Root);
            Assert.True((rig.Right != null && rig.Left != null) || rig.Neck != null);
            Assert.Null(EnemyRig.For(actor.Actor + "(Clone)").Root);
        }
        Assert.Equal(EnemyRig.For("Troll"), EnemyRig.For("Troll_sleeping"));
        Assert.Equal(EnemyRig.For("Draugr_Elite"), EnemyRig.For("Draugr_Elite_sleeping"));
        Assert.Null(EnemyRig.For("FrozenKing").Root);
        Assert.Null(EnemyRig.For("RP_Hel_P2").Root);
        Assert.Null(EnemyRig.For("RP_Poseidon_P3").Root);
    }

    [Fact]
    public void JointOffsetsStayBoundedAndAlwaysReturnToNeutral()
    {
        foreach (var p in EnemyRhythmRules.Patterns)
        for (int move = 0; move < p.Moves.Length; move++)
        for (int cue = 0; cue <= 4; cue++)
        {
            foreach (float t in new[] { -.01f, 0, 1, 1.1f, float.NaN })
                Assert.Equal(default, EnemyRig.Motion(p.Style, t, cue, move));
            for (int frame = 1; frame < 60; frame++)
            {
                var (right, left, neck, jaw) = EnemyRig.Motion(p.Style, frame / 60f, cue, move);
                Assert.InRange(right, -26, 26);
                Assert.InRange(left, -26, 26);
                Assert.InRange(neck, -13, 13);
                Assert.InRange(jaw, -17, 17);
            }
        }
    }

    [Fact]
    public void LeadShoulderTracksTheMoveAndRecoveryTelegraphsExhaustion()
    {
        var smash = EnemyRig.Motion(EnemyStyle.Stone, .72f, 0, 0);
        var left = EnemyRig.Motion(EnemyStyle.Stone, .72f, 0, 1);
        Assert.Equal(smash.Left, smash.Right);
        Assert.True(left.Left < left.Right && left.Left < smash.Left);
        var guard = EnemyRig.Motion(EnemyStyle.Guard, .72f, 1, 0);
        var counter = EnemyRig.Motion(EnemyStyle.Guard, .72f, 4, 0);
        Assert.True(guard.Left < guard.Right && counter.Left > counter.Right);
        var tired = EnemyRig.Motion(EnemyStyle.Guard, .23f, 3, 0);
        var ordinary = EnemyRig.Motion(EnemyStyle.Guard, .23f, 2, 0);
        Assert.True(tired.Right > ordinary.Right && ordinary.Right > 0);
        var wolf = EnemyRig.Motion(EnemyStyle.Hunter, .72f, 0, 0);
        Assert.True(wolf.Neck > 0 && wolf.Jaw < 0);
    }

    [Fact]
    public void RejectsOldRepeatedForeignOrFutureCues()
    {
        Assert.True(EnemyRhythmRules.AcceptSignal(37, 37, 9980, 9800, 10, .45f));
        Assert.False(EnemyRhythmRules.AcceptSignal(0, 0, 9980, 9800, 10, .45f));
        Assert.False(EnemyRhythmRules.AcceptSignal(37, 22, 9980, 9800, 10, .45f));
        Assert.False(EnemyRhythmRules.AcceptSignal(37, 37, 9980, 9980, 10, .45f));
        Assert.False(EnemyRhythmRules.AcceptSignal(37, 37, 9980, 8800, 11, .45f));
        Assert.False(EnemyRhythmRules.AcceptSignal(37, 37, 10160, 8800, 10, .45f));
        Assert.False(EnemyRhythmRules.AcceptSignal(37, 37, 10100, 8800, 10, 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimationEnvelopeReturnsToRestWithoutOvershoot(bool recovery)
    {
        Assert.Equal(0f, EnemyRhythmRules.Pose(0, recovery));
        Assert.Equal(1f, EnemyRhythmRules.Pose(recovery ? .23f : .72f, recovery));
        Assert.Equal(0f, EnemyRhythmRules.Pose(1, recovery));
        for (int i = -10; i <= 110; i++) Assert.InRange(EnemyRhythmRules.Pose(i / 100f, recovery), 0, 1);
    }
}
