using Xunit;

// Database workflows use isolated schemas and run serially across classes.
// Concurrency tests still run competing operations explicitly inside each test.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
