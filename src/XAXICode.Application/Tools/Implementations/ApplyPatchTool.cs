using System.Text.Json;
using System.Text.RegularExpressions;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class ApplyPatchTool : IAssistantTool
{
    #region Fields
    private static readonly Regex HunkHeaderRegex =
        new(@"^@@ -(?<oldStart>\d+)(?:,(?<oldCount>\d+))? \+(?<newStart>\d+)(?:,(?<newCount>\d+))? @@",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "patch": {
              "type": "string",
              "description": "Unified diff patch text describing changes to one or more workspace files."
            }
          },
          "required": ["patch"]
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public ApplyPatchTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "apply_patch", """
        Applies a unified diff to one or more files. Hunk header counts must match the hunk. Create a file with --- /dev/null and delete one with +++ /dev/null.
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
        var patchText = WorkspaceToolHelper.GetRequiredString(arguments, "patch");
        var filePatches = ParsePatch(patchText);

        if (filePatches.Count == 0)
        {
            throw new ArgumentException("Patch does not contain any file changes.", nameof(argumentsJson));
        }

        var results = new List<PatchFileResult>();

        foreach (var filePatch in filePatches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(ApplyFilePatch(filePatch));
        }

        return Task.FromResult(new ToolResultDto(JsonSerializer.Serialize(new { files = results })));
    }
    #endregion

    #region Private Methods
    private static List<FilePatch> ParsePatch(string patchText)
    {
        var lines = patchText
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n');
        var filePatches = new List<FilePatch>();
        var index = 0;

        while (index < lines.Length)
        {
            if (!lines[index].StartsWith("--- ", StringComparison.Ordinal) ||
                index + 1 >= lines.Length ||
                !lines[index + 1].StartsWith("+++ ", StringComparison.Ordinal))
            {
                index++;
                continue;
            }

            var oldPath = ParseHeaderPath(lines[index][4..]);
            var newPath = ParseHeaderPath(lines[index + 1][4..]);
            index += 2;

            var hunks = new List<Hunk>();

            while (index < lines.Length)
            {
                var line = lines[index];

                if (line.StartsWith("@@ ", StringComparison.Ordinal))
                {
                    hunks.Add(ParseHunk(lines, ref index));
                    continue;
                }

                if (line.StartsWith("diff --git ", StringComparison.Ordinal))
                {
                    break;
                }

                if (line.StartsWith("--- ", StringComparison.Ordinal) &&
                    index + 1 < lines.Length &&
                    lines[index + 1].StartsWith("+++ ", StringComparison.Ordinal))
                {
                    break;
                }

                index++;
            }

            filePatches.Add(new FilePatch(oldPath, newPath, hunks));
        }

        return filePatches;
    }

    private static Hunk ParseHunk(string[] lines, ref int index)
    {
        var header = lines[index];
        var match = HunkHeaderRegex.Match(header);

        if (!match.Success)
        {
            throw new ArgumentException($"Invalid unified diff hunk header: '{header}'.");
        }

        var oldStart = int.Parse(match.Groups["oldStart"].Value);
        var oldCount = match.Groups["oldCount"].Success
            ? int.Parse(match.Groups["oldCount"].Value)
            : 1;
        var newStart = int.Parse(match.Groups["newStart"].Value);
        var newCount = match.Groups["newCount"].Success
            ? int.Parse(match.Groups["newCount"].Value)
            : 1;
        index++;

        var hunkLines = new List<HunkLine>();
        var oldSeen = 0;
        var newSeen = 0;
        var hasNoNewlineMarker = false;

        while (index < lines.Length && (oldSeen < oldCount || newSeen < newCount))
        {
            var line = lines[index];

            if (line.StartsWith("\\", StringComparison.Ordinal))
            {
                hasNoNewlineMarker = true;
                index++;
                continue;
            }

            if (line.Length == 0)
            {
                throw new ArgumentException("Unified diff hunk is incomplete.");
            }

            var prefix = line[0];

            switch (prefix)
            {
                case ' ':
                    oldSeen++;
                    newSeen++;
                    hunkLines.Add(new HunkLine(prefix, line[1..]));
                    break;
                case '-':
                    oldSeen++;
                    hunkLines.Add(new HunkLine(prefix, line[1..]));
                    break;
                case '+':
                    newSeen++;
                    hunkLines.Add(new HunkLine(prefix, line[1..]));
                    break;
                default:
                    throw new ArgumentException($"Invalid unified diff hunk line: '{line}'.");
            }

            if (oldSeen > oldCount || newSeen > newCount)
            {
                throw new ArgumentException("Unified diff hunk line counts do not match its header.");
            }

            index++;
        }

        if (oldSeen != oldCount || newSeen != newCount)
        {
            throw new ArgumentException("Unified diff hunk is incomplete.");
        }

        while (index < lines.Length && lines[index].StartsWith("\\", StringComparison.Ordinal))
        {
            hasNoNewlineMarker = true;
            index++;
        }

        return new Hunk(oldStart, oldCount, newStart, newCount, hunkLines, hasNoNewlineMarker);
    }

    private static string? ParseHeaderPath(string header)
    {
        var value = header.Trim();

        if (value.Length == 0)
        {
            return null;
        }

        var tabIndex = value.IndexOf('\t');

        if (tabIndex >= 0)
        {
            value = value[..tabIndex].Trim();
        }

        if (string.Equals(value, "/dev/null", StringComparison.Ordinal))
        {
            return null;
        }

        if (value.StartsWith("a/", StringComparison.Ordinal) ||
            value.StartsWith("b/", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        return value;
    }

    private PatchFileResult ApplyFilePatch(FilePatch filePatch)
    {
        if (filePatch.OldPath is null)
        {
            if (filePatch.NewPath is null)
            {
                throw new ArgumentException("Patch cannot have /dev/null for both old and new paths.");
            }

            var createdFilePath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, filePatch.NewPath);

            if (File.Exists(createdFilePath))
            {
                throw new InvalidOperationException(
                    $"Cannot create file '{filePatch.NewPath}' because it already exists.");
            }

            var lines = new List<string>();
            var counts = ApplyHunks(lines, filePatch.Hunks);
            var content = BuildContent(lines, !filePatch.Hunks.Any(hunk => hunk.HasNoNewlineMarker));
            var parentDirectory = Path.GetDirectoryName(createdFilePath);

            if (!string.IsNullOrEmpty(parentDirectory))
            {
                Directory.CreateDirectory(parentDirectory);
            }

            File.WriteAllText(createdFilePath, content);

            return new PatchFileResult(
                WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, createdFilePath),
                "created",
                counts.Added,
                counts.Removed);
        }

        var oldFilePath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, filePatch.OldPath);

        if (!File.Exists(oldFilePath))
        {
            throw new FileNotFoundException(
                $"File '{filePatch.OldPath}' was not found.",
                oldFilePath);
        }

        var existingContent = File.ReadAllText(oldFilePath);
        var newline = existingContent.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var existingLines = SplitContent(existingContent, out var endsWithNewline);
        var hunkCounts = ApplyHunks(existingLines, filePatch.Hunks);

        if (filePatch.NewPath is null)
        {
            if (existingLines.Count != 0)
            {
                throw new InvalidOperationException(
                    $"Delete patch for '{filePatch.OldPath}' does not remove all file content.");
            }

            File.Delete(oldFilePath);

            return new PatchFileResult(
                WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, oldFilePath),
                "deleted",
                hunkCounts.Added,
                hunkCounts.Removed);
        }

        var newFilePath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, filePatch.NewPath);

        if (!string.Equals(oldFilePath, newFilePath, StringComparison.Ordinal) &&
            File.Exists(newFilePath))
        {
            throw new InvalidOperationException(
                $"Cannot move '{filePatch.OldPath}' to '{filePatch.NewPath}' because the target already exists.");
        }

        var finalEndsWithNewline = filePatch.Hunks.Any(hunk => hunk.HasNoNewlineMarker)
            ? false
            : endsWithNewline;
        var updatedContent = BuildContent(existingLines, finalEndsWithNewline, newline);
        var targetDirectory = Path.GetDirectoryName(newFilePath);

        if (!string.IsNullOrEmpty(targetDirectory))
        {
            Directory.CreateDirectory(targetDirectory);
        }

        File.WriteAllText(newFilePath, updatedContent);

        if (!string.Equals(oldFilePath, newFilePath, StringComparison.Ordinal))
        {
            File.Delete(oldFilePath);
        }

        return new PatchFileResult(
            WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, newFilePath),
            oldFilePath == newFilePath ? "modified" : "moved",
            hunkCounts.Added,
            hunkCounts.Removed);
    }

    private static HunkCounts ApplyHunks(List<string> lines, List<Hunk> hunks)
    {
        var lineDelta = 0;
        var added = 0;
        var removed = 0;

        foreach (var hunk in hunks)
        {
            var oldLines = hunk.Lines
                .Where(line => line.Prefix != '+')
                .Select(line => line.Text)
                .ToList();
            var newLines = hunk.Lines
                .Where(line => line.Prefix != '-')
                .Select(line => line.Text)
                .ToList();

            if (oldLines.Count != hunk.OldCount || newLines.Count != hunk.NewCount)
            {
                throw new ArgumentException("Unified diff hunk line counts do not match its header.");
            }

            var expectedIndex = hunk.OldCount == 0
                ? hunk.OldStart + lineDelta
                : hunk.OldStart - 1 + lineDelta;
            expectedIndex = Math.Clamp(expectedIndex, 0, lines.Count);

            var matchIndex = FindMatchIndex(lines, oldLines, expectedIndex);

            if (matchIndex < 0)
            {
                throw new InvalidOperationException(
                    $"Patch hunk at line {hunk.OldStart} does not match the target file.");
            }

            if (oldLines.Count > 0)
            {
                lines.RemoveRange(matchIndex, oldLines.Count);
            }

            lines.InsertRange(matchIndex, newLines);
            lineDelta += matchIndex - expectedIndex + newLines.Count - oldLines.Count;
            added += hunk.Lines.Count(line => line.Prefix == '+');
            removed += hunk.Lines.Count(line => line.Prefix == '-');
        }

        return new HunkCounts(added, removed);
    }

    private static int FindMatchIndex(List<string> lines, List<string> oldLines, int expectedIndex)
    {
        if (oldLines.Count == 0)
        {
            return expectedIndex;
        }

        var maxOffset = Math.Max(lines.Count, oldLines.Count);

        for (var offset = 0; offset <= maxOffset; offset++)
        {
            var lower = expectedIndex - offset;
            var upper = expectedIndex + offset;

            if (lower >= 0 && MatchesAt(lines, oldLines, lower))
            {
                return lower;
            }

            if (offset > 0 && upper + oldLines.Count <= lines.Count && MatchesAt(lines, oldLines, upper))
            {
                return upper;
            }
        }

        return -1;
    }

    private static bool MatchesAt(List<string> lines, List<string> oldLines, int index)
    {
        if (index < 0 || index + oldLines.Count > lines.Count)
        {
            return false;
        }

        for (var offset = 0; offset < oldLines.Count; offset++)
        {
            if (!string.Equals(lines[index + offset], oldLines[offset], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static List<string> SplitContent(string content, out bool endsWithNewline)
    {
        var normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');
        endsWithNewline = normalized.EndsWith('\n');

        if (normalized.Length == 0)
        {
            return [];
        }

        var lines = normalized.Split('\n').ToList();

        if (endsWithNewline && lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    private static string BuildContent(List<string> lines, bool endsWithNewline, string newline = "\n")
    {
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        var content = string.Join(newline, lines);

        return endsWithNewline ? content + newline : content;
    }
    #endregion

    #region Nested Types
    private sealed record HunkLine(char Prefix, string Text);

    private sealed record Hunk(
        int OldStart,
        int OldCount,
        int NewStart,
        int NewCount,
        List<HunkLine> Lines,
        bool HasNoNewlineMarker);

    private sealed record FilePatch(
        string? OldPath,
        string? NewPath,
        List<Hunk> Hunks);

    private sealed record HunkCounts(int Added, int Removed);

    private sealed record PatchFileResult(
        string Path,
        string Action,
        int AddedLines,
        int RemovedLines);
    #endregion
}
