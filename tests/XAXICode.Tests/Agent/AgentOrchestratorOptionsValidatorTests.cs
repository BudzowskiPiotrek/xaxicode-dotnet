using XAXICode.Application.Agent;
using XAXICode.Infrastructure.Agent;

namespace XAXICode.Tests.Agent;

public class AgentOrchestratorOptionsValidatorTests
{
    private readonly AgentOrchestratorOptionsValidator _validator = new();

    [Theory]
    [InlineData(AgentOrchestratorOptionsValidator.MinIterations)]
    [InlineData(4)]
    [InlineData(AgentOrchestratorOptionsValidator.MaxIterations)]
    public void Validate_ValidMaxIterations_Succeeds(int maxIterations)
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new AgentOrchestratorOptions { MaxIterations = maxIterations };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = _validator.Validate(null, options);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(AgentOrchestratorOptionsValidator.MaxIterations + 1)]
    public void Validate_OutOfRangeMaxIterations_Fails(int maxIterations)
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new AgentOrchestratorOptions { MaxIterations = maxIterations };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = _validator.Validate(null, options);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("MaxIterations"));
    }
}
