namespace CurrencyConverter.core.Models;


public record CurrencyRate(string Code, string Name, int Nominal, decimal Value)
{
    public override string ToString() => $"{Code} · {Name}";

    public decimal RublesPerUnit => Value / Nominal;
}
