using System;
using System.IO;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Compare;
using EventPipelineInspector.Core.Parsing;
using EventPipelineInspector.Core.Settings;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Xunit;

namespace EventPipelineInspector.Tests.Dataverse
{
    /// <summary>The comparison tool runs on a real environment: it must never send anything else than a read.</summary>
    public class CompareToolTests
    {
        private static readonly IOrganizationService Guarded = new ReadOnlyOrganizationService(DataverseFixture.Create());

        [Fact]
        public void Writes_are_refused()
        {
            var account = new Entity("account", Guid.NewGuid());
            var relationship = new Relationship("contact_customer_accounts");
            Assert.Throws<ReadOnlyViolationException>(() => Guarded.Create(account));
            Assert.Throws<ReadOnlyViolationException>(() => Guarded.Update(account));
            Assert.Throws<ReadOnlyViolationException>(() => Guarded.Delete("account", account.Id));
            Assert.Throws<ReadOnlyViolationException>(() => Guarded.Associate("account", account.Id, relationship, new EntityReferenceCollection()));
            Assert.Throws<ReadOnlyViolationException>(() => Guarded.Disassociate("account", account.Id, relationship, new EntityReferenceCollection()));
        }

        [Fact]
        public void Only_read_requests_can_be_executed()
        {
            var account = new Entity("account", Guid.NewGuid());
            foreach (var request in new OrganizationRequest[]
                     {
                         new CreateRequest { Target = account }, new UpdateRequest { Target = account }, new UpsertRequest { Target = account },
                         new DeleteRequest { Target = account.ToEntityReference() }, new AssignRequest(), new SetStateRequest(),
                         new ExecuteMultipleRequest(), new ExecuteTransactionRequest(), new PublishAllXmlRequest(),
                         new OrganizationRequest("Update"), new OrganizationRequest("new_CustomAction"), null
                     })
                Assert.Throws<ReadOnlyViolationException>(() => Guarded.Execute(request));

            Assert.NotNull(Guarded.Execute(new WhoAmIRequest()));
            Assert.NotNull(Guarded.Execute(new RetrieveVersionRequest()));
            Assert.NotNull(Guarded.Execute(new RetrieveAllEntitiesRequest()));
        }

        /// <summary>The report explains a change of a classic workflow with accepted corrections, and not a change of another element.</summary>
        [Fact]
        public void Report_separates_the_reading_corrections_from_the_other_differences()
        {
            var folder = Path.Combine(Path.GetTempPath(), "epi-compare-" + Guid.NewGuid().ToString("N"));
            try
            {
                Core.Localization.L.Language = "en";
                var first = Path.Combine(folder, "first");
                var service = new ReadOnlyOrganizationService(DataverseFixture.Create());
                Capture.Write(Loader.Load(service, null, new RuleSettings(), null, CancellationToken.None), first, _ => { }, 50);
                XamlCheck.Write(service, first, _ => { });
                var corrected = File.ReadAllLines(Path.Combine(first, XamlCheck.FileName)).First(l => l.Contains(XamlCorrections.ConditionValues)).Split('	')[0];

                string Alter(string match, Func<Newtonsoft.Json.Linq.JToken, bool> node)
                {
                    var second = Path.Combine(folder, "second-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(second);
                    foreach (var file in Directory.GetFiles(first)) File.Copy(file, Path.Combine(second, Path.GetFileName(file)));
                    var lines = File.ReadAllLines(Path.Combine(second, "graphs.jsonl"));
                    var i = Array.FindIndex(lines, l => l.Contains(match));
                    Assert.True(i >= 0, match);
                    var parts = lines[i].Split(new[] { '	' }, 2);
                    var json = Newtonsoft.Json.Linq.JObject.Parse(parts[1]);
                    var target = json["Nodes"].First(node);
                    target["Name"] = "changed " + (string)target["Name"];
                    lines[i] = parts[0] + "	" + json.ToString(Newtonsoft.Json.Formatting.None);
                    File.WriteAllLines(Path.Combine(second, "graphs.jsonl"), lines);
                    return second;
                }

                var workflow = Alter("\"WorkflowId\":\"" + corrected + "\"", n => (string)n["WorkflowId"] == corrected);
                Assert.Equal(0, Diff.Run(first, workflow, Path.Combine(folder, "workflow.md")));
                Assert.Contains("no unexplained difference", File.ReadAllText(Path.Combine(folder, "workflow.md")));

                var plugin = Alter("Contoso.Plugins.SetSegment", n => (string)n["TypeName"] == "Contoso.Plugins.SetSegment");
                Assert.Equal(1, Diff.Run(first, plugin, Path.Combine(folder, "plugin.md")));
                Assert.Contains("UNEXPLAINED", File.ReadAllText(Path.Combine(folder, "plugin.md")));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        /// <summary>A full load and capture through the guard: no request is refused, and a capture compared with itself has no difference.</summary>
        [Fact]
        public void Capture_goes_through_the_guard_and_compares()
        {
            var folder = Path.Combine(Path.GetTempPath(), "epi-compare-" + Guid.NewGuid().ToString("N"));
            try
            {
                Core.Localization.L.Language = "en";
                foreach (var name in new[] { "first", "second" })
                {
                    var service = new ReadOnlyOrganizationService(DataverseFixture.Create());
                    var snapshot = Loader.Load(service, null, new RuleSettings(), null, CancellationToken.None);
                    Assert.DoesNotContain(snapshot.Warnings, w => w.Contains("Read only:"));
                    Capture.Write(snapshot, Path.Combine(folder, name), _ => { }, 50);
                    XamlCheck.Write(service, Path.Combine(folder, name), _ => { });
                }
                Assert.True(new FileInfo(Path.Combine(folder, "first", "graphs.jsonl")).Length > 10000);
                Assert.True(File.ReadLines(Path.Combine(folder, "first", "simulations.jsonl")).Any());
                // Every classic workflow of the fixture is classified: only the accepted corrections, no "other".
                var check = File.ReadAllLines(Path.Combine(folder, "first", XamlCheck.FileName));
                Assert.NotEmpty(check);
                Assert.DoesNotContain(check, l => l.Contains("\"Category\":\"other\""));
                Assert.Contains(check, l => l.Contains(XamlCorrections.ConditionValues));
                var code = Diff.Run(Path.Combine(folder, "first"), Path.Combine(folder, "second"), Path.Combine(folder, "report.md"));
                Assert.True(code == 0, File.ReadAllText(Path.Combine(folder, "report.md")));
                Assert.Contains("no difference", File.ReadAllText(Path.Combine(folder, "report.md")));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
