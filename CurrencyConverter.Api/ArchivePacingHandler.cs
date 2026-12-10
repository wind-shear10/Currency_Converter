using System.Diagnostics;

namespace CurrencyConverter.Api;

public sealed class ArchiveRequestClock
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long? _lastStart;

    public async Task WaitAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (_lastStart is long start)
            {
                var remaining = TimeSpan.FromSeconds(2.1) - Stopwatch.GetElapsedTime(start);
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining, ct);
            }
            _lastStart = Stopwatch.GetTimestamp();
        }
        finally { _gate.Release(); }
    }
}

public sealed class ArchivePacingHandler(ArchiveRequestClock clock) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await clock.WaitAsync(ct);
        return await base.SendAsync(request, ct);
    }
}
