namespace Clarity.Domain.ValueObjects;

public readonly record struct Confidence
{
    public decimal Value { get; }

    public Confidence(decimal value)
    {
        if (value < 0m || value > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Confidence must be within [0, 1].");
        }

        Value = value;
    }

    public override string ToString() => Value.ToString("0.###");
}
