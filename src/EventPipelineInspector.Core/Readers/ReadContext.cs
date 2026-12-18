using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace EventPipelineInspector.Core.Readers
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

    /// <summary>Shared state of one environment load: connection, query log and lookups shared by readers.</summary>
    public class ReadContext
    {
        public const int PageSize = 5000;

        private readonly Func<IOrganizationService> serviceFactory;
        private readonly ThreadLocal<IOrganizationService> threadService;

        public ReadContext(IOrganizationService service, Func<IOrganizationService> serviceFactory = null)
        {
            Service = service ?? throw new ArgumentNullException(nameof(service));
            this.serviceFactory = serviceFactory;
            threadService = new ThreadLocal<IOrganizationService>(() => this.serviceFactory?.Invoke() ?? Service);
        }

        /// <summary>Main connection.</summary>
        public IOrganizationService Service { get; }

        /// <summary>Connection to use from the current thread (a clone when a factory was provided).</summary>
        public IOrganizationService ThreadService => threadService.Value;

        public ConcurrentQueue<QueryLogEntry> Log { get; } = new ConcurrentQueue<QueryLogEntry>();
        public ConcurrentBag<string> Warnings { get; } = new ConcurrentBag<string>();

        /// <summary>Raised for each log entry (progress display).</summary>
        public event EventHandler<QueryLogEntry> Logged;

        /// <summary>Shared values computed once by a reader and reused by others (plugin types, users...).</summary>
        public ConcurrentDictionary<string, object> Items { get; } = new ConcurrentDictionary<string, object>();

        /// <summary>False on on-premises 9.x: no cloud flows nor callbackregistration.</summary>
        public bool IsOnline { get; set; } = true;

        public void AddLog(QueryLogEntry entry)
        {
            Log.Enqueue(entry);
            Logged?.Invoke(this, entry);
        }

        /// <summary>Retrieves every page of a query (5,000 rows per page).</summary>
        public List<Entity> RetrieveAll(string source, QueryExpression query, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var result = new List<Entity>();
            query.PageInfo = new PagingInfo { Count = PageSize, PageNumber = 1 };
            var description = Describe(query);
            try
            {
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    var page = ThreadService.RetrieveMultiple(query);
                    result.AddRange(page.Entities);
                    if (!page.MoreRecords) break;
                    query.PageInfo.PageNumber++;
                    query.PageInfo.PagingCookie = page.PagingCookie;
                }
                AddLog(new QueryLogEntry { Source = source, Description = description, Rows = result.Count, DurationMs = sw.ElapsedMilliseconds });
                return result;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AddLog(new QueryLogEntry { Source = source, Description = description, DurationMs = sw.ElapsedMilliseconds, Error = ex.Message });
                throw;
            }
        }

        /// <summary>Same as <see cref="RetrieveAll"/> but returns an empty list and a warning when the table is not available.</summary>
        public List<Entity> TryRetrieveAll(string source, QueryExpression query, CancellationToken ct)
        {
            try
            {
                return RetrieveAll(source, query, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Warnings.Add($"{source}: {query.EntityName} – {ex.Message}");
                return new List<Entity>();
            }
        }

        public OrganizationResponse Execute(string source, OrganizationRequest request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var sw = Stopwatch.StartNew();
            try
            {
                var response = ThreadService.Execute(request);
                AddLog(new QueryLogEntry { Source = source, Description = request.RequestName, Rows = 1, DurationMs = sw.ElapsedMilliseconds });
                return response;
            }
            catch (Exception ex)
            {
                AddLog(new QueryLogEntry { Source = source, Description = request.RequestName, DurationMs = sw.ElapsedMilliseconds, Error = ex.Message });
                throw;
            }
        }

        public T GetOrAdd<T>(string key, Func<T> factory) where T : class
            => (T)Items.GetOrAdd(key, _ => factory());

        private static string Describe(QueryExpression query)
        {
            var conditions = query.Criteria.Conditions.Select(c => $"{c.AttributeName} {c.Operator} {string.Join("|", c.Values)}");
            var links = query.LinkEntities.Select(l => "⋈ " + l.LinkToEntityName);
            var parts = conditions.Concat(links).ToList();
            return parts.Count == 0 ? query.EntityName : $"{query.EntityName} ({string.Join(", ", parts)})";
        }
    }

    internal static class EntityExtensions
    {
        public static T Get<T>(this Entity e, string attribute)
        {
            if (!e.Attributes.TryGetValue(attribute, out var value) || value == null) return default;
            if (value is AliasedValue aliased) value = aliased.Value;
            if (value is T typed) return typed;
            if (typeof(T) == typeof(int) && value is OptionSetValue osv) return (T)(object)osv.Value;
            if (typeof(T) == typeof(int?) && value is OptionSetValue osv2) return (T)(object)osv2.Value;
            if (typeof(T) == typeof(Guid) && value is EntityReference er) return (T)(object)er.Id;
            if (typeof(T) == typeof(Guid?) && value is EntityReference er2) return (T)(object)er2.Id;
            return default;
        }

        public static int OptionValue(this Entity e, string attribute, int defaultValue = -1)
        {
            if (!e.Attributes.TryGetValue(attribute, out var value) || value == null) return defaultValue;
            if (value is AliasedValue aliased) value = aliased.Value;
            if (value is OptionSetValue osv) return osv.Value;
            if (value is int i) return i;
            return defaultValue;
        }

        public static string Text(this Entity e, string attribute)
        {
            if (!e.Attributes.TryGetValue(attribute, out var value) || value == null) return null;
            if (value is AliasedValue aliased) value = aliased.Value;
            if (value is EntityReference er) return er.Name ?? er.Id.ToString();
            if (value is OptionSetValue osv) return e.FormattedValues.ContainsKey(attribute) ? e.FormattedValues[attribute] : osv.Value.ToString();
            return value.ToString();
        }

        public static string Formatted(this Entity e, string attribute)
            => e.FormattedValues.TryGetValue(attribute, out var s) ? s : e.Text(attribute);

        public static bool Bool(this Entity e, string attribute, bool defaultValue = false)
        {
            if (!e.Attributes.TryGetValue(attribute, out var value) || value == null) return defaultValue;
            if (value is AliasedValue aliased) value = aliased.Value;
            if (value is bool b) return b;
            if (value is BooleanManagedProperty bmp) return bmp.Value;
            return defaultValue;
        }

        public static EntityReference Ref(this Entity e, string attribute)
        {
            if (!e.Attributes.TryGetValue(attribute, out var value) || value == null) return null;
            if (value is AliasedValue aliased) value = aliased.Value;
            return value as EntityReference;
        }

        public static List<string> SplitColumns(string value)
            => string.IsNullOrWhiteSpace(value)
                ? new List<string>()
                : value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                       .Select(s => s.Trim().ToLowerInvariant())
                       .Where(s => s.Length > 0)
                       .Distinct()
                       .ToList();
    }
}
