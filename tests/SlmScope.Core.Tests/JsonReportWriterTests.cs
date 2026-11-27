using System.Text.Json;
using SlmScope.Core.Models;
using SlmScope.Core.Reporting;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class JsonReportWriterTests
{
    private readonly JsonReportWriter _writer = new();

    [Fact]
    public void Serialize_ValidReport_PreservesSchemaAndAnalysis()
    {
        var report = CreateReport();

        var json = _writer.Serialize(report);

        using var document = JsonDocument.Parse(json);

        var root = document.RootElement;

        Assert.Equal(
            "1.0",
            root.GetProperty("schemaVersion").GetString()
        );

        Assert.Equal(
            "static-dependency-analysis",
            root.GetProperty("analysisType").GetString()
        );

        var analysis = root.GetProperty("analysis");

        Assert.Equal(
            1,
            analysis.GetProperty("componentCount").GetInt32()
        );

        Assert.True(
            analysis.GetProperty("isValid").GetBoolean()
        );
    }

    [Fact]
    public void Serialize_DiagnosticSeverity_UsesStringValue()
    {
        var report = CreateReport();

        report = report with
        {
            Analysis = new SlmAnalysisResult(
                1,
                1,
                [
                    new SlmDiagnostic(
                        "SLM002",
                        DiagnosticSeverity.Error,
                        "Unknown dependency."
                    )
                ],
                []
            )
        };

        var json = _writer.Serialize(report);

        using var document = JsonDocument.Parse(json);

        var analysis = document.RootElement
            .GetProperty("analysis");

        var diagnostic = analysis
            .GetProperty("diagnostics")[0];

        Assert.Equal(
            "Error",
            diagnostic.GetProperty("severity").GetString()
        );

        Assert.False(
            analysis.GetProperty("isValid").GetBoolean()
        );
    }

    [Fact]
    public void Write_MissingOutputDirectory_CreatesReport()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"slmscope-tests-{Guid.NewGuid():N}"
        );

        var outputPath = Path.Combine(
            directory,
            "reports",
            "analysis.json"
        );

        try
        {
            _writer.Write(CreateReport(), outputPath);

            Assert.True(File.Exists(outputPath));

            using var document = JsonDocument.Parse(
                File.ReadAllText(outputPath)
            );

            Assert.Equal(
                "slm.cfg",
                document.RootElement
                    .GetProperty("sourceFile")
                    .GetString()
            );
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static SlmReport CreateReport()
    {
        var configuration = new SlmConfiguration(
        [
            new SlmComponent(
                "example-service",
                "/example/service",
                [],
                new SlmWaitFor(
                    "pathname",
                    "/tmp/example.ready",
                    null
                ),
                null
            )
        ]);

        var analysis = new SlmAnalysisResult(
            1,
            0,
            [],
            ["example-service"]
        );

        return new SlmReport(
            SchemaVersion: "1.0",
            ToolVersion: "0.3.0",
            GeneratedAtUtc: DateTimeOffset.UtcNow,
            SourceFile: "slm.cfg",
            AnalysisType: "static-dependency-analysis",
            Configuration: configuration,
            Analysis: analysis
        );
    }
}