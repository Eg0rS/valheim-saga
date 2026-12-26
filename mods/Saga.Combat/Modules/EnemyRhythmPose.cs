using Saga.Combat.Logic;
using UnityEngine;

namespace Saga.Combat.Modules;

internal sealed partial class EnemyRhythm
{
    private Material material;
    private float nextSound;

    private void Signal(Fighter f, int code)
    {
        if (!ZNet.instance || ZRoutedRpc.instance == null || !f.Actor.m_nview.IsOwner()) return;
        long started = EnemyRhythmRules.NextStamp((long)(ZNet.instance.GetTimeSeconds() * 1000.0), f.LastSent);
        f.LastSent = started;
        float yaw = Mathf.Atan2(f.Direction.x, f.Direction.z) * Mathf.Rad2Deg;
        f.Actor.m_nview.InvokeRPC(ZNetView.Everybody, CueRpc, code | (f.Move << 3), started, yaw);
    }

    private void Receive(Fighter f, long sender, int code, long stamp, float yaw)
    {
        if (headless || !Enabled.Value || !Player.m_localPlayer || !ZNet.instance ||
            float.IsNaN(yaw) || Mathf.Abs(yaw) > 180.01f ||
            !f.SameController || !f.Actor.m_nview || !f.Actor.m_nview.IsValid() || f.Actor.IsDead() ||
            f.Actor.IsTamed() || (f.Actor.transform.position - Player.m_localPlayer.transform.position).sqrMagnitude > 42f * 42f)
            return;
        int move = code >> 3;
        if (move < 0 || move >= f.Pattern.Moves.Length) return;
        code &= 7;
        float duration = EnemyRhythmRules.CueDuration(f.Pattern, code);
        double now = ZNet.instance.GetTimeSeconds();
        if (duration == 0 || !EnemyRhythmRules.AcceptSignal(sender, f.Actor.m_nview.GetZDO().GetOwner(),
                stamp, f.LastCue, now, duration)) return;
        f.LastCue = stamp;
        if (code == EnemyRhythmRules.CancelCue)
        {
            if (f.Pose) f.Pose.enabled = false;
            return;
        }
        if (!material)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            if (shader) material = new Material(shader);
        }
        if (!f.Pose) f.Pose = f.Actor.gameObject.AddComponent<EnemyRhythmPose>();
        var stats = Counter(f.Pattern, f.Pattern.Moves[move].Weapon);
        f.Pose.Play(f.Actor, f.Pattern, code, move, duration, (float)(now - stamp * .001), yaw, material, stats);
        if (code > 1 || Time.time < nextSound || !ZNetScene.instance) return;
        var source = ZNetScene.instance.GetPrefab(f.Pattern.Sound);
        if (!source) return;
        nextSound = Time.time + .22f;
        bool previous = ZNetView.m_forceDisableInit;
        try
        {
            ZNetView.m_forceDisableInit = true;
            var sound = Object.Instantiate(source, f.Actor.GetCenterPoint(), Quaternion.identity);
            stats.Sound++;
            Object.Destroy(sound, 4f);
        }
        finally { ZNetView.m_forceDisableInit = previous; }
    }
}

// Local-only animation layer. Never reposition the character, a hitbox, an attack origin or a network view.
internal sealed class EnemyRhythmPose : MonoBehaviour
{
    private struct Joint
    {
        private Transform bone;
        private Quaternion initial, applied;
        private bool modified;

        internal void Select(Transform value)
        {
            Restore();
            bone = value && !value.GetComponentInChildren<Collider>(true) &&
                !value.GetComponentInChildren<ZNetView>(true) ? value : null;
        }

        internal bool Turn(Vector3 axis, float angle)
        {
            if (!bone || !bone.parent || Mathf.Abs(angle) < .001f) return false;
            initial = bone.localRotation;
            applied = Quaternion.AngleAxis(angle, bone.parent.InverseTransformDirection(axis)) * initial;
            bone.localRotation = applied;
            modified = true;
            return true;
        }

        internal void Restore()
        {
            // The Animator or a higher-priority mod may already have supplied the next pose.
            if (modified && bone && Mathf.Abs(Quaternion.Dot(bone.localRotation, applied)) > .999999f)
                bone.localRotation = initial;
            modified = false;
        }
    }

    private Humanoid actor;
    private EnemyPattern pattern;
    private Joint right, left, neck, jaw;
    private LineRenderer streak;
    private float start, duration, radius;
    private int code, moveIndex;
    private Color color;
    private Vector3 direction;
    private EnemyRhythm.Counts firstFrame, firstPose;
    private long owner;
    private ushort revision;
    private RuntimeAnimatorController controller;

    internal void Play(Humanoid unit, EnemyPattern data, int signal, int move, float seconds, float elapsed, float yaw,
        Material shared, EnemyRhythm.Counts stats)
    {
        actor = unit;
        owner = unit.m_nview.GetZDO().GetOwner();
        revision = unit.m_nview.GetZDO().OwnerRevision;
        controller = unit.m_animator.runtimeAnimatorController;
        pattern = data;
        code = signal;
        moveIndex = move;
        firstPose = firstFrame = signal < 2 ? stats : null;
        duration = seconds;
        start = Time.time - Mathf.Max(0, elapsed);
        direction = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        radius = Mathf.Clamp(actor.GetRadius(), .4f, 1.8f);
        BindBones();
        color = signal switch
        {
            2 or 3 => new Color(.57f, .84f, .64f),
            4 => new Color(1f, .38f, .1f),
            _ => data.Style switch
            {
                EnemyStyle.Stone => new Color(.46f, .81f, 1f),
                EnemyStyle.Hunter => new Color(1f, .52f, .18f),
                EnemyStyle.Rush => new Color(.96f, .62f, .28f),
                EnemyStyle.Thrust => new Color(1f, .84f, .61f),
                EnemyStyle.Branch => new Color(.92f, .73f, .29f),
                EnemyStyle.Guard => new Color(.94f, .85f, .61f),
                _ => new Color(1f, .49f, .22f)
            }
        };
        if (!streak && shared)
        {
            var trail = new GameObject("RP_EnemyRhythm");
            trail.transform.SetParent(transform, false);
            streak = trail.AddComponent<LineRenderer>();
            streak.sharedMaterial = shared;
            streak.positionCount = 7;
            streak.useWorldSpace = true;
            streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            streak.receiveShadows = false;
        }
        if (streak) streak.enabled = true;
        enabled = true;
    }

    private void BindBones()
    {
        var rig = EnemyRig.For(pattern.Actor);
        var basis = string.IsNullOrEmpty(rig.Root) ? null : actor.transform.Find(rig.Root);
        Transform FindBone(string path) => basis && !string.IsNullOrEmpty(path) ? basis.Find(path) : null;
        var r = FindBone(rig.Right);
        var l = FindBone(rig.Left);
        right.Select(r);
        left.Select(l);
        neck.Select(FindBone(rig.Neck));
        jaw.Select(FindBone(rig.Jaw));
    }

    private void Restore()
    {
        right.Restore();
        left.Restore();
        neck.Restore();
        jaw.Restore();
    }

    private void Update() => Restore();

    private void LateUpdate()
    {
        if (!EnemyRhythm.Showing || !actor || actor.IsDead() || actor.IsStaggering() || !actor.m_nview || !actor.m_nview.IsValid() ||
            actor.m_nview.GetZDO().GetOwner() != owner || actor.m_nview.GetZDO().OwnerRevision != revision ||
            !actor.m_animator || actor.m_animator.runtimeAnimatorController != controller || actor.IsTamed())
        {
            enabled = false;
            return;
        }
        float t = (Time.time - start) / duration;
        if (t >= 1f) { enabled = false; return; }
        bool opening = code is 2 or 3;
        float w = EnemyRhythmRules.CuePose(t, code);
        var angles = EnemyRig.Motion(pattern.Style, t, code, moveIndex);
        var pitch = actor.transform.right;
        bool posed = right.Turn(pitch, angles.Right);
        posed |= left.Turn(pitch, angles.Left);
        posed |= neck.Turn(pitch, angles.Neck);
        posed |= jaw.Turn(pitch, angles.Jaw);
        if (posed && firstPose != null) { firstPose.Articulated++; firstPose = null; }
        var side = Vector3.Cross(Vector3.up, direction);
        if (!streak) return;
        if (firstFrame != null && w > 0) { firstFrame.Shown++; firstFrame = null; }
        // A short curved glint near the raised weapon, folding downward during the punish window.
        var center = actor.GetCenterPoint();
        for (int i = 0; i < 7; i++)
        {
            var point = EnemyRhythmRules.Stroke(pattern.Style, i, w, opening, code == 4);
            var offset = side * point.Side + Vector3.up * point.Lift + direction * point.Forward;
            streak.SetPosition(i, center + radius * offset);
        }
        color.a = w * .91f;
        streak.startColor = streak.endColor = color;
        streak.startWidth = streak.endWidth = (.018f + .042f * radius) * w;
    }

    private void OnDisable()
    {
        Restore();
        if (streak) streak.enabled = false;
    }

    private void OnDestroy()
    {
        if (streak) Object.Destroy(streak.gameObject);
    }
}
