namespace Saga.Combat.Logic;

// Root-relative paths from the R2 rig dump. The two sleeping variants use their awake
// counterpart only if that exact hierarchy also exists on the live instance.
internal readonly struct EnemyRig
{
    internal readonly string Root, Right, Left, Neck, Jaw;
    private EnemyRig(string root, string right, string left, string neck = null, string jaw = null) =>
        (Root, Right, Left, Neck, Jaw) = (root, right, left, neck, jaw);

    internal static EnemyRig For(string actor) => actor switch
    {
        "Troll" or "Troll_sleeping" => new("Visual/Armature/Root/Spine0/Spine1/Spine2", "RightShoulder/RightArm", "LeftShoulder/LeftArm", null, "Head/Jaw"),
        "StoneGolem" or "IceGolem_DoD" or "ObsidianGolem" => new("Visual/Armature/Root/Hip/Spine0/Spine1/Spine2", "Shoulder.r/Upperarm.r", "Shoulder.l/Upperarm.l"),
        "Draugr_Elite" or "Draugr_Elite_sleeping" => new("Visual/_draugr_base/Armature/Hips/Spine0/Spine1/Spine2", "RightShoulder/RightArm", "LeftShoulder/LeftArm"),
        "Skeleton_Poison" or "SkeletonG_DoD" or "SkeletonR_DoD" => new("Visual/_skeleton_base/Armature/Hips/Spine/Spine1/Spine2", "RightShoulder/RightArm", "LeftShoulder/LeftArm", "Neck", "Neck/Head/Jaw"),
        "Fenring" => new("Visual/Armature/Root/Hips/Spine/Spine1/Spine2", "RightShoulder/RightArm", "LeftShoulder/LeftArm", "Neck", "Neck/Head/Jaw"),
        "DireWolf_DoD" => new("Visual/WolfSmooth/CG/Pelvis/Spine/Spine1/Spine2/Neck", null, null, "Head", "Head/Jaw"),
        "TreeEnt_DoD" => new("Visual/root/OAK_TEE_ENT_/OAK_TEE_ENT_ Pelvis/OAK_TEE_ENT_ Spine/OAK_TEE_ENT_ Spine1", "OAK_TEE_ENT_ R Clavicle/OAK_TEE_ENT_ R UpperArm", "OAK_TEE_ENT_ L Clavicle/OAK_TEE_ENT_ L UpperArm", "OAK_TEE_ENT_ Neck"),
        "BlacKForestTreeEnt_RtD" => new("Visual/OakTreeEnt_BlackForest/root/OAK_TEE_ENT_/OAK_TEE_ENT_ Pelvis/OAK_TEE_ENT_ Spine/OAK_TEE_ENT_ Spine1", "OAK_TEE_ENT_ R Clavicle/OAK_TEE_ENT_ R UpperArm", "OAK_TEE_ENT_ L Clavicle/OAK_TEE_ENT_ L UpperArm", "OAK_TEE_ENT_ Neck"),
        "BlacKForestTroll_RtD" => new("Visual/Troll_PBR/root/TROLL_/TROLL_ Pelvis/TROLL_ Spine/TROLL_ Spine1", "TROLL_ R Clavicle/TROLL_ R UpperArm", "TROLL_ L Clavicle/TROLL_ L UpperArm"),
        "BlackForestGolem_RtD" => new("Visual/SkeletonKnight_Golem/root/SkeletonKnight_/SkeletonKnight_ Pelvis/SkeletonKnight_ Spine/SkeletonKnight_ Spine1/SkeletonKnight_ Spine2", "SkeletonKnight_ R Clavicle/SkeletonKnight_ R UpperArm", "SkeletonKnight_ L Clavicle/SkeletonKnight_ L UpperArm", "SkeletonKnight_ Neck"),
        "CursedKnight_RtD" => new("Visual/Dark_Knight_02_01/root/pelvis/spine_01/spine_02/spine_03", "clavicle_r/upperarm_r", "clavicle_l/upperarm_l"),
        "Berserker_RtD" => new("Visual/A_SpiritalGolem/Root/Hips/Spine/Chest", "Scapula_R/Shoulder_R", "Scapula_L/Shoulder_L"),
        "Barka" => new("Visual/Armature/root/hip/spine1/spine2/spine3", "r.clavicle/r.upperarm/r.lowerarm_A/r.lowerarm_B", "l.clavicle/l.upperarm/l.lowerarm/l.hand", "neck"),
        "EarthElemental_DoD" or "IceElemental_DoD" or "FireElemental_DoD" => new("Visual/root/GOLEM_/GOLEM_ Pelvis/GOLEM_ Spine/GOLEM_ Spine1", "GOLEM_ R Clavicle/GOLEM_ R UpperArm", "GOLEM_ L Clavicle/GOLEM_ L UpperArm"),
        "GoblinBrute" => new("Visual/Armature/Root/Hip2/Hip/Spine1/Spine2/Spine3", "Clavicle.r/Upperarm.r", "Clavicle.l/Upperarm.l", "Neck", "Neck/Neck2/Head/Jaw"),
        "JotunWarrior" => new("Visual/Jotun/Armature/Hips/Spine/Spine1/Spine2", "RightShoulder/RightArm", "LeftShoulder/LeftArm"),
        "ElakingLantern" => new("Visual/Armature/Root/spine1/spine2/spine3", "r_shoulder/r_upperarm", "l_shoulder/l_upperarm"),
        "Charred_Melee" => new("Visual/TheCharred/Armature/Root/Hips/Spine/Spine1/Spine2", "RightShoulder/RightArm", "LeftShoulder/LeftArm", "Neck"),
        "FallenValkyrie" => new("Visual/FallenValkyrie/Armature/root/hip/spine0/spine1/spine2", "r_shoulder/r_arm0", "l_shoulder/l_arm0"),
        "Moose" => new("Visual/offset/Moose Rig 2/DEF-char_root/DEF-spine.001/DEF-spine.002/DEF-spine.003/DEF-spine.004/DEF-spine.005/DEF-spine.006", null, null, "DEF-neck.001", "DEF-neck.001/DEF-neck.004/DEF-head/DEF-jaw"),
        "Morgen" or "Morgen_NonSleeping" => new("Visual/Armature/Root/Hip/Spine/Chest", "Shoulder.r/UpperArm.r/LowerArm.r/Hand.r", "Shoulder.l/UpperArm.l/LowerArm.l/Hand.l", null, "Jaw"),
        "NorthernTroll_RtD" => new("Visual/Troll/root/pelvis/spine_01/spine_02/spine_03", "clavicle_r/upperarm_r", "clavicle_l/upperarm_l"),
        "Executioner_RtD" => new("Visual/Executioner/root/pelvis/spine_01/spine_02/spine_03", "clavicle_r/upperarm_r", "clavicle_l/upperarm_l"),
        "Asksvin" => new("Visual/Asksvin/Armature/Root/Hip/Spine2/Spine3", null, null, "Neck1", "Neck1/Neck2/Head/Jaw"),
        "SeekerBrute" => new("Visual/Armature/root/root2/hip/spine/neck/head", "r.bigmandible", "l.bigmandible"),
        "InfernalMinotaur" => new("Visual/root/pelvis/spine_01/spine_02/spine_03", "clavicle_r/upperarm_r", "clavicle_l/upperarm_l"),
        "Manticore_FC" => new("Visual/Model/root/CHIMERA_/CHIMERA_ Pelvis/CHIMERA_ Spine/CHIMERA_ Spine1/CHIMERA_ Spine2", null, null, "CHIMERA_ Neck"),
        "FaeWolfIce_RtD" or "FaeWolfLightening_RtD" => new("Visual/wolf_hell1/Wolf_Armature/spine1/spine2/spine3", null, null, "neck", "neck/Head/jaw"),
        "CrystalhideUrsar" => new("Visual/Armature/Root_M/Spine1_M/Spine2_M/Chest_M", null, null, "Neck_M", "Neck_M/Head_M/Jaw_M"),
        "MagmaSkarab" => new("Visual/RigPelvis/RigSpine/RigRibcage/RigNeck", null, null, "RigHead", "RigHead/RigJaw"),
        "Demon_RtD" => new("Visual/DemonLord_PBR_demon/root/DEMON_LORD_/DEMON_LORD_ Pelvis/DEMON_LORD_ Spine/DEMON_LORD_ Spine1/DEMON_LORD_ Spine2", "DEMON_LORD_ R Clavicle/DEMON_LORD_ R UpperArm", "DEMON_LORD_ L Clavicle/DEMON_LORD_ L UpperArm", "DEMON_LORD_ Neck"),
        "DragonBoar_RtD" => new("Visual/DragonBoar/Root/Spine1/Chest", null, null, "Head", "Head/Jaw1"),
        _ => default
    };

    // Degrees relative to the animated frame. Let the off-hand follow the leading shoulder.
    internal static (float Right, float Left, float Neck, float Jaw) Motion(EnemyStyle style, float t, int cue, int move)
    {
        if (!(t > 0 && t < 1)) return default;
        bool recovering = cue is 2 or 3;
        float a = EnemyRhythmRules.CuePose(t, cue);
        float b = EnemyRhythmRules.CuePose((t - .09f) / .91f, cue);
        if (recovering)
        {
            float sag = cue == 3 ? 19f : 12f;
            return (sag * a, sag * b, .65f * sag * b, -5f * a);
        }
        if (cue == 1) return (-8f * b, -23f * a, 5f * a, -4f * b);
        if (cue == 4) return (-20f * a, 9f * b, -5f * a, -8f * a);
        return style switch
        {
            EnemyStyle.Maul => (-23f * a, -20f * b, -6f * a, -14f * b),
            EnemyStyle.Stone when move == 1 => (-5f * b, -26f * a, 0, 0),
            EnemyStyle.Stone => (-20f * a, -20f * a, 0, 0),
            EnemyStyle.Hunter => (12f * a, 12f * b, 11f * a, -17f * b),
            EnemyStyle.Rush => (14f * a, 14f * a, 12.5f * b, -8f * a),
            EnemyStyle.Thrust => (-18f * b, 10f * a, -7f * a, -4f * b),
            EnemyStyle.Guard => (-16f * a, 6f * b, -4f * a, -6f * a),
            EnemyStyle.Cleave => (-26f * a, 12f * b, 0, 0),
            _ => (-17f * a, 15f * b, -8f * b, 0)
        };
    }
}
