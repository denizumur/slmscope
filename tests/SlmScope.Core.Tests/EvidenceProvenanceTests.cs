using System.Text.Json;
using SlmScope.Core.Models;
using SlmScope.Core.Runtime;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class EvidenceProvenanceTests
{
    private readonly RuntimeEvidenceParser _parser = new();

    private const string RunA =
        "2013ddda-b718-4aca-8f27-9acb6472a58d";

    private const string RunB =
        "72d42bb0-1dc4-4fd5-aad1-782b010ff431";

    [Fact]
    public void Parse_SameRun_ReturnsConsistentMetadata()
    {
        var evidence = ParseLines(
            Event("started", 1000000000, RunA),
            Event("ready", 2000000000, RunA)
        );

        Assert.NotNull(evidence.Provenance);
        Assert.True(evidence.Provenance.IsConsistent);
        Assert.Equal(RunA, evidence.Provenance.RunId);
        Assert.Equal(
            "synthetic-fixture",
            evidence.Provenance.Source
        );
    }

    [Fact]
    public void Parse_MixedRunIds_ThrowsFormatException()
    {
        var exception = Assert.Throws<FormatException>(() =>
            ParseLines(
                Event("started", 1000000000, RunA),
                Event("ready", 2000000000, RunB)
            )
        );

        Assert.Contains("mixed run IDs", exception.Message);
    }

    [Fact]
    public void Parse_MixedSources_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event(
                    "started",
                    1000000000,
                    RunA,
                    "synthetic-fixture"
                ),
                Event(
                    "ready",
                    2000000000,
                    RunA,
                    "qnx-native-simulator"
                )
            )
        );
    }

    [Fact]
    public void Parse_UnsupportedSchema_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event(
                    "started",
                    1000000000,
                    RunA,
                    schemaVersion: "99.0"
                )
            )
        );
    }

    [Fact]
    public void Parse_InvalidRunId_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event(
                    "started",
                    1000000000,
                    "invalid-run-id"
                )
            )
        );
    }

    [Fact]
    public void Parse_IncompleteMetadata_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event(
                    "started",
                    1000000000,
                    RunA,
                    source: null
                )
            )
        );
    }

    [Fact]
    public void Parse_LegacyEvents_ReturnsUnverified()
    {
        var evidence = ParseLines(
            LegacyEvent("started", 1000000000),
            LegacyEvent("ready", 2000000000)
        );

        Assert.NotNull(evidence.Provenance);
        Assert.False(evidence.Provenance.IsConsistent);

        Assert.Equal(
            "LegacyUnverified",
            evidence.Provenance.Status
        );
    }

    [Fact]
    public void Parse_MixedLegacyAndVersionedEvents_Throws()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                LegacyEvent("started", 1000000000),
                Event("ready", 2000000000, RunA)
            )
        );
    }

    [Fact]
    public void Parse_UnknownSource_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event(
                    "started",
                    1000000000,
                    RunA,
                    "unknown-source"
                )
            )
        );
    }

    private RuntimeEvidence ParseLines(params string[] lines)
    {
        var filePath = Path.Combine(
            Path.GetTempPath(),
            $"slmscope-{Guid.NewGuid():N}.jsonl"
        );

        try
        {
            File.WriteAllLines(filePath, lines);

            return _parser.Parse(filePath);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    private static string Event(
        string eventName,
        long timestampNs,
        string runId,
        string? source = "synthetic-fixture",
        string schemaVersion = "1.1")
    {
        return JsonSerializer.Serialize(new
        {
            schemaVersion,
            runId,
            source,
            component = "database",
            @event = eventName,
            timestampNs,
            clock = "CLOCK_MONOTONIC",
            pid = 100
        });
    }

    private static string LegacyEvent(
        string eventName,
        long timestampNs)
    {
        return JsonSerializer.Serialize(new
        {
            component = "database",
            @event = eventName,
            timestampNs,
            clock = "CLOCK_MONOTONIC",
            pid = 100
        });
    }
}