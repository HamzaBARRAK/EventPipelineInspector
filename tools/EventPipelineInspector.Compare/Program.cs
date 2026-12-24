using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Settings;
using Microsoft.Xrm.Tooling.Connector;

namespace EventPipelineInspector.Compare
{
    /// <summary>
    /// EventPipelineInspector.Compare capture --connection "&lt;connection string&gt;" --out &lt;folder&gt;
    /// EventPipelineInspector.Compare diff &lt;first capture&gt; &lt;second capture&gt; --report report.md
    /// Read only: every request goes through <see cref="ReadOnlyOrganizationService"/>.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length >= 3 && args[0] == "diff")
                    return Diff.Run(args[1], args[2], Option(args, "--report") ?? "report.md");
                if (args.Length >= 1 && args[0] == "xaml-check")
                    return CheckXaml(Option(args, "--connection"), Option(args, "--out") ?? "capture");
                if (args.Length >= 1 && args[0] == "capture")
                    return CaptureEnvironment(Option(args, "--connection"), Option(args, "--out") ?? "capture", int.TryParse(Option(args, "--tables"), out var t) ? t : 300);
                Console.WriteLine("Usage:");
                Console.WriteLine("  EventPipelineInspector.Compare capture --connection \"AuthType=OAuth;Url=https://<org>.crm.dynamics.com;...\" --out <folder> [--tables 300]");
                Console.WriteLine("  EventPipelineInspector.Compare diff <first capture> <second capture> [--report report.md]");
                return 2;
            }
            catch (ReadOnlyViolationException ex)
            {
                Console.Error.WriteLine("STOPPED: " + ex.Message);
                return 3;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex);
                return 2;
            }
        }

        private static int CaptureEnvironment(string connection, string folder, int maxSimulatedTables)
        {
            if (string.IsNullOrEmpty(connection)) throw new ArgumentException("--connection is required");
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Directory.CreateDirectory(folder);
            var logPath = Path.Combine(folder, "capture.log");
            File.WriteAllText(logPath, "");
            void Log(string line)
            {
                Console.WriteLine(line);
                File.AppendAllText(logPath, line + Environment.NewLine);
            }

            var client = new CrmServiceClient(connection);
            if (!client.IsReady) throw new InvalidOperationException("Connection failed: " + client.LastCrmError);
            Log($"{client.ConnectedOrgFriendlyName} ({client.ConnectedOrgUniqueName}) – {client.ConnectedOrgVersion} – tool {typeof(EventGraphBuilder).Assembly.GetName().Version}");

            Core.Localization.L.Language = "en";
            var service = new ReadOnlyOrganizationService(client);
            var settings = new RuleSettings();
            var started = DateTime.Now;
            var snapshot = Loader.Load(service, () => new ReadOnlyOrganizationService(client.Clone()), settings,
                new Progress<EventPipelineInspector.Dataverse.LoadProgress>(p => Console.WriteLine($"{p.Percent,3}% {p.Message}")), CancellationToken.None);
            Log($"loaded in {(DateTime.Now - started).TotalSeconds:0} s");
            var failures = snapshot.Warnings.Where(w => w.Contains("Read only:")).ToList();
            if (failures.Count > 0) throw new ReadOnlyViolationException(string.Join("; ", failures));

            Capture.Write(snapshot, folder, Log, maxSimulatedTables);
            XamlCheck.Write(service, folder, Log, snapshot);
            Sweep.Write(snapshot, folder, Log);
            return 0;
        }

        /// <summary>Writes only the XAML check (classification of the workflow reading corrections) into an existing capture.</summary>
        private static int CheckXaml(string connection, string folder)
        {
            if (string.IsNullOrEmpty(connection)) throw new ArgumentException("--connection is required");
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new CrmServiceClient(connection);
            if (!client.IsReady) throw new InvalidOperationException("Connection failed: " + client.LastCrmError);
            Directory.CreateDirectory(folder);
            XamlCheck.Write(new ReadOnlyOrganizationService(client), folder, Console.WriteLine);
            return 0;
        }

        private static string Option(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
