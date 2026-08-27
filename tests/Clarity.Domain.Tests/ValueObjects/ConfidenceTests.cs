using Clarity.Domain.ValueObjects;
using Xunit;

namespace Clarity.Domain.Tests.ValueObjects;

public sealed class ConfidenceTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    public void Constructor_ValueWithinRange_Succeeds(double value)
    {
        var confidence = new Confidence((decimal)value);

        Assert.Equal((decimal)value, confidence.Value);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Constructor_ValueOutsideRange_ThrowsArgumentOutOfRangeException(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Confidence((decimal)value));
    }
}
