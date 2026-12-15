using System.Collections.Concurrent;

namespace Swapster.Services
{

    public class LoginAttemptTracker
    {
        public const int MaxAttempts = 5;

        private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(10);

        private readonly ConcurrentDictionary<string, AttemptInfo> _attempts = new();

        private class AttemptInfo
        {
            public int FailedCount { get; set; }

            public DateTime? LockedUntilUtc { get; set; }
        }

        private static string Key(string email) =>
            (email ?? string.Empty).Trim().ToLowerInvariant();

        public int? GetMinutesLeft(string email)
        {
            if (!_attempts.TryGetValue(Key(email), out var info) ||
                info.LockedUntilUtc == null)
            {
                return null;
            }

            TimeSpan left = info.LockedUntilUtc.Value - DateTime.UtcNow;

            if (left <= TimeSpan.Zero)
            {
                _attempts.TryRemove(Key(email), out _);
                return null;
            }

            return (int)Math.Ceiling(left.TotalMinutes);
        }


        public int RecordFailure(string email)
        {
            var info = _attempts.GetOrAdd(Key(email), _ => new AttemptInfo());

            lock (info)
            {
                info.FailedCount++;

                if (info.FailedCount >= MaxAttempts)
                {
                    info.LockedUntilUtc = DateTime.UtcNow.Add(LockDuration);
                    return 0;
                }

                return MaxAttempts - info.FailedCount;
            }
        }

        public void Reset(string email)
        {
            _attempts.TryRemove(Key(email), out _);
        }
    }
}
