using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class WaitModeDiagnosticsTests
{
    private readonly SlmGraphAnalyzer _analyzer = new();

    [Theory]
    [InlineData("none")]
    [InlineData("delay")]
    [InlineData("pathname")]
    [InlineData("exits")]
    [InlineData("blocks")]
    public void Analyze_KnownWaitMode_DoesNotWarn(
        string mode)
    {
        var result = Analyze(mode);

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Analyze_ExitMode_ReturnsSLM004()
    {
        var result = Analyze("exit");

        var diagnostic = Assert.Single(result.Diagnostics);

        Assert.Equal("SLM004", diagnostic.Code);

        Assert.Equal(
            DiagnosticSeverity.Warning,
            diagnostic.Severity
        );

        Assert.True(result.IsValid);

        Assert.Single(result.StartupOrder);
    }

    [Fact]
    public void Analyze_UnknownWaitMode_ReturnsSLM005()
    {
        var result = Analyze("unknown-mode");

        var diagnostic = Assert.Single(result.Diagnostics);

        Assert.Equal("SLM005", diagnostic.Code);

        Assert.Equal(
            DiagnosticSeverity.Warning,
            diagnostic.Severity
        );

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Analyze_UnspecifiedWaitMode_DoesNotWarn()
    {
        var result = Analyze(null);

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);
    }

    private SlmAnalysisResult Analyze(string? mode)
    {
        var configuration = new SlmConfiguration(
        [
            new SlmComponent(
                "example-service",
                "/example/service",
                [],
                mode is null
                    ? null
                    : new SlmWaitFor(mode, null, null),
                null
            )
        ]);

        return _analyzer.Analyze(configuration);
    }
}