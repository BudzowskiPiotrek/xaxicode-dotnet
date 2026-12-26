using XAXICode.Application.Agent;
using Microsoft.Extensions.Options;

namespace XAXICode.Infrastructure.Agent;

public sealed class AgentOrchestratorOptionsValidator : IValidateOptions<AgentOrchestratorOptions>
{
    public const int MinIterations = 1;
    public const int MaxIterations = 20;

    public ValidateOptionsResult Validate(string? name, AgentOrchestratorOptions options)
    {
        if (options.MaxIterations is < MinIterations or > MaxIterations)
        {
            return ValidateOptionsResult.Fail(
                $"AgentOrchestrator:MaxIterations must be between {MinIterations} and {MaxIterations}.");
        }

        return ValidateOptionsResult.Success;
    }
}
