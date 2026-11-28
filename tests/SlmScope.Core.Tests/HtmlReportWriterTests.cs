using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using SlmScope.Core.Models;
using SlmScope.Core.Reporting;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class HtmlReportWriterTests
{
    private readonly HtmlReportWriter _writer = new();

    [Fact]
    public void Generate_ValidReport_ContainsDashboard()
    {
        var html = _writer.Generate(CreateReport());

        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("SLMScope", html);
        Assert.Contains("Dependency Graph", html);
        Assert.Contains("Observed Service Timeline", html);
        Assert.Contains("renderReport(JSON.parse(json))", html);
    }

    [Fact]
    public void Generate_ValidReport_EmbedsCorrectJson()
    {
        var html = _writer.Generate(CreateReport());

        using var document = ReadEmbeddedReport(html);

        var root = document.RootElement;

        Assert.Equal(
            "1.4",
            root.GetProperty("schemaVersion").GetString()
        );

        Assert.Equal(
            1,
            root.GetProperty("analysis")
                .GetProperty("componentCount")
                .GetInt32()
        );
    }

    [Fact]
    public void Generate_UnicodeText_PreservesOriginalValue()
    {
        const string componentName = "örnek-bileşen";

        var report = CreateReport(componentName);

        var html = _writer.Generate(report);

        using var document = ReadEmbeddedReport(html);

        var component = document.RootElement
            .GetProperty("configuration")
            .GetProperty("components")[0];

        Assert.Equal(
            componentName,
            component.GetProperty("name").GetString()
        );
    }

    [Fact]
    public void Write_MissingDirectory_CreatesHtmlReport()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"slmscope-html-{Guid.NewGuid():N}"
        );

        var outputPath = Path.Combine(
            directory,
            "reports",
            "analysis.html"
        );

        try
        {
            _writer.Write(CreateReport(), outputPath);

            Assert.True(File.Exists(outputPath));

            var html = File.ReadAllText(outputPath);

            Assert.Contains("SLMScope", html);
            Assert.Contains("encodedReport", html);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(
                    directory,
                    recursive: true
                );
            }
        }
    }

    private static JsonDocument ReadEmbeddedReport(
        string html)
    {
        var match = Regex.Match(
            html,
            """const encodedReport = "([A-Za-z0-9+/=]+)";"""
        );

        Assert.True(match.Success);

        var bytes = Convert.FromBase64String(
            match.Groups[1].Value
        );

        return JsonDocument.Parse(
            Encoding.UTF8.GetString(bytes)
        );
    }

    private static SlmReport CreateReport(
        string componentName = "example-service")
    {
        var configuration = new SlmConfiguration(
        [
            new SlmComponent(
                componentName,
                "/example/service",
                [],
                null,
                null
            )
        ]);

        var analysis = new SlmAnalysisResult(
            1,
            0,
            [],
            [componentName]
        );

        return new SlmReport(
            SchemaVersion: "1.4",
            ToolVersion: "0.7.0",
            GeneratedAtUtc: DateTimeOffset.UtcNow,
            SourceFile: "slm.cfg",
            AnalysisType: "static-dependency-analysis",
            Configuration: configuration,
            Analysis: analysis
        );
    }
}