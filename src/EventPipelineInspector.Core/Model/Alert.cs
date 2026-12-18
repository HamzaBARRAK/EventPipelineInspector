using System;
using System.Collections.Generic;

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

        /// <summary>Identifier used to ignore the alert for an environment: code + first node id.</summary>
        public string IgnoreKey => NodeIds.Count == 0 ? Code : $"{Code}:{NodeIds[0]:N}";

        public bool IsIgnored { get; set; }

        public override string ToString() => $"{Code} ({Severity}) {Reason}";
    }
}
