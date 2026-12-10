using System.Text.Json;
using CurrencyConverter.Api;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Timeout;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
var logPath = Path.Combine(builder.Environment.ContentRootPath, "Logs", "api-.log");
builder.Logging.AddSerilog(new LoggerConfiguration()
    .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14,
        fileSizeLimitBytes: 10_000_000, rollOnFileSizeLimit: true,
        outputTemplate: "{Timestamp:O} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger(), dispose: true);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ArchiveRequestClock>();
builder.Services.AddHttpClient("archive", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Archive:BaseUrl"] ?? "https://www.cbr-xml-daily.ru/");
    c.Timeout = TimeSpan.FromSeconds(60); // Общий предел c повторами и чтение ответа
})
.AddResilienceHandler("archive-policy", pipeline =>
{
    //  сетевые сбои, тайм-ауты, 408, 429 и 5..
    pipeline.AddRetry(new HttpRetryStrategyOptions
    {
        MaxRetryAttempts = 2,
        Delay = TimeSpan.FromSeconds(2),
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true
    });
    pipeline.AddTimeout(TimeSpan.FromSeconds(12));
});
//  заново для каждой физической попытки
builder.Services.AddHttpClient("archive")
    .AddHttpMessageHandler(sp => new ArchivePacingHandler(sp.GetRequiredService<ArchiveRequestClock>()));
builder.Services.AddSingleton<ArchiveRates>();
var app = builder.Build();

app.MapGet("/rates", async (DateOnly date, ArchiveRates archive, CancellationToken ct) =>
{
    if (date > DateOnly.FromDateTime(DateTime.Today))
        return Results.BadRequest("Дата не может быть в будущем.");
    try
    {
        var result = await archive.FindAsync(date, ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
    catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or TimeoutRejectedException ||
                               ex is OperationCanceledException && !ct.IsCancellationRequested)
    {
        app.Logger.LogWarning(ex, "Failed to load rates for {Date}", date);
        return Results.Problem("Источник курсов недоступен.", statusCode: 502);
    }
});
app.Run();
