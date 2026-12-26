using System;
using System.Collections.Generic;
using System.Globalization;

namespace Saga.ServerMemory;

internal static class ProcStatus
{
    /// <summary>Parses /proc/self/status memory rows into MiB. Missing rows are absent from the result.</summary>
    public static Dictionary<string, double> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (string line in lines)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0) continue;
            string key = line.Substring(0, colon);
            if (key != "VmRSS" && key != "RssAnon" && key != "RssFile" && key != "VmSwap" && key != "VmHWM") continue;
            string[] value = line.Substring(colon + 1).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (value.Length > 0 && long.TryParse(value[0], NumberStyles.None, CultureInfo.InvariantCulture, out long kib))
                result[key] = kib / 1024.0;
        }
        return result;
    }
}
