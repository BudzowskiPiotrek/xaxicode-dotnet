using XAXICode.Application.Context;
using XAXICode.Infrastructure.Context;

namespace XAXICode.Tests.Context;

public class ContextBudgetOptionsValidatorTests
{
    private readonly ContextBudgetOptionsValidator _validator = new();

    [Fact]
    public void Validate_DefaultOptions_Succeeds()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new ContextBudgetOptions();

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = _validator.Validate(null, options);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(ContextBudgetOptionsValidator.MinMaxContextTokens - 1)]
    [InlineData(ContextBudgetOptionsValidator.MaxMaxContextTokens + 1)]
    public void Validate_OutOfRangeMaxContextTokens_Fails(int maxContextTokens)
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new ContextBudgetOptions { MaxContextTokens = maxContextTokens };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = _validator.Validate(null, options);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("MaxContextTokens"));
    }

    [Fact]
    public void Validate_ReserveOutputTokensOutOfRange_Fails()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new ContextBudgetOptions();

        //---------------------------------------------------------------------------------------------------------------- Act
        var negative = _validator.Validate(null, new ContextBudgetOptions
        {
            MaxContextTokens = options.MaxContextTokens,
            ReserveOutputTokens = -1
        });
        var tooHigh = _validator.Validate(null, new ContextBudgetOptions
        {
            MaxContextTokens = options.MaxContextTokens,
            ReserveOutputTokens = options.MaxContextTokens
        });

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(negative.Failed);
        Assert.Contains(negative.Failures, failure => failure.Contains("ReserveOutputTokens"));
        Assert.True(tooHigh.Failed);
        Assert.Contains(tooHigh.Failures, failure => failure.Contains("ReserveOutputTokens"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ContextBudgetOptionsValidator.MaxToolResultChars + 1)]
    public void Validate_OutOfRangeMaxToolResultChars_Fails(int maxToolResultChars)
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new ContextBudgetOptions { MaxToolResultChars = maxToolResultChars };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = _validator.Validate(null, options);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("MaxToolResultChars"));
    }
}
