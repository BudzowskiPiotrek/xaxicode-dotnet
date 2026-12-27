namespace XAXICode.Application.Agent;

public sealed class AgentOrchestratorOptions
{
    public const string SectionName = "AgentOrchestrator";

    public int MaxIterations { get; set; } = 10;
}
