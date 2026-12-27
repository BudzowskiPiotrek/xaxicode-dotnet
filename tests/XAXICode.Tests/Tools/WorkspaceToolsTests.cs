using System.Text.Json;
using XAXICode.Application.Tools;
using XAXICode.Application.Tools.Implementations;

namespace XAXICode.Tests.Tools;

public class WorkspaceToolsTests : IDisposable
{
    private readonly string _workspace = Path.Combine(
        Path.GetTempPath(),
        $"xaxi-tools-{Guid.NewGuid():N}");

    public WorkspaceToolsTests()
    {
        Directory.CreateDirectory(_workspace);
    }

    [Fact]
    public async Task ListDirectoryTool_ReturnsWorkspaceEntries()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        Directory.CreateDirectory(Path.Combine(_workspace, "src"));
        File.WriteAllText(Path.Combine(_workspace, "README.md"), "hello");
        var tool = new ListDirectoryTool(new ToolsOptions { WorkspaceRoot = _workspace });

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await tool.ExecuteAsync("{}");

        //---------------------------------------------------------------------------------------------------------------- Assert
        using var content = JsonDocument.Parse(result.Content);
        Assert.Equal(".", content.RootElement.GetProperty("path").GetString());
        var entries = content.RootElement.GetProperty("entries").EnumerateArray().ToList();
        Assert.Collection(entries,
            entry =>
            {
                Assert.Equal("src", entry.GetProperty("name").GetString());
                Assert.Equal("directory", entry.GetProperty("type").GetString());
            },
            entry =>
            {
                Assert.Equal("README.md", entry.GetProperty("name").GetString());
                Assert.Equal("file", entry.GetProperty("type").GetString());
            });
    }

    [Fact]
    public async Task ReadFileTool_ReturnsRequestedLineRange()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        File.WriteAllText(Path.Combine(_workspace, "notes.txt"), "one\ntwo\nthree");
        var tool = new ReadFileTool(new ToolsOptions { WorkspaceRoot = _workspace });

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await tool.ExecuteAsync("""{"path":"notes.txt","startLine":2,"endLine":2}""");

        //---------------------------------------------------------------------------------------------------------------- Assert
        using var content = JsonDocument.Parse(result.Content);
        Assert.Equal("notes.txt", content.RootElement.GetProperty("path").GetString());
        Assert.Equal(2, content.RootElement.GetProperty("startLine").GetInt32());
        Assert.Equal(2, content.RootElement.GetProperty("endLine").GetInt32());
        Assert.Equal(3, content.RootElement.GetProperty("totalLines").GetInt32());
        Assert.Equal("two", content.RootElement.GetProperty("content").GetString());
    }

    [Fact]
    public async Task SearchFilesTool_ReturnsMatchingLine()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        File.WriteAllText(Path.Combine(_workspace, "notes.txt"), "alpha\nneedle\nomega");
        var tool = new SearchFilesTool(new ToolsOptions { WorkspaceRoot = _workspace });

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await tool.ExecuteAsync("""{"pattern":"needle"}""");

        //---------------------------------------------------------------------------------------------------------------- Assert
        using var content = JsonDocument.Parse(result.Content);
        var match = Assert.Single(content.RootElement.GetProperty("matches").EnumerateArray());
        Assert.Equal("notes.txt", match.GetProperty("path").GetString());
        Assert.Equal(2, match.GetProperty("line").GetInt32());
        Assert.Equal("needle", match.GetProperty("text").GetString());
        Assert.False(content.RootElement.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task GetFileInfoTool_ReturnsFileMetadata()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        File.WriteAllText(Path.Combine(_workspace, "notes.txt"), "hola");
        var tool = new GetFileInfoTool(new ToolsOptions { WorkspaceRoot = _workspace });

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await tool.ExecuteAsync("""{"path":"notes.txt"}""");

        //---------------------------------------------------------------------------------------------------------------- Assert
        using var content = JsonDocument.Parse(result.Content);
        Assert.Equal("notes.txt", content.RootElement.GetProperty("path").GetString());
        Assert.Equal("notes.txt", content.RootElement.GetProperty("name").GetString());
        Assert.Equal(".txt", content.RootElement.GetProperty("extension").GetString());
        Assert.False(content.RootElement.GetProperty("isDirectory").GetBoolean());
        Assert.Equal(4L, content.RootElement.GetProperty("sizeBytes").GetInt64());
    }

    public void Dispose()
    {
        if (Directory.Exists(_workspace))
        {
            Directory.Delete(_workspace, recursive: true);
        }
    }
}
