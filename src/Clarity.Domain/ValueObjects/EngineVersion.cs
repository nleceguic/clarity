namespace Clarity.Domain.ValueObjects;

public readonly record struct EngineVersion
{
    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }

    public EngineVersion(int major, int minor, int patch)
    {
        if (major < 0 || minor < 0 || patch < 0)
        {
            throw new ArgumentOutOfRangeException(
                major < 0 ? nameof(major) : minor < 0 ? nameof(minor) : nameof(patch),
                "Engine version components must be non-negative.");
        }

        Major = major;
        Minor = minor;
        Patch = patch;
    }

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}
