namespace CurrencyConverter.core.Services;

public static class RateDates
{
    public static readonly DateOnly Earliest = new(2001, 1, 1);

    public static DateOnly ForRequest(DateOnly selected) => selected < Earliest ? Earliest : selected;
}
