using SlmScope.Core.Models;
using SlmScope.Core.Runtime;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class RuntimeEvidenceParserTests
{
    private readonly RuntimeEvidenceParser _parser = new();

    [Fact]
    public void Parse_ValidEvents_CalculatesStartupDuration()
    {
        var evidence = ParseLines(
            Event("database", "started", 1000000000),
            Event("database", "ready", 2500000000)
        );

        var service = Assert.Single(evidence.Services);

        Assert.Equal(2, evidence.Events.Count);
        Assert.Equal("database", service.Component);
        Assert.Equal(1500.0, service.StartupDurationMs!.Value);
        Assert.True(service.IsComplete);
    }

    [Fact]
    public void Parse_MissingReadyEvent_ReturnsIncompleteService()
    {
        var evidence = ParseLines(
            Event("database", "started", 1000000000)
        );

        var service = Assert.Single(evidence.Services);

        Assert.False(service.IsComplete);
        Assert.Null(service.ReadyAtNs);
        Assert.Null(service.StartupDurationMs);
    }

    [Fact]
    public void Parse_DuplicateStartedEvents_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event("database", "started", 1000000000),
                Event("database", "started", 1100000000)
            )
        );
    }

    [Fact]
    public void Parse_ReversedTimestamps_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines(
                Event("database", "started", 2000000000),
                Event("database", "ready", 1000000000)
            )
        );
    }

    [Fact]
    public void Parse_InvalidJson_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines("invalid-json")
        );
    }

    [Fact]
    public void Parse_UnsupportedClock_ThrowsFormatException()
    {
        var line = Event(
            "database",
            "started",
            1000000000
        ).Replace(
            "CLOCK_MONOTONIC",
            "CLOCK_REALTIME"
        );

        Assert.Throws<FormatException>(() =>
            ParseLines(line)
        );
    }

    [Fact]
    public void Parse_DifferentPids_KeepsSeparateInstances()
    {
        var evidence = ParseLines(
            Event("database", "started", 1000000000, 100),
            Event("database", "ready", 2000000000, 100),
            Event("database", "started", 3000000000, 200),
            Event("database", "ready", 4000000000, 200)
        );

        Assert.Equal(2, evidence.Services.Count);

        Assert.All(
            evidence.Services,
            service => Assert.True(service.IsComplete)
        );
    }

    [Fact]
    public void Parse_EmptyFile_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() =>
            ParseLines()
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
        string component,
        string eventName,
        long timestampNs,
        long pid = 100)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            component,
            @event = eventName,
            timestampNs,
            clock = "CLOCK_MONOTONIC",
            pid
        });
    }
}