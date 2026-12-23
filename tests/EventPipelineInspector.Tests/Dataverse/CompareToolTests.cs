using System;
using System.IO;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Compare;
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
                }
                Assert.True(new FileInfo(Path.Combine(folder, "first", "graphs.jsonl")).Length > 10000);
                Assert.True(File.ReadLines(Path.Combine(folder, "first", "simulations.jsonl")).Any());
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
