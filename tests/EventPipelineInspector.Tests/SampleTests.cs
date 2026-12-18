using System;
using System.IO;
using System.Linq;
using EventPipelineInspector.Core.Comparison;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using Xunit;

namespace EventPipelineInspector.Tests
{
    /// <summary>The files of the samples folder, referenced by the README, must stay readable by the current version.</summary>
    public class SampleTests
    {
        public SampleTests()
        {
            Core.Localization.L.Language = "en";
        }

        private static EnvironmentSnapshot Sample(string file)
            => JsonExporter.Read(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Samples", file))).Snapshot;

        [Fact]
        public void Sample_environment_opens_and_simulates()
        {
            var snapshot = Sample("contoso-dev.json");
            var builder = new EventGraphBuilder();
            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()));

            var request = new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" } };
            request.SampleValues["revenue"] = "2500000";
            var result = engine.Simulate(request);

            Assert.Contains(result.Waves[0].Items, i => i.NodeName == "Key account alert" && i.Outcome == SimulationOutcome.Triggered);
            Assert.True(result.Waves.Count > 1);
            Assert.NotEmpty(result.LoopNodeKeys);
        }

        [Fact]
        public void Sample_environments_differ_by_three_elements()
        {
            var dev = new PipelineDocument { Snapshot = Sample("contoso-dev.json") };
            var prod = new PipelineDocument { Snapshot = Sample("contoso-prod.json") };

            Assert.Equal(3, EnvironmentComparer.Compare(dev, prod).Differences.Count);
        }
    }
}
