using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>Dataverse trigger of a cloud flow ("When a row is added, modified or deleted").</summary>
    public class FlowTrigger
    {
        public string Name { get; set; }
        public string EntityName { get; set; }

        /// <summary>callbackregistration message code: 1 Create, 2 Delete, 3 Update, 4 Create|Update, 5 Create|Delete, 6 Update|Delete, 7 all.</summary>
        public int MessageCode { get; set; }

        public List<string> FilteringAttributes { get; set; } = new List<string>();
        public string FilterExpression { get; set; }

        /// <summary>1 User, 2 Business unit, 3 Parent: child business unit, 4 Organization.</summary>
        public int Scope { get; set; }

        /// <summary>1 Triggering user, 2 Record owner, 3 Modifying user (flow "Run as").</summary>
        public int? RunAs { get; set; }

        /// <summary>Trigger conditions (expressions evaluated by Power Automate after the trigger fires).</summary>
        public List<string> TriggerConditions { get; set; } = new List<string>();

        /// <summary>Trigger conditions combined (AND) and parsed; Unknown parts are kept as such.</summary>
        public Model.ConditionNode TriggerCondition => Model.ConditionNode.And(TriggerConditions.Select(FlowExpressionParser.FromString));
    }

    /// <summary>Dataverse action of a flow writing a row.</summary>
    public class FlowWrite
    {
        public string Operation { get; set; }
        public string EntityName { get; set; }
        public HashSet<string> Columns { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Conditions of the If / Switch / Foreach containing the action (null = always).</summary>
        public Model.ConditionNode Condition { get; set; }
    }

    public class FlowDefinition
    {
        public List<FlowTrigger> Triggers { get; } = new List<FlowTrigger>();
        public List<FlowWrite> Writes { get; } = new List<FlowWrite>();
        public bool ParseFailed { get; set; }
    }

    /// <summary>Reads workflow.clientdata of a cloud flow (category 5).</summary>
    public static class FlowClientDataParser
    {
        private const string Prefix = "subscriptionRequest/";

        private static readonly string[] UpdateOperations = { "UpdateRecord", "UpdateOnlyRecord", "UpdateRecordWithOrganization", "UpdateOnlyRecordWithOrganization", "PatchItem" };
        private static readonly string[] CreateOperations = { "CreateRecord", "CreateRecordWithOrganization", "PostItem" };
        private static readonly string[] DeleteOperations = { "DeleteRecord", "DeleteRecordWithOrganization", "DeleteItem" };

        public static FlowDefinition Parse(string clientData)
        {
            var result = new FlowDefinition();
            if (string.IsNullOrWhiteSpace(clientData)) return result;

            JObject root;
            try
            {
                root = JObject.Parse(clientData);
            }
            catch (Exception)
            {
                result.ParseFailed = true;
                return result;
            }

            var definition = root.SelectToken("properties.definition") as JObject ?? root.SelectToken("definition") as JObject;
            if (definition == null) return result;

            if (definition["triggers"] is JObject triggers)
            {
                foreach (var prop in triggers.Properties())
                {
                    var trigger = prop.Value as JObject;
                    var operationId = trigger?.SelectToken("inputs.host.operationId")?.ToString();
                    if (!string.Equals(operationId, "SubscribeWebhookTrigger", StringComparison.OrdinalIgnoreCase)) continue;
                    var parameters = trigger.SelectToken("inputs.parameters") as JObject;
                    if (parameters == null) continue;

                    var t = new FlowTrigger
                    {
                        Name = prop.Name,
                        EntityName = Param(parameters, "entityname")?.ToLowerInvariant(),
                        MessageCode = IntParam(parameters, "message") ?? 0,
                        FilteringAttributes = Readers.EntityExtensions.SplitColumns(Param(parameters, "filteringattributes")),
                        FilterExpression = Param(parameters, "filterexpression"),
                        Scope = IntParam(parameters, "scope") ?? 4,
                        RunAs = IntParam(parameters, "runas")
                    };
                    if (trigger["conditions"] is JArray conditions)
                        t.TriggerConditions = conditions.Select(c => c["expression"]?.ToString()).Where(s => !string.IsNullOrEmpty(s)).ToList();
                    result.Triggers.Add(t);
                }
            }

            if (definition["actions"] is JObject actions)
                WalkActions(actions, result, null);

            return result;
        }

        private static void WalkActions(JObject actions, FlowDefinition result, Model.ConditionNode condition)
        {
            foreach (var prop in actions.Properties())
            {
                if (!(prop.Value is JObject action)) continue;

                var operationId = action.SelectToken("inputs.host.operationId")?.ToString();
                var connector = action.SelectToken("inputs.host.apiId")?.ToString()
                                ?? action.SelectToken("inputs.host.connectionName")?.ToString()
                                ?? string.Empty;
                var isDataverse = connector.IndexOf("commondataservice", StringComparison.OrdinalIgnoreCase) >= 0
                                  || connector.IndexOf("shared_commondataserviceforapps", StringComparison.OrdinalIgnoreCase) >= 0
                                  || connector.Length == 0;

                if (operationId != null && isDataverse && action.SelectToken("inputs.parameters") is JObject parameters)
                {
                    string kind = null;
                    if (UpdateOperations.Contains(operationId, StringComparer.OrdinalIgnoreCase)) kind = "Update";
                    else if (CreateOperations.Contains(operationId, StringComparer.OrdinalIgnoreCase)) kind = "Create";
                    else if (DeleteOperations.Contains(operationId, StringComparer.OrdinalIgnoreCase)) kind = "Delete";

                    if (kind != null)
                    {
                        var entity = (parameters["entityName"] ?? parameters["entityname"] ?? parameters["dataset"])?.ToString();
                        var write = new FlowWrite { Operation = kind, EntityName = NormalizeEntity(entity), Condition = condition };
                        foreach (var p in parameters.Properties().Where(p => p.Name.StartsWith("item/", StringComparison.OrdinalIgnoreCase)))
                            write.Columns.Add(NormalizeColumn(p.Name.Substring(5)));
                        if (parameters["item"] is JObject item)
                            foreach (var p in item.Properties()) write.Columns.Add(NormalizeColumn(p.Name));
                        result.Writes.Add(write);
                    }
                }

                // Nested containers, each with the condition under which its actions run.
                var type = action["type"]?.ToString() ?? "";
                if (string.Equals(type, "If", StringComparison.OrdinalIgnoreCase))
                {
                    var test = FlowExpressionParser.FromJson(action["expression"]) ?? Model.ConditionNode.Unknown("if");
                    if (action["actions"] is JObject thenActions) WalkActions(thenActions, result, Model.ConditionNode.And(new[] { condition, test }));
                    if (action.SelectToken("else.actions") is JObject elseActions) WalkActions(elseActions, result, Model.ConditionNode.And(new[] { condition, Model.ConditionNode.Not(test) }));
                }
                else if (string.Equals(type, "Switch", StringComparison.OrdinalIgnoreCase))
                {
                    var column = FlowExpressionParser.ColumnOf(action["expression"]?.ToString());
                    var caseConditions = new List<Model.ConditionNode>();
                    if (action["cases"] is JObject cases)
                        foreach (var c in cases.Properties())
                        {
                            var value = c.Value["case"]?.ToString();
                            var test = column != null && value != null ? Model.ConditionNode.Compare(column, "Equal", value) : Model.ConditionNode.Unknown("case " + c.Name);
                            caseConditions.Add(test);
                            if (c.Value.SelectToken("actions") is JObject caseActions) WalkActions(caseActions, result, Model.ConditionNode.And(new[] { condition, test }));
                        }
                    if (action.SelectToken("default.actions") is JObject defaultActions)
                        WalkActions(defaultActions, result, Model.ConditionNode.And(new[] { condition, Model.ConditionNode.Not(Model.ConditionNode.Or(caseConditions) ?? Model.ConditionNode.Unknown("switch")) }));
                }
                else if (action["actions"] is JObject nested)
                {
                    // Foreach may run zero times; Scope and Until run their actions.
                    var inner = string.Equals(type, "Foreach", StringComparison.OrdinalIgnoreCase)
                        ? Model.ConditionNode.And(new[] { condition, Model.ConditionNode.Unknown("foreach") })
                        : condition;
                    WalkActions(nested, result, inner);
                }
            }
        }

        /// <summary>Flow actions use the entity set name (accounts); the trigger uses the logical name (account).</summary>
        public static string NormalizeEntity(string entity) => entity?.Trim().ToLowerInvariant();

        /// <summary>Lookups are written as "parentcustomerid_account@odata.bind" or "_parentaccountid_value".</summary>
        public static string NormalizeColumn(string column)
        {
            var c = column.Trim().ToLowerInvariant();
            var at = c.IndexOf('@');
            if (at > 0) c = c.Substring(0, at);
            if (c.StartsWith("_") && c.EndsWith("_value")) c = c.Substring(1, c.Length - 7);
            return c;
        }

        /// <summary>Messages covered by a callbackregistration message code.</summary>
        public static IEnumerable<string> Messages(int code)
        {
            switch (code)
            {
                case 1: return new[] { "Create" };
                case 2: return new[] { "Delete" };
                case 3: return new[] { "Update" };
                case 4: return new[] { "Create", "Update" };
                case 5: return new[] { "Create", "Delete" };
                case 6: return new[] { "Update", "Delete" };
                case 7: return new[] { "Create", "Update", "Delete" };
                default: return Array.Empty<string>();
            }
        }

        private static string Param(JObject parameters, string name)
        {
            var token = parameters[Prefix + name] ?? parameters[name];
            return token?.Type == JTokenType.Null ? null : token?.ToString();
        }

        private static int? IntParam(JObject parameters, string name)
            => int.TryParse(Param(parameters, name), out var v) ? v : (int?)null;
    }
}
