namespace Saga.ServerMemory;

/// <summary>Decides when a pass of Resources.UnloadUnusedAssets is worth its pause. Pure, so it is unit tested.</summary>
internal sealed class SweepPolicy
{
    public long GrowthBytes = 512L << 20;
    public long CrowdedGrowthBytes; // 0: never while somebody is connected
    public double MinIntervalSeconds = 900;
    public double EmptySeconds = 60;

    private long baseline = -1;
    private double lastSweep, emptySince = -1;

    public long Baseline => baseline;

    public void Start(double now, long allocated)
    {
        baseline = allocated;
        lastSweep = now;
        emptySince = -1;
    }

    public bool Due(double now, long allocated, int peers)
    {
        if (baseline < 0) return false;
        // The game's own hourly pass may have freed memory in between.
        if (allocated < baseline) baseline = allocated;
        if (peers > 0) emptySince = -1;
        else if (emptySince < 0) emptySince = now;

        if (now - lastSweep < MinIntervalSeconds) return false;
        long growth = allocated - baseline;
        if (peers > 0) return CrowdedGrowthBytes > 0 && growth >= CrowdedGrowthBytes;
        return growth >= GrowthBytes && now - emptySince >= EmptySeconds;
    }
}
