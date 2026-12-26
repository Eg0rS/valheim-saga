using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Profiling;

namespace Saga.ServerMemory;

[BepInPlugin("saga.fjord.servermemory", "Saga.ServerMemory", "0.1.1")]
public sealed class Plugin : BaseUnityPlugin
{
    private const double SettleSeconds = 90;

    private ConfigEntry<int> reportSeconds, growthMiB, crowdedMiB, intervalMinutes;
    private ConfigEntry<bool> sweepEnabled;
    private ConfigEntry<string> closeBundles, trigger;
    private readonly SweepPolicy policy = new();
    private double nextTick, nextReport, readySince = -1;
    private bool settled, triggerBroken;
    private AsyncOperation pass;
    private readonly Stopwatch watch = new();
    private string before, reason;

    private void Awake()
    {
        if (!Path.GetFileName(Paths.ExecutablePath).StartsWith("valheim_server", StringComparison.OrdinalIgnoreCase))
        {
            enabled = false;
            return;
        }
        reportSeconds = Config.Bind("Report", "IntervalSeconds", 300, "Как часто писать строку RPMEM в журнал. 0 отключает.");
        sweepEnabled = Config.Bind("Sweep", "Enabled", true, "Выгружать неиспользуемые ассеты, когда их накопилось много.");
        growthMiB = Config.Bind("Sweep", "GrowthMiB", 512, "Прирост памяти Unity, после которого нужна очистка на пустом сервере.");
        crowdedMiB = Config.Bind("Sweep", "GrowthWithPlayersMiB", 0, "То же при игроках в сети. Очистка останавливает сервер на 0,6-4 секунды. 0 запрещает.");
        intervalMinutes = Config.Bind("Sweep", "MinIntervalMinutes", 15, "Минимальный промежуток между очистками.");
        trigger = Config.Bind("Sweep", "TriggerFile", "/tmp/saga-memory-sweep", "Если такой файл появится, очистка запустится сразу, а файл будет удалён. Пусто отключает.");
        closeBundles = Config.Bind("Bundles", "CloseAfterStart", "", "Имена бандлов через запятую, которые закрыть после старта через Unload(false). Только проверенные: мод не сможет догрузить из них ассеты.");
    }

    private void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (pass != null)
        {
            if (!pass.isDone) return;
            pass = null;
            Logger.LogInfo($"RPMEM sweep reason={reason} ms={watch.ElapsedMilliseconds} before[{before}] after[{Sample()}]");
            policy.Start(now, Profiler.GetTotalAllocatedMemoryLong());
            return;
        }
        if (now < nextTick) return;
        nextTick = now + 1;

        bool ready = ZNet.instance && ZNetScene.instance && Game.instance;
        if (!ready)
        {
            readySince = -1;
            settled = false;
            return;
        }
        if (readySince < 0) readySince = now;
        if (!settled)
        {
            if (now - readySince < SettleSeconds) return;
            settled = true;
            CloseListed();
            policy.GrowthBytes = Math.Max(64L, growthMiB.Value) << 20;
            policy.CrowdedGrowthBytes = Math.Max(0L, crowdedMiB.Value) << 20;
            policy.MinIntervalSeconds = Math.Max(1, intervalMinutes.Value) * 60.0;
            policy.Start(now, Profiler.GetTotalAllocatedMemoryLong());
            Report("ready");
            nextReport = now + reportSeconds.Value;
            return;
        }

        if (reportSeconds.Value > 0 && now >= nextReport)
        {
            nextReport = now + reportSeconds.Value;
            Report("periodic");
        }
        if (Requested()) Sweep("request");
        else if (sweepEnabled.Value && policy.Due(now, Profiler.GetTotalAllocatedMemoryLong(), Peers()))
            Sweep("growth");
    }

    // Includes peers that are still in the handshake: a pause there could drop the connection.
    private static int Peers() => ZNet.instance.GetPeers().Count;

    private bool Requested()
    {
        string path = trigger.Value;
        if (triggerBroken || string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception e)
        {
            // Without the delete it would run every second.
            Logger.LogWarning($"Файл запроса не удаляется, очистка по файлу отключена. {e.Message}");
            triggerBroken = true;
            return false;
        }
    }

    private void Sweep(string why)
    {
        reason = why;
        before = Sample();
        watch.Restart();
        pass = Resources.UnloadUnusedAssets();
    }

    private void CloseListed()
    {
        var names = new HashSet<string>(closeBundles.Value.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0), StringComparer.OrdinalIgnoreCase);
        if (names.Count == 0) return;
        foreach (var bundle in AssetBundle.GetAllLoadedAssetBundles().ToArray())
        {
            if (!bundle || !names.Remove(bundle.name)) continue;
            string name = bundle.name;
            if (bundle.isStreamedSceneAssetBundle)
            {
                Logger.LogWarning($"{name}: содержит сцены, оставлен открытым.");
                continue;
            }
            long allocated = Profiler.GetTotalAllocatedMemoryLong();
            bundle.Unload(false);
            Logger.LogInfo($"RPMEM close bundle={name} unity_freed_mib={Mib(allocated - Profiler.GetTotalAllocatedMemoryLong())}");
        }
        foreach (string name in names) Logger.LogWarning($"Бандл {name} из CloseAfterStart не найден.");
    }

    private void Report(string kind)
    {
        var stats = AppDomain.CurrentDomain.GetData("saga.fjord.servermemory.stats") as Func<string>;
        Logger.LogInfo($"RPMEM {kind} {Sample()} peers={Peers()} zdos={ZDOMan.instance?.NrOfObjects() ?? 0} " +
                       $"bundles[{(stats == null ? "off" : stats())}]");
    }

    private static string Sample()
    {
        var proc = new Dictionary<string, double>();
        try
        {
            if (File.Exists("/proc/self/status")) proc = ProcStatus.Parse(File.ReadAllLines("/proc/self/status"));
        }
        catch (IOException) { }
        string Row(string key) => proc.TryGetValue(key, out double v) ? v.ToString("F0", CultureInfo.InvariantCulture) : "na";
        return $"anon={Row("RssAnon")} file={Row("RssFile")} swap={Row("VmSwap")} unity={Mib(Profiler.GetTotalAllocatedMemoryLong())} " +
               $"reserved={Mib(Profiler.GetTotalReservedMemoryLong())} mono={Mib(Profiler.GetMonoUsedSizeLong())}";
    }

    private static string Mib(long bytes) => (bytes / 1048576.0).ToString("F0", CultureInfo.InvariantCulture);
}
