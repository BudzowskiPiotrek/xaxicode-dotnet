namespace XAXICode.Application.Tools;

public sealed class ToolsOptions
{
    public const string SectionName = "Tools";

    public string[] Enabled { get; set; } = [];

    public string WorkspaceRoot { get; set; } = ".";
}
