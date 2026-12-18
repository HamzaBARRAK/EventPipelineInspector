using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace EventPipelineInspector.Core.Settings
{
    /// <summary>
    /// Local file where developers declare the columns written by their plugins (static analysis cannot see them).
    /// <code>
    /// {
    ///   "Contoso.Plugins.Account.CalculateCreditLimit": {
    ///     "writes": { "account": [ "creditlimit" ] },
    ///     "creates": [ "task" ],
    ///     "guards": [ "depth" ],
    ///     "notes": "Updates the parent account"
    ///   }
    /// }
    /// </code>
    /// </summary>
    public class PluginAnnotations : Dictionary<string, PluginAnnotation>
    {
        public PluginAnnotations() : base(StringComparer.OrdinalIgnoreCase) { }

        public static PluginAnnotations Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var loaded = JsonConvert.DeserializeObject<Dictionary<string, PluginAnnotation>>(File.ReadAllText(path));
                    var result = new PluginAnnotations();
                    if (loaded != null) foreach (var kv in loaded) result[kv.Key] = kv.Value;
                    return result;
                }
            }
            catch (Exception)
            {
                // invalid file: ignore
            }
            return new PluginAnnotations();
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
        }
    }

    public class PluginAnnotation
    {
        /// <summary>Table → columns written.</summary>
        [JsonProperty("writes")]
        public Dictionary<string, List<string>> Writes { get; set; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty("creates")]
        public List<string> Creates { get; set; } = new List<string>();

        [JsonProperty("deletes")]
        public List<string> Deletes { get; set; } = new List<string>();

        /// <summary>Loop guards present in the code: "depth" (context.Depth test), "preimage" (comparison with the PreImage).</summary>
        [JsonProperty("guards")]
        public List<string> Guards { get; set; } = new List<string>();

        [JsonProperty("notes")]
        public string Notes { get; set; }
    }
}
