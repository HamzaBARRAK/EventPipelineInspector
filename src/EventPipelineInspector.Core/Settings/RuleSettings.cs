using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace EventPipelineInspector.Core.Settings
{
    /// <summary>settings.json stored in the XrmToolBox settings folder.</summary>
    public class RuleSettings
    {
        /// <summary>A04: synchronous plugin considered slow above this average duration.</summary>
        public int SlowPluginThresholdMs { get; set; } = 2000;

        /// <summary>A05: failure rate threshold (0.05 = 5 %).</summary>
        public double FailureRateThreshold { get; set; } = 0.05;

        /// <summary>A05: ignore plugins executed fewer times than this (rate not significant).</summary>
        public int MinimumExecutionsForFailureRate { get; set; } = 20;

        /// <summary>Prefixes of Microsoft / ISV elements hidden unless "Include Microsoft" is checked.</summary>
        public List<string> IgnoredPrefixes { get; set; } = new List<string> { "msdyn_", "adx_", "mspp_", "msfp_", "mspcat_", "msdynce_", "Microsoft." };

        /// <summary>Codes of disabled rules ("A14", ...).</summary>
        public List<string> DisabledRules { get; set; } = new List<string>();

        /// <summary>Severity overrides per rule code.</summary>
        [JsonProperty(ItemConverterType = typeof(StringEnumConverter))]
        public Dictionary<string, Model.Severity> SeverityOverrides { get; set; } = new Dictionary<string, Model.Severity>();

        /// <summary>Alerts ignored per environment: organization id → list of <see cref="Model.Alert.IgnoreKey"/>.</summary>
        public Dictionary<Guid, List<string>> IgnoredAlerts { get; set; } = new Dictionary<Guid, List<string>>();

        /// <summary>Maximum number of simulation waves (default Dataverse depth limit).</summary>
        public int MaxSimulationWaves { get; set; } = 8;

        /// <summary>Read the plugin assemblies to detect written columns and loop guards (heuristic, downloads the assemblies).</summary>
        public bool ScanAssemblies { get; set; } = true;

        /// <summary>Simulation: an element whose writes are unknown may write any column (pessimistic hypothesis).</summary>
        public bool AssumeUnknownWrites { get; set; } = true;

        /// <summary>Read the component layers to detect unmanaged layers (A13); one query per managed component.</summary>
        public bool CheckComponentLayers { get; set; } = true;

        /// <summary>Path of the plugin annotations file (columns written by plugins); empty = default path.</summary>
        public string AnnotationsPath { get; set; }

        /// <summary>Last table and message per connection (organization id).</summary>
        public Dictionary<Guid, string[]> LastSelection { get; set; } = new Dictionary<Guid, string[]>();

        /// <summary>UI language: "en", "fr" or empty (XrmToolBox / Windows language).</summary>
        public string Language { get; set; }

        public bool IsDisabled(string code) => DisabledRules.Any(r => string.Equals(r, code, StringComparison.OrdinalIgnoreCase));

        public bool IsIgnored(Guid organizationId, string ignoreKey)
            => IgnoredAlerts.TryGetValue(organizationId, out var list) && list.Contains(ignoreKey);

        public void Ignore(Guid organizationId, string ignoreKey)
        {
            if (!IgnoredAlerts.TryGetValue(organizationId, out var list)) IgnoredAlerts[organizationId] = list = new List<string>();
            if (!list.Contains(ignoreKey)) list.Add(ignoreKey);
        }

        public void Unignore(Guid organizationId, string ignoreKey)
        {
            if (IgnoredAlerts.TryGetValue(organizationId, out var list)) list.Remove(ignoreKey);
        }

        public bool HasIgnoredPrefix(string name)
            => !string.IsNullOrEmpty(name) && IgnoredPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        public static RuleSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    // Replace: otherwise the saved lists are appended to the default ones on every load
                    var settings = JsonConvert.DeserializeObject<RuleSettings>(File.ReadAllText(path),
                        new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace }) ?? new RuleSettings();
                    settings.IgnoredPrefixes = (settings.IgnoredPrefixes ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    return settings;
                }
            }
            catch (Exception)
            {
                // corrupted file: start from defaults
            }
            return new RuleSettings();
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
        }
    }
}
