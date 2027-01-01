using Xunit;

// The game runs on one thread and keeps its last office calculation in shared caches (CloudDatacenter,
// WorkstationConditions, StudioNavigation). Tests running side by side would overwrite each other's.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
