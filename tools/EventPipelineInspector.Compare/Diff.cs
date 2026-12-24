using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace EventPipelineInspector.Compare
{
    /// <summary>
    /// Compares two captures file by file (keyed lines for the .jsonl files) and writes a Markdown report. When the second
    /// capture has the XAML check, the differences caused only by classic workflows with accepted reading corrections are
    /// "explained"; every other difference is "unexplained" (a defect to report).
    /// </summary>
    internal static class Diff
    {
        private class Difference
        {
            public string File;
            public string Key;
            public string Text;
            public bool Explained;
        }

        public static int Run(string before, string after, string report)
        {
            var differences = new List<Difference>();
            var counts = new List<string>();
            var check = ReadCheck(Path.Combine(after, XamlCheck.FileName));
            var corrected = new HashSet<string>(check.Where(c => c.Value.Categories.Count > 0 && !c.Value.Categories.Any(IsDefect)).Select(c => c.Key), StringComparer.OrdinalIgnoreCase);
            var explainedGraphs = new HashSet<string>(StringComparer.Ordinal);
            var tablesWithCorrections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var files = Directory.GetFiles(before).Select(Path.GetFileName)
                .Union(Directory.GetFiles(after).Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase)
                .Where(f => f != "capture.log" && f != XamlCheck.FileName && f != Sweep.FileName)
                // graphs first: the explanation of the exports and simulations depends on them
                .OrderBy(f => f == "graphs.jsonl" ? 0 : 1).ThenBy(f => f, StringComparer.Ordinal).ToList();

            foreach (var file in files)
            {
                var b = Path.Combine(before, file);
                var a = Path.Combine(after, file);
                if (!File.Exists(b)) { differences.Add(new Difference { File = file, Text = "only in the second capture" }); continue; }
                if (!File.Exists(a)) { differences.Add(new Difference { File = file, Text = "only in the first capture" }); continue; }
                if (file.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase))
                {
                    var changed = 0;
                    var (beforeCount, afterCount) = (0, 0);
                    // Captures of large environments weigh several gigabytes: the lines are streamed, never loaded together.
                    foreach (var (key, bv, av) in Pairs(b, a))
                    {
                        if (bv != null) beforeCount++;
                        if (av != null) afterCount++;
                        if (av == null) { differences.Add(new Difference { File = file, Key = key, Text = "missing in the second capture" }); changed++; continue; }
                        if (bv == null) { differences.Add(new Difference { File = file, Key = key, Text = "new in the second capture" }); changed++; continue; }
                        if (av == bv) continue;
                        changed++;
                        var d = new Difference { File = file, Key = key, Text = Where(bv, av) };
                        if (file == "graphs.jsonl" && OnlyCorrectedWorkflows(bv, av, corrected, out var nodes))
                        {
                            d.Explained = true;
                            d.Text = "classic workflows with reading corrections only: " + string.Join(", ", nodes);
                            explainedGraphs.Add(key);
                            tablesWithCorrections.Add(key.Split('|')[0]);
                        }
                        else if (file == "exports.jsonl" && explainedGraphs.Contains(key))
                        {
                            d.Explained = true;
                            d.Text = "export of a graph explained above";
                        }
                        else if (file == "simulations.jsonl" && tablesWithCorrections.Contains(key.Split('|')[0]))
                        {
                            d.Explained = true;
                            d.Text = "simulation of a table whose classic workflows have reading corrections (to review: " + Where(bv, av).Split('\n')[0] + ")";
                        }
                        differences.Add(d);
                    }
                    counts.Add($"| `{file}` | {beforeCount} | {afterCount} | {changed} |");
                }
                else
                {
                    var bt = File.ReadAllText(b);
                    var at = File.ReadAllText(a);
                    if (bt != at)
                    {
                        var d = new Difference { File = file, Text = FirstLine(bt, at) };
                        if (file == "snapshot.json" && SameOutsideNodes(bt, at) && OnlyCorrectedWorkflows(Nodes(bt), Nodes(at), corrected, out var nodes))
                        {
                            d.Explained = true;
                            d.Text = "classic workflows with reading corrections only: " + string.Join(", ", nodes.Take(20));
                        }
                        differences.Add(d);
                    }
                    counts.Add($"| `{file}` | {bt.Split('\n').Length} lines | {at.Split('\n').Length} lines | {(bt == at ? 0 : 1)} |");
                }
            }

            var unexplained = differences.Where(d => !d.Explained).ToList();
            var explained = differences.Where(d => d.Explained).ToList();
            var checkOther = check.Where(c => c.Value.Categories.Any(IsDefect)).ToList();

            var sb = new StringBuilder();
            sb.AppendLine("# Event Pipeline Inspector – before / after comparison");
            sb.AppendLine();
            sb.AppendLine($"- First capture: `{before}`");
            sb.AppendLine($"- Second capture: `{after}`");
            foreach (var folder in new[] { before, after })
            {
                var log = Path.Combine(folder, "capture.log");
                if (File.Exists(log)) sb.AppendLine($"- {(folder == before ? "First" : "Second")}: {File.ReadLines(log).FirstOrDefault()}");
            }
            sb.AppendLine();
            if (differences.Count == 0 && checkOther.Count == 0) sb.AppendLine("**Result: no difference.**");
            else if (unexplained.Count == 0 && checkOther.Count == 0) sb.AppendLine($"**Result: no unexplained difference.** {explained.Count} difference(s) come only from the accepted workflow reading corrections.");
            else sb.AppendLine($"**Result: {unexplained.Count + checkOther.Count} UNEXPLAINED difference(s)** (and {explained.Count} explained by the workflow reading corrections).");
            sb.AppendLine();
            sb.AppendLine("| File | First capture | Second capture | Differences |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var c in counts) sb.AppendLine(c);

            if (check.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Classic workflows and business rules: reading corrections");
                sb.AppendLine();
                sb.AppendLine($"{check.Count} classic workflows and business rules, read by Xrm.Workflow.Core and by the former reader of the tool.");
                sb.AppendLine();
                sb.AppendLine("| Category | Workflows |");
                sb.AppendLine("|---|---|");
                foreach (var category in check.SelectMany(c => c.Value.Categories).Distinct().OrderBy(c => c, StringComparer.Ordinal))
                    sb.AppendLine($"| {category}{(IsDefect(category) ? " (defect)" : "")} | {check.Count(c => c.Value.Categories.Contains(category))} |");
                foreach (var (id, item) in checkOther.Select(c => (c.Key, c.Value)))
                    foreach (var detail in item.Other) sb.AppendLine($"- **defect** – {item.Name} ({id}): {detail}");
            }
            if (unexplained.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Unexplained differences");
                sb.AppendLine();
                foreach (var d in unexplained.Take(500)) sb.AppendLine($"- `{d.File}` {d.Key}: {d.Text}");
                if (unexplained.Count > 500) sb.AppendLine($"- … and {unexplained.Count - 500} more");
            }
            if (explained.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Differences explained by the workflow reading corrections");
                sb.AppendLine();
                foreach (var d in explained.Take(300)) sb.AppendLine($"- `{d.File}` {d.Key}: {d.Text}");
                if (explained.Count > 300) sb.AppendLine($"- … and {explained.Count - 300} more");
            }
            var sweep = Sweep.Report(after);
            if (sweep != null) { sb.AppendLine(); sb.Append(sweep); }
            File.WriteAllText(report, sb.ToString(), new UTF8Encoding(false));
            var result = unexplained.Count + checkOther.Count;
            Console.WriteLine(result == 0
                ? $"No unexplained difference ({explained.Count} explained by the workflow reading corrections)."
                : $"{result} unexplained difference(s): see {report}");
            return result == 0 ? 0 : 1;
        }

        private static bool IsDefect(string category) => !XamlCorrections.Accepted.Contains(category);

        private class CheckItem
        {
            public string Name;
            public HashSet<string> Categories = new HashSet<string>(StringComparer.Ordinal);
            public List<string> Other = new List<string>();
        }

        private static Dictionary<string, CheckItem> ReadCheck(string path)
        {
            var result = new Dictionary<string, CheckItem>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return result;
            foreach (var (id, json) in Keyed(path).Select(kv => (kv.Key, JObject.Parse(kv.Value))))
            {
                var item = new CheckItem { Name = (string)json["Name"] };
                foreach (var d in json["Differences"])
                {
                    item.Categories.Add((string)d["Category"]);
                    if (IsDefect((string)d["Category"])) item.Other.Add((string)d["Detail"]);
                }
                result[id] = item;
            }
            return result;
        }

        private static bool SameOutsideNodes(string before, string after)
        {
            var b = JObject.Parse(before);
            var a = JObject.Parse(after);
            b.Remove("Nodes");
            a.Remove("Nodes");
            // Dataverse metadata returns the relationships of a table in any order from one call to the next.
            foreach (var snapshot in new[] { b, a })
                foreach (var table in (snapshot["Relationships"] as JObject)?.Properties().ToList() ?? new List<JProperty>())
                    table.Value = new JArray(table.Value.OrderBy(r => r.ToString(Newtonsoft.Json.Formatting.None), StringComparer.Ordinal));
            return JToken.DeepEquals(b, a);
        }

        private static string Nodes(string snapshot)
            => new JObject { ["Nodes"] = JObject.Parse(snapshot)["Nodes"] }.ToString(Newtonsoft.Json.Formatting.None);

        /// <summary>True when the only nodes that differ are classic workflows with accepted corrections, and alerts only differ on them.</summary>
        private static bool OnlyCorrectedWorkflows(string before, string after, HashSet<string> corrected, out List<string> names)
        {
            names = new List<string>();
            if (corrected.Count == 0) return false;
            JObject b, a;
            try { b = JObject.Parse(before); a = JObject.Parse(after); }
            catch (Exception) { return false; }

            var bn = Index(b["Nodes"]);
            var an = Index(a["Nodes"]);
            if (!bn.Keys.ToList().OrderBy(k => k).SequenceEqual(an.Keys.OrderBy(k => k))) return false;
            var changedKeys = new HashSet<string>();
            foreach (var key in bn.Keys)
            {
                if (JToken.DeepEquals(bn[key], an[key])) continue;
                var id = (string)an[key]["WorkflowId"] ?? (string)an[key]["Id"];
                if (id == null || !corrected.Contains(id)) return false;
                changedKeys.Add(key);
                names.Add((string)an[key]["Name"]);
            }
            if (!JToken.DeepEquals(b["Warnings"], a["Warnings"])) return false;
            // Alerts may change only on the corrected workflows.
            var ba = (b["Alerts"] as JArray ?? new JArray()).Where(x => !Touches(x, changedKeys)).ToList();
            var aa = (a["Alerts"] as JArray ?? new JArray()).Where(x => !Touches(x, changedKeys)).ToList();
            if (ba.Count != aa.Count || ba.Zip(aa, JToken.DeepEquals).Any(x => !x)) return false;
            names = names.Distinct().ToList();
            return changedKeys.Count > 0 || (b["Alerts"]?.Count() ?? 0) != (a["Alerts"]?.Count() ?? 0);
        }

        private static bool Touches(JToken alert, HashSet<string> keys) => (alert["NodeKeys"] as JArray ?? new JArray()).Any(k => keys.Contains((string)k));

        private static Dictionary<string, JToken> Index(JToken nodes)
        {
            var map = new Dictionary<string, JToken>(StringComparer.Ordinal);
            foreach (var n in nodes as JArray ?? new JArray())
            {
                var key = (string)n["Id"] + "|" + (string)n["Message"] + "|" + (string)n["Entity"] + "|" + (string)n["Stage"] + "|" + (string)n["Kind"];
                map[key] = n;
            }
            return map;
        }

        /// <summary>
        /// Lines of both files with the same key (null when the key is only in one file). Both captures write the keys in the
        /// same order, so the files are read side by side; only keys out of step are kept in memory until their pair comes.
        /// </summary>
        private static IEnumerable<(string Key, string Before, string After)> Pairs(string before, string after)
        {
            var waitingBefore = new Dictionary<string, string>(StringComparer.Ordinal);
            var waitingAfter = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var b = Lines(before).GetEnumerator())
            using (var a = Lines(after).GetEnumerator())
            {
                bool hasB = b.MoveNext(), hasA = a.MoveNext();
                while (hasB || hasA)
                {
                    if (hasB && hasA && b.Current.Key == a.Current.Key)
                    {
                        yield return (b.Current.Key, b.Current.Value, a.Current.Value);
                    }
                    else
                    {
                        if (hasB)
                        {
                            if (waitingAfter.TryGetValue(b.Current.Key, out var match)) { waitingAfter.Remove(b.Current.Key); yield return (b.Current.Key, b.Current.Value, match); }
                            else waitingBefore[b.Current.Key] = b.Current.Value;
                        }
                        if (hasA)
                        {
                            if (waitingBefore.TryGetValue(a.Current.Key, out var match)) { waitingBefore.Remove(a.Current.Key); yield return (a.Current.Key, match, a.Current.Value); }
                            else waitingAfter[a.Current.Key] = a.Current.Value;
                        }
                    }
                    if (hasB) hasB = b.MoveNext();
                    if (hasA) hasA = a.MoveNext();
                }
            }
            foreach (var kv in waitingBefore) yield return (kv.Key, kv.Value, null);
            foreach (var kv in waitingAfter) yield return (kv.Key, null, kv.Value);
        }

        private static IEnumerable<KeyValuePair<string, string>> Lines(string path)
        {
            foreach (var line in File.ReadLines(path))
            {
                var tab = line.IndexOf('\t');
                if (tab >= 0) yield return new KeyValuePair<string, string>(line.Substring(0, tab), line.Substring(tab + 1));
            }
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
