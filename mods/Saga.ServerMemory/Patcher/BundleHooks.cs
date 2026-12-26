using System;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Saga.ServerMemory;

/// <summary>
/// Unity keeps an in-memory LZ4 copy of every LZMA bundle until it is unloaded, whichever Load API is used. These
/// prefixes open the prepared chunk-compressed file instead, which Unity reads from disk on demand.
/// Any failure falls through to the original call.
/// </summary>
internal static class BundleHooks
{
    private static Store store;
    private static ManualLogSource log;
    private static int served, failed, missed;
    private static long servedBytes;
    [ThreadStatic] private static bool inside;

    public static void Install(Store source, ManualLogSource logger)
    {
        store = source;
        log = logger;
        var harmony = new Harmony("saga.fjord.servermemory.bundles");
        try
        {
            Hook(harmony, "LoadFromStreamInternal", nameof(StreamSync), typeof(Stream), typeof(uint), typeof(uint));
            Hook(harmony, "LoadFromStreamAsyncInternal", nameof(StreamAsync), typeof(Stream), typeof(uint), typeof(uint));
            Hook(harmony, "LoadFromMemory_Internal", nameof(MemorySync), typeof(byte[]), typeof(uint));
            Hook(harmony, "LoadFromMemoryAsync_Internal", nameof(MemoryAsync), typeof(byte[]), typeof(uint));
            Hook(harmony, "LoadFromFile_Internal", nameof(FileSync), typeof(string), typeof(uint), typeof(ulong));
            Hook(harmony, "LoadFromFileAsync_Internal", nameof(FileAsync), typeof(string), typeof(uint), typeof(ulong));
        }
        catch
        {
            harmony.UnpatchSelf();
            throw;
        }
        // Read by the plugin without a compile-time dependency between the two DLLs.
        AppDomain.CurrentDomain.SetData("saga.fjord.servermemory.stats", (Func<string>)Stats);
    }

    private static string Stats() => $"served={served} served_mib={servedBytes >> 20} missed={missed} failed={failed}";

    private static void Hook(Harmony harmony, string name, string prefix, params Type[] parameters)
    {
        var target = AccessTools.DeclaredMethod(typeof(AssetBundle), name, parameters);
        if (target?.GetMethodBody() == null) throw new MissingMethodException("AssetBundle", name);
        harmony.Patch(target, prefix: new HarmonyMethod(typeof(BundleHooks).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)));
    }

    private static bool StreamSync(Stream __0, uint __1, ref AssetBundle __result) => Sync(Find(__0), __1, ref __result);
    private static bool StreamAsync(Stream __0, uint __1, ref AssetBundleCreateRequest __result) => Async(Find(__0), __1, ref __result);
    private static bool MemorySync(byte[] __0, uint __1, ref AssetBundle __result) => Sync(Find(__0), __1, ref __result);
    private static bool MemoryAsync(byte[] __0, uint __1, ref AssetBundleCreateRequest __result) => Async(Find(__0), __1, ref __result);
    private static bool FileSync(string __0, uint __1, ulong __2, ref AssetBundle __result) => Sync(Find(__0, __2), __1, ref __result);
    private static bool FileAsync(string __0, uint __1, ulong __2, ref AssetBundleCreateRequest __result) => Async(Find(__0, __2), __1, ref __result);

    private static bool Sync(Store.Entry entry, uint crc, ref AssetBundle result)
    {
        if (entry == null) return true;
        AssetBundle bundle = null;
        inside = true;
        try
        {
            bundle = AssetBundle.LoadFromFile(entry.Path, entry.Exact ? crc : 0u);
        }
        catch (Exception e)
        {
            log.LogWarning($"{entry.Origin}: {e.Message}");
        }
        finally
        {
            inside = false;
        }
        if (!bundle)
        {
            failed++;
            log.LogWarning($"Готовый файл для {entry.Origin} не открылся, используется исходный бандл.");
            return true;
        }
        result = bundle;
        Count(entry);
        return false;
    }

    private static bool Async(Store.Entry entry, uint crc, ref AssetBundleCreateRequest result)
    {
        if (entry == null) return true;
        AssetBundleCreateRequest request = null;
        inside = true;
        try
        {
            request = AssetBundle.LoadFromFileAsync(entry.Path, entry.Exact ? crc : 0u);
        }
        catch (Exception e)
        {
            log.LogWarning($"{entry.Origin}: {e.Message}");
        }
        finally
        {
            inside = false;
        }
        if (request == null)
        {
            failed++;
            return true;
        }
        result = request;
        Count(entry);
        return false;
    }

    private static void Count(Store.Entry entry)
    {
        served++;
        servedBytes += entry.SourceSize;
    }

    private static Store.Entry Find(byte[] data)
    {
        if (inside || data == null || data.Length == 0) return null;
        using var stream = new MemoryStream(data, false);
        return Find(stream);
    }

    private static Store.Entry Find(string path, ulong offset)
    {
        if (inside || offset != 0 || string.IsNullOrEmpty(path)) return null;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || !store.HasSize(file.Length)) return null;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return store.Find(stream);
        }
        catch (Exception e)
        {
            log.LogWarning($"{path}: {e.Message}");
            return null;
        }
    }

    private static Store.Entry Find(Stream stream)
    {
        if (inside || stream == null) return null;
        try
        {
            var entry = store.Find(stream);
            if (entry == null)
            {
                missed++;
                // Bundles that were LZ4 from the start are left out by the builder and end up here too.
                if (stream.CanSeek && stream.Length >= 1 << 20)
                    log.LogInfo($"RPMEM miss bytes={stream.Length}");
            }
            return entry;
        }
        catch (Exception e)
        {
            log.LogWarning($"Поток бандла не распознан. {e.Message}");
            return null;
        }
    }
}
