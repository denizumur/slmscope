using System.Text;
using System.Xml;
using SlmScope.Core.Models;

namespace SlmScope.Core.Parsing;

public sealed class SlmConfigurationParser
{
    private static readonly HashSet<string> KnownUnmodeledElements =
        new(StringComparer.Ordinal)
        {
            "ability",
            "args",
            "cd",
            "debug",
            "envvar",
            "groups",
            "priority",
            "rlimit",
            "runmask",
            "stderr",
            "stdin",
            "stdout",
            "stop",
            "tty",
            "type",
            "user"
        };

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

        reader.MoveToContent();

        if (reader.NodeType != XmlNodeType.Element ||
            !HasName(reader.Name, "system"))
        {
            throw new FormatException(
                "Expected an SLM system root element."
            );
        }

        var components = new List<SlmComponent>();

        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.Depth != 1)
            {
                throw new FormatException(
                    $"Unexpected nested element '{reader.Name}'."
                );
            }

            if (HasName(reader.Name, "component"))
            {
                using var subtree = reader.ReadSubtree();

                components.Add(ParseComponent(subtree));
            }
            else if (HasName(reader.Name, "module"))
            {
                throw new FormatException(
                    "SLM modules and wildcard membership " +
                    "are not supported by this version."
                );
            }
            else
            {
                throw new FormatException(
                    $"Unsupported SLM system element '{reader.Name}'."
                );
            }
        }

        if (components.Count == 0)
        {
            throw new FormatException(
                "The SLM configuration contains no components."
            );
        }

        return new SlmConfiguration(components);
    }

    private static SlmComponent ParseComponent(XmlReader reader)
    {
        reader.Read();

        var name = reader.GetAttribute("name")?.Trim();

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

            var elementName = NormalizeName(reader.Name);

            switch (elementName)
            {
                case "command":
                    if (command is not null)
                    {
                        throw new FormatException(
                            $"Component '{name}' contains " +
                            "multiple command elements."
                        );
                    }

                    command = ReadElementValue(reader);
                    break;

                case "depend":
                    var state = reader.GetAttribute("state");
                    var dependencyName = ReadElementValue(reader);

                    if (string.IsNullOrWhiteSpace(dependencyName))
                    {
                        throw new FormatException(
                            $"Component '{name}' contains " +
                            "an empty dependency reference."
                        );
                    }

                    dependencies.Add(
                        new SlmDependency(
                            dependencyName,
                            state
                        )
                    );

                    break;

                case "waitfor":
                    if (waitFor is not null)
                    {
                        throw new FormatException(
                            $"Component '{name}' contains " +
                            "multiple waitfor elements."
                        );
                    }

                    var mode =
                        reader.GetAttribute("wait") ?? "none";

                    var pollTime =
                        reader.GetAttribute("polltime");

                    var value = ReadElementValue(reader);

                    waitFor = new SlmWaitFor(
                        mode,
                        value,
                        pollTime
                    );

                    break;

                case "repair":
                    if (repairMode is not null)
                    {
                        throw new FormatException(
                            $"Component '{name}' contains " +
                            "multiple repair elements."
                        );
                    }

                    repairMode = ReadElementValue(reader);
                    break;

                default:
                    if (!KnownUnmodeledElements.Contains(
                            elementName))
                    {
                        throw new FormatException(
                            $"Component '{name}' contains " +
                            $"unsupported element '{reader.Name}'."
                        );
                    }

                    SkipElement(reader);
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(command))
        {
            throw new FormatException(
                $"Component '{name}' is missing its command."
            );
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

        var value = new StringBuilder();

        while (subtree.Read())
        {
            if (subtree.NodeType == XmlNodeType.Element &&
                subtree.Depth > 0)
            {
                throw new FormatException(
                    $"Unexpected nested element '{subtree.Name}'."
                );
            }

            if (subtree.NodeType is
                XmlNodeType.Text or
                XmlNodeType.CDATA or
                XmlNodeType.SignificantWhitespace or
                XmlNodeType.Whitespace)
            {
                value.Append(subtree.Value);
            }
        }

        return value.ToString().Trim();
    }

    private static void SkipElement(XmlReader reader)
    {
        using var subtree = reader.ReadSubtree();

        while (subtree.Read())
        {
        }
    }

    private static string NormalizeName(string name)
    {
        return name.StartsWith(
            "SLM:",
            StringComparison.Ordinal
        )
            ? name[4..]
            : name;
    }

    private static bool HasName(
        string actualName,
        string expectedName)
    {
        return NormalizeName(actualName) == expectedName;
    }
}