using System.Net;
using CurrencyConverter.core.Models;
using CurrencyConverter.core.Services;
using Microsoft.Extensions.Caching.Memory;

namespace CurrencyConverter.Api;

public sealed class ArchiveRates(IHttpClientFactory clients, IMemoryCache cache)
{
    private readonly SemaphoreSlim _gate = new(1);

    public async Task<DailyRates?> FindAsync(DateOnly date, CancellationToken ct)
    {
        date = RateDates.ForRequest(date);
        await _gate.WaitAsync(ct);
        try
        {
            using var client = clients.CreateClient("archive");
            for (var offset = 0; offset < 31 && offset <= date.DayNumber; offset++)
            {
                var day = date.AddDays(-offset);
                if (!cache.TryGetValue(day, out DailyRates? rates))
                {
                    var path = FormattableString.Invariant($"archive/{day:yyyy/MM/dd}/daily_json.js");
                    using var response = await client.GetAsync(path, ct);
                    if (response.StatusCode != HttpStatusCode.NotFound)
                    {
                        response.EnsureSuccessStatusCode();
                        var json = await response.Content.ReadFromJsonAsync<Publication>(ct);
                        if (json?.Valute is not { Count: > 0 } || json.Date == default ||
                            json.Valute.Values.Any(c => c.Nominal <= 0 || c.Value <= 0 || string.IsNullOrWhiteSpace(c.CharCode)))
                            throw new InvalidDataException("Некорректные курсы.");
                        var currencies = json.Valute.Values.Select(c =>
                            new CurrencyRate(c.CharCode, c.Name, c.Nominal, c.Value)).ToList();
                        rates = new DailyRates(DateOnly.FromDateTime(json.Date.Date), currencies);
                        if (rates.ActualDate > day) throw new InvalidDataException("Некорректная дата.");
                    }
                    cache.Set(day, rates, rates is null ? TimeSpan.FromMinutes(15) : TimeSpan.FromHours(12));
                }
                if (rates is not null) return rates;
            }
            return null;
        }
        finally { _gate.Release(); }
    }

    private record Publication(DateTimeOffset Date, Dictionary<string, Quote> Valute);
    private record Quote(string CharCode, string Name, int Nominal, decimal Value);
}
