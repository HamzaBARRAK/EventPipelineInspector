using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace EventPipelineInspector.Compare
{
    /// <summary>Compares two captures file by file (keyed lines for the .jsonl files) and writes a Markdown report.</summary>
    internal static class Diff
    {
        public static int Run(string before, string after, string report)
        {
            var differences = new List<string>();
            var counts = new List<string>();
            var files = Directory.GetFiles(before).Select(Path.GetFileName)
                .Union(Directory.GetFiles(after).Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase)
                .Where(f => f != "capture.log")
                .OrderBy(f => f, StringComparer.Ordinal).ToList();

            foreach (var file in files)
            {
                var b = Path.Combine(before, file);
                var a = Path.Combine(after, file);
                if (!File.Exists(b)) { differences.Add($"`{file}`: only in the second capture"); continue; }
                if (!File.Exists(a)) { differences.Add($"`{file}`: only in the first capture"); continue; }
                if (file.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase))
                {
                    var bl = Keyed(b);
                    var al = Keyed(a);
                    var changed = 0;
                    foreach (var key in bl.Keys.Union(al.Keys).OrderBy(k => k, StringComparer.Ordinal))
                    {
                        if (!al.TryGetValue(key, out var av)) { differences.Add($"`{file}` {key}: missing in the second capture"); changed++; continue; }
                        if (!bl.TryGetValue(key, out var bv)) { differences.Add($"`{file}` {key}: new in the second capture"); changed++; continue; }
                        if (av != bv) { differences.Add($"`{file}` {key}: {Where(bv, av)}"); changed++; }
                    }
                    counts.Add($"| `{file}` | {bl.Count} | {al.Count} | {changed} |");
                }
                else
                {
                    var bt = File.ReadAllText(b);
                    var at = File.ReadAllText(a);
                    var lines = bt.Split('\n').Length;
                    if (bt != at) differences.Add($"`{file}`: {FirstLine(bt, at)}");
                    counts.Add($"| `{file}` | {lines} lines | {at.Split('\n').Length} lines | {(bt == at ? 0 : 1)} |");
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("# Event Pipeline Inspector – before / after comparison");
            sb.AppendLine();
            sb.AppendLine($"- First capture: `{before}`");
            sb.AppendLine($"- Second capture: `{after}`");
            foreach (var file in new[] { "capture.log" })
            {
                var log = Path.Combine(after, file);
                if (File.Exists(log)) sb.AppendLine($"- Environment: {File.ReadLines(log).FirstOrDefault()}");
            }
            sb.AppendLine();
            sb.AppendLine(differences.Count == 0 ? "**Result: no difference.**" : $"**Result: {differences.Count} difference(s).**");
            sb.AppendLine();
            sb.AppendLine("| File | First capture | Second capture | Differences |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var c in counts) sb.AppendLine(c);
            if (differences.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Differences");
                sb.AppendLine();
                foreach (var d in differences.Take(500)) sb.AppendLine("- " + d);
                if (differences.Count > 500) sb.AppendLine($"- … and {differences.Count - 500} more");
            }
            File.WriteAllText(report, sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(differences.Count == 0 ? "No difference." : $"{differences.Count} difference(s): see {report}");
            return differences.Count == 0 ? 0 : 1;
        }

        private static Dictionary<string, string> Keyed(string path)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var line in File.ReadLines(path))
            {
                var tab = line.IndexOf('\t');
                if (tab < 0) continue;
                map[line.Substring(0, tab)] = line.Substring(tab + 1);
            }
            return map;
        }

        /// <summary>Position and context of the first different character.</summary>
        private static string Where(string expected, string actual)
        {
            var i = 0;
            while (i < expected.Length && i < actual.Length && expected[i] == actual[i]) i++;
            var start = Math.Max(0, i - 80);
            return $"differs at character {i}\n  - before: `…{Cut(expected, start)}…`\n  - after:  `…{Cut(actual, start)}…`";
        }

        private static string FirstLine(string expected, string actual)
        {
            var e = expected.Split('\n');
            var a = actual.Split('\n');
            for (var i = 0; i < Math.Max(e.Length, a.Length); i++)
            {
                var el = i < e.Length ? e[i] : "<end>";
                var al = i < a.Length ? a[i] : "<end>";
                if (el != al) return $"line {i + 1}\n  - before: `{Cut(el, 0)}`\n  - after:  `{Cut(al, 0)}`";
            }
            return "same lines, different line endings";
        }

        private static string Cut(string s, int start)
        {
            var part = s.Substring(Math.Min(start, s.Length));
            return (part.Length > 200 ? part.Substring(0, 200) : part).Replace("`", "'");
        }
    }
}
