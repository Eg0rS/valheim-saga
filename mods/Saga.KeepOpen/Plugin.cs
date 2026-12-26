using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace Saga.KeepOpen;

[BepInPlugin(Id, "Saga Keep Open", "0.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
    private const string Id = "saga.fjord.keepopen";
    private static ConfigEntry<bool> keepOpen;
    private static ManualLogSource log;
    private Harmony patches;

    private void Awake()
    {
        if (UnityEngine.Application.isBatchMode ||
            UnityEngine.SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        log = Logger;
        log.LogInfo("Saga Keep Open | Неофициальный мод для Valheim / Unofficial Valheim mod");
        keepOpen = Config.Bind("InventoryKeys", "Enabled", true,
            "Оставлять инвентарь открытым при нажатии клавиши взаимодействия.");
        patches = new Harmony(Id);
        patches.PatchAll(typeof(Plugin));
    }

    private void OnDestroy()
    {
        patches?.UnpatchSelf();
        keepOpen = null;
        log = null;
    }

    private static bool UseCloses(string button) => keepOpen?.Value != true && ZInput.GetButtonDown(button);

    // Swap only the GetButtonDown("Use") of the close check; ResetButtonStatus("Use") stays as it is.
    [HarmonyTranspiler, HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Update))]
    private static IEnumerable<CodeInstruction> KeepOpenOnUse(IEnumerable<CodeInstruction> code)
    {
        var down = AccessTools.Method(typeof(ZInput), nameof(ZInput.GetButtonDown), new[] { typeof(string) });
        var list = new List<CodeInstruction>(code);
        for (int i = 0; i + 1 < list.Count; i++)
            if (list[i].opcode == OpCodes.Ldstr && list[i].operand as string == "Use" && list[i + 1].Calls(down))
            {
                list[i + 1].operand = AccessTools.Method(typeof(Plugin), nameof(UseCloses));
                return list;
            }
        log?.LogWarning("InventoryGui.Update: Use binding not found. The original controls remain active.");
        return list;
    }

}
