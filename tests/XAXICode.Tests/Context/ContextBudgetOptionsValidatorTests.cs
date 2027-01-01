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
    [InlineData(0)]
    [InlineData(255)]
    [InlineData(2_000_001)]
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

    [Theory]
    [InlineData(-1)]
    [InlineData(1000)]
    public void Validate_OutOfRangeReserveOutputTokens_Fails(int reserveOutputTokens)
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var options = new ContextBudgetOptions
        {
            MaxContextTokens = 1000,
            ReserveOutputTokens = reserveOutputTokens
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = _validator.Validate(null, options);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, failure => failure.Contains("ReserveOutputTokens"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_001)]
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
