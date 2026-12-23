using System;

namespace EventPipelineInspector.Core.Model
{
    /// <summary>Entry of the "Journal" tab: one query and its duration.</summary>
    public class QueryLogEntry
    {
        public DateTime Time { get; set; } = DateTime.Now;
        public string Source { get; set; }
        public string Description { get; set; }
        public int Rows { get; set; }
        public long DurationMs { get; set; }
        public string Error { get; set; }

        public override string ToString()
            => Error == null
                ? $"{Time:HH:mm:ss} [{Source}] {Description} – {Rows} rows in {DurationMs} ms"
                : $"{Time:HH:mm:ss} [{Source}] {Description} – ERROR {Error}";
    }
}
