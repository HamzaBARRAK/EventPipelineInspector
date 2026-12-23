using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace EventPipelineInspector.Tests
{
    /// <summary>
    /// The file shipped to XrmToolBox: bin\&lt;configuration&gt;\net48\Merged\EventPipelineInspector.dll, built by the
    /// MergeLibraries target of the plugin project (ILRepack /internalize).
    /// </summary>
    public class MergedAssemblyTests
    {
        private static readonly Lazy<Assembly> Merged = new Lazy<Assembly>(Load);

        private static string Root([CallerFilePath] string source = null) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source), "..", ".."));

        private static Assembly Load()
        {
            var configuration = AppDomain.CurrentDomain.BaseDirectory.Contains(@"\Debug\") ? "Debug" : "Release";
            var bin = Path.Combine(Root(), "src", "EventPipelineInspector.XTB", "bin", configuration, "net48");
            var path = Path.Combine(bin, "Merged", "EventPipelineInspector.dll");
            Assert.True(File.Exists(path), "Merged plugin not built: " + path);
            var packages = Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? "", ".nuget", "packages");
            var probes = new[]
            {
                bin,
                Path.Combine(packages, "xrmtoolboxpackage", "1.2025.10.74", "lib", "net48"),
                Path.Combine(packages, "mscrmtools.xrm.connection", "1.2025.9.64", "lib", "net48")
            };
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                var name = new AssemblyName(e.Name).Name + ".dll";
                var file = probes.Select(p => Path.Combine(p, name)).FirstOrDefault(File.Exists);
                return file == null ? null : Assembly.LoadFrom(file);
            };
            return Assembly.Load(File.ReadAllBytes(path));
        }

        private static Type[] Types()
        {
            try { return Merged.Value.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null).ToArray(); }
        }

        [Fact]
        public void The_plugin_class_is_exported_for_XrmToolBox()
        {
            var plugin = Types().Single(t => t.Name == "EventPipelineInspectorPlugin");
            Assert.True(plugin.IsPublic);
            Assert.NotEmpty(plugin.GetCustomAttributes(typeof(ExportAttribute), false));
            Assert.Contains(plugin.GetCustomAttributesData(), a => a.AttributeType == typeof(ExportMetadataAttribute)
                                                                   && (string)a.ConstructorArguments[0].Value == "Name"
                                                                   && (string)a.ConstructorArguments[1].Value == "Event Pipeline Inspector");
        }

        [Fact]
        public void Merged_libraries_are_internal()
        {
            var types = Types();
            Assert.Contains(types, t => t.FullName == "Xrm.Workflow.Core.Parsing.WorkflowXamlParser");
            Assert.Contains(types, t => t.FullName == "EventPipelineInspector.Core.Engine.EventGraphBuilder");
            Assert.Contains(types, t => t.FullName == "EventPipelineInspector.Export.Excel.ExcelExporter");
            Assert.Contains(types, t => t.FullName == "EventPipelineInspector.Scanning.AssemblyScanner");
            // Core types used by the public classes of the plugin (controls) stay public: they belong to the EventPipelineInspector
            // assembly, so they cannot clash with the core merged into another tool. Xrm.Workflow.Core is shared: always internal.
            var visible = types.Where(t => t.IsVisible && t.Namespace != null
                                           && (t.Namespace.StartsWith("Xrm.Workflow.Core", StringComparison.Ordinal)
                                               || t.Namespace.StartsWith("EventPipelineInspector.Dataverse", StringComparison.Ordinal)
                                               || t.Namespace.StartsWith("EventPipelineInspector.Scanning", StringComparison.Ordinal)
                                               || t.Namespace.StartsWith("EventPipelineInspector.Export", StringComparison.Ordinal)))
                .Select(t => t.FullName).ToList();
            Assert.True(visible.Count == 0, "Public merged types: " + string.Join(", ", visible));
            Assert.DoesNotContain(Merged.Value.GetReferencedAssemblies(), r => r.Name == "Xrm.Workflow.Core" || r.Name.StartsWith("EventPipelineInspector.", StringComparison.Ordinal));
        }

        /// <summary>The merged code opens a document of the samples and evaluates the rules as the unmerged libraries do.</summary>
        [Fact]
        public void Merged_code_opens_a_sample_and_evaluates_the_rules()
        {
            Core.Localization.L.Language = "en";
            var types = Types();
            T Static<T>(string type, string method, params object[] args)
                => (T)types.Single(t => t.FullName == type).GetMethod(method, BindingFlags.Public | BindingFlags.Static).Invoke(null, args);

            var language = types.Single(t => t.FullName == "EventPipelineInspector.Core.Localization.L").GetProperty("Language", BindingFlags.Public | BindingFlags.Static);
            language.SetValue(null, "en");

            var json = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Samples", "contoso-dev.json"));
            var document = Static<object>("EventPipelineInspector.Core.Export.JsonExporter", "Read", json);
            var snapshot = document.GetType().GetProperty("Snapshot").GetValue(document);
            var builderType = types.Single(t => t.FullName == "EventPipelineInspector.Core.Engine.EventGraphBuilder");
            var queryType = types.Single(t => t.FullName == "EventPipelineInspector.Core.Model.PipelineQuery");
            var graph = builderType.GetMethod("BuildGraph").Invoke(Activator.CreateInstance(builderType), new[] { snapshot, "account", "Update", Activator.CreateInstance(queryType) });
            var engineType = types.Single(t => t.FullName == "EventPipelineInspector.Core.Rules.RuleEngine");
            var settings = Activator.CreateInstance(types.Single(t => t.FullName == "EventPipelineInspector.Core.Settings.RuleSettings"));
            var engine = Activator.CreateInstance(engineType, new object[] { new Assembly[0] });
            var alerts = (System.Collections.IList)engineType.GetMethod("Evaluate").Invoke(engine, new[] { graph, settings });

            var expectedDocument = Core.Export.JsonExporter.Read(json);
            var expectedGraph = new Core.Engine.EventGraphBuilder().BuildGraph(expectedDocument.Snapshot, "account", "Update", new Core.Model.PipelineQuery());
            var expected = new Core.Rules.RuleEngine().Evaluate(expectedGraph, new Core.Settings.RuleSettings());
            Assert.Equal(expected.Count, alerts.Count);
            Assert.Equal(expected.Select(a => a.Code + "|" + a.IgnoreKey), alerts.Cast<object>().Select(a => a.GetType().GetProperty("Code").GetValue(a) + "|" + a.GetType().GetProperty("IgnoreKey").GetValue(a)));
        }
    }
}
