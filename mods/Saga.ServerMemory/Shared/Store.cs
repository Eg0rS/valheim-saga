using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Saga.ServerMemory;

/// <summary>Read-only index of prepared bundles. Built offline by tools/saga-server-bundles/build_store.py.</summary>
internal sealed class Store
{
    public const string Header = "RPSB1";

    internal sealed class Entry
    {
        public string Fingerprint;
        public long SourceSize;
        public string Path;
        public long Size;
        public bool Exact;
        public string Origin;
    }

    private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private readonly HashSet<long> sizes = new();

    public string Root { get; private set; }
    public string Profile { get; private set; }
    public int Count => entries.Count;
    public int Rejected { get; private set; }

    public static Store Open(string root)
    {
        root = Path.GetFullPath(root);
        string[] lines = File.ReadAllLines(Path.Combine(root, "index.tsv"));
        string[] head = lines.Length > 0 ? lines[0].Split('\t') : Array.Empty<string>();
        if (head.Length != 3 || head[0] != Header) throw new InvalidDataException("Неизвестный формат index.tsv");
        var store = new Store { Root = root, Profile = head[1] };
        int expected = int.Parse(head[2], CultureInfo.InvariantCulture), rows = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            string[] f = lines[i].Split('\t');
            if (f.Length != 6) throw new InvalidDataException($"index.tsv, строка {i + 1}");
            rows++;
            var entry = new Entry
            {
                Fingerprint = f[0],
                SourceSize = long.Parse(f[1], CultureInfo.InvariantCulture),
                Path = Path.Combine(root, f[2]),
                Size = long.Parse(f[3], CultureInfo.InvariantCulture),
                Exact = f[4] == "exact",
                Origin = f[5]
            };
            // A bare file name only: the index must not point outside its own folder.
            if (f[2].Length == 0 || Path.GetFileName(f[2]) != f[2]) throw new InvalidDataException($"index.tsv, имя файла в строке {i + 1}");
            var file = new FileInfo(entry.Path);
            if (!file.Exists || file.Length != entry.Size || !HasSignature(entry.Path))
            {
                store.Rejected++;
                continue;
            }
            store.entries[entry.Fingerprint] = entry;
            store.sizes.Add(entry.SourceSize);
        }
        if (rows != expected) throw new InvalidDataException($"index.tsv обрезан: строк {rows}, ожидалось {expected}");
        return store;
    }

    /// <summary>An async request cannot fall back once it has started, so an unreadable file is dropped here.</summary>
    private static bool HasSignature(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            foreach (char c in "UnityFS")
                if (file.ReadByte() != c) return false;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The size filter keeps unrelated bundles, such as the game's own LZ4 files, from being read at all.</summary>
    public Entry Find(Stream stream)
    {
        if (!stream.CanSeek || !stream.CanRead || !sizes.Contains(stream.Length)) return null;
        return entries.TryGetValue(Fingerprint.Of(stream), out var entry) ? entry : null;
    }

    public bool HasSize(long size) => sizes.Contains(size);
}
