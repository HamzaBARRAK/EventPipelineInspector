using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace EventPipelineInspector.Core.Model
{
    public class Alert
    {
        /// <summary>Rule code: "A01" … "A15".</summary>
        public string Code { get; set; }

        public Severity Severity { get; set; }
        public string Title { get; set; }
        public string Reason { get; set; }
        public string Recommendation { get; set; }

        /// <summary>Keys of the nodes concerned (<see cref="EventNode.Key"/>).</summary>
        public List<string> NodeKeys { get; set; } = new List<string>();

        /// <summary>Source ids of the nodes concerned (stable across messages, used to ignore an alert).</summary>
        public List<Guid> NodeIds { get; set; } = new List<Guid>();

        public string Entity { get; set; }
        public string Message { get; set; }

        /// <summary>Columns concerned, readable by a program: columns that loop (A01), column written by several elements (A11). Not part of the document format.</summary>
        [JsonIgnore]
        public List<string> Columns { get; set; } = new List<string>();

        /// <summary>Simulation wave where the alert was found (alerts of a simulation). Not part of the document format.</summary>
        [JsonIgnore]
        public int? Wave { get; set; }

        /// <summary>
        /// Facts of the alert readable by a program, independent of the language: keys of <see cref="AlertFacts"/>, values
        /// "true" / "false" or invariant numbers. Empty for the rules that give none. Not part of the document format.
        /// </summary>
        [JsonIgnore]
        public Dictionary<string, string> Facts { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Stable key of the alert for an environment: code + first node id. It is the key of the ignored alerts (settings file):
        /// it does not depend on the reasons, the conditions or the language, so a change of the analysis keeps ignored alerts ignored.
        /// </summary>
        public string IgnoreKey => NodeIds.Count == 0 ? Code : $"{Code}:{NodeIds[0]:N}";

        public bool IsIgnored { get; set; }

        public override string ToString() => $"{Code} ({Severity}) {Reason}";
    }

    /// <summary>Stable keys of <see cref="Alert.Facts"/>. Keys are only added, never renamed.</summary>
    public static class AlertFacts
    {
        /// <summary>A01: every element of the loop tests context.Depth or compares with the PreImage ("true" / "false").</summary>
        public const string Guarded = "guarded";

        /// <summary>A01: the loop only happens through writes made under a condition ("true" / "false").</summary>
        public const string Conditional = "conditional";

        /// <summary>A01 of a simulation: wave where the loop was found (invariant integer). Absent for the alerts of a graph.</summary>
        public const string Wave = "wave";

        /// <summary>A01 of a simulation: the chain reached the maximum number of waves ("true" / "false"). Absent for the alerts of a graph.</summary>
        public const string DepthLimitReached = "depthLimitReached";

        internal static string Of(bool value) => value ? "true" : "false";
    }
}
