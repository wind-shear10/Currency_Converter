using System.Net.Http.Json;
using CurrencyConverter.core.Services;

namespace CurrencyConverter.app;

internal sealed class LocalRatesService(HttpClient client) : IRatesService
{
    public async Task<DailyRates> GetRatesAsync(DateOnly requestedDate) =>
        await client.GetFromJsonAsync<DailyRates>($"rates?date={requestedDate:yyyy-MM-dd}")
        ?? throw new InvalidDataException("Пустой ответ сервера.");
}
