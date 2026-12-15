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

    [Theory]
    [InlineData("1.10.0", "1.2.0")]
    [InlineData("2.0.0", "1.99.99")]
    [InlineData("1.2.1", "1.2.0")]
    public void CompareTo_ComparesComponentsNumerically_NotAsText(string newer, string older)
    {
        var (a, b) = (Parse(newer), Parse(older));

        Assert.True(a > b);
        Assert.True(b < a);
        Assert.Equal(a, new[] { b, a }.Max());
    }

    private static EngineVersion Parse(string value)
    {
        var parts = value.Split('.').Select(int.Parse).ToArray();
        return new EngineVersion(parts[0], parts[1], parts[2]);
    }
}
