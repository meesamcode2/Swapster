using System.Collections.Concurrent;

namespace Swapster.Services
{
    // Counts wrong-password attempts per email address.
    // After 5 wrong attempts the email is locked for 10 minutes,
    // which stops someone from guessing passwords again and again.
    // The counts are kept in memory, so they reset when the app restarts.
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

        // Returns how many minutes are left if the email is locked, otherwise null.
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
                // The lock has ended: start counting again from zero.
                _attempts.TryRemove(Key(email), out _);
                return null;
            }

            return (int)Math.Ceiling(left.TotalMinutes);
        }

        // Records one wrong attempt and returns how many attempts are left
        // before the lock (0 means the email is now locked).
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
