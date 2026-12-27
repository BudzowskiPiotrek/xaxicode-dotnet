using System.IO.Enumeration;
using System.Text.Json;
using System.Text.RegularExpressions;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class SearchFilesTool : IAssistantTool
{
    #region Fields
    private const int MaxResults = 100;
    private const int MaxLineLength = 500;
    private const int BinaryCheckBytes = 8192;
    private const long MaxFileBytes = 1_000_000;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin",
        "obj",
        ".git",
        ".vs"
    };

    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "pattern": {
              "type": "string",
              "description": "Regular expression to search for."
            },
            "path": {
              "type": "string",
              "description": "Optional relative file or directory path inside the workspace. Defaults to the workspace root."
            },
            "filePattern": {
              "type": "string",
              "description": "Optional file name glob such as *.cs. Defaults to *."
            },
            "caseSensitive": {
              "type": "boolean",
              "description": "Whether matching is case-sensitive. Defaults to false."
            }
          },
          "required": ["pattern"]
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public SearchFilesTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "search_files", """
        Searches for text, class names, methods, symbols or references inside files in the configured workspace.
        Supports regular expressions and file filters. The workspace root is already configured, do not ask the user for its path.
        """,
        ParametersJsonSchema);
    #endregion

    #region Methods
    public Task<ToolResultDto> ExecuteAsync(
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var arguments = WorkspaceToolHelper.ParseArguments(argumentsJson);
        var pattern = WorkspaceToolHelper.GetRequiredString(arguments, "pattern");
        var requestedPath = WorkspaceToolHelper.GetOptionalString(arguments, "path");
        var filePattern = WorkspaceToolHelper.GetOptionalString(arguments, "filePattern") ?? "*";
        var caseSensitive = WorkspaceToolHelper.GetOptionalBoolean(arguments, "caseSensitive") ?? false;

        if (string.IsNullOrWhiteSpace(filePattern))
        {
            throw new ArgumentException("Tool argument 'filePattern' cannot be empty.");
        }

        Regex regex;

        try
        {
            var options = RegexOptions.CultureInvariant;

            if (!caseSensitive)
            {
                options |= RegexOptions.IgnoreCase;
            }

            regex = new Regex(pattern, options, RegexTimeout);
        }
        catch (ArgumentException exception)
        {
            throw new ArgumentException(
                $"Invalid regular expression pattern: {exception.Message}",
                nameof(argumentsJson),
                exception);
        }

        var targetPath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, requestedPath);
        IEnumerable<string> files;

        if (File.Exists(targetPath))
        {
            files = [targetPath];
        }
        else if (Directory.Exists(targetPath))
        {
            files = EnumerateFiles(targetPath);
        }
        else
        {
            throw new FileNotFoundException(
                $"Path '{requestedPath ?? "."}' was not found.",
                targetPath);
        }

        var normalizedFilePattern = filePattern.Trim();
        var matches = new List<SearchMatch>();
        var truncated = false;

        foreach (var filePath in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fileName = Path.GetFileName(filePath);

            if (!FileSystemName.MatchesSimpleExpression(
                    normalizedFilePattern,
                    fileName,
                    ignoreCase: true))
            {
                continue;
            }

            var fileInfo = new FileInfo(filePath);

            if (fileInfo.Length > MaxFileBytes || !IsTextFile(filePath, cancellationToken))
            {
                continue;
            }

            var workspacePath = WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, filePath);
            var lineNumber = 0;

            try
            {
                foreach (var line in File.ReadLines(filePath))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    lineNumber++;

                    if (!regex.IsMatch(line))
                    {
                        continue;
                    }

                    var text = line.Length > MaxLineLength
                        ? line[..MaxLineLength]
                        : line;

                    matches.Add(new SearchMatch(workspacePath, lineNumber, text));

                    if (matches.Count >= MaxResults)
                    {
                        truncated = true;
                        break;
                    }
                }
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            catch (RegexMatchTimeoutException)
            {
                throw new InvalidOperationException("The search pattern timed out.");
            }

            if (truncated)
            {
                break;
            }
        }

        var result = new
        {
            matches,
            truncated
        };

        return Task.FromResult(new ToolResultDto(JsonSerializer.Serialize(result)));
    }
    #endregion

    #region Private Methods
    private static IEnumerable<string> EnumerateFiles(string directoryPath)
    {
        var pending = new Stack<string>();
        pending.Push(directoryPath);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            string[] files;

            try
            {
                files = Directory.GetFiles(current);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            string[] directories;

            try
            {
                directories = Directory.GetDirectories(current);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var directory in directories)
            {
                if (IgnoredDirectories.Contains(Path.GetFileName(directory)))
                {
                    continue;
                }

                try
                {
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                }
                catch (IOException)
                {
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }

                pending.Push(directory);
            }
        }
    }

    private static bool IsTextFile(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);

            Span<byte> buffer = stackalloc byte[BinaryCheckBytes];
            var read = stream.Read(buffer);

            for (var index = 0; index < read; index++)
            {
                if (buffer[index] == 0)
                {
                    return false;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
    #endregion

    #region Nested Types
    private sealed record SearchMatch(string path, int line, string text);
    #endregion
}
