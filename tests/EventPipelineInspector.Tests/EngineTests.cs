using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using EventPipelineInspector.Core.Comparison;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;
using EventPipelineInspector.Dataverse;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using Xunit;

namespace EventPipelineInspector.Tests
{
    public class EngineTests
    {
        private static readonly PipelineQuery All = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };

        public EngineTests()
        {
            Core.Localization.L.Language = "en";
        }

        private static EventGraph Graph(string entity = "account", string message = "Update", PipelineQuery filters = null)
            => new EventGraphBuilder().BuildGraph(DemoEnvironment.Create(), entity, message, filters ?? All);

        [Fact]
        public void Timeline_is_ordered_by_stage_then_rank()
        {
            var graph = Graph();
            var lanes = graph.Nodes.Select(n => n.Lane).ToList();
            var expected = lanes.OrderBy(l => Array.IndexOf(PipelineOrderer.LaneOrder, l)).ToList();
            Assert.Equal(expected, lanes);

            var pre = graph.InLane(Lane.PreOperation).ToList();
            Assert.Equal(pre.OrderBy(n => n.Rank).Select(n => n.Key), pre.Select(n => n.Key));
            Assert.Equal(Lane.Declarative, graph.Nodes.First().Lane);
        }

        [Fact]
        public void Update_pipeline_includes_assign_steps_through_ownerid()
        {
            var graph = Graph();
            var assign = Assert.Single(graph.Nodes, n => n.ViaMessage == "Assign");
            Assert.Equal(new[] { "ownerid" }, assign.ImplicitTriggerColumns);

            var assignGraph = Graph(message: "Assign");
            // Update steps filtered on other columns do not run for an Assign.
            Assert.DoesNotContain(assignGraph.Nodes, n => n.ViaMessage == "Update" && n.HasFilter && !n.FilteringAttributes.Contains("ownerid"));
            Assert.Contains(assignGraph.Nodes, n => n.ViaMessage == "Update" && n.Kind == EventKind.BackgroundWorkflow);
        }

        [Fact]
        public void Calculated_columns_come_from_metadata()
        {
            Assert.Contains(Graph().Nodes, n => n.Kind == EventKind.CalculatedColumn && n.Writes.Contains("new_margin"));
            Assert.DoesNotContain(Graph(filters: new PipelineQuery { IncludeInformational = false }).Nodes, n => n.Mode == ExecutionMode.Informational);
        }

        [Fact]
        public void Display_filters_hide_disabled_elements()
        {
            Assert.Contains(Graph().Nodes, n => n.State == NodeState.Disabled);
            Assert.DoesNotContain(Graph(filters: new PipelineQuery()).Nodes, n => n.State == NodeState.Disabled);
        }

        [Fact]
        public void Merge_removes_internal_realtime_workflow_steps_and_duplicates()
        {
            var id = Guid.NewGuid();
            var nodes = EventGraphBuilder.Merge(new[]
            {
                new EventNode { Id = id, Kind = EventKind.PluginStep, Message = "Update", TypeName = "x" },
                new EventNode { Id = id, Kind = EventKind.PluginStep, Message = "Update", TypeName = "x" },
                new EventNode { Id = Guid.NewGuid(), Kind = EventKind.PluginStep, Message = "Update", TypeName = PluginStepNodes.SyncWorkflowPluginType }
            });
            Assert.Single(nodes);
        }

        [Fact]
        public void Rules_detect_every_trap_of_the_demo_environment()
        {
            var settings = new RuleSettings();
            var engine = new RuleEngine();
            Assert.Equal(15, engine.Rules.Count);

            var alerts = engine.Evaluate(Graph(), settings);
            var codes = alerts.Select(a => a.Code).Distinct().ToList();
            foreach (var code in new[] { "A01", "A02", "A03", "A04", "A05", "A06", "A07", "A08", "A09", "A10", "A14", "A15" })
                Assert.Contains(code, codes);

            Assert.Contains(alerts, a => a.Code == "A01" && a.Reason.Contains("RollupToParent"));
            Assert.Equal(Severity.Critical, alerts.First().Severity);

            Assert.Contains(engine.Evaluate(Graph(message: "Retrieve"), settings), a => a.Code == "A12");
        }

        [Fact]
        public void Rules_can_be_disabled_overridden_and_ignored()
        {
            var graph = Graph();
            var settings = new RuleSettings { DisabledRules = { "A14" }, SeverityOverrides = { ["A02"] = Severity.Info } };
            var a03 = new RuleEngine().Evaluate(graph, settings).First(a => a.Code == "A03");
            settings.Ignore(graph.OrganizationId, a03.IgnoreKey);

            var alerts = new RuleEngine().Evaluate(graph, settings);
            Assert.DoesNotContain(alerts, a => a.Code == "A14");
            Assert.All(alerts.Where(a => a.Code == "A02"), a => Assert.Equal(Severity.Info, a.Severity));
            Assert.True(alerts.First(a => a.Code == "A03").IsIgnored);
        }

        [Fact]
        public void A04_threshold_comes_from_settings()
        {
            var alerts = new RuleEngine().Evaluate(Graph(), new RuleSettings { SlowPluginThresholdMs = 5000 });
            Assert.DoesNotContain(alerts, a => a.Code == "A04");
        }

        [Fact]
        public void Simulation_classifies_elements()
        {
            var snapshot = DemoEnvironment.Create();
            var builder = new EventGraphBuilder();
            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()));
            var result = engine.Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "vatnumber" } });

            var wave = result.Waves[0];
            Assert.Equal(SimulationOutcome.Triggered, Outcome(wave, "ValidateVat"));
            Assert.Equal(SimulationOutcome.NotTriggered, Outcome(wave, "CalculateCreditLimit"));
            Assert.Equal(SimulationOutcome.Triggered, Outcome(wave, "SyncToErp"));          // no filtering
            Assert.Equal(SimulationOutcome.NotTriggered, Outcome(wave, "Notify the account manager"));
            Assert.Equal(SimulationOutcome.NotTriggered, Outcome(wave, "ShareWithTeam"));   // Assign: ownerid not modified
            Assert.Equal(SimulationOutcome.Triggered, Outcome(wave, "Teams synchronization"));
            Assert.Contains(result.Waves, w => w.Entity == "contact" && !w.IsConditional); // through the flow
        }

        private static SimulationEngine Engine(EnvironmentSnapshot snapshot)
        {
            var builder = new EventGraphBuilder();
            var full = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };
            return new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, full), e => snapshot.RelationshipsOf(e, false));
        }

        [Fact]
        public void Conditional_writes_are_evaluated_on_sample_values()
        {
            var snapshot = DemoEnvironment.Create();
            var request = new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" }, FollowOtherTables = false };

            // No sample value: "Recalculate segment" may write customertypecode.
            var item = Item(Engine(snapshot).Simulate(request).Waves[0], "Recalculate segment");
            Assert.Contains("customertypecode", item.Reason);

            request.SampleValues["revenue"] = "10";
            Assert.DoesNotContain("customertypecode", Item(Engine(snapshot).Simulate(request).Waves[0], "Recalculate segment").Reason);

            request.SampleValues["revenue"] = "5000000";
            Assert.Contains("customertypecode", Item(Engine(snapshot).Simulate(request).Waves[0], "Recalculate segment").Reason);
        }

        [Fact]
        public void Conditional_columns_make_what_they_trigger_conditional()
        {
            var node = new EventNode { Id = Guid.NewGuid(), Kind = EventKind.CloudFlow, Entity = "account", Message = "Update", Mode = ExecutionMode.Async, Stage = Stages.Async, FilteringAttributes = { "revenue" } };
            node.WriteGroups.Add(new WriteGroup { Entity = "account", Columns = { "creditlimit" }, Condition = ConditionNode.Compare("revenue", "GreaterThan", "100") });
            var listener = new EventNode { Id = Guid.NewGuid(), Kind = EventKind.PluginStep, Entity = "account", Message = "Update", Mode = ExecutionMode.Sync, Stage = Stages.PostOperation, FilteringAttributes = { "creditlimit" }, WritesSource = WritesSource.Annotation };
            var snapshot = new EnvironmentSnapshot { Nodes = { node, listener } };
            var result = Engine(snapshot).Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" } });

            var wave2 = result.Waves[1];
            Assert.Equal(new[] { "creditlimit" }, wave2.ConditionalColumns);
            Assert.Equal(SimulationOutcome.Conditional, wave2.Items.Single(i => i.NodeKey == listener.Key).Outcome);
        }

        [Fact]
        public void Relationship_cascades_are_followed()
        {
            var snapshot = DemoEnvironment.Create();
            var result = Engine(snapshot).Simulate(new SimulationRequest { Entity = "account", Message = "Assign" });

            var cascade = result.Waves.Single(w => w.Entity == "contact" && w.Message == "Assign");
            Assert.Equal("contact_customer_accounts", cascade.Cascade);
            Assert.Equal(SimulationOutcome.Triggered, Item(cascade, "NotifyNewOwner").Outcome);

            // Update of ownerid = Assign: the cascade applies too.
            var update = Engine(snapshot).Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "ownerid" } });
            Assert.Contains(update.Waves, w => w.Entity == "contact" && w.Message == "Assign");

            // No cascade when the owner does not change.
            var other = Engine(snapshot).Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "name" } });
            Assert.DoesNotContain(other.Waves, w => w.Cascade != null);
        }

        [Fact]
        public void Unknown_writes_follow_the_pessimistic_hypothesis()
        {
            var snapshot = DemoEnvironment.Create();
            var request = new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "vatnumber" }, FollowOtherTables = false };

            // SyncToErp (no annotation) may write anything: filtered elements of the next wave become conditional.
            var pessimistic = Engine(snapshot).Simulate(request);
            var unknownWave = pessimistic.Waves.Single(w => w.UnknownWritesBy.Count > 0);
            Assert.True(unknownWave.IsConditional);
            Assert.Equal(SimulationOutcome.Conditional, Item(unknownWave, "CalculateCreditLimit").Outcome);
            Assert.Contains(pessimistic.Notes, n => n.Contains("SyncToErp"));

            request.AssumeUnknownWrites = false;
            Assert.DoesNotContain(Engine(snapshot).Simulate(request).Waves, w => w.UnknownWritesBy.Count > 0);
        }

        [Fact]
        public void Guards_lower_the_loop_severity()
        {
            var graph = Graph();
            graph.Nodes.First(n => n.Name.Contains("RollupToParent")).HasDepthGuard = true;
            var a01 = new RuleEngine().Evaluate(graph, new RuleSettings()).Single(a => a.Code == "A01" && a.Reason.Contains("RollupToParent"));
            Assert.Equal(Severity.Medium, a01.Severity);

            var snapshot = DemoEnvironment.Create();
            snapshot.Nodes.First(n => n.Name.Contains("RollupToParent")).ComparesPreImage = true;
            var result = Engine(snapshot).Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" }, FollowOtherTables = false, AssumeUnknownWrites = false });
            Assert.NotEmpty(result.GuardedLoopNodeKeys);
        }

        [Fact]
        public void Annotations_cover_webhooks_and_custom_activities()
        {
            var webhook = new EventNode { Kind = EventKind.Webhook, Entity = "account", TypeName = "ERP webhook" };
            var workflow = new EventNode { Kind = EventKind.BackgroundWorkflow, Entity = "account" };
            workflow.WriteGroups.Add(new WriteGroup { Entity = "account", UnknownColumns = true, Via = "Contoso.Workflows.ComputeScore", Condition = ConditionNode.Unknown("x") });
            Assert.True(webhook.HasUnknownWrites);

            PluginWritesResolver.ApplyAnnotations(new[] { webhook, workflow }, new PluginAnnotations
            {
                ["ERP webhook"] = new PluginAnnotation { Writes = { ["account"] = new System.Collections.Generic.List<string> { "accountnumber" } }, Guards = { "preimage" } },
                ["Contoso.Workflows.ComputeScore"] = new PluginAnnotation { Writes = { ["account"] = new System.Collections.Generic.List<string> { "new_score" } } }
            });

            Assert.Equal(new[] { "accountnumber" }, webhook.Writes);
            Assert.True(webhook.ComparesPreImage);
            Assert.False(webhook.HasUnknownWrites);
            var group = Assert.Single(workflow.WriteGroups);
            Assert.False(group.UnknownColumns);
            Assert.Equal(new[] { "new_score" }, group.Columns);
            Assert.NotNull(group.Condition);
            Assert.Equal(new[] { "new_score" }, workflow.Writes);
        }

        [Fact]
        public void Simulation_sees_elements_hidden_by_the_display_filters()
        {
            var snapshot = DemoEnvironment.Create();
            var hidden = snapshot.Nodes.First(n => n.Name.Contains("SyncToErp"));
            hidden.IsMicrosoft = true;
            var displayed = new EventGraphBuilder().BuildGraph(snapshot, "account", "Update", new PipelineQuery());
            Assert.DoesNotContain(displayed.Nodes, n => n.Key == hidden.Key);

            var result = Engine(snapshot).Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "name" } });
            Assert.Equal(SimulationOutcome.Triggered, result.Waves[0].Items.Single(i => i.NodeKey == hidden.Key).Outcome);
        }

        private static SimulationItem Item(SimulationWave wave, string name) => wave.Items.First(i => i.NodeName.Contains(name));

        [Fact]
        public void Simulation_follows_writes_and_detects_loops()
        {
            var snapshot = DemoEnvironment.Create();
            var builder = new EventGraphBuilder();
            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()));
            var result = engine.Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" } });

            // CalculateCreditLimit (PreOperation) changes the Target: AuditTrail, filtered on creditlimit, runs in the same wave.
            Assert.Equal(SimulationOutcome.Triggered, Outcome(result.Waves[0], "AuditTrail"));
            // RollupToParent writes revenue, part of its own filter.
            Assert.Contains(result.LoopNodeKeys, k => snapshot.Nodes.Any(n => n.Key == k && n.Name.Contains("RollupToParent")));
            Assert.True(result.Waves.Count > 1);
            Assert.Equal(SimulationOutcome.Conditional, Outcome(result.Waves[0], "Key account alert"));
            Assert.True(result.EstimatedSyncDurationMs >= 3400);

            var a01 = new RuleEngine().EvaluateSimulation(result, builder.BuildGraph(snapshot, "account", "Update", new PipelineQuery()), new RuleSettings());
            Assert.Equal("A01", Assert.Single(a01).Code);
        }

        [Fact]
        public void Simulation_sample_values_evaluate_flow_filters()
        {
            var snapshot = DemoEnvironment.Create();
            var builder = new EventGraphBuilder();
            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()));
            var request = new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" }, FollowOtherTables = false };
            request.SampleValues["revenue"] = "500";
            Assert.Equal(SimulationOutcome.NotTriggered, Outcome(engine.Simulate(request).Waves[0], "Key account alert"));
            request.SampleValues["revenue"] = "5000000";
            Assert.Equal(SimulationOutcome.Triggered, Outcome(engine.Simulate(request).Waves[0], "Key account alert"));
        }

        [Fact]
        public void Caller_sending_all_columns_triggers_filtered_steps()
        {
            var snapshot = DemoEnvironment.Create();
            var builder = new EventGraphBuilder();
            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()));
            var result = engine.Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "name" }, CallerSendsAllColumns = true, MaxWaves = 1 });
            Assert.Equal(SimulationOutcome.Triggered, Outcome(result.Waves[0], "CalculateCreditLimit"));
        }

        [Fact]
        public void Exports_produce_every_format()
        {
            var graph = Graph();
            var alerts = new RuleEngine().Evaluate(graph, new RuleSettings());
            var exporters = ExportHelper.All(typeof(Export.Excel.ExcelExporter).Assembly).ToList();
            Assert.Equal(new[] { "md", "xlsx", "html", "mmd", "json", "txt" }, exporters.Select(e => e.Format));

            foreach (var exporter in exporters)
            {
                using (var ms = new MemoryStream())
                {
                    exporter.Export(graph, alerts, null, ms);
                    Assert.True(ms.Length > 200, exporter.Format);
                }
            }

            var md = new MarkdownExporter().Build(graph, alerts, null);
            Assert.Contains("# Pipeline – account / Update", md);
            Assert.Contains("## PreOperation (20) – in the transaction", md);
            Assert.Contains("A03", md);
            Assert.Contains("rect", MermaidExporter.Build(graph));
        }

        [Fact]
        public void Json_export_round_trips_and_feeds_the_comparison()
        {
            var dev = DemoEnvironment.Create();
            var prod = DemoEnvironment.Create();
            prod.EnvironmentName = "contoso-prod";
            prod.Nodes.First(n => n.Name.Contains("SyncToErp")).Rank = 3;
            prod.Nodes.First(n => n.Name.Contains("ValidateVat") && n.Message == "Update").FilteringAttributes.Add("name");
            prod.Nodes.RemoveAll(n => n.Name == "Teams synchronization");

            PipelineDocument RoundTrip(EnvironmentSnapshot s)
            {
                using (var ms = new MemoryStream())
                {
                    JsonExporter.Write(new PipelineDocument { Snapshot = s }, ms);
                    return JsonExporter.Read(System.Text.Encoding.UTF8.GetString(ms.ToArray()));
                }
            }

            var result = EnvironmentComparer.Compare(RoundTrip(dev), RoundTrip(prod));
            Assert.Contains(result.Differences, d => d.Kind == DifferenceKind.Rank && d.Name.Contains("SyncToErp") && d.TargetValue == "3");
            Assert.Contains(result.Differences, d => d.Kind == DifferenceKind.Filtering && d.Name.Contains("ValidateVat"));
            Assert.Contains(result.Differences, d => d.Kind == DifferenceKind.OnlyInSource && d.Name == "Teams synchronization");
            Assert.Equal(3, result.Differences.Count);
            Assert.Contains("contoso-prod", EnvironmentComparer.ToMarkdown(result));
        }

        [Fact]
        public void Multi_table_export_writes_one_file_per_table_and_an_index()
        {
            var folder = Path.Combine(Path.GetTempPath(), "pi-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                var summaries = new MultiTableExporter().Export(DemoEnvironment.Create(), new[] { "account", "contact" }, new PipelineQuery(),
                    new RuleSettings(), new MarkdownExporter(), folder, null, default);
                Assert.Contains(summaries, s => s.Entity == "account" && s.Message == "Update" && s.Critical > 0);
                Assert.True(File.Exists(Path.Combine(folder, "index.md")));
                Assert.True(File.Exists(Path.Combine(folder, "contact_Update.md")));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void Trace_log_executions_are_nested_by_depth()
        {
            var correlation = Guid.NewGuid();
            var t0 = new DateTime(2026, 12, 16, 10, 0, 0);
            var operations = Enrichment.ObservedOperations(new[]
            {
                new ObservedExecution { CorrelationId = correlation, Depth = 1, TypeName = "A", StartTime = t0, DurationMs = 100 },
                new ObservedExecution { CorrelationId = correlation, Depth = 2, TypeName = "B", StartTime = t0.AddMilliseconds(10) },
                new ObservedExecution { CorrelationId = correlation, Depth = 3, TypeName = "C", StartTime = t0.AddMilliseconds(20), ExceptionDetails = "boom" },
                new ObservedExecution { CorrelationId = correlation, Depth = 2, TypeName = "D", StartTime = t0.AddMilliseconds(30) },
                new ObservedExecution { CorrelationId = correlation, Depth = 1, TypeName = "E", StartTime = t0.AddMilliseconds(40), DurationMs = 50 }
            });

            var op = Assert.Single(operations);
            Assert.Equal(new[] { "A", "E" }, op.Roots.Select(r => r.TypeName));
            Assert.Equal(new[] { "B", "D" }, op.Roots[0].Children.Select(c => c.TypeName));
            Assert.Equal("C", op.Roots[0].Children[0].Children.Single().TypeName);
            Assert.True(op.HasFailure);
            Assert.Equal(3, op.MaxDepth);
            Assert.Equal(150, op.TotalDurationMs);
            Assert.Equal(new[] { "A", "B", "C", "D", "E" }, op.Flatten().Select(e => e.TypeName));
        }

        [Fact]
        public void Annotations_override_unknown_plugin_writes()
        {
            var node = new EventNode { Kind = EventKind.PluginStep, Entity = "account", TypeName = "Contoso.X" };
            var annotations = new PluginAnnotations
            {
                ["contoso.x"] = new PluginAnnotation { Writes = { ["account"] = new System.Collections.Generic.List<string> { "Revenue" }, ["contact"] = new System.Collections.Generic.List<string> { "description" } }, Creates = { "task" } }
            };
            PluginWritesResolver.ApplyAnnotations(new[] { node }, annotations);
            Assert.Equal(new[] { "revenue" }, node.Writes);
            Assert.Equal(new[] { "description" }, node.WritesOtherTables["contact"]);
            Assert.Equal(new[] { "task" }, node.CreatesRecords);
            Assert.Equal(WritesSource.Annotation, node.WritesSource);
        }

        [Fact]
        public void Settings_and_snapshot_serialize()
        {
            var settings = new RuleSettings();
            settings.Ignore(Guid.Empty, "A02:abc");
            var copy = JsonConvert.DeserializeObject<RuleSettings>(JsonConvert.SerializeObject(settings));
            Assert.True(copy.IsIgnored(Guid.Empty, "A02:abc"));

            var json = JsonConvert.SerializeObject(DemoEnvironment.Create(), JsonExporter.Settings);
            var snapshot = JsonConvert.DeserializeObject<EnvironmentSnapshot>(json, JsonExporter.Settings);
            Assert.Equal(DemoEnvironment.Create().Nodes.Count, snapshot.Nodes.Count);
            Assert.NotEmpty(new EventGraphBuilder().BuildGraph(snapshot, "account", "Update", All).Nodes);
        }

        [Fact]
        public void French_texts_are_available()
        {
            try
            {
                Core.Localization.L.Language = "fr";
                Assert.Equal("Rang en double", Core.Localization.L.T("A03.Title"));
                Assert.Equal("Workflow temps réel", Core.Localization.L.Kind(EventKind.RealtimeWorkflow));
            }
            finally
            {
                Core.Localization.L.Language = "en";
            }
        }

        private static SimulationOutcome Outcome(SimulationWave wave, string name)
            => wave.Items.First(i => i.NodeName.Contains(name)).Outcome;
    }
}
