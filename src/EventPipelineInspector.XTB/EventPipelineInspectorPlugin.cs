using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Reflection;
using XrmToolBox.Extensibility;
using XrmToolBox.Extensibility.Interfaces;

namespace EventPipelineInspector.XTB
{
    /// <summary>MEF entry point of the XrmToolBox tool.</summary>
    [Export(typeof(IXrmToolBoxPlugin)),
     ExportMetadata("Name", "Event Pipeline Inspector"),
     ExportMetadata("Description", "Everything Dataverse runs when a record of a table receives a message: plugins, workflows, cloud flows and business rules on one ordered timeline, with field simulation, alerts and documentation export."),
     ExportMetadata("SmallImageBase64", SmallImage),
     ExportMetadata("BigImageBase64", BigImage),
     ExportMetadata("BackgroundColor", "#242942"),
     ExportMetadata("PrimaryFontColor", "#FFFFFF"),
     ExportMetadata("SecondaryFontColor", "#C9D1E8")]
    public class EventPipelineInspectorPlugin : PluginBase
    {
        private const string SmallImage = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAHgSURBVFhH7ZcxSMNAFIYz6uamCBowaXvpYDu0aBZjrlRpES2IiAqiWLBOCi5SEMRFkOrqqAjiqlNxdNHN6mLEwdWxbh1P3mlj+hJCUpK69OBryd3//vdTrpAnCA4rGtVIJEbXJEU/CALwisS1JO5jWyCUCa3LCmUh0ZCJvof78iUTvepQEAqSQh9FUev5a67QEhaFjaTQI2uABhZ0AjGuDQhwOfABMJZcZ/n0oSugwXV+kBRaEGRCd/ABAA226b0roMF1foB/iAAf+ADoBujMHXAJ0Ak8BxhSS6w/d+oLqME+GM8BwLB3690XUIN9MN0AngP8+x0IC8cAI9NZJhZzngAtNvWDYwAwHrwoeAK02NQP3QC2AOX9CqsZBqt9vHHSuyvs5ObSfAag6d3Tw8+zYbCr61te+/zyagI+c/ObLXvFUpnvN88dA6gTC7ywiTI6xbTMUsse6PKzG+ZzNrfK96wa8EmkZlr2UmrB9IdvxwBeWKQqO15OtgXUWr3aCgBGX5XhtoBaWwB4T8dN3Ag8gBTLTOImbgQZAAYhAQYE3MSNIO8AjIB8LpCIfoYbhQ7Rq+Zgwn8FQj9torAgtM6HEusSE1qfrOjnNnHQEL1qa25dv5NSCW5okPABiGjjuN830W+JUyzaZf0AAAAASUVORK5CYII=";
        private const string BigImage = "iVBORw0KGgoAAAANSUhEUgAAAFAAAABQCAYAAACOEfKtAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAMFSURBVHhe7Zw/bNNQEIczwpYNxEAQduXnLumCxOb4ZSpTR8TEwFAmGJCokJAQI6qABbHCxMjYETEgNgoLtAwwMjDAltHoXuLIOb+8PHNxk9q/k74ud42fv96L/0i9Tuc/IlTJ1SAaDjYifTOI00enGXMO0XBA8PNcWvQ2k/NhrHdDlR6Esc6aTBDrj6FK96IoucQ9VI5eP+nSXymM9YgfqA0EKn1JzcO9eAW1dKj0H/6hLWR0Wenr3I8z6HuhrV03D9qJ3JM1JvJKHwCMxGfc10yYbYvOW8Qu92bCXGnxnefDaGMz2eL+OtSelmJgQ6VvZ+RN7vOwdSsw04V048gLgBu6R5wKNHffliLgQOlf4+3bT7qlJPDCbGN6McATvly78ji7o9/XAj/WOmKeUIJY7/CEL20XGCp9t0M/SglP2i7QPN5N3raUkj5AIASKgEAhECgEAoVAoBAIFCIW2HYgUAgECoFAIRAopHaBZ29/Xynntp+W1rRMIFAIBAqBQCEQKAQChUCgEAgUAoFCIFBI7QKbDgQKgUAhECgEAoVUEti7tZ1deLVzYvDjryMQKAQChUCgEAgUAoFCIFAIBArxEvjg4b7h/uvn2b0PL6wUT5znbPjU58clbOtxsex67iTHS+DnL18Nhz+Osk+/j60UhfCcDZ/6/LiEbT0ull3PneRUEuii6fXFfBEvgbydbTS9vpgv4iUQzAcChUCgkJUKfHJjK/u7f3Ht4Ot0AYEW+DpdQKAFvk4XEGiBr9MFBFrg63QBgRb4Ol0Ygaua2NEYgfR//zxxEjRBIDVfPi+rnKyZJgikQW351KJSsm6aIJAmnownF8X6ZykJFjHq9ZIzk8lFGDxWmeIAMprAUyoATmjezlQgBRnlRcBOoPThjDwKdKE/pe7LY1U31aeJmbF3tgjj9A3/JTCGxgROr7zzggogsYyR10+63NfcWNVLhnXETDRf1Hm2mDzmveMf2BaCWH+be8GoEuMZg2Zbt2NQrUoPzHNuHTGesZ/u0RZvHNFwUHWr/gNe/tql4Z0/qwAAAABJRU5ErkJggg==";

        /// <summary>
        /// Dependencies (Core, ClosedXML, OpenXml...) are deployed in the "EventPipelineInspector" sub-folder of the Plugins folder
        /// to avoid version conflicts with other tools: they are resolved from there.
        /// </summary>
        static EventPipelineInspectorPlugin()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromSubfolder;
        }

        public override IXrmToolBoxPluginControl GetControl() => new EventPipelineInspectorControl();

        private static Assembly ResolveFromSubfolder(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            var folder = Path.Combine(Path.GetDirectoryName(typeof(EventPipelineInspectorPlugin).Assembly.Location) ?? ".", "EventPipelineInspector");
            var path = Path.Combine(folder, name + ".dll");
            if (!File.Exists(path)) return null;

            // Requested by this tool only: never hijack resolutions of other tools.
            var requesting = args.RequestingAssembly?.Location;
            if (requesting != null && !requesting.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(requesting, typeof(EventPipelineInspectorPlugin).Assembly.Location, StringComparison.OrdinalIgnoreCase))
                return null;
            return Assembly.LoadFrom(path);
        }
    }
}
