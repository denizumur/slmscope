using SlmScope.Core.Models;

namespace SlmScope.Core.Analysis;

public sealed class SlmGraphAnalyzer
{
    public SlmAnalysisResult Analyze(SlmConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var diagnostics = new List<SlmDiagnostic>();
        var components = configuration.Components;

        var dependencyCount = components.Sum(
            component => component.Dependencies.Count
        );

        var componentMap = new Dictionary<string, SlmComponent>(
            StringComparer.Ordinal
        );

        foreach (var component in components)
        {
            if (!componentMap.TryAdd(component.Name, component))
            {
                diagnostics.Add(new SlmDiagnostic(
                    "SLM001",
                    DiagnosticSeverity.Error,
                    $"Duplicate component name: '{component.Name}'."
                ));
            }
        }

        foreach (var component in components)
        {
            foreach (var dependency in component.Dependencies)
            {
                if (!componentMap.ContainsKey(dependency.ComponentName))
                {
                    diagnostics.Add(new SlmDiagnostic(
                        "SLM002",
                        DiagnosticSeverity.Error,
                        $"Component '{component.Name}' depends on " +
                        $"unknown component '{dependency.ComponentName}'."
                    ));
                }
            }
        }

        var startupOrder = new List<string>();

        if (!diagnostics.Any(
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            startupOrder = CalculateStartupOrder(
                componentMap,
                diagnostics
            );
        }

        return new SlmAnalysisResult(
            components.Count,
            dependencyCount,
            diagnostics,
            startupOrder
        );
    }

    private static List<string> CalculateStartupOrder(
        Dictionary<string, SlmComponent> components,
        List<SlmDiagnostic> diagnostics)
    {
        var inDegree = new Dictionary<string, int>(
            StringComparer.Ordinal
        );

        var dependents = new Dictionary<string, List<string>>(
            StringComparer.Ordinal
        );

        foreach (var name in components.Keys)
        {
            inDegree[name] = 0;
            dependents[name] = new List<string>();
        }

        foreach (var component in components.Values)
        {
            foreach (var dependency in component.Dependencies)
            {
                inDegree[component.Name]++;

                dependents[dependency.ComponentName]
                    .Add(component.Name);
            }
        }

        var ready = new SortedSet<string>(
            inDegree
                .Where(entry => entry.Value == 0)
                .Select(entry => entry.Key),
            StringComparer.Ordinal
        );

        var startupOrder = new List<string>();

        while (ready.Count > 0)
        {
            var current = ready.Min!;

            ready.Remove(current);
            startupOrder.Add(current);

            foreach (var dependent in dependents[current])
            {
                inDegree[dependent]--;

                if (inDegree[dependent] == 0)
                {
                    ready.Add(dependent);
                }
            }
        }

        if (startupOrder.Count != components.Count)
        {
            var blockedComponents = inDegree
                .Where(entry => entry.Value > 0)
                .Select(entry => entry.Key)
                .OrderBy(name => name, StringComparer.Ordinal);

            diagnostics.Add(new SlmDiagnostic(
                "SLM003",
                DiagnosticSeverity.Error,
                "Circular dependency detected. " +
                "Components blocked by unresolved dependencies: " +
                string.Join(", ", blockedComponents)
            ));

            return new List<string>();
        }

        return startupOrder;
    }
}