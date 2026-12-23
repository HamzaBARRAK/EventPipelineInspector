using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Sources
{
    /// <summary>
    /// Plugin steps (including Custom API steps, webhooks and service endpoints), their images, plugin types and assemblies.
    /// </summary>
    public static class PluginStepNodes
    {
        /// <summary>Platform step that runs real-time workflows: replaced by the workflow nodes themselves.</summary>
        public const string SyncWorkflowPluginType = "Microsoft.Crm.ObjectModel.SyncWorkflowExecutionPlugin";

        /// <param name="query">Only <see cref="PipelineQuery.Entity"/> is applied here (steps of the table and steps of every table).</param>
        public static IEnumerable<EventNode> Build(IEnumerable<PluginStepRecord> steps, IEnumerable<PluginTypeRecord> types, IEnumerable<PluginAssemblyRecord> assemblies,
            IEnumerable<ServiceEndpointRecord> endpoints, IEnumerable<PluginPackageRecord> packages, IEnumerable<StepImageRecord> images, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            var list = steps.ToList();
            if (!string.IsNullOrEmpty(query.Entity))
                list = list.Where(s => string.Equals(s.PrimaryEntity, query.Entity, StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(s.PrimaryEntity)).ToList();

            var typesById = types.ToDictionary(t => t.Id);
            var assembliesById = assemblies.ToDictionary(a => a.Id);
            var endpointsById = endpoints.ToDictionary(e => e.Id);
            var packagesById = packages.ToDictionary(p => p.Id);
            var imagesByStep = images.GroupBy(i => i.StepId).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var step in list)
            {
                var stage = step.Stage ?? Stages.PostOperation;
                var isAsync = (step.Mode ?? 0) == 1;
                var entity = step.PrimaryEntity;
                var node = new EventNode
                {
                    Id = step.Id,
                    Kind = EventKind.PluginStep,
                    Name = step.Name,
                    Description = step.Description,
                    Entity = string.IsNullOrEmpty(entity) || entity == "none" ? "*" : entity,
                    Message = step.MessageName,
                    RegisteredStage = stage,
                    Stage = isAsync ? Stages.Async : stage,
                    Mode = isAsync ? ExecutionMode.Async : ExecutionMode.Sync,
                    Rank = step.Rank ?? 1,
                    FilteringAttributes = Columns.Split(step.FilteringAttributes),
                    State = (step.StateCode ?? 0) == 0 ? NodeState.Active : NodeState.Disabled,
                    IsManaged = step.IsManaged,
                    IsHidden = step.IsHidden,
                    AsyncAutoDelete = step.AsyncAutoDelete,
                    SupportedDeployment = step.SupportedDeployment,
                    Configuration = step.Configuration,
                    WritesSource = WritesSource.Unknown
                };

                var impersonating = step.ImpersonatingUser;
                if (impersonating != null)
                {
                    node.ImpersonatingUserId = impersonating.Id;
                    node.RunAs = impersonating.Name ?? impersonating.Id.ToString();
                }
                else
                {
                    node.RunAs = Localization.L.T("RunAs.Caller");
                }

                var handler = step.EventHandler ?? step.PluginType;
                if (handler != null && handler.LogicalName == "serviceendpoint" && endpointsById.TryGetValue(handler.Id, out var ep))
                {
                    node.Kind = (ep.ContractCode ?? -1) == 8 ? EventKind.Webhook : EventKind.ServiceEndpoint;
                    node.ServiceEndpoint = new ServiceEndpointInfo
                    {
                        Id = ep.Id,
                        Name = ep.Name,
                        Contract = ep.Contract,
                        Url = ep.Url ?? $"{ep.NamespaceAddress}{ep.Path}",
                        MessageFormat = ep.MessageFormat
                    };
                    node.TypeName = ep.Name;
                }
                else if (handler != null && typesById.TryGetValue(handler.Id, out var type))
                {
                    node.PluginTypeId = type.Id;
                    node.TypeName = type.TypeName;
                    var assemblyRef = type.PluginAssembly;
                    if (assemblyRef != null && assembliesById.TryGetValue(assemblyRef.Id, out var asm))
                    {
                        node.AssemblyId = asm.Id;
                        node.AssemblyName = asm.Name;
                        node.AssemblyVersion = asm.Version;
                        node.IsolationMode = asm.IsolationMode;
                        node.AssemblySource = asm.SourceType;
                        var package = asm.Package;
                        if (package != null)
                            node.PackageName = packagesById.TryGetValue(package.Id, out var p) ? $"{p.UniqueName} {p.Version}" : package.Name;
                    }
                }

                node.IsMicrosoft = node.IsHidden
                                   || (node.TypeName?.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ?? false)
                                   || (node.AssemblyName?.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ?? false);

                if (imagesByStep.TryGetValue(step.Id, out var stepImages))
                {
                    node.Images = stepImages.Select(i => new ImageInfo
                    {
                        Type = (ImageType)(i.ImageType ?? 0),
                        Alias = i.EntityAlias,
                        Attributes = Columns.Split(i.Attributes),
                        MessagePropertyName = i.MessagePropertyName
                    }).ToList();
                }

                yield return node;
            }
        }
    }

    /// <summary>Helpers shared by the conversions. Only <see cref="Split"/> is public: the caller reads Dataverse and splits its column lists.</summary>
    public static class Columns
    {
        /// <summary>"name, telephone1;Name" → [name, telephone1]: lower case, trimmed, without duplicates.</summary>
        public static List<string> Split(string value)
            => string.IsNullOrWhiteSpace(value)
                ? new List<string>()
                : value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                       .Select(s => s.Trim().ToLowerInvariant())
                       .Where(s => s.Length > 0)
                       .Distinct()
                       .ToList();

        /// <summary>Stable id for elements that have no record of their own (form handlers, calculated columns).</summary>
        internal static Guid DeterministicId(string value)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return new Guid(md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value)));
        }

        /// <summary>The messages among <paramref name="messages"/> kept by <see cref="PipelineQuery.Message"/>.</summary>
        internal static IEnumerable<string> MessagesOf(PipelineQuery query, params string[] messages)
            => messages.Where(m => string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, m, StringComparison.OrdinalIgnoreCase));

        /// <summary>Names of Microsoft solutions (Dynamics 365 apps, portals).</summary>
        internal static bool IsMicrosoftName(string name)
            => !string.IsNullOrEmpty(name) && (name.StartsWith("msdyn_", StringComparison.OrdinalIgnoreCase)
                                               || name.StartsWith("adx_", StringComparison.OrdinalIgnoreCase)
                                               || name.StartsWith("mspp_", StringComparison.OrdinalIgnoreCase));
    }
}
