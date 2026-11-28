using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using SlmScope.Core.Parsing;
using SlmScope.Core.Reporting;
using SlmScope.Core.Runtime;

const string version = "0.5.0";

Console.WriteLine($"SLMScope v{version}");
Console.WriteLine("QNX SLM Configuration and Readiness Analyzer");
Console.WriteLine(new string('=', 60));
Console.WriteLine();

if (args.Length < 2 || args[0] != "analyze")
{
    PrintUsage();
    return 1;
}

try
{
    var configurationPath = args[1];

    string? jsonOutputPath = null;
    string? eventsPath = null;

    for (var index = 2; index < args.Length; index += 2)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException(
                $"Missing value for '{args[index]}'."
            );
        }

        switch (args[index])
        {
            case "--json" when jsonOutputPath is null:
                jsonOutputPath = args[index + 1];
                break;

            case "--events" when eventsPath is null:
                eventsPath = args[index + 1];
                break;

            default:
                throw new ArgumentException(
                    $"Unknown or duplicate option '{args[index]}'."
                );
        }
    }

    if (jsonOutputPath is not null)
    {
        EnsureDifferentPaths(
            configurationPath,
            jsonOutputPath
        );

        if (eventsPath is not null)
        {
            EnsureDifferentPaths(
                eventsPath,
                jsonOutputPath
            );
        }
    }

    var parser = new SlmConfigurationParser();
    var configuration = parser.Parse(configurationPath);

    var analyzer = new SlmGraphAnalyzer();
    var result = analyzer.Analyze(configuration);

    PrintSection("CONFIGURATION SUMMARY");

    Console.WriteLine($"Components   : {result.ComponentCount}");
    Console.WriteLine($"Dependencies : {result.DependencyCount}");
    Console.WriteLine($"Diagnostics  : {result.Diagnostics.Count}");

    Console.WriteLine(
        $"Status       : {(result.IsValid ? "VALID" : "INVALID")}"
    );

    PrintSection("DIAGNOSTICS");

    if (result.Diagnostics.Count == 0)
    {
        Console.WriteLine("No dependency graph issues detected.");
    }
    else
    {
        foreach (var diagnostic in result.Diagnostics)
        {
            Console.WriteLine(
                $"[{diagnostic.Severity}] " +
                $"{diagnostic.Code}: {diagnostic.Message}"
            );
        }
    }

    PrintSection("COMPONENTS");

    foreach (var component in configuration.Components)
    {
        Console.WriteLine($"Component: {component.Name}");

        Console.WriteLine(
            $"  Command: {component.Command ?? "-"}"
        );

        Console.WriteLine(
            $"  Wait mode: " +
            $"{component.WaitFor?.Mode ?? "not specified"}"
        );

        if (component.WaitFor is not null)
        {
            Console.WriteLine(
                $"  Wait value: {component.WaitFor.Value}"
            );
        }

        foreach (var dependency in component.Dependencies)
        {
            Console.WriteLine(
                $"  Depends on: {dependency.ComponentName} " +
                $"(state: {dependency.State ?? "not specified"})"
            );
        }

        Console.WriteLine();
    }

    if (result.IsValid)
    {
        PrintSection("VALID TOPOLOGICAL ORDER");

        for (var index = 0;
             index < result.StartupOrder.Count;
             index++)
        {
            Console.WriteLine(
                $"{index + 1,2}. {result.StartupOrder[index]}"
            );
        }

        Console.WriteLine();

        Console.WriteLine(
            "Note: This is one valid dependency order, " +
            "not an observed runtime startup sequence."
        );
    }

    ReadinessAnalysisResult? readiness = null;
    EvidenceProvenance? provenance = null;

    if (eventsPath is not null && result.IsValid)
    {
        var evidenceParser = new RuntimeEvidenceParser();
        var evidence = evidenceParser.Parse(eventsPath);

        provenance = evidence.Provenance;

        PrintSection("EVIDENCE PROVENANCE");

        Console.WriteLine(
            $"Schema version : {provenance?.SchemaVersion ?? "legacy"}"
        );

        Console.WriteLine(
            $"Run ID         : {provenance?.RunId ?? "unknown"}"
        );

        Console.WriteLine(
            $"Source         : {provenance?.Source ?? "unknown"}"
        );

        Console.WriteLine(
            $"Clock          : {provenance?.Clock ?? "unknown"}"
        );

        Console.WriteLine(
            $"Status         : {provenance?.Status ?? "unknown"}"
        );

        Console.WriteLine();

        Console.WriteLine(
            "Metadata consistency does not prove evidence authenticity."
        );

        if (provenance?.Source == "synthetic-fixture")
        {
            Console.WriteLine(
                "NOTICE: Synthetic test data, not a QNX measurement."
            );
        }

        if (provenance?.Source == "qnx-native-simulator")
        {
            Console.WriteLine(
                "Source label: QNX native service simulator."
            );

            Console.WriteLine(
                "SLM-managed execution is not established by this label."
            );
        }

        if (provenance?.IsConsistent != true)
        {
            Console.WriteLine(
                "WARNING: Evidence has no consistent run identity."
            );

            Console.WriteLine(
                "Readiness comparisons will be marked indeterminate."
            );
        }

        var readinessAnalyzer = new ReadinessAnalyzer();

        readiness = readinessAnalyzer.Analyze(
            configuration,
            evidence
        );

        if (provenance?.IsConsistent != true)
        {
            readiness = readiness with
            {
                Constraints = readiness.Constraints
                    .Select(constraint => constraint with
                    {
                        Status = ConstraintStatus.Indeterminate,
                        GapMs = null,
                        ReasonCode = "UNVERIFIED_PROVENANCE",
                        Explanation =
                            "A common run identity could not be established."
                    })
                    .ToArray()
            };
        }

        PrintSection("OBSERVED SERVICE TIMINGS");

        foreach (var service in readiness.Services)
        {
            var duration = service.StartupDurationMs.HasValue
                ? $"{service.StartupDurationMs.Value:F3} ms"
                : "unknown";

            Console.WriteLine(
                $"{service.Component,-20} {duration}"
            );
        }

        if (provenance?.IsConsistent != true)
        {
            Console.WriteLine(
                "WARNING: Service timing values are unverified."
            );
        }

        PrintSection("READINESS CONSTRAINTS");

        foreach (var constraint in readiness.Constraints)
        {
            var gap = constraint.GapMs.HasValue
                ? $"{constraint.GapMs.Value:F3} ms"
                : "unknown";

            Console.WriteLine(
                $"{constraint.Prerequisite} -> " +
                $"{constraint.Dependent}"
            );

            Console.WriteLine(
                $"  Status : {constraint.Status}"
            );

            Console.WriteLine($"  Gap    : {gap}");

            Console.WriteLine(
                $"  Reason : {constraint.ReasonCode}"
            );

            Console.WriteLine(
                $"  Details: {constraint.Explanation}"
            );
        }

        PrintSection("READINESS SUMMARY");

        Console.WriteLine(
            $"Satisfied     : {readiness.SatisfiedCount}"
        );

        Console.WriteLine(
            $"Violated      : {readiness.ViolatedCount}"
        );

        Console.WriteLine(
            $"Indeterminate : {readiness.IndeterminateCount}"
        );

        Console.WriteLine();

        Console.WriteLine(
            "Evidence must originate from one run and " +
            "one monotonic clock domain."
        );

        Console.WriteLine(
            "Application readiness is not equivalent to SLM activation."
        );

        Console.WriteLine(
            "Virtual machine timings are not " +
            "real-time performance guarantees."
        );
    }

    if (eventsPath is not null && !result.IsValid)
    {
        Console.WriteLine();
        Console.WriteLine(
            "Runtime analysis skipped: invalid dependency graph."
        );
    }

    if (jsonOutputPath is not null)
    {
        var analysisType = readiness is null
            ? "static-dependency-analysis"
            : provenance?.IsConsistent != true
                ? "unverified-readiness-analysis"
                : provenance.Source == "synthetic-fixture"
                    ? "synthetic-readiness-analysis"
                    : "observed-readiness-analysis";

        var report = new SlmReport(
            SchemaVersion: "1.2",
            ToolVersion: version,
            GeneratedAtUtc: DateTimeOffset.UtcNow,
            SourceFile: Path.GetFileName(configurationPath),
            AnalysisType: analysisType,
            Configuration: configuration,
            Analysis: result,
            Readiness: readiness,
            EvidenceSource: eventsPath is null
                ? null
                : Path.GetFileName(eventsPath),
            Provenance: provenance
        );

        var writer = new JsonReportWriter();

        writer.Write(report, jsonOutputPath);

        PrintSection("JSON REPORT");

        Console.WriteLine(
            $"Saved to: {Path.GetFullPath(jsonOutputPath)}"
        );
    }

    Console.WriteLine();

    if (!result.IsValid)
    {
        Console.WriteLine("ANALYSIS FAILED");
        return 2;
    }

    if (readiness is not null)
    {
        if (readiness.ViolatedCount > 0)
        {
            Console.WriteLine("READINESS VIOLATIONS DETECTED");
            return 3;
        }

        if (readiness.IndeterminateCount > 0 ||
            provenance?.IsConsistent != true)
        {
            Console.WriteLine("READINESS ANALYSIS INCOMPLETE");
            return 4;
        }
    }

    Console.WriteLine("ANALYSIS PASSED");

    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Error: {exception.Message}");

    return 1;
}

static void PrintSection(string title)
{
    Console.WriteLine();
    Console.WriteLine(title);
    Console.WriteLine(new string('-', 60));
}

static void PrintUsage()
{
    Console.WriteLine("Usage:");

    Console.WriteLine(
        "  slmscope analyze <config>"
    );

    Console.WriteLine(
        "  slmscope analyze <config> --json <output>"
    );

    Console.WriteLine(
        "  slmscope analyze <config> --events <jsonl>"
    );

    Console.WriteLine(
        "  slmscope analyze <config> --events <jsonl> --json <output>"
    );
}

static void EnsureDifferentPaths(
    string inputPath,
    string outputPath)
{
    if (string.Equals(
        Path.GetFullPath(inputPath),
        Path.GetFullPath(outputPath),
        StringComparison.OrdinalIgnoreCase))
    {
        throw new ArgumentException(
            "The report cannot overwrite an input file."
        );
    }
}