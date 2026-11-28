using SlmScope.Core.Models;
using SlmScope.Core.Parsing;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class ParserValidationTests
{
    private readonly SlmConfigurationParser _parser = new();

    [Fact]
    public void Parse_EmptySystem_ThrowsFormatException()
    {
        const string xml = """
            <SLM:system />
            """;

        var exception = Assert.Throws<FormatException>(
            () => Parse(xml)
        );

        Assert.Contains(
            "contains no components",
            exception.Message
        );
    }

    [Fact]
    public void Parse_InvalidRoot_ThrowsFormatException()
    {
        const string xml = """
            <configuration>
                <SLM:component name="database">
                    <SLM:command>database</SLM:command>
                </SLM:component>
            </configuration>
            """;

        var exception = Assert.Throws<FormatException>(
            () => Parse(xml)
        );

        Assert.Contains(
            "system root element",
            exception.Message
        );
    }

    [Fact]
    public void Parse_MissingCommand_ThrowsFormatException()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="database" />
            </SLM:system>
            """;

        var exception = Assert.Throws<FormatException>(
            () => Parse(xml)
        );

        Assert.Contains(
            "missing its command",
            exception.Message
        );
    }

    [Fact]
    public void Parse_UnsupportedModule_ThrowsFormatException()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="database">
                    <SLM:command>database</SLM:command>
                </SLM:component>

                <SLM:module name="services">
                    <SLM:member>database*</SLM:member>
                </SLM:module>
            </SLM:system>
            """;

        var exception = Assert.Throws<FormatException>(
            () => Parse(xml)
        );

        Assert.Contains(
            "not supported",
            exception.Message
        );
    }

    [Fact]
    public void Parse_UnknownComponentElement_ThrowsFormatException()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="database">
                    <SLM:command>database</SLM:command>
                    <SLM:unknown>value</SLM:unknown>
                </SLM:component>
            </SLM:system>
            """;

        var exception = Assert.Throws<FormatException>(
            () => Parse(xml)
        );

        Assert.Contains(
            "unsupported element",
            exception.Message
        );
    }

    [Fact]
    public void Parse_EmptyDependency_ThrowsFormatException()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="backend">
                    <SLM:command>backend</SLM:command>
                    <SLM:depend />
                </SLM:component>
            </SLM:system>
            """;

        var exception = Assert.Throws<FormatException>(
            () => Parse(xml)
        );

        Assert.Contains(
            "empty dependency reference",
            exception.Message
        );
    }

    [Fact]
    public void Parse_KnownUnmodeledFields_PreservesGraph()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="database">
                    <SLM:command>svcsim</SLM:command>
                    <SLM:args>database 1500</SLM:args>
                    <SLM:user>qnxuser</SLM:user>
                    <SLM:stdout iomode="w">
                        /tmp/database.jsonl
                    </SLM:stdout>
                    <SLM:waitfor wait="exits">0</SLM:waitfor>
                </SLM:component>

                <SLM:component name="backend">
                    <SLM:command>svcsim</SLM:command>
                    <SLM:depend>database</SLM:depend>
                </SLM:component>
            </SLM:system>
            """;

        var configuration = Parse(xml);

        Assert.Equal(2, configuration.Components.Count);

        var database = configuration.Components[0];
        var backend = configuration.Components[1];

        Assert.Equal("database", database.Name);
        Assert.Equal("exits", database.WaitFor?.Mode);

        var dependency = Assert.Single(backend.Dependencies);

        Assert.Equal(
            "database",
            dependency.ComponentName
        );
    }

    private SlmConfiguration Parse(string content)
    {
        var filePath = Path.Combine(
            Path.GetTempPath(),
            $"slmscope-validation-{Guid.NewGuid():N}.xml"
        );

        try
        {
            File.WriteAllText(filePath, content);

            return _parser.Parse(filePath);
        }
        finally
        {
            File.Delete(filePath);
        }
    }
}