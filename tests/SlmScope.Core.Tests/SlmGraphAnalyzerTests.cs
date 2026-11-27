using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class SlmGraphAnalyzerTests
{
    private readonly SlmGraphAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_ValidGraph_ReturnsValidResult()
    {
        var configuration = new SlmConfiguration(
        [
            Component("Database"),
            Component("Backend", "Database"),
            Component("Frontend", "Backend")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, result.ComponentCount);
        Assert.Equal(2, result.DependencyCount);

        Assert.Equal(
            new[] { "Database", "Backend", "Frontend" },
            result.StartupOrder
        );
    }

    [Fact]
    public void Analyze_UnknownDependency_ReturnsSLM002()
    {
        var configuration = new SlmConfiguration(
        [
            Component("Backend", "MissingService")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.False(result.IsValid);

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "SLM002"
        );
    }

    [Fact]
    public void Analyze_DuplicateComponent_ReturnsSLM001()
    {
        var configuration = new SlmConfiguration(
        [
            Component("Database"),
            Component("Database")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.False(result.IsValid);

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "SLM001"
        );
    }

    [Fact]
    public void Analyze_CircularDependency_ReturnsSLM003()
    {
        var configuration = new SlmConfiguration(
        [
            Component("A", "B"),
            Component("B", "C"),
            Component("C", "A")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.False(result.IsValid);
        Assert.Empty(result.StartupOrder);

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "SLM003"
        );
    }

    [Fact]
    public void Analyze_SelfDependency_ReturnsSLM003()
    {
        var configuration = new SlmConfiguration(
        [
            Component("Backend", "Backend")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.False(result.IsValid);

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == "SLM003"
        );
    }

    [Fact]
    public void Analyze_IndependentComponents_ReturnsValidOrder()
    {
        var configuration = new SlmConfiguration(
        [
            Component("Logger"),
            Component("Database"),
            Component("Cache")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);

        Assert.Equal(
            new[] { "Cache", "Database", "Logger" },
            result.StartupOrder
        );
    }

    [Fact]
    public void Analyze_MultipleDependencies_RespectsAllConstraints()
    {
        var configuration = new SlmConfiguration(
        [
            Component("Database"),
            Component("Cache"),
            Component("Backend", "Database", "Cache"),
            Component("Frontend", "Backend")
        ]);

        var result = _analyzer.Analyze(configuration);

        Assert.True(result.IsValid);

        var order = result.StartupOrder.ToList();

        Assert.True(
            order.IndexOf("Database") < order.IndexOf("Backend")
        );

        Assert.True(
            order.IndexOf("Cache") < order.IndexOf("Backend")
        );

        Assert.True(
            order.IndexOf("Backend") < order.IndexOf("Frontend")
        );
    }

    private static SlmComponent Component(
        string name,
        params string[] dependencies)
    {
        return new SlmComponent(
            name,
            $"/example/{name}",
            dependencies
                .Select(dependency => new SlmDependency(
                    dependency,
                    null
                ))
                .ToArray(),
            null,
            null
        );
    }
}