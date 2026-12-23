using Xunit;

// The display language (L.Language) is a global setting of the tool and some tests switch it to French:
// test classes must not run at the same time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
