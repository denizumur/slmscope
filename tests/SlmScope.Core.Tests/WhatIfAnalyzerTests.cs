using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class WhatIfAnalyzerTests
{
    private readonly WhatIfAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_ShorterInitialization_ReducesMakespan()
    {
        var configuration = SequentialConfiguration();

        var timing = SequentialTiming(configuration);

        var result = _analyzer.Analyze(
            configuration,
            timing,
            new WhatIfScenario("database", 1000)
        );

        Assert.Equal("Predicted", result.Status);
        Assert.Equal(2650.0, result.BaselineModelMakespanMs);
        Assert.Equal(2150.0, result.PredictedMakespanMs);
        Assert.Equal(500.0, result.EstimatedReductionMs);

        var database = Assert.Single(
            result.Timeline,
            item => item.Component == "database"
        );

        Assert.True(database.IsModified);
        Assert.Equal(1000.0, database.InitializationMs);
    }

    [Fact]
    public void Analyze_SameDuration_PreservesBaseline()
    {
        var configuration = SequentialConfiguration();

        var result = _analyzer.Analyze(
            configuration,
            SequentialTiming(configuration),
            new WhatIfScenario("database", 1500)
        );

        Assert.Equal(
            result.BaselineModelMakespanMs,
            result.PredictedMakespanMs
        );

        Assert.Equal(0.0, result.EstimatedReductionMs);
    }

    [Fact]
    public void Analyze_LongDuration_IncreasesMakespan()
    {
        var configuration = SequentialConfiguration();

        var result = _analyzer.Analyze(
            configuration,
            SequentialTiming(configuration),
            new WhatIfScenario("database", 2000)
        );

        Assert.Equal(3150.0, result.PredictedMakespanMs);
        Assert.Equal(-500.0, result.EstimatedReductionMs);
    }

    [Fact]
    public void Analyze_ParallelNonLimitingBranch_PreservesMakespan()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database"),
            Component("cache"),
            Component("backend", "database", "cache")
        ]);

        var timing = CreateTiming(
            configuration,
            Timing("database", 0, 1500),
            Timing("cache", 0, 300),
            Timing("backend", 1600, 2400)
        );

        var result = _analyzer.Analyze(
            configuration,
            timing,
            new WhatIfScenario("cache", 100)
        );

        Assert.Equal(2400.0, result.BaselineModelMakespanMs);
        Assert.Equal(2400.0, result.PredictedMakespanMs);
        Assert.Equal(0.0, result.EstimatedReductionMs);
    }

    [Fact]
    public void Analyze_UnknownComponent_ThrowsArgumentException()
    {
        var configuration = SequentialConfiguration();

        Assert.Throws<ArgumentException>(() =>
            _analyzer.Analyze(
                configuration,
                SequentialTiming(configuration),
                new WhatIfScenario("missing", 1000)
            )
        );
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Analyze_InvalidDuration_Throws(double duration)
    {
        var configuration = SequentialConfiguration();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _analyzer.Analyze(
                configuration,
                SequentialTiming(configuration),
                new WhatIfScenario("database", duration)
            )
        );
    }

    [Fact]
    public void Analyze_MissingEvidence_ReturnsUnavailable()
    {
        var configuration = SequentialConfiguration();

        var timing = CreateTiming(
            configuration,
            Timing("database", 0, 1500)
        );

        var result = _analyzer.Analyze(
            configuration,
            timing,
            new WhatIfScenario("database", 1000)
        );

        Assert.Equal("InsufficientEvidence", result.Status);
        Assert.Null(result.PredictedMakespanMs);
    }

    [Fact]
    public void Analyze_SyntheticEarlyStart_ReturnsUnsupportedModel()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database"),
            Component("backend", "database")
        ]);

        var timing = CreateTiming(
            configuration,
            Timing("database", 0, 1500),
            Timing("backend", 1000, 1800)
        );

        var result = _analyzer.Analyze(
            configuration,
            timing,
            new WhatIfScenario("database", 1000)
        );

        Assert.Equal(
            "UnsupportedReadinessModel",
            result.Status
        );

        Assert.Null(result.PredictedMakespanMs);
    }

    private static SlmConfiguration SequentialConfiguration()
    {
        return new SlmConfiguration(
        [
            Component("database"),
            Component("backend", "database"),
            Component("frontend", "backend")
        ]);
    }

    private static TimingAnalysisResult SequentialTiming(
        SlmConfiguration configuration)
    {
        return CreateTiming(
            configuration,
            Timing("database", 0, 1500),
            Timing("backend", 1600, 2400),
            Timing("frontend", 2450, 2650)
        );
    }

    private static TimingAnalysisResult CreateTiming(
        SlmConfiguration configuration,
        params ServiceTiming[] services)
    {
        var evidence = new RuntimeEvidence(
            [],
            services,
            new EvidenceProvenance(
                "1.1",
                "2013ddda-b718-4aca-8f27-9acb6472a58d",
                "synthetic-fixture",
                "CLOCK_MONOTONIC",
                "MetadataConsistent"
            )
        );

        return new ObservedTimingAnalyzer()
            .Analyze(configuration, evidence);
    }

    private static SlmComponent Component(
        string name,
        params string[] dependencies)
    {
        return new SlmComponent(
            name,
            $"/example/{name}",
            dependencies.Select(
                dependency =>
                    new SlmDependency(dependency, null)
            ).ToArray(),
            null,
            null
        );
    }

    private static ServiceTiming Timing(
        string component,
        long startedMs,
        long readyMs)
    {
        const long origin = 1000000000;

        return new ServiceTiming(
            component,
            100,
            origin + startedMs * 1000000,
            origin + readyMs * 1000000
        );
    }
}