using System.Globalization;
using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using SlmScope.Core.Parsing;
using SlmScope.Core.Reporting;
using SlmScope.Core.Runtime;

const string version = "0.8.0";

Console.WriteLine($"SLMScope v{version}");
Console.WriteLine("QNX SLM Configuration and Timing Analyzer");
Console.WriteLine(new string('=', 70));

if (args.Length < 2 || args[0] != "analyze")
{
    PrintUsage();
    return 1;
}

try
{
    var configurationPath = args[1];

    string? jsonOutputPath = null;
    string? htmlOutputPath = null;
    string? eventsPath = null;

    WhatIfScenario? scenario = null;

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

            case "--html" when htmlOutputPath is null:
                htmlOutputPath = args[index + 1];
                break;

            case "--events" when eventsPath is null:
                eventsPath = args[index + 1];
                break;

            case "--what-if" when scenario is null:
                scenario = ParseScenario(args[index + 1]);
                break;

            default:
                throw new ArgumentException(
                    $"Unknown or duplicate option '{args[index]}'."
                );
        }
    }

    if (scenario is not null && eventsPath is null)
    {
        throw new ArgumentException(
            "--what-if requires --events."
        );
    }

    ValidateOutputPaths(
        configurationPath,
        eventsPath,
        jsonOutputPath,
        htmlOutputPath
    );

    var configuration = new SlmConfigurationParser()
        .Parse(configurationPath);

    var result = new SlmGraphAnalyzer()
        .Analyze(configuration);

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
        Console.WriteLine(
            "No dependency graph issues detected."
        );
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
            $"  Wait mode: {component.WaitFor?.Mode ?? "not specified"}"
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

        Console.WriteLine(
            "Note: This is one valid dependency order, " +
            "not an observed runtime startup sequence."
        );
    }

    ReadinessAnalysisResult? readiness = null;
    EvidenceProvenance? provenance = null;
    TimingAnalysisResult? timing = null;
    WhatIfAnalysisResult? whatIf = null;

    if (eventsPath is not null && result.IsValid)
    {
        var evidence = new RuntimeEvidenceParser()
            .Parse(eventsPath);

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
        }

        readiness = new ReadinessAnalyzer()
            .Analyze(configuration, evidence);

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
            Console.WriteLine(
                $"{service.Component,-20} " +
                FormatMilliseconds(service.StartupDurationMs)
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
            Console.WriteLine(
                $"{constraint.Prerequisite} -> {constraint.Dependent}"
            );

            Console.WriteLine(
                $"  Status : {constraint.Status}"
            );

            Console.WriteLine(
                $"  Gap    : {FormatMilliseconds(constraint.GapMs)}"
            );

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

        timing = new CausalTimingAnalyzer()
            .Analyze(configuration, evidence);

        PrintSection("CAUSAL TIMING ANALYSIS");

        Console.WriteLine($"Status: {timing.Status}");

        Console.WriteLine(
            "Observed makespan: " +
            FormatMilliseconds(timing.ObservedMakespanMs)
        );

        if (timing.LongestDependencyPath is not null)
        {
            Console.WriteLine();
            Console.WriteLine(
                "Longest weighted dependency path:"
            );

            Console.WriteLine(
                string.Join(
                    " -> ",
                    timing.LongestDependencyPath.Components
                )
            );

            Console.WriteLine(
                "Total initialization: " +
                FormatMilliseconds(
                    timing.LongestDependencyPath.TotalInitializationMs
                )
            );
        }

        PrintSection("RELATIVE SERVICE TIMELINE");

        foreach (var entry in timing.Timeline)
        {
            Console.WriteLine(
                $"Component: {entry.Component}"
            );

            Console.WriteLine(
                $"  Started at : {FormatMilliseconds(entry.RelativeStartMs)}"
            );

            Console.WriteLine(
                $"  Ready at   : {FormatMilliseconds(entry.RelativeReadyMs)}"
            );

            Console.WriteLine(
                "  Duration   : " +
                FormatMilliseconds(entry.InitializationDurationMs)
            );

            Console.WriteLine(
                $"  Gap        : {FormatMilliseconds(entry.ObservedGapMs)}"
            );

            Console.WriteLine(
                "  Latest prerequisite: " +
                $"{entry.LatestReadyPrerequisite ?? "-"}"
            );

            Console.WriteLine(
                $"  Status     : {entry.Status}"
            );

            Console.WriteLine();
        }

        PrintSection("ANALYSIS LIMITATIONS");

        foreach (var note in timing.Notes)
        {
            Console.WriteLine($"- {note}");
        }

        Console.WriteLine(
            "- Application readiness is not equivalent to SLM activation."
        );

        Console.WriteLine(
            "- The weighted dependency path is a model, " +
            "not the operating system's measured critical path."
        );

        if (scenario is not null)
        {
            whatIf = new WhatIfAnalyzer().Analyze(
                configuration,
                timing,
                scenario
            );

            PrintSection("WHAT-IF ANALYSIS");

            Console.WriteLine(
                "HYPOTHETICAL MODEL - NOT AN OBSERVED MEASUREMENT"
            );

            Console.WriteLine();

            Console.WriteLine($"Status: {whatIf.Status}");

            Console.WriteLine(
                $"Modified component    : {scenario.Component}"
            );

            Console.WriteLine(
                "New initialization   : " +
                FormatMilliseconds(scenario.InitializationMs)
            );

            Console.WriteLine(
                "Observed makespan    : " +
                FormatMilliseconds(whatIf.ObservedMakespanMs)
            );

            Console.WriteLine(
                "Baseline model       : " +
                FormatMilliseconds(whatIf.BaselineModelMakespanMs)
            );

            Console.WriteLine(
                "Predicted makespan   : " +
                FormatMilliseconds(whatIf.PredictedMakespanMs)
            );

            Console.WriteLine(
                "Estimated reduction  : " +
                FormatMilliseconds(whatIf.EstimatedReductionMs)
            );

            Console.WriteLine(
                "Estimated reduction %: " +
                FormatPercent(whatIf.EstimatedReductionPercent)
            );

            PrintSection("PREDICTED SERVICE TIMELINE");

            foreach (var entry in whatIf.Timeline)
            {
                Console.WriteLine(
                    $"Component: {entry.Component}" +
                    (entry.IsModified ? " [MODIFIED]" : "")
                );

                Console.WriteLine(
                    "  Predicted start : " +
                    FormatMilliseconds(entry.PredictedStartMs)
                );

                Console.WriteLine(
                    "  Predicted ready : " +
                    FormatMilliseconds(entry.PredictedReadyMs)
                );

                Console.WriteLine(
                    "  Initialization  : " +
                    FormatMilliseconds(entry.InitializationMs)
                );

                Console.WriteLine(
                    "  Gap assumption  : " +
                    FormatMilliseconds(entry.ObservedGapAssumptionMs)
                );

                Console.WriteLine();
            }

            PrintSection("WHAT-IF MODEL ASSUMPTIONS");

            foreach (var assumption in whatIf.Assumptions)
            {
                Console.WriteLine($"- {assumption}");
            }
        }
    }

    if (eventsPath is not null && !result.IsValid)
    {
        Console.WriteLine(
            "Runtime analysis skipped: invalid dependency graph."
        );
    }

    if (jsonOutputPath is not null ||
        htmlOutputPath is not null)
    {
        var analysisType = readiness is null
            ? "static-dependency-analysis"
            : provenance?.IsConsistent != true
                ? "unverified-readiness-analysis"
                : provenance.Source == "synthetic-fixture"
                    ? "synthetic-readiness-analysis"
                    : "observed-readiness-analysis";

        var report = new SlmReport(
            SchemaVersion: "1.4",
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
            Provenance: provenance,
            Timing: timing,
            WhatIf: whatIf
        );

        if (jsonOutputPath is not null)
        {
            new JsonReportWriter()
                .Write(report, jsonOutputPath);

            PrintSection("JSON REPORT");

            Console.WriteLine(
                $"Saved to: {Path.GetFullPath(jsonOutputPath)}"
            );
        }

        if (htmlOutputPath is not null)
        {
            new HtmlReportWriter()
                .Write(report, htmlOutputPath);

            PrintSection("HTML REPORT");

            Console.WriteLine(
                $"Saved to: {Path.GetFullPath(htmlOutputPath)}"
            );

            Console.WriteLine(
                "Standalone report with embedded analysis data."
            );

            Console.WriteLine(
                "Open the HTML file in a modern browser."
            );
        }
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
            Console.WriteLine(
                "READINESS VIOLATIONS DETECTED"
            );

            return 3;
        }

        if (readiness.IndeterminateCount > 0 ||
            provenance?.IsConsistent != true ||
            timing?.Status != "Complete")
        {
            Console.WriteLine(
                "READINESS ANALYSIS INCOMPLETE"
            );

            return 4;
        }
    }

    if (whatIf is not null &&
        whatIf.Status != "Predicted")
    {
        Console.WriteLine(
            "WHAT-IF PREDICTION UNAVAILABLE"
        );

        return 4;
    }

    Console.WriteLine("ANALYSIS PASSED");

    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(
        $"Error: {exception.Message}"
    );

    return 1;
}

static WhatIfScenario ParseScenario(string value)
{
    var parts = value.Split('=', 2);

    if (parts.Length != 2 ||
        string.IsNullOrWhiteSpace(parts[0]))
    {
        throw new ArgumentException(
            "Invalid scenario. Expected component=duration-ms."
        );
    }

    if (!double.TryParse(
            parts[1],
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var duration) ||
        !double.IsFinite(duration) ||
        duration < 0 ||
        duration > 60000)
    {
        throw new ArgumentException(
            "Duration must be a finite number between " +
            "0 and 60000 milliseconds."
        );
    }

    return new WhatIfScenario(
        parts[0].Trim(),
        duration
    );
}

static string FormatMilliseconds(double? value)
{
    return value.HasValue
        ? $"{value.Value:F3} ms"
        : "unknown";
}

static string FormatPercent(double? value)
{
    return value.HasValue
        ? $"{value.Value:F2}%"
        : "unknown";
}

static void PrintSection(string title)
{
    Console.WriteLine();
    Console.WriteLine(title);
    Console.WriteLine(new string('-', 70));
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
        "  slmscope analyze <config> --html <output>"
    );

    Console.WriteLine(
        "  slmscope analyze <config> --events <jsonl>"
    );

    Console.WriteLine(
        "  slmscope analyze <config> --events <jsonl> " +
        "--what-if <component=duration-ms> " +
        "--json <output> --html <output>"
    );
}

static void ValidateOutputPaths(
    string configurationPath,
    string? eventsPath,
    string? jsonOutputPath,
    string? htmlOutputPath)
{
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

    if (htmlOutputPath is not null)
    {
        EnsureDifferentPaths(
            configurationPath,
            htmlOutputPath
        );

        if (eventsPath is not null)
        {
            EnsureDifferentPaths(
                eventsPath,
                htmlOutputPath
            );
        }
    }

    if (jsonOutputPath is not null &&
        htmlOutputPath is not null)
    {
        EnsureDifferentPaths(
            jsonOutputPath,
            htmlOutputPath
        );
    }
}

static void EnsureDifferentPaths(
    string firstPath,
    string secondPath)
{
    if (string.Equals(
        Path.GetFullPath(firstPath),
        Path.GetFullPath(secondPath),
        StringComparison.OrdinalIgnoreCase))
    {
        throw new ArgumentException(
            "Input and output paths must be distinct. " +
            "Report files cannot overwrite input files " +
            "or each other."
        );
    }
}