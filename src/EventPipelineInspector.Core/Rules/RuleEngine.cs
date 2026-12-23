using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Settings;

namespace EventPipelineInspector.Core.Rules
{
    /// <summary>An alert rule. Implementations are discovered by reflection: a new rule is a new class.</summary>
    public interface IAlertRule
    {
        string Code { get; }
        Severity DefaultSeverity { get; }
        IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings);
    }

    /// <summary>Base class: builds alerts with the localized title and recommendation of the rule.</summary>
    public abstract class AlertRuleBase : IAlertRule
    {
        public abstract string Code { get; }
        public abstract Severity DefaultSeverity { get; }
        public abstract IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings);

        public string Title => Localization.L.T($"{Code}.Title");
        public string Recommendation => Localization.L.T($"{Code}.Recommendation");

        protected Alert Create(EventGraph graph, string reason, params EventNode[] nodes) => new Alert
        {
            Code = Code,
            Severity = DefaultSeverity,
            Title = Title,
            Reason = reason,
            Recommendation = Recommendation,
            Entity = graph.Entity,
            Message = graph.Message,
            NodeKeys = nodes.Select(n => n.Key).ToList(),
            NodeIds = nodes.Select(n => n.Id).Distinct().ToList()
        };

        protected static string F(string key, params object[] args) => string.Format(Localization.L.T(key), args);

        /// <summary>Active server-side elements registered on the graph message (not reached through another message).</summary>
        protected static IEnumerable<EventNode> Active(EventGraph graph)
            => graph.Nodes.Where(n => n.State == NodeState.Active && (n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async));

        protected static bool IsStep(EventNode n)
            => n.Kind == EventKind.PluginStep || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint;
    }

    public class RuleEngine
    {
        public RuleEngine(params Assembly[] extraAssemblies)
        {
            Rules = EventGraphBuilder.Discover<IAlertRule>(extraAssemblies).OrderBy(r => r.Code).ToList();
        }

        public List<IAlertRule> Rules { get; }

        public List<Alert> Evaluate(EventGraph graph, RuleSettings settings)
        {
            settings = settings ?? new RuleSettings();
            var alerts = new List<Alert>();
            foreach (var rule in Rules.Where(r => !settings.IsDisabled(r.Code)))
            {
                try
                {
                    alerts.AddRange(rule.Evaluate(graph, settings));
                }
                catch (Exception ex)
                {
                    graph.Warnings.Add($"{rule.Code}: {ex.Message}");
                }
            }
            return Finalize(alerts, graph.OrganizationId, settings);
        }

        /// <summary>A01 alerts coming from a simulation (loop or chain deeper than the limit).</summary>
        public List<Alert> EvaluateSimulation(SimulationResult simulation, EventGraph graph, RuleSettings settings)
        {
            settings = settings ?? new RuleSettings();
            if (settings.IsDisabled("A01") || simulation == null) return new List<Alert>();
            var alerts = new List<Alert>();
            if (simulation.DepthLimitReached || simulation.LoopNodeKeys.Count > 0)
            {
                var nodes = simulation.LoopNodeKeys.Select(k => graph.Find(k)).Where(n => n != null).ToList();
                var names = simulation.Waves.SelectMany(w => w.Items).Where(i => simulation.LoopNodeKeys.Contains(i.NodeKey)).Select(i => i.NodeName).Distinct();
                var guarded = simulation.LoopNodeKeys.Count > 0 && simulation.LoopNodeKeys.All(k => simulation.GuardedLoopNodeKeys.Contains(k));
                var reason = simulation.DepthLimitReached
                    ? string.Format(Localization.L.T("A01.ReasonDepth"), simulation.Request.MaxWaves, string.Join(", ", names))
                    : string.Format(Localization.L.T("A01.ReasonSimulation"), string.Join(", ", names));
                if (guarded) reason += " " + Localization.L.T("A01.Guarded");
                else if (simulation.LoopIsConditional) reason += " " + Localization.L.T("A01.Conditional");
                alerts.Add(new Alert
                {
                    Code = "A01",
                    Severity = guarded ? Severity.Medium : simulation.LoopIsConditional ? Severity.High : Severity.Critical,
                    Title = Localization.L.T("A01.Title"),
                    Reason = reason,
                    Recommendation = Localization.L.T("A01.Recommendation"),
                    Entity = graph.Entity,
                    Message = graph.Message,
                    NodeKeys = simulation.LoopNodeKeys.ToList(),
                    NodeIds = nodes.Select(n => n.Id).Distinct().ToList(),
                    Columns = simulation.LoopColumns.ToList(),
                    Wave = simulation.LoopDetectedAtWave
                });
            }
            return Finalize(alerts, graph.OrganizationId, settings);
        }

        private static List<Alert> Finalize(List<Alert> alerts, Guid organizationId, RuleSettings settings)
        {
            foreach (var a in alerts)
            {
                if (settings.SeverityOverrides.TryGetValue(a.Code, out var severity)) a.Severity = severity;
                a.IsIgnored = settings.IsIgnored(organizationId, a.IgnoreKey);
            }
            return alerts
                .GroupBy(a => a.Code + "|" + string.Join(",", a.NodeKeys.OrderBy(k => k)) + "|" + a.Reason)
                .Select(g => g.First())
                .OrderByDescending(a => a.Severity)
                .ThenBy(a => a.Code)
                .ToList();
        }

        /// <summary>Highest severity per node key (border color of the cards).</summary>
        public static Dictionary<string, Severity> MaxSeverityByNode(IEnumerable<Alert> alerts)
            => alerts.Where(a => !a.IsIgnored)
                     .SelectMany(a => a.NodeKeys.Select(k => (Key: k, a.Severity)))
                     .GroupBy(x => x.Key)
                     .ToDictionary(g => g.Key, g => g.Max(x => x.Severity));
    }
}
