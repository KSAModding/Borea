using Xunit;

// The tests share one headless Avalonia session, and some build controls outside it, so they run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
