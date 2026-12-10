using CurrencyConverter.core.Models;

namespace CurrencyConverter.core.Services;

public record DailyRates(DateOnly ActualDate, IReadOnlyList<CurrencyRate> Currencies);

public interface IRatesService
{
    Task<DailyRates> GetRatesAsync(DateOnly requestedDate);
}
