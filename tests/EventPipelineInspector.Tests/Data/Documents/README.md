# Documents saved by a published version

`published-1.2026.12.23.json` was saved by the published version 1.2026.12.23 (commit 8698df5 of `main`), from the test
environment of `Dataverse/DataverseFixture.cs`: snapshot, every graph and all their alerts, including the test rule
`Z98ReadingRule`, whose text holds what the reading corrections 5 and 6 change. `published-1.2026.12.23-ignored.txt`
lists the keys of these alerts (`IgnoreKey`, code, table, message), as a user who ignored all of them has them in
`settings.json`. Used by `Dataverse/PublishedDocumentTests.cs`. Never regenerate them with a later version.

They were produced by this test, added for the occasion to the tests of 1.2026.12.23 (and not kept there), with
`EPI_PUBLISHED_OUT` set to the output folder:

```csharp
    public class PublishedDocumentGenerator
    {
        [Fact]
        public void Generate()
        {
            Core.Localization.L.Language = "en";
            var settings = new RuleSettings();
            var annotations = new PluginAnnotations();
            annotations["Contoso.Workflows.ComputeScore"] = new PluginAnnotation { Writes = { ["target"] = new List<string> { "new_score" } } };
            var snapshot = new EnvironmentLoader().LoadEnvironment(new ReadContext(DataverseFixture.Create()), settings, annotations, null, CancellationToken.None);
            snapshot.ColumnsOf("account");
            snapshot.ColumnsOf("contact");
            snapshot.LoadedOn = new DateTime(2026, 12, 23, 12, 0, 0);
            snapshot.ToolVersion = EventGraphBuilder.ToolVersion;

            var builder = new EventGraphBuilder();
            var rules = new RuleEngine(typeof(PublishedDocumentGenerator).Assembly);
            var all = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };
            var graphs = new List<EventGraph>();
            var alerts = new List<Alert>();
            foreach (var (entity, messages) in snapshot.TablesWithMessages(n => true).ToList())
                foreach (var message in messages)
                {
                    var graph = builder.BuildGraph(snapshot, entity, message, all);
                    graph.GeneratedOn = snapshot.LoadedOn;
                    graphs.Add(graph);
                    alerts.AddRange(rules.Evaluate(graph, settings));
                    if (message == "Update" && entity != "*")
                    {
                        var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, all), e => snapshot.RelationshipsOf(e, false));
                        alerts.AddRange(rules.EvaluateSimulation(engine.Simulate(new SimulationRequest { Entity = entity, Message = "Update", CallerSendsAllColumns = true }), graph, settings));
                    }
                }

            var folder = Environment.GetEnvironmentVariable("EPI_PUBLISHED_OUT");
            Directory.CreateDirectory(folder);
            using (var file = File.Create(Path.Combine(folder, "published-1.2026.12.23.json")))
                JsonExporter.Write(new PipelineDocument { Snapshot = snapshot, Graphs = graphs, Alerts = alerts }, file);
            File.WriteAllLines(Path.Combine(folder, "published-1.2026.12.23-ignored.txt"),
                alerts.Select(a => $"{a.IgnoreKey}\t{a.Code}\t{a.Entity}\t{a.Message}").Distinct().OrderBy(l => l, StringComparer.Ordinal));
        }
    }
```

The rule `Z98ReadingRule` is the one of `PublishedDocumentTests.cs`.
