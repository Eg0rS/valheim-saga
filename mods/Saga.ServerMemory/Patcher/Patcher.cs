using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;

namespace Saga.ServerMemory;

/// <summary>
/// BepInEx 5 preloader patcher. It edits no assembly; running here only guarantees that the hooks exist before the
/// first plugin opens its bundles.
/// AssetBundle must not be touched in Finish: Unity registers its internal calls later, and Mono remembers a failed
/// lookup forever, which also breaks the game's own loader. Chainloader.Initialize runs after that registration and
/// before any plugin.
/// </summary>
public static class Patcher
{
    internal static ManualLogSource Log;
    private static Store store;

    public static IEnumerable<string> TargetDLLs => Array.Empty<string>();

    public static void Patch(AssemblyDefinition assembly) { }

    public static void Finish()
    {
        // The dedicated server is valheim_server.x86_64 or valheim_server.exe. A client must never use stripped bundles.
        if (!Path.GetFileName(Paths.ExecutablePath).StartsWith("valheim_server", StringComparison.OrdinalIgnoreCase)) return;
        Log = Logger.CreateLogSource("ServerMemory");
        if (string.Equals(Environment.GetEnvironmentVariable("SAGA_SERVER_MEMORY"), "off", StringComparison.OrdinalIgnoreCase))
        {
            Log.LogInfo("Подмена бандлов отключена переменной SAGA_SERVER_MEMORY=off.");
            return;
        }
        string root = Environment.GetEnvironmentVariable("SAGA_SERVER_BUNDLES");
        if (string.IsNullOrEmpty(root)) root = Path.Combine(Paths.BepInExRootPath, "ServerBundles");
        if (!File.Exists(Path.Combine(root, "index.tsv")))
        {
            Log.LogWarning($"Нет {root}/index.tsv. Бандлы загружаются как обычно.");
            return;
        }
        try
        {
            store = Store.Open(root);
            new Harmony("saga.fjord.servermemory.start").Patch(
                AccessTools.DeclaredMethod(typeof(Chainloader), nameof(Chainloader.Initialize)),
                postfix: new HarmonyMethod(typeof(Patcher), nameof(OnInitialized)));
            Log.LogInfo($"RPMEM store profile={store.Profile} bundles={store.Count} rejected={store.Rejected}");
        }
        catch (Exception e)
        {
            Log.LogError($"Подмена бандлов не включена, сервер продолжит обычную загрузку. {e}");
        }
    }

    private static void OnInitialized()
    {
        var source = store;
        store = null;
        if (source == null) return;
        try
        {
            Install(source);
            Log.LogInfo("RPMEM hooks installed");
        }
        catch (Exception e)
        {
            Log.LogError($"Подмена бандлов не включена, сервер продолжит обычную загрузку. {e}");
        }
    }

    // Separate method: UnityEngine types resolve only when it is compiled.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Install(Store source) => BundleHooks.Install(source, Log);
}
