using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Settings;

namespace EventPipelineInspector.Core.Rules
{
    /// <summary>A01 – Potential loop: an element writes a column of its own trigger, or two elements re-trigger each other.</summary>
    public class A01LoopRule : AlertRuleBase
    {
        public override string Code => "A01";
        public override Severity DefaultSeverity => Severity.Critical;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
        {
            if (!string.Equals(graph.Message, "Update", StringComparison.OrdinalIgnoreCase)) yield break;
            var nodes = Active(graph).Where(n => n.ViaMessage == null).ToList();
            var writers = nodes.Where(n => n.Writes.Count > 0 && !n.WritesInSameOperation).ToList();

            foreach (var n in writers)
            {
                var self = n.Writes.Where(c => Triggers(n, c)).ToList();
                if (self.Count > 0)
                    {
                    var alert = Create(graph, F("A01.ReasonSelf", n.Name, string.Join(", ", self)), n);
                    alert.Columns = self.ToList();
                    yield return Adjust(alert, n);
                }
            }

            for (var i = 0; i < writers.Count; i++)
            for (var j = i + 1; j < writers.Count; j++)
            {
                var a = writers[i];
                var b = writers[j];
                var ab = a.Writes.Where(c => Triggers(b, c)).ToList();
                var ba = b.Writes.Where(c => Triggers(a, c)).ToList();
                if (ab.Count > 0 && ba.Count > 0)
                    {
                    var alert = Create(graph, F("A01.ReasonCycle", a.Name, b.Name, string.Join(", ", ab.Union(ba))), a, b);
                    alert.Columns = ab.Union(ba).ToList();
                    yield return Adjust(alert, a, b);
                }
            }
        }

        /// <summary>
        /// A loop is less likely when every element tests context.Depth or compares with the PreImage,
        /// or when the writes only happen under a condition.
        /// </summary>
        private static Alert Adjust(Alert alert, params EventNode[] nodes)
        {
            var guarded = nodes.All(n => n.HasDepthGuard || n.ComparesPreImage);
            var conditional = nodes.All(n => n.WriteGroups.Count > 0 && n.WriteGroups.Where(g => g.Columns.Any(c => Triggers(n, c))).All(g => g.Condition != null));
            alert.Facts[AlertFacts.Guarded] = AlertFacts.Of(guarded);
            alert.Facts[AlertFacts.Conditional] = AlertFacts.Of(conditional);
            if (guarded)
            {
                alert.Severity = Severity.Medium;
                alert.Reason += " " + Localization.L.T("A01.Guarded");
            }
            else if (conditional)
            {
                alert.Severity = Severity.High;
                alert.Reason += " " + Localization.L.T("A01.Conditional");
            }
            return alert;
        }

        internal static bool Triggers(EventNode n, string column)
        {
            var trigger = n.Kind == EventKind.RealtimeWorkflow || n.Kind == EventKind.BackgroundWorkflow ? n.TriggerAttributes : n.FilteringAttributes;
            return trigger.Count == 0 || trigger.Contains(column, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>A02 – Update step without filtering attributes.</summary>
    public class A02UnfilteredUpdateRule : AlertRuleBase
    {
        public override string Code => "A02";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => IsStep(n) && n.ViaMessage == null && string.Equals(n.Message, "Update", StringComparison.OrdinalIgnoreCase) && !n.HasFilter)
                .Select(n => Create(graph, F("A02.Reason", n.Name, Stages.Name(n.RegisteredStage)), n));
    }

    /// <summary>A03 – Same rank in the same stage: order not guaranteed.</summary>
    public class A03DuplicateRankRule : AlertRuleBase
    {
        public override string Code => "A03";
        public override Severity DefaultSeverity => Severity.Medium;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => PipelineOrderer.SameRankGroups(graph.Nodes)
                .Select(g => Create(graph, F("A03.Reason", Stages.Name(g[0].Stage), g[0].Rank, string.Join(", ", g.Select(n => n.Name))), g.ToArray()));
    }

    /// <summary>A04 – Slow synchronous plugin.</summary>
    public class A04SlowPluginRule : AlertRuleBase
    {
        public override string Code => "A04";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.Mode == ExecutionMode.Sync && n.Statistics != null && n.Statistics.AverageExecuteTimeMs > settings.SlowPluginThresholdMs)
                .Select(n => Create(graph, F("A04.Reason", n.Name, Math.Round(n.Statistics.AverageExecuteTimeMs), settings.SlowPluginThresholdMs), n));
    }

    /// <summary>A05 – High failure rate.</summary>
    public class A05FailureRateRule : AlertRuleBase
    {
        public override string Code => "A05";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.Statistics != null && n.Statistics.ExecuteCount >= settings.MinimumExecutionsForFailureRate
                            && n.Statistics.FailureRate > settings.FailureRateThreshold)
                .Select(n => Create(graph, F("A05.Reason", n.Name, Math.Round(n.Statistics.FailureRate * 100, 1),
                    n.Statistics.FailureCount, n.Statistics.ExecuteCount), n));
    }

    /// <summary>A06 – Async step keeping its system jobs.</summary>
    public class A06AsyncAutoDeleteRule : AlertRuleBase
    {
        public override string Code => "A06";
        public override Severity DefaultSeverity => Severity.Medium;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => IsStep(n) && n.Mode == ExecutionMode.Async && !n.AsyncAutoDelete && n.ViaMessage == null)
                .Select(n => Create(graph, F("A06.Reason", n.Name), n));
    }

    /// <summary>A07 – Image with all columns.</summary>
    public class A07FullImageRule : AlertRuleBase
    {
        public override string Code => "A07";
        public override Severity DefaultSeverity => Severity.Medium;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.ViaMessage == null)
                .SelectMany(n => n.Images.Where(i => i.Attributes.Count == 0).Select(i => (Node: n, Image: i)))
                .Select(x => Create(graph, F("A07.Reason", x.Node.Name, x.Image.Type, x.Image.Alias), x.Node));
    }

    /// <summary>A08 – Synchronous call to an external endpoint inside the transaction.</summary>
    public class A08SyncExternalCallRule : AlertRuleBase
    {
        public override string Code => "A08";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.Mode == ExecutionMode.Sync && n.ServiceEndpoint != null)
                .Select(n => Create(graph, F("A08.Reason", n.Name, n.ServiceEndpoint.Contract, n.ServiceEndpoint.Url), n));
    }

    /// <summary>A09 – Impersonation / run-as user disabled or deleted.</summary>
    public class A09InvalidImpersonationRule : AlertRuleBase
    {
        public override string Code => "A09";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.RunAsUserIsValid == false)
                .Select(n => Create(graph, F("A09.Reason", n.Name, n.RunAs ?? n.ImpersonatingUserId?.ToString()), n));
    }

    /// <summary>A10 – Organization-wide flow on Update without filter.</summary>
    public class A10WideFlowRule : AlertRuleBase
    {
        public override string Code => "A10";
        public override Severity DefaultSeverity => Severity.Medium;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.Kind == EventKind.CloudFlow && n.ScopeCode == 4 && n.ViaMessage == null
                            && string.Equals(n.Message, "Update", StringComparison.OrdinalIgnoreCase)
                            && !n.HasFilter && string.IsNullOrWhiteSpace(n.FilterExpression))
                .Select(n => Create(graph, F("A10.Reason", n.Name), n));
    }

    /// <summary>A11 – Two elements of the same wave write the same column.</summary>
    public class A11WriteConflictRule : AlertRuleBase
    {
        public override string Code => "A11";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
        {
            var writers = Active(graph).Where(n => n.ViaMessage == null && n.Writes.Count > 0).ToList();
            return writers
                .SelectMany(n => n.Writes.Select(c => (Column: c.ToLowerInvariant(), Node: n)))
                .GroupBy(x => x.Column)
                .Where(g => g.Select(x => x.Node.Key).Distinct().Count() > 1)
                .Select(g =>
                {
                    var alert = Create(graph, F("A11.Reason", g.Key, string.Join(", ", g.Select(x => x.Node.Name).Distinct())), g.Select(x => x.Node).Distinct().ToArray());
                    alert.Columns = new List<string> { g.Key };
                    return alert;
                });
        }
    }

    /// <summary>A12 – Synchronous plugin on Retrieve / RetrieveMultiple.</summary>
    public class A12RetrievePluginRule : AlertRuleBase
    {
        public override string Code => "A12";
        public override Severity DefaultSeverity => Severity.High;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => IsStep(n) && n.Mode == ExecutionMode.Sync
                            && (string.Equals(n.Message, "Retrieve", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(n.Message, "RetrieveMultiple", StringComparison.OrdinalIgnoreCase)))
                .Select(n => Create(graph, F("A12.Reason", n.Name, n.Message), n));
    }

    /// <summary>A13 – Unmanaged layer on a managed component.</summary>
    public class A13UnmanagedLayerRule : AlertRuleBase
    {
        public override string Code => "A13";
        public override Severity DefaultSeverity => Severity.Medium;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => graph.Nodes
                .Where(n => n.HasUnmanagedLayer && n.ViaMessage == null)
                .Select(n => Create(graph, F("A13.Reason", n.Name, string.Join(", ", n.ManagedSolutions.DefaultIfEmpty("?"))), n));
    }

    /// <summary>A14 – Classic background workflow.</summary>
    public class A14ClassicWorkflowRule : AlertRuleBase
    {
        public override string Code => "A14";
        public override Severity DefaultSeverity => Severity.Info;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => Active(graph)
                .Where(n => n.Kind == EventKind.BackgroundWorkflow && n.ViaMessage == null)
                .Select(n => Create(graph, F("A14.Reason", n.Name), n));
    }

    /// <summary>A15 – Disabled element still shipped in a solution.</summary>
    public class A15InactiveRule : AlertRuleBase
    {
        public override string Code => "A15";
        public override Severity DefaultSeverity => Severity.Info;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
            => graph.Nodes
                .Where(n => n.State == NodeState.Disabled && n.Solutions.Count > 0 && n.ViaMessage == null
                            && (n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async))
                .Select(n => Create(graph, F("A15.Reason", n.Name, string.Join(", ", n.Solutions)), n));
    }
}
