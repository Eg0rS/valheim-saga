using System;
using System.IO;
using System.Linq;
using System.Text;
using Saga.ServerMemory;
using Xunit;

public sealed class SharedTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("rp-store-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    private static byte[] Data(int size) => Enumerable.Range(0, size).Select(i => (byte)(i * 31 + (i >> 8))).ToArray();

    // The same numbers are asserted by tools/saga-server-bundles/test_store.py.
    [Theory]
    [InlineData(0, "89f354384f971dee3874cd0acf48f7311a0678565b4690cf08a3f1bedce22b74")]
    [InlineData(5, "4eb327b181f2c9771a61c6ca108e924c914d7376e6cddfd5648b23e66e88ed16")]
    [InlineData(262144, "e14a4e23a77188016865cab148e9096b8bcc188f7c10f58f8c89e875448218b0")]
    [InlineData(262145, "c482f6b1de8f9698f456d50b567676a4f3b94e4022b1c3f866ac635880fa81a7")]
    [InlineData(1000003, "c58723397e96a19b1e3cfc4f66485fa2a75526bcb9ed7c0bd502894cd0205821")]
    public void FingerprintMatchesTheBuilder(int size, string expected)
    {
        using var stream = new Trickle(Data(size));
        stream.Position = Math.Min(3, size);
        long before = stream.Position;
        Assert.Equal(expected, Fingerprint.Of(stream));
        Assert.Equal(before, stream.Position);
    }

    private void Index(string text) => File.WriteAllText(Path.Combine(root, "index.tsv"), text);

    private static string Row(byte[] source, string file, long size, string kind = "exact") =>
        string.Join('\t', Fingerprint.Of(new MemoryStream(source)), source.Length, file, size, kind, "Mod.dll@4") + "\n";

    [Fact]
    public void FindsOnlyKnownContentWithAnIntactFile()
    {
        byte[] known = Data(300_000), lost = Data(400_000), shorter = Data(500_000), blank = Data(600_000);
        File.WriteAllBytes(Path.Combine(root, "a.bundle"), Encoding.ASCII.GetBytes("UnityFS\0ab"));
        File.WriteAllBytes(Path.Combine(root, "d.bundle"), new byte[10]);
        File.WriteAllBytes(Path.Combine(root, "c.bundle"), new byte[9]);
        Index("RPSB1\tlight\t4\n" + Row(known, "a.bundle", 10, "stripped") + Row(lost, "b.bundle", 10) + Row(shorter, "c.bundle", 10) + Row(blank, "d.bundle", 10));
        var store = Store.Open(root);
        Assert.Equal((1, 3, "light"), (store.Count, store.Rejected, store.Profile));
        var entry = store.Find(new MemoryStream(known));
        Assert.Equal(Path.Combine(root, "a.bundle"), entry.Path);
        Assert.False(entry.Exact);
        Assert.Null(store.Find(new MemoryStream(lost)));
        Assert.Null(store.Find(new MemoryStream(shorter)));
        known[0] ^= 1;
        Assert.Null(store.Find(new MemoryStream(known)));
        Assert.True(store.HasSize(300_000));
        Assert.False(store.HasSize(400_000));
    }

    [Theory]
    [InlineData("")]
    [InlineData("OTHER\texact\t0\n")]
    [InlineData("RPSB1\texact\t2\nf\t1\ta\t1\texact\tm\n")]
    [InlineData("RPSB1\texact\t1\nf\t1\t../a\t1\texact\tm\n")]
    [InlineData("RPSB1\texact\t1\nf\t1\ta\t1\texact\n")]
    public void RefusesADamagedIndex(string text)
    {
        Index(text);
        Assert.Throws<InvalidDataException>(() => Store.Open(root));
    }

    private const long Mb = 1L << 20;

    [Fact]
    public void SweepWaitsForGrowthIntervalAndAnEmptyServer()
    {
        var policy = new SweepPolicy();
        Assert.False(policy.Due(0, 9000 * Mb, 0));
        policy.Start(0, 1000 * Mb);
        Assert.False(policy.Due(800, 3000 * Mb, 0));
        Assert.False(policy.Due(1000, 1511 * Mb, 0));
        Assert.True(policy.Due(1001, 1512 * Mb, 0));
        Assert.False(policy.Due(1002, 3000 * Mb, 1));
        Assert.False(policy.Due(1003, 3000 * Mb, 0));
        Assert.False(policy.Due(1062, 3000 * Mb, 0));
        Assert.True(policy.Due(1063, 3000 * Mb, 0));
    }

    [Fact]
    public void SweepWithPlayersIsOptInAndBaselineFollowsTheGame()
    {
        var policy = new SweepPolicy { CrowdedGrowthBytes = 2048 * Mb };
        policy.Start(0, 3000 * Mb);
        Assert.False(policy.Due(1000, 2000 * Mb, 2));
        Assert.Equal(2000 * Mb, policy.Baseline);
        Assert.False(policy.Due(1001, 4047 * Mb, 2));
        Assert.True(policy.Due(1002, 4048 * Mb, 2));
    }

    [Fact]
    public void ReadsProcStatus()
    {
        var rows = ProcStatus.Parse(new[] { "Name:\tvalheim", "VmRSS:\t 2048 kB", "RssAnon:\t    1024 kB", "VmSwap:", "junk" });
        Assert.Equal((2, 2.0, 1.0), (rows.Count, rows["VmRSS"], rows["RssAnon"]));
    }

    /// <summary>Returns short reads, as resource streams may.</summary>
    private sealed class Trickle(byte[] data) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1000));
    }
}
