namespace XAXICode.Application.Context;

public sealed class ContextBudgetOptions
{
    public const string SectionName = "Context";

    public int MaxContextTokens { get; set; } = 24_000;

    public int ReserveOutputTokens { get; set; } = 1_500;

    public int MaxToolResultChars { get; set; } = 8_000;
}
