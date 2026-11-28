using System.Reflection;
using System.Text;
using SlmScope.Core.Models;

namespace SlmScope.Core.Reporting;

public sealed class HtmlReportWriter
{
    private const string ResourceName =
        "SlmScope.Dashboard.index.html";

    public string Generate(SlmReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var template = LoadTemplate();

        return EmbedReport(template, report);
    }

    public void Write(
        SlmReport report,
        string outputPath)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var fullPath = Path.GetFullPath(outputPath);

        var directory = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(
            fullPath,
            Generate(report),
            new UTF8Encoding(false)
        );
    }

    private static string LoadTemplate()
    {
        var assembly = typeof(HtmlReportWriter).Assembly;

        using var stream = assembly.GetManifestResourceStream(
            ResourceName
        );

        if (stream is null)
        {
            throw new InvalidOperationException(
                "Embedded dashboard template was not found."
            );
        }

        using var reader = new StreamReader(
            stream,
            Encoding.UTF8
        );

        return reader.ReadToEnd();
    }

    private static string EmbedReport(
        string template,
        SlmReport report)
    {
        var json = new JsonReportWriter().Serialize(report);

        var encodedReport = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(json)
        );

        const string closingTag = "</body>";

        var insertionIndex = template.LastIndexOf(
            closingTag,
            StringComparison.OrdinalIgnoreCase
        );

        if (insertionIndex < 0)
        {
            throw new InvalidOperationException(
                "Invalid dashboard template."
            );
        }

        var embeddedScript = $$"""
            <script>
                (() => {
                    const encodedReport = "{{encodedReport}}";

                    try {
                        const bytes = Uint8Array.from(
                            atob(encodedReport),
                            character => character.charCodeAt(0)
                        );

                        const json = new TextDecoder("utf-8")
                            .decode(bytes);

                        renderReport(JSON.parse(json));
                    } catch (error) {
                        const message = document.getElementById(
                            "error-message"
                        );

                        message.hidden = false;

                        message.textContent =
                            "Unable to load embedded report: " +
                            error.message;
                    }
                })();
            </script>

            """;

        return template.Insert(
            insertionIndex,
            embeddedScript
        );
    }
}