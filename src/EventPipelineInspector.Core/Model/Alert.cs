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
        /// Stable key of the alert for an environment: code + first node id. It is the key of the ignored alerts (settings file):
        /// it does not depend on the reasons, the conditions or the language, so a change of the analysis keeps ignored alerts ignored.
        /// </summary>
        public string IgnoreKey => NodeIds.Count == 0 ? Code : $"{Code}:{NodeIds[0]:N}";

        public bool IsIgnored { get; set; }

        public override string ToString() => $"{Code} ({Severity}) {Reason}";
    }
}
