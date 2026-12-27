using Microsoft.Extensions.Options;
using XAXICode.Application.Tools;

namespace XAXICode.Infrastructure.Tools;

public sealed class ToolsOptionsValidator : IValidateOptions<ToolsOptions>
{
    public ValidateOptionsResult Validate(string? name, ToolsOptions options)
    {
        var failures = new List<string>();
        var workspaceRoot = options.WorkspaceRoot;

        if (string.IsNullOrWhiteSpace(workspaceRoot))
        {
            failures.Add("Tools:WorkspaceRoot cannot be empty.");
        }
        else
        {
            try
            {
                var fullPath = Path.GetFullPath(workspaceRoot.Trim());

                if (!Directory.Exists(fullPath))
                {
                    failures.Add($"Tools:WorkspaceRoot directory '{workspaceRoot}' does not exist.");
                }
            }
            catch (Exception exception) when (
                exception is ArgumentException or
                    NotSupportedException or
                    PathTooLongException or
                    System.Security.SecurityException)
            {
                failures.Add($"Tools:WorkspaceRoot '{workspaceRoot}' is not a valid path.");
            }
        }

        var enabledTools = options.Enabled ?? [];
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var toolName in enabledTools)
        {
            if (string.IsNullOrWhiteSpace(toolName))
            {
                failures.Add("Tools:Enabled cannot contain empty tool names.");
                continue;
            }

            if (!string.Equals(toolName, toolName.Trim(), StringComparison.Ordinal))
            {
                failures.Add($"Tools:Enabled tool name '{toolName}' cannot contain leading or trailing whitespace.");
                continue;
            }

            if (!seen.Add(toolName))
            {
                failures.Add($"Tools:Enabled contains duplicate tool name '{toolName}'.");
            }
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
