namespace SlmScope.Core.Models;

public sealed record SlmConfiguration(
    IReadOnlyList<SlmComponent> Components
);

public sealed record SlmComponent(
    string Name,
    string? Command,
    IReadOnlyList<SlmDependency> Dependencies,
    SlmWaitFor? WaitFor,
    string? RepairMode
);

public sealed record SlmDependency(
    string ComponentName,
    string? State
);

public sealed record SlmWaitFor(
    string Mode,
    string? Value,
    string? PollTime
);