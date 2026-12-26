using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Tests.Tools;

public class AssistantToolRegistryTests
{
    [Fact]
    public void GetAvailableTools_ReturnsOnlyEnabledTools()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var ragSearch = new StubTool("rag_search");
        var other = new StubTool("other");
        var registry = new AssistantToolRegistry([ragSearch, other], new ToolsOptions { Enabled = ["rag_search"] });

        //---------------------------------------------------------------------------------------------------------------- Act and Assert
        var definition = Assert.Single(registry.GetAvailableTools());
        Assert.Equal("rag_search", definition.Name);
        Assert.Same(ragSearch, registry.Find("rag_search"));
        Assert.Null(registry.Find("other"));
    }

    [Fact]
    public void GetAvailableTools_WithEmptyEnabledList_ReturnsNoTools()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var registry = new AssistantToolRegistry([new StubTool("rag_search")], new ToolsOptions());

        //---------------------------------------------------------------------------------------------------------------- Act and Assert
        Assert.Empty(registry.GetAvailableTools());
        Assert.Null(registry.Find("rag_search"));
    }

    private sealed class StubTool : IAssistantTool
    {
        public StubTool(string name)
        {
            Definition = new LlmToolDto(name, "Stub tool.", """{"type":"object"}""");
        }

        public LlmToolDto Definition { get; }

        public Task<ToolResultDto> ExecuteAsync(string argumentsJson, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}
