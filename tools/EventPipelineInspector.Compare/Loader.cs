using System.Threading;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Dataverse;
using EventPipelineInspector.Core.Settings;
using Microsoft.Xrm.Sdk;

namespace EventPipelineInspector.Compare
{
    /// <summary>The only entry point that follows the API of the version being compared (environment load).</summary>
    internal static class Loader
    {
        public static EnvironmentSnapshot Load(IOrganizationService service, System.Func<IOrganizationService> clone, RuleSettings settings,
            System.IProgress<EventPipelineInspector.Dataverse.LoadProgress> progress, CancellationToken ct)
            => new EnvironmentLoader().LoadEnvironment(new ReadContext(service, clone), settings, new PluginAnnotations(), progress, ct);
    }
}
