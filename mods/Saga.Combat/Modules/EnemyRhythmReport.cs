using System;
using System.Collections.Generic;
using System.Text;
using Saga.Combat.Logic;
using UnityEngine;

namespace Saga.Combat.Modules;

internal sealed partial class EnemyRhythm
{
    // Bounded, per-world statistics. This command never spawns actors, changes state or writes files.
    internal sealed class Counts
    {
        internal int Prepare, Guard, Counter, Start, Trigger, Contact, Open, Tired, Blocked, Cancel, Shown, Articulated, Sound;
        internal int Recovered, Incoming, Block, Broken, CounterReady, CounterLost, CounterContact, Timeout;
        internal float Lead, Impact, Window, Rest, Absorbed, BlockToStart;
        internal string Last = "-";
    }

    private readonly Dictionary<(string, string), Counts> counters = new();

    private Counts Counter(EnemyPattern pattern, string weapon)
    {
        var key = (pattern.Actor, weapon);
        if (!counters.TryGetValue(key, out var value)) counters[key] = value = new Counts();
        return value;
    }

    private static void Command(Terminal.ConsoleEventArgs cmd)
    {
        string filter = cmd.Args.Length > 1 ? cmd.Args[1] : "";
        foreach (var line in Snapshot(filter).Split('\n'))
            if (line.Length > 0) cmd.Context.AddString(line);
    }

    internal static string Snapshot(string filter = "")
    {
        var module = current;
        if (module == null) return "saga_rhythm disabled";
        var lines = new StringBuilder();
        lines.Append($"saga_rhythm enabled={module.Enabled.Value} profiles={module.profiles.Count} loaded={module.fighters.Count} active={module.busy.Count}\n");
        foreach (var p in EnemyRhythmRules.Patterns)
        {
            if (!string.IsNullOrEmpty(filter) && !p.Actor.Equals(filter, StringComparison.OrdinalIgnoreCase) &&
                !p.Style.ToString().Equals(filter, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var move in p.Moves)
            {
                if (!module.counters.TryGetValue((p.Actor, move.Weapon), out var m))
                {
                    if (string.IsNullOrEmpty(filter)) continue;
                    m = new Counts();
                }
                lines.Append(FormattableString.Invariant($"saga_rhythm {p.Style} {p.Actor} {move.Weapon} anim={move.Animation} prep={m.Prepare} guard={m.Guard} counter={m.Counter} show={m.Shown} sfx={m.Sound} start={m.Start} trigger={m.Trigger} contact={m.Contact} open={m.Open} tired={m.Tired} wall={m.Blocked} cancel={m.Cancel} lead={m.Lead:F2} impact={m.Impact:F2} window={m.Window:F2} last={m.Last} pose={m.Articulated} recovered={m.Recovered} rest={m.Rest:F2} timeout={m.Timeout}"));
                if (p.Style == EnemyStyle.Guard)
                    lines.Append(FormattableString.Invariant($" incoming={m.Incoming} block={m.Block} broken={m.Broken} absorbed={m.Absorbed:F2} ready={m.CounterReady} lost={m.CounterLost} counterContact={m.CounterContact} blockToStart={m.BlockToStart:F2}"));
                lines.Append('\n');
            }
        }
        return lines.ToString();
    }
}
