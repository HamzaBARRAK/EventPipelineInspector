using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>One table of the navigation tree: its messages with the number of elements and the highest alert.</summary>
    public class NavigationTable
    {
        public string Entity { get; set; }
        public List<NavigationMessage> Messages { get; } = new List<NavigationMessage>();
        public int Total => Messages.Sum(m => m.Count);
        public Severity? MaxSeverity => Messages.Select(m => m.MaxSeverity).DefaultIfEmpty(null).Max();
    }

    public class NavigationMessage
    {
        public string Message { get; set; }
        public int Count { get; set; }
        public Severity? MaxSeverity { get; set; }
    }

    /// <summary>
    /// Content of the navigation tree. Every table × message graph is built and evaluated, which is heavy with the
    /// Microsoft steps of a large environment: the tool computes it outside the UI thread.
    /// </summary>
    public static class NavigationSummary
    {
        public static List<NavigationTable> Build(EnvironmentSnapshot snapshot, EventGraphBuilder builder, RuleEngine rules,
            RuleSettings settings, PipelineQuery filters, PipelineQuery display, CancellationToken cancel = default)
        {
            // Graphs and rules only read the snapshot: the tables are computed in parallel, in their display order.
            return snapshot.TablesWithMessages(n => EventGraphBuilder.IsVisible(n, display))
                .ToList()
                .AsParallel().AsOrdered().WithCancellation(cancel)
                .Select(t =>
                {
                    var table = new NavigationTable { Entity = t.Entity };
                    foreach (var message in t.Messages)
                    {
                        cancel.ThrowIfCancellationRequested();
                        var g = builder.BuildGraph(snapshot, t.Entity, message, filters);
                        var count = g.ServerNodes.Count(n => EventGraphBuilder.IsVisible(n, display) && n.ViaMessage == null);
                        if (count == 0) continue;
                        var max = rules.Evaluate(g, settings).Where(a => !a.IsIgnored).Select(a => (Severity?)a.Severity).DefaultIfEmpty(null).Max();
                        table.Messages.Add(new NavigationMessage { Message = message, Count = count, MaxSeverity = max });
                    }
                    return table;
                })
                .Where(t => t.Messages.Count > 0)
                .ToList();
        }
    }
}
