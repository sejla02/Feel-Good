using FeelGood.Application;

namespace FeelGood.API;

/// <summary>Limits password guessing. Counts are kept in memory for one API instance.</summary>
public sealed class LoginLimiter(TimeProvider time)
{
    private const int MaxFailures = 5;
    private const int CleanupThreshold = 1000;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly Lock gate = new();
    private readonly Dictionary<string, (int Count, DateTimeOffset Until)> attempts = [];

    /// <summary>
    /// Counts an attempt before the password is checked, so parallel guesses cannot pass the limit.
    /// </summary>
    public void Enter(string key, string problem)
    {
        if (Begin(key) is { } wait)
            throw new TooManyAttemptsException($"{problem} Pokušajte ponovo za {Math.Ceiling(wait.TotalMinutes)} min.", wait);
    }

    /// <returns>The remaining waiting time when the limit is reached, otherwise null.</returns>
    public TimeSpan? Begin(string key)
    {
        lock (gate)
        {
            var now = time.GetUtcNow();
            if (attempts.Count >= CleanupThreshold)
                foreach (var expired in attempts.Where(a => a.Value.Until <= now).Select(a => a.Key).ToList())
                    attempts.Remove(expired);

            var current = attempts.TryGetValue(key, out var found) && found.Until > now
                ? found : (Count: 0, Until: now + Window);
            if (current.Count >= MaxFailures) return current.Until - now;
            attempts[key] = (current.Count + 1, current.Until);
            return null;
        }
    }

    public void Succeeded(string key)
    {
        lock (gate) attempts.Remove(key);
    }
}
