using System.Text.Json;

namespace XAXICode.Application.Tools.Implementations;

internal static class WorkspaceToolHelper
{
    #region Methods
    public static string NormalizeRoot(string workspaceRoot)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot))
        {
            throw new ArgumentException("Workspace root cannot be empty.", nameof(workspaceRoot));
        }

        var fullPath = Path.GetFullPath(workspaceRoot.Trim());

        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"Workspace root '{fullPath}' does not exist.");
        }

        return Path.TrimEndingDirectorySeparator(fullPath);
    }

    public static JsonElement ParseArguments(string argumentsJson)
    {
        var json = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;

        try
        {
            using var document = JsonDocument.Parse(json);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Tool arguments must be a JSON object.");
            }

            return document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            throw new ArgumentException(
                "Tool arguments are not valid JSON.",
                nameof(argumentsJson),
                exception);
        }
    }

    public static string GetRequiredString(JsonElement arguments, string propertyName)
    {
        var value = GetOptionalString(arguments, propertyName);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                $"Tool arguments must include a non-empty string '{propertyName}'.");
        }

        return value;
    }

    public static string? GetOptionalString(JsonElement arguments, string propertyName)
    {
        if (!arguments.TryGetProperty(propertyName, out var value) ||
            value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"Tool argument '{propertyName}' must be a string.");
        }

        return value.GetString();
    }

    public static int? GetOptionalInt32(JsonElement arguments, string propertyName)
    {
        if (!arguments.TryGetProperty(propertyName, out var value) ||
            value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new ArgumentException(
                $"Tool argument '{propertyName}' must be a 32-bit integer.");
        }

        return result;
    }

    public static bool? GetOptionalBoolean(JsonElement arguments, string propertyName)
    {
        if (!arguments.TryGetProperty(propertyName, out var value) ||
            value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new ArgumentException($"Tool argument '{propertyName}' must be a boolean.");
        }

        return value.GetBoolean();
    }

    public static string ResolvePath(string workspaceRoot, string? path)
    {
        var relativePath = string.IsNullOrWhiteSpace(path) ? "." : path.Trim();
        var fullPath = Path.GetFullPath(Path.Combine(workspaceRoot, relativePath));

        if (!IsInsideRoot(workspaceRoot, fullPath))
        {
            throw new ArgumentException("Path must be inside the workspace root.", nameof(path));
        }

        return fullPath;
    }

    public static string ToWorkspacePath(string workspaceRoot, string fullPath)
    {
        var relativePath = Path.GetRelativePath(workspaceRoot, fullPath);

        return relativePath == "."
            ? "."
            : relativePath.Replace('\\', '/');
    }
    #endregion

    #region Private Methods
    private static bool IsInsideRoot(string workspaceRoot, string fullPath)
    {
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (string.Equals(fullPath, workspaceRoot, comparison))
        {
            return true;
        }

        var prefix = Path.EndsInDirectorySeparator(workspaceRoot)
            ? workspaceRoot
            : workspaceRoot + Path.DirectorySeparatorChar;

        if (fullPath.StartsWith(prefix, comparison))
        {
            return true;
        }

        return Path.AltDirectorySeparatorChar != Path.DirectorySeparatorChar &&
               fullPath.StartsWith(workspaceRoot + Path.AltDirectorySeparatorChar, comparison);
    }
    #endregion
}
