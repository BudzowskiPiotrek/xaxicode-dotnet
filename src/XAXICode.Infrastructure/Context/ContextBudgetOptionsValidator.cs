using Microsoft.Extensions.Options;
using XAXICode.Application.Context;

namespace XAXICode.Infrastructure.Context;

public sealed class ContextBudgetOptionsValidator : IValidateOptions<ContextBudgetOptions>
{
    public const int MinMaxContextTokens = 256;
    public const int MaxMaxContextTokens = 2_000_000;
    public const int MaxToolResultChars = 1_000_000;

    public ValidateOptionsResult Validate(string? name, ContextBudgetOptions options)
    {
        var failures = new List<string>();

        if (options.MaxContextTokens is < MinMaxContextTokens or > MaxMaxContextTokens)
        {
            failures.Add($"Context:MaxContextTokens must be between {MinMaxContextTokens} and {MaxMaxContextTokens}.");
        }

        if (options.ReserveOutputTokens < 0 || options.ReserveOutputTokens >= options.MaxContextTokens)
        {
            failures.Add("Context:ReserveOutputTokens must be zero or greater and less than Context:MaxContextTokens.");
        }

        if (options.MaxToolResultChars is < 1 or > MaxToolResultChars)
        {
            failures.Add($"Context:MaxToolResultChars must be between 1 and {MaxToolResultChars}.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
