using System.Xml;
using SlmScope.Core.Parsing;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class SlmConfigurationParserTests
{
    private readonly SlmConfigurationParser _parser = new();

    [Fact]
    public void Parse_QnxConfiguration_ReadsComponentsAndDependencies()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="database">
                    <SLM:command>/example/database</SLM:command>
                    <SLM:waitfor wait="pathname" polltime="100">
                        /tmp/database.ready
                    </SLM:waitfor>
                </SLM:component>

                <SLM:component name="backend">
                    <SLM:command>/example/backend</SLM:command>
                    <SLM:depend state="stateless">
                        database
                    </SLM:depend>
                    <SLM:repair>restart</SLM:repair>
                </SLM:component>
            </SLM:system>
            """;

        var filePath = CreateTemporaryFile(xml);

        try
        {
            var configuration = _parser.Parse(filePath);

            Assert.Equal(2, configuration.Components.Count);

            var database = configuration.Components[0];

            Assert.Equal("database", database.Name);
            Assert.Equal("/example/database", database.Command);

            Assert.NotNull(database.WaitFor);
            Assert.Equal("pathname", database.WaitFor.Mode);
            Assert.Equal("/tmp/database.ready", database.WaitFor.Value);
            Assert.Equal("100", database.WaitFor.PollTime);

            var backend = configuration.Components[1];

            Assert.Equal("backend", backend.Name);
            Assert.Equal("restart", backend.RepairMode);

            var dependency = Assert.Single(backend.Dependencies);

            Assert.Equal("database", dependency.ComponentName);
            Assert.Equal("stateless", dependency.State);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void Parse_EmptyWaitElement_PreservesRawMode()
    {
        const string xml = """
            <SLM:system>
                <SLM:component name="initializer">
                    <SLM:command>/example/init</SLM:command>
                    <SLM:waitfor wait="exit" />
                </SLM:component>
            </SLM:system>
            """;

        var filePath = CreateTemporaryFile(xml);

        try
        {
            var configuration = _parser.Parse(filePath);

            var component = Assert.Single(
                configuration.Components
            );

            Assert.NotNull(component.WaitFor);
            Assert.Equal("exit", component.WaitFor.Mode);
            Assert.Equal(string.Empty, component.WaitFor.Value);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void Parse_UnsupportedDtd_ThrowsXmlException()
    {
        const string xml = """
            <!DOCTYPE system>
            <system />
            """;

        var filePath = CreateTemporaryFile(xml);

        try
        {
            Assert.Throws<XmlException>(
                () => _parser.Parse(filePath)
            );
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    private static string CreateTemporaryFile(string content)
    {
        var filePath = Path.Combine(
            Path.GetTempPath(),
            $"slmscope-{Guid.NewGuid():N}.xml"
        );

        File.WriteAllText(filePath, content);

        return filePath;
    }
}