using System.Text.Json;
using SlmScope.Core.Models;

namespace SlmScope.Core.Runtime;

public sealed class RuntimeEvidenceParser
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public RuntimeEvidence Parse(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                "Runtime evidence file was not found.",
                filePath
            );
        }

        var events = new List<RuntimeEvent>();

        var lineNumber = 0;

        foreach (var line in File.ReadLines(filePath))
        {
            lineNumber++;

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            RuntimeEvent? runtimeEvent;

            try
            {
                runtimeEvent =
                    JsonSerializer.Deserialize<RuntimeEvent>(
                        line,
                        Options
                    );
            }
            catch (JsonException exception)
            {
                throw new FormatException(
                    $"Invalid JSON at line {lineNumber}.",
                    exception
                );
            }

            if (runtimeEvent is null)
            {
                throw new FormatException(
                    $"Missing event at line {lineNumber}."
                );
            }

            ValidateEvent(runtimeEvent, lineNumber);

            events.Add(runtimeEvent);
        }

        if (events.Count == 0)
        {
            throw new FormatException(
                "The runtime evidence file contains no events."
            );
        }

        var provenance = ValidateProvenance(events);

        var services = events
            .GroupBy(runtimeEvent => new
            {
                runtimeEvent.Component,
                runtimeEvent.Pid
            })
            .Select(group =>
            {
                var startedEvents = group
                    .Where(item => item.Event == "started")
                    .ToList();

                var readyEvents = group
                    .Where(item => item.Event == "ready")
                    .ToList();

                if (startedEvents.Count > 1 ||
                    readyEvents.Count > 1)
                {
                    throw new FormatException(
                        $"Duplicate lifecycle events for " +
                        $"'{group.Key.Component}' " +
                        $"with PID {group.Key.Pid}."
                    );
                }

                long? startedAt = startedEvents.Count == 1
                    ? startedEvents[0].TimestampNs
                    : null;

                long? readyAt = readyEvents.Count == 1
                    ? readyEvents[0].TimestampNs
                    : null;

                if (startedAt.HasValue &&
                    readyAt.HasValue &&
                    readyAt.Value < startedAt.Value)
                {
                    throw new FormatException(
                        $"Ready timestamp precedes start timestamp " +
                        $"for '{group.Key.Component}'."
                    );
                }

                return new ServiceTiming(
                    group.Key.Component,
                    group.Key.Pid,
                    startedAt,
                    readyAt
                );
            })
            .OrderBy(service =>
                service.StartedAtNs ?? long.MaxValue)
            .ToList();

        return new RuntimeEvidence(
            events,
            services,
            provenance
        );
    }

    private static EvidenceProvenance ValidateProvenance(
        IReadOnlyList<RuntimeEvent> events)
    {
        var legacyCount = events.Count(item =>
            item.SchemaVersion is null &&
            item.RunId is null &&
            item.Source is null
        );

        if (legacyCount == events.Count)
        {
            return new EvidenceProvenance(
                SchemaVersion: null,
                RunId: null,
                Source: null,
                Clock: "CLOCK_MONOTONIC",
                Status: "LegacyUnverified"
            );
        }

        if (legacyCount > 0)
        {
            throw new FormatException(
                "Legacy and versioned runtime events " +
                "cannot be mixed."
            );
        }

        foreach (var runtimeEvent in events)
        {
            if (string.IsNullOrWhiteSpace(
                    runtimeEvent.SchemaVersion) ||
                string.IsNullOrWhiteSpace(
                    runtimeEvent.RunId) ||
                string.IsNullOrWhiteSpace(
                    runtimeEvent.Source))
            {
                throw new FormatException(
                    "Runtime event provenance metadata is incomplete."
                );
            }

            if (runtimeEvent.SchemaVersion != "1.1")
            {
                throw new FormatException(
                    $"Unsupported runtime schema version: " +
                    $"'{runtimeEvent.SchemaVersion}'."
                );
            }

            if (!Guid.TryParse(
                    runtimeEvent.RunId,
                    out var runId) ||
                runId == Guid.Empty)
            {
                throw new FormatException(
                    "Runtime event contains an invalid run ID."
                );
            }

            if (runtimeEvent.Source is not
                ("qnx-native-simulator" or "synthetic-fixture"))
            {
                throw new FormatException(
                    $"Unsupported evidence source: " +
                    $"'{runtimeEvent.Source}'."
                );
            }
        }

        var firstEvent = events[0];

        var expectedRunId = Guid.Parse(
            firstEvent.RunId!
        );

        foreach (var runtimeEvent in events)
        {
            if (Guid.Parse(runtimeEvent.RunId!) != expectedRunId)
            {
                throw new FormatException(
                    "Runtime evidence contains mixed run IDs."
                );
            }

            if (!string.Equals(
                    runtimeEvent.Source,
                    firstEvent.Source,
                    StringComparison.Ordinal))
            {
                throw new FormatException(
                    "Runtime evidence contains mixed sources."
                );
            }

            if (!string.Equals(
                    runtimeEvent.Clock,
                    firstEvent.Clock,
                    StringComparison.Ordinal))
            {
                throw new FormatException(
                    "Runtime evidence contains mixed clock types."
                );
            }
        }

        return new EvidenceProvenance(
            SchemaVersion: firstEvent.SchemaVersion,
            RunId: expectedRunId.ToString(),
            Source: firstEvent.Source,
            Clock: firstEvent.Clock,
            Status: "MetadataConsistent"
        );
    }

    private static void ValidateEvent(
        RuntimeEvent runtimeEvent,
        int lineNumber)
    {
        if (string.IsNullOrWhiteSpace(runtimeEvent.Component))
        {
            throw new FormatException(
                $"Missing component at line {lineNumber}."
            );
        }

        if (runtimeEvent.Event is not ("started" or "ready"))
        {
            throw new FormatException(
                $"Unsupported event at line {lineNumber}."
            );
        }

        if (runtimeEvent.Clock != "CLOCK_MONOTONIC")
        {
            throw new FormatException(
                $"Unsupported clock at line {lineNumber}."
            );
        }

        if (runtimeEvent.TimestampNs <= 0)
        {
            throw new FormatException(
                $"Invalid timestamp at line {lineNumber}."
            );
        }

        if (runtimeEvent.Pid <= 0)
        {
            throw new FormatException(
                $"Invalid PID at line {lineNumber}."
            );
        }
    }
}