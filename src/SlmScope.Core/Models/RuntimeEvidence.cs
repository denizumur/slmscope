namespace SlmScope.Core.Models;

public sealed record RuntimeEvent(
    string Component,
    string Event,
    long TimestampNs,
    string Clock,
    long Pid
);

public sealed record ServiceTiming(
    string Component,
    long Pid,
    long? StartedAtNs,
    long? ReadyAtNs
)
{
    public double? StartupDurationMs =>
        StartedAtNs.HasValue &&
        ReadyAtNs.HasValue &&
        ReadyAtNs.Value >= StartedAtNs.Value
            ? (ReadyAtNs.Value - StartedAtNs.Value) / 1_000_000.0
            : null;

    public bool IsComplete => StartupDurationMs.HasValue;
}

public sealed record RuntimeEvidence(
    IReadOnlyList<RuntimeEvent> Events,
    IReadOnlyList<ServiceTiming> Services
);