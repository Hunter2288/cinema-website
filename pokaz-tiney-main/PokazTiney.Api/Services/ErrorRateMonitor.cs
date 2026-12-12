using System.Collections.Concurrent;

namespace PokazTiney.Api.Services;

public sealed class ErrorRateMonitor
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private const double ErrorRateThreshold = 0.01;

    private readonly ConcurrentQueue<RequestResult> _requests = new();
    private readonly object _alertLock = new();
    private bool _alertActive;

    public void Record(int statusCode, DateTimeOffset? timestamp = null)
    {
        _requests.Enqueue(new RequestResult(timestamp ?? DateTimeOffset.UtcNow, statusCode >= 500));
        Prune(timestamp ?? DateTimeOffset.UtcNow);
    }

    public bool TryStartAlert(out ErrorRateSnapshot snapshot, DateTimeOffset? timestamp = null)
    {
        var now = timestamp ?? DateTimeOffset.UtcNow;
        Prune(now);
        var requests = _requests.ToArray();
        var failures = requests.Count(request => request.IsServerError);
        snapshot = new ErrorRateSnapshot(requests.Length, failures,
            requests.Length == 0 ? 0 : (double)failures / requests.Length);

        lock (_alertLock)
        {
            if (snapshot.TotalRequests == 0 || snapshot.ErrorRate <= ErrorRateThreshold)
            {
                _alertActive = false;
                return false;
            }

            if (_alertActive) return false;
            _alertActive = true;
            return true;
        }
    }

    public void RetryAlert() { lock (_alertLock) _alertActive = false; }

    private void Prune(DateTimeOffset now)
    {
        var cutoff = now - Window;
        while (_requests.TryPeek(out var request) && request.Timestamp < cutoff)
            _requests.TryDequeue(out _);
    }

    private sealed record RequestResult(DateTimeOffset Timestamp, bool IsServerError);
}

public sealed record ErrorRateSnapshot(int TotalRequests, int FailedRequests, double ErrorRate);
