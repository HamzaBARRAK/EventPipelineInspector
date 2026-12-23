using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Readers;
using EventPipelineInspector.Core.Settings;
using Newtonsoft.Json;
using Xunit;

namespace EventPipelineInspector.Tests.Dataverse
{
    /// <summary>
    /// Golden master of the Dataverse readers: the whole environment load (readers, enrichers, annotations, metadata,
    /// Plugin Trace Log) on the fixed rows of <see cref="DataverseFixture"/>, compared with the references of version 1.2026.12.18.
    /// </summary>
    public class ReaderGoldenTests
    {
        public ReaderGoldenTests()
        {
            Core.Localization.L.Language = "en";
        }

        [Fact]
        public void Environment_load_is_unchanged() => GoldenMasterTests.Check("dataverse", Load(new RuleSettings(), Annotations()));

        [Fact]
        public void Environment_load_without_layers_nor_scan_is_unchanged()
            => GoldenMasterTests.Check("dataverse-minimal", Load(new RuleSettings { CheckComponentLayers = false, ScanAssemblies = false }, null));

        [Fact]
        public void French_environment_load_is_unchanged()
        {
            try
            {
                Core.Localization.L.Language = "fr";
                GoldenMasterTests.Check("dataverse-fr", Load(new RuleSettings(), Annotations()));
            }
            finally
            {
                Core.Localization.L.Language = "en";
            }
        }

        [Fact]
        public void Observed_mode_is_unchanged()
        {
            var service = DataverseFixture.Create();
            var operations = Observed(service, "account", "Update");
            var all = Observed(service, null, null);
            GoldenMasterTests.Check("dataverse-observed", new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["account_Update.json"] = Json(operations),
                ["all.json"] = Json(all)
            });
        }

        private static PluginAnnotations Annotations()
        {
            var annotations = new PluginAnnotations();
            annotations["Contoso.Package.Plugins.SyncToErp"] = new PluginAnnotation
            {
                Writes = { ["account"] = new List<string> { "Description", "new_erpid" }, ["contact"] = new List<string> { "description" } },
                Creates = { "Task" },
                Guards = { "depth" },
                Notes = "Writes the ERP id back"
            };
            annotations["Contoso.Workflows.ComputeScore"] = new PluginAnnotation { Writes = { ["target"] = new List<string> { "new_score" } } };
            annotations["Contoso ERP webhook"] = new PluginAnnotation { Writes = { ["account"] = new List<string> { "new_erpstatus" } }, Guards = { "preimage" } };
            return annotations;
        }

        private static SortedDictionary<string, string> Load(RuleSettings settings, PluginAnnotations annotations)
        {
            var service = DataverseFixture.Create();
            var snapshot = LoadEnvironment(service, settings, annotations);
            snapshot.ColumnsOf("account");
            snapshot.ColumnsOf("contact");
            snapshot.ColumnsOf("missingtable");
            snapshot.RelationshipsOf("account", allowNetwork: true);

            var log = snapshot.Log.Select(l => $"{l.Source} | {l.Description} | {l.Rows} | {l.Error}").OrderBy(l => l, StringComparer.Ordinal).ToList();
            snapshot.LoadedOn = new DateTime(2026, 1, 1, 12, 0, 0);
            snapshot.ToolVersion = "0.0.0.0";
            snapshot.Warnings = snapshot.Warnings.OrderBy(w => w, StringComparer.Ordinal).ToList();

            var files = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["snapshot.json"] = Json(snapshot),
                ["queries.txt"] = string.Join("\n", log),
                ["requests.txt"] = string.Join("\n", service.Requests.OrderBy(r => r, StringComparer.Ordinal).Distinct())
            };
            foreach (var (name, nodes) in new[] { ("nodes", snapshot.Nodes) })
                files[$"{name}.txt"] = string.Join("\n", nodes.Select(n => $"{n.Key} | {n.Kind} | {n.Entity} | {n.Message} | {n.Stage} | {n.Rank} | {n.Mode} | {n.Name}"));
            return files;
        }

        // ---- Entry points of the readers (the only lines that follow the API of the version under test) ----

        private static EnvironmentSnapshot LoadEnvironment(FakeOrganizationService service, RuleSettings settings, PluginAnnotations annotations)
            => new EventGraphBuilder().LoadEnvironment(new ReadContext(service), settings, annotations, null, CancellationToken.None);

        private static List<ObservedOperation> Observed(FakeOrganizationService service, string entity, string message)
            => new TraceLogReader().Read(new ReadContext(service), entity, message, new DateTime(2026, 11, 1), 5000, CancellationToken.None);

        private static string Json(object value) => JsonConvert.SerializeObject(value, Core.Export.JsonExporter.Settings);
    }
}
