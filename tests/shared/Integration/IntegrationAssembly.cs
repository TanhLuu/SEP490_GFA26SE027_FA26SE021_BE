using Xunit;

// A fixture may use a service-required database name inside the disposable cluster.
// Cases use explicit Task.WhenAll when concurrency is the behavior under test.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
