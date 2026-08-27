using Clarity.Domain.ValueObjects;
using Xunit;

namespace Clarity.Domain.Tests.ValueObjects;

public sealed class EngineVersionTests
{
    [Fact]
    public void Constructor_NonNegativeComponents_Succeeds()
    {
        var version = new EngineVersion(1, 2, 3);

        Assert.Equal(1, version.Major);
        Assert.Equal(2, version.Minor);
        Assert.Equal(3, version.Patch);
        Assert.Equal("1.2.3", version.ToString());
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, -1)]
    public void Constructor_AnyNegativeComponent_ThrowsArgumentOutOfRangeException(int major, int minor, int patch)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EngineVersion(major, minor, patch));
    }
}
