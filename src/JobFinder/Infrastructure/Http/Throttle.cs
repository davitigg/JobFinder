namespace JobFinder.Infrastructure.Http;

// Keeps at least minGap between requests to one site, for its crawl-delay or simple politeness.
public sealed class Throttle(TimeSpan minGap, TimeProvider time)
{
    private DateTimeOffset _last = DateTimeOffset.MinValue;

    public async Task WaitAsync(CancellationToken ct)
    {
        var wait = _last + minGap - time.GetUtcNow();
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, time, ct);
        _last = time.GetUtcNow();
    }
}
