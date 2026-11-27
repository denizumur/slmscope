using SlmScope.Core.Analysis;
using SlmScope.Core.Parsing;

Console.WriteLine("SLMScope v0.2.0");
Console.WriteLine("QNX SLM Configuration Analyzer");
Console.WriteLine(new string('=', 50));
Console.WriteLine();

if (args.Length != 2 || args[0] != "analyze")
{
    Console.WriteLine("Usage:");
    Console.WriteLine("  slmscope analyze <slm-config-path>");
    return 1;
}

try
{
    var parser = new SlmConfigurationParser();

    var configuration = parser.Parse(args[1]);

    var analyzer = new SlmGraphAnalyzer();

    var result = analyzer.Analyze(configuration);

    Console.WriteLine("CONFIGURATION SUMMARY");
    Console.WriteLine(new string('-', 50));

    Console.WriteLine($"Components   : {result.ComponentCount}");
    Console.WriteLine($"Dependencies : {result.DependencyCount}");
    Console.WriteLine($"Diagnostics  : {result.Diagnostics.Count}");
    Console.WriteLine($"Status       : {(result.IsValid ? "VALID" : "INVALID")}");

    Console.WriteLine();

    Console.WriteLine("DIAGNOSTICS");
    Console.WriteLine(new string('-', 50));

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

    Console.WriteLine();

    Console.WriteLine("COMPONENTS");
    Console.WriteLine(new string('-', 50));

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
        Console.WriteLine("VALID TOPOLOGICAL ORDER");
        Console.WriteLine(new string('-', 50));

        for (var index = 0; index < result.StartupOrder.Count; index++)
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

    Console.WriteLine();

    Console.WriteLine(
        result.IsValid
            ? "ANALYSIS PASSED"
            : "ANALYSIS FAILED"
    );

    return result.IsValid ? 0 : 2;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Error: {exception.Message}");
    return 1;
}