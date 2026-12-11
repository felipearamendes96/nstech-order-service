namespace OrderService.Domain;

/// <summary>Código de moeda com três letras, sempre em maiúsculas.</summary>
public sealed record Currency
{
    private const int CodeLength = 3;

    private Currency(string code) => Code = code;

    public string Code { get; }

    public static bool IsValidCode(string? code) =>
        code is { Length: CodeLength } && code.All(char.IsAsciiLetter);

    public static Currency FromCode(string code)
    {
        if (!IsValidCode(code))
            throw new ArgumentException("A moeda deve ter três letras de A a Z.", nameof(code));

        return new Currency(code.ToUpperInvariant());
    }

    public override string ToString() => Code;
}
