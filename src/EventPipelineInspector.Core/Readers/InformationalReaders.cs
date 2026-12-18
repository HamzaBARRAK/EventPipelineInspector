using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Readers
{
    internal static class NodeIds
    {
        /// <summary>Stable id for elements that have no record of their own (form handlers).</summary>
        public static Guid Deterministic(string value)
        {
            using (var md5 = MD5.Create())
                return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        public static IEnumerable<string> MessagesOf(PipelineQuery query, params string[] messages)
            => messages.Where(m => string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, m, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Duplicate detection rules (informational: evaluated on Create / Update when duplicate detection is enabled).</summary>
    public class DuplicateDetectionRuleReader : IEventSourceReader
    {
        public string SourceName => "Duplicate detection rules";
        public int Order => 60;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeInformational) yield break;
            var q = new QueryExpression("duplicaterule")
            {
                ColumnSet = new ColumnSet("name", "description", "baseentityname", "matchingentityname", "statecode", "statuscode", "excludeinactiverecords", "ismanaged")
            };
            if (!string.IsNullOrEmpty(query.Entity)) q.Criteria.AddCondition("baseentityname", ConditionOperator.Equal, query.Entity);
            var rules = context.TryRetrieveAll(SourceName, q, ct);
            if (rules.Count == 0) yield break;

            var conditions = context.TryRetrieveAll(SourceName, new QueryExpression("duplicaterulecondition")
            {
                ColumnSet = new ColumnSet("baseattributename", "matchingattributename", "operatorcode", "regardingobjectid")
            }, ct).GroupBy(c => c.Ref("regardingobjectid")?.Id ?? Guid.Empty).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var rule in rules)
            {
                var published = rule.OptionValue("statecode", 0) == 1;
                if (!published && !query.IncludeDisabled) continue;
                conditions.TryGetValue(rule.Id, out var ruleConditions);
                var node = new EventNode
                {
                    Id = rule.Id,
                    Kind = EventKind.DuplicateDetectionRule,
                    Name = rule.Text("name"),
                    Description = rule.Text("description"),
                    Entity = rule.Text("baseentityname")?.ToLowerInvariant(),
                    Mode = ExecutionMode.Informational,
                    Stage = Stages.PreOperation,
                    State = published ? NodeState.Active : NodeState.Disabled,
                    IsManaged = rule.Bool("ismanaged"),
                    Reads = (ruleConditions ?? new List<Entity>()).Select(c => c.Text("baseattributename")?.ToLowerInvariant()).Where(s => s != null).Distinct().ToList(),
                    Detail = $"{Localization.L.T("Detail.MatchingEntity")}: {rule.Text("matchingentityname")}"
                };
                foreach (var m in NodeIds.MessagesOf(query, "Create", "Update")) yield return node.CloneFor(m);
            }
        }
    }

    /// <summary>Service level agreements (informational).</summary>
    public class SlaReader : IEventSourceReader
    {
        public string SourceName => "SLA";
        public int Order => 61;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeInformational) yield break;
            var otc = context.Items.TryGetValue("otc", out var map) ? (Dictionary<int, string>)map : new Dictionary<int, string>();
            var slas = context.TryRetrieveAll(SourceName, new QueryExpression("sla")
            {
                ColumnSet = new ColumnSet("name", "description", "primaryentityotc", "statecode", "isdefault", "slaversion", "applicablefrom", "ismanaged", "workflowid")
            }, ct);

            foreach (var sla in slas)
            {
                var code = sla.Get<int?>("primaryentityotc") ?? 0;
                var entity = otc.TryGetValue(code, out var name) ? name : null;
                if (entity == null) continue;
                if (!string.IsNullOrEmpty(query.Entity) && !string.Equals(entity, query.Entity, StringComparison.OrdinalIgnoreCase)) continue;
                var active = sla.OptionValue("statecode", 0) == 1;
                if (!active && !query.IncludeDisabled) continue;
                var node = new EventNode
                {
                    Id = sla.Id,
                    Kind = EventKind.Sla,
                    Name = sla.Text("name"),
                    Description = sla.Text("description"),
                    Entity = entity,
                    Mode = ExecutionMode.Informational,
                    Stage = Stages.PostOperation,
                    State = active ? NodeState.Active : NodeState.Disabled,
                    IsManaged = sla.Bool("ismanaged"),
                    Detail = $"{sla.Formatted("slaversion")} · {Localization.L.T("Detail.Default")}: {sla.Bool("isdefault")} · {Localization.L.T("Detail.ApplicableFrom")}: {sla.Text("applicablefrom")}"
                };
                foreach (var m in NodeIds.MessagesOf(query, "Create", "Update")) yield return node.CloneFor(m);
            }
        }
    }

    /// <summary>Routing rule sets (cases, informational).</summary>
    public class RoutingRuleReader : IEventSourceReader
    {
        public string SourceName => "Routing rules";
        public int Order => 62;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeInformational) yield break;
            if (!string.IsNullOrEmpty(query.Entity) && query.Entity != "incident") yield break;
            foreach (var rule in context.TryRetrieveAll(SourceName, new QueryExpression("routingrule")
                     {
                         ColumnSet = new ColumnSet("name", "description", "statecode", "ismanaged")
                     }, ct))
            {
                var active = rule.OptionValue("statecode", 0) == 1;
                if (!active && !query.IncludeDisabled) continue;
                var node = new EventNode
                {
                    Id = rule.Id,
                    Kind = EventKind.RoutingRule,
                    Name = rule.Text("name"),
                    Description = rule.Text("description"),
                    Entity = "incident",
                    Mode = ExecutionMode.Informational,
                    Stage = Stages.PostOperation,
                    State = active ? NodeState.Active : NodeState.Disabled,
                    IsManaged = rule.Bool("ismanaged"),
                    Detail = Localization.L.T("Detail.RoutingRule")
                };
                foreach (var m in NodeIds.MessagesOf(query, "Create")) yield return node.CloneFor(m);
            }
        }
    }

    /// <summary>Form JavaScript (OnLoad, OnSave, OnChange): client side, shown in a separate tab.</summary>
    public class FormScriptReader : IEventSourceReader
    {
        public string SourceName => "Form scripts";
        public int Order => 70;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeClientScripts) yield break;
            var q = new QueryExpression("systemform")
            {
                ColumnSet = new ColumnSet("name", "objecttypecode", "type", "formxml", "formactivationstate", "ismanaged")
            };
            q.Criteria.AddCondition("type", ConditionOperator.In, 2, 7); // main, quick create
            if (!string.IsNullOrEmpty(query.Entity)) q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, query.Entity);

            foreach (var form in context.TryRetrieveAll(SourceName, q, ct))
            {
                ct.ThrowIfCancellationRequested();
                var active = form.OptionValue("formactivationstate", 1) == 1;
                if (!active && !query.IncludeDisabled) continue;
                var entity = form.Text("objecttypecode")?.ToLowerInvariant();
                if (string.IsNullOrEmpty(entity)) continue;

                XDocument doc;
                try { doc = XDocument.Parse(form.Text("formxml") ?? "<form/>"); }
                catch (Exception) { continue; }

                foreach (var ev in doc.Descendants("event"))
                {
                    var eventName = (string)ev.Attribute("name");
                    var attribute = (string)ev.Attribute("attribute");
                    foreach (var handler in ev.Descendants("Handler"))
                    {
                        var function = (string)handler.Attribute("functionName");
                        var library = (string)handler.Attribute("libraryName");
                        if (string.IsNullOrEmpty(function)) continue;
                        var enabled = !string.Equals((string)handler.Attribute("enabled"), "false", StringComparison.OrdinalIgnoreCase);
                        var node = new EventNode
                        {
                            Id = NodeIds.Deterministic($"{form.Id}|{eventName}|{attribute}|{library}|{function}"),
                            Kind = EventKind.FormScript,
                            Name = $"{function}",
                            Entity = entity,
                            Mode = ExecutionMode.Client,
                            State = enabled && active ? NodeState.Active : NodeState.Disabled,
                            IsManaged = form.Bool("ismanaged"),
                            ClientEvent = attribute == null ? eventName : $"{eventName} ({attribute})",
                            Reads = attribute == null ? new List<string>() : new List<string> { attribute.ToLowerInvariant() },
                            TypeName = library,
                            Detail = $"{Localization.L.T("Detail.Form")}: {form.Text("name")} ({form.Formatted("type")}) · {Localization.L.T("Detail.Library")}: {library}"
                        };
                        foreach (var m in NodeIds.MessagesOf(query, "Create", "Update")) yield return node.CloneFor(m);
                    }
                }
            }
        }
    }
}
