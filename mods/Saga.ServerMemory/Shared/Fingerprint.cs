using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Saga.ServerMemory;

/// <summary>
/// Sampled SHA-256 of a source bundle. Hashing gigabytes on every start would touch every page of the mod DLLs,
/// so only the length, both ends and 32 evenly spaced windows are read. tools/saga-server-bundles/build_store.py
/// implements the same function; the golden values in both test suites keep them equal.
/// </summary>
internal static class Fingerprint
{
    private const int Edge = 64 * 1024;
    private const int Window = 4 * 1024;
    private const int Windows = 32;
    private const int Whole = 256 * 1024;

    public static string Of(Stream stream)
    {
        long length = stream.Length, position = stream.Position;
        try
        {
            using var hash = SHA256.Create();
            Add(hash, Encoding.ASCII.GetBytes("RPFP1"), 5);
            var size = new byte[8];
            for (int i = 0; i < 8; i++) size[i] = (byte)(length >> (8 * i));
            Add(hash, size, 8);

            var buffer = new byte[Edge];
            if (length <= Whole)
            {
                for (long at = 0; at < length; at += Edge) Append(stream, hash, buffer, at, (int)Math.Min(Edge, length - at));
            }
            else
            {
                Append(stream, hash, buffer, 0, Edge);
                for (int i = 1; i <= Windows; i++)
                    Append(stream, hash, buffer, (length - Window) / (Windows + 1) * i, Window);
                Append(stream, hash, buffer, length - Edge, Edge);
            }
            hash.TransformFinalBlock(buffer, 0, 0);
            return BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
        }
        finally
        {
            stream.Position = position;
        }
    }

    private static void Append(Stream stream, HashAlgorithm hash, byte[] buffer, long at, int count)
    {
        stream.Position = at;
        for (int done = 0; done < count;)
        {
            int read = stream.Read(buffer, done, count - done);
            if (read <= 0) throw new EndOfStreamException();
            done += read;
        }
        Add(hash, buffer, count);
    }

    private static void Add(HashAlgorithm hash, byte[] data, int count) => hash.TransformBlock(data, 0, count, null, 0);
}
