using System.Xml;
using SlmScope.Core.Models;

namespace SlmScope.Core.Parsing;

public sealed class SlmConfigurationParser
{
    public SlmConfiguration Parse(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                "SLM configuration file was not found.",
                filePath
            );
        }

        using var reader = new XmlTextReader(filePath)
        {
            Namespaces = false,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        var components = new List<SlmComponent>();

        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element &&
                HasName(reader.Name, "component"))
            {
                using var componentReader = reader.ReadSubtree();

                components.Add(ParseComponent(componentReader));
            }
        }

        return new SlmConfiguration(components);
    }

    private static SlmComponent ParseComponent(XmlReader reader)
    {
        reader.Read();

        var name = reader.GetAttribute("name");

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new FormatException(
                "An SLM component is missing its name."
            );
        }

        string? command = null;
        string? repairMode = null;

        SlmWaitFor? waitFor = null;

        var dependencies = new List<SlmDependency>();

        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element ||
                reader.Depth != 1)
            {
                continue;
            }

            if (HasName(reader.Name, "command"))
            {
                command = ReadElementValue(reader);
            }
            else if (HasName(reader.Name, "depend"))
            {
                var state = reader.GetAttribute("state");
                var dependencyName = ReadElementValue(reader);

                dependencies.Add(
                    new SlmDependency(dependencyName, state)
                );
            }
            else if (HasName(reader.Name, "waitfor"))
            {
                var mode = reader.GetAttribute("wait") ?? "none";
                var pollTime = reader.GetAttribute("polltime");
                var value = ReadElementValue(reader);

                waitFor = new SlmWaitFor(
                    mode,
                    value,
                    pollTime
                );
            }
            else if (HasName(reader.Name, "repair"))
            {
                repairMode = ReadElementValue(reader);
            }
        }

        return new SlmComponent(
            name,
            command,
            dependencies,
            waitFor,
            repairMode
        );
    }

    private static string ReadElementValue(XmlReader reader)
    {
        using var subtree = reader.ReadSubtree();

        var value = new System.Text.StringBuilder();

        while (subtree.Read())
        {
            if (subtree.NodeType == XmlNodeType.Text ||
                subtree.NodeType == XmlNodeType.CDATA ||
                subtree.NodeType == XmlNodeType.SignificantWhitespace ||
                subtree.NodeType == XmlNodeType.Whitespace)
            {
                value.Append(subtree.Value);
            }
        }

        return value.ToString().Trim();
    }

    private static bool HasName(string actualName, string expectedName)
    {
        return actualName == expectedName ||
               actualName == $"SLM:{expectedName}";
    }
}