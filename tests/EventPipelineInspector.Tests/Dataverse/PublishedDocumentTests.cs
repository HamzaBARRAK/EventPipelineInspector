using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using EventPipelineInspector.Dataverse;
using Newtonsoft.Json;
using Xunit;

namespace EventPipelineInspector.Tests.Dataverse
{
    /// <summary>
    /// Data/Documents/published-1.2026.12.23.json was saved by the published 1.2026.12.23 from the test environment
    /// (<see cref="DataverseFixture"/>), with every graph and its alerts, including those of <see cref="Z98ReadingRule"/>;
    /// published-1.2026.12.23-ignored.txt lists the keys of these alerts, as a user who ignored all of them would have them
    /// in settings.json. The reading corrections 5 and 6 must neither prevent the document from opening nor bring back an
    /// ignored alert.
    /// </summary>
    public class PublishedDocumentTests
    {
        public PublishedDocumentTests()
        {
            Core.Localization.L.Language = "en";
        }

        private static string File(string name) => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "Documents", name);

        private static PipelineDocument Published() => JsonExporter.Read(System.IO.File.ReadAllText(File("published-1.2026.12.23.json")));

        private static List<string> IgnoredKeys() => System.IO.File.ReadAllLines(File("published-1.2026.12.23-ignored.txt")).Select(l => l.Split('\t')[0]).ToList();

        private static readonly PipelineQuery All = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };

        /// <summary>Settings of a user who ignored every alert shown by the published version.</summary>
        private static RuleSettings Settings(Guid organizationId)
        {
            var settings = new RuleSettings();
            foreach (var key in IgnoredKeys()) settings.Ignore(organizationId, key);
            return settings;
        }

        /// <summary>Alerts of every graph and of the "all columns" simulation of each Update, as the generator computed them.</summary>
        private static List<Alert> Alerts(EnvironmentSnapshot snapshot, RuleSettings settings)
        {
            var builder = new EventGraphBuilder();
            var rules = new RuleEngine(typeof(PublishedDocumentTests).Assembly);
            var alerts = new List<Alert>();
            foreach (var (entity, messages) in snapshot.TablesWithMessages(n => true).ToList())
                foreach (var message in messages)
                {
                    var graph = builder.BuildGraph(snapshot, entity, message, All);
                    alerts.AddRange(rules.Evaluate(graph, settings));
                    if (message == "Update" && entity != "*")
                    {
                        var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, All), e => snapshot.RelationshipsOf(e, false));
                        alerts.AddRange(rules.EvaluateSimulation(engine.Simulate(new SimulationRequest { Entity = entity, Message = "Update", CallerSendsAllColumns = true }), graph, settings));
                    }
                }
            return alerts;
        }

        [Fact]
        public void A_document_saved_by_the_published_version_opens_and_gives_the_same_alerts()
        {
            var document = Published();
            Assert.Equal("EventPipelineInspector/1", document.Format);
            Assert.Equal("1.2026.12.23", document.Snapshot.ToolVersion);
            Assert.NotEmpty(document.Snapshot.Nodes);
            Assert.Equal(document.Graphs.Count, document.Snapshot.TablesWithMessages(n => true).Sum(t => t.Messages.Count()));

            // The graphs rebuilt from the saved snapshot are the saved ones (generation date apart).
            var builder = new EventGraphBuilder();
            foreach (var saved in document.Graphs)
            {
                var rebuilt = builder.BuildGraph(document.Snapshot, saved.Entity, saved.Message, All);
                rebuilt.GeneratedOn = saved.GeneratedOn;
                Assert.Equal(JsonConvert.SerializeObject(saved, JsonExporter.Settings), JsonConvert.SerializeObject(rebuilt, JsonExporter.Settings));
            }

            // Same alerts, and all ignored with the settings of the user.
            var alerts = Alerts(document.Snapshot, Settings(document.Snapshot.OrganizationId));
            Assert.Equal(document.Alerts.Select(Line), alerts.Select(Line));
            Assert.All(alerts, a => Assert.True(a.IsIgnored, a.IgnoreKey));
        }

        [Fact]
        public void Alerts_ignored_with_the_published_version_stay_ignored_after_the_reading_corrections()
        {
            var published = Published();
            var annotations = new PluginAnnotations();
            annotations["Contoso.Workflows.ComputeScore"] = new PluginAnnotation { Writes = { ["target"] = new List<string> { "new_score" } } };
            var snapshot = new EnvironmentLoader().LoadEnvironment(new ReadContext(DataverseFixture.Create()), new RuleSettings(), annotations, null, CancellationToken.None);
            snapshot.ColumnsOf("account");
            snapshot.ColumnsOf("contact");
            Assert.Equal(published.Snapshot.OrganizationId, snapshot.OrganizationId);

            var alerts = Alerts(snapshot, Settings(snapshot.OrganizationId));

            // Every alert of the published version is still raised, with the same key, and stays ignored; no new alert.
            Assert.Equal(IgnoredKeys().Distinct(), alerts.Select(a => a.IgnoreKey).Distinct().OrderBy(k => k, StringComparer.Ordinal));
            Assert.All(alerts, a => Assert.True(a.IsIgnored, a.IgnoreKey));

            // The texts did change where the corrections apply, and the keys did not.
            string Reason(IEnumerable<Alert> list, string key, string message) => list.Single(a => a.IgnoreKey == key && a.Message == message).Reason;
            var activities = "Z98:00000000000000000000000000008003";   // syn-03: correction 6, order of the custom activities
            var businessRule = "Z98:00000000000000000000000000008203"; // br-03: correction 5, column set in the Otherwise branch
            Assert.Contains("Legacy.Tools.ArchiveRecord, WMRef.Activities.CalculateDiscount", Reason(published.Alerts, activities, "Create"));
            Assert.Contains("WMRef.Activities.CalculateDiscount, Legacy.Tools.ArchiveRecord", Reason(alerts, activities, "Create"));
            Assert.Contains("description,websiteurl,fax if name NotNull", Reason(published.Alerts, businessRule, "Update"));
            Assert.Contains("fax if NOT name NotNull", Reason(alerts, businessRule, "Update"));
        }

        private static string Line(Alert a) => $"{a.IgnoreKey}|{a.Entity}|{a.Message}|{a.Severity}|{a.Reason}";
    }

    /// <summary>Alert whose text holds what the reading corrections 5 and 6 change: activity detail and write conditions.</summary>
    public class Z98ReadingRule : AlertRuleBase
    {
        public override string Code => "Z98";
        public override Severity DefaultSeverity => Severity.Info;

        public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
        {
            foreach (var n in graph.Nodes.Where(n => n.CustomActivities.Count > 0 || n.Kind == EventKind.BusinessRule))
                yield return Create(graph, n.Detail + " | " + string.Join("; ", n.WriteGroups.Select(g => string.Join(",", g.Columns) + " if " + g.Condition)), n);
        }
    }
}
