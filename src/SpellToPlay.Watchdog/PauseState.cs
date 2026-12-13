namespace SpellToPlay.Watchdog;

/// <summary>
/// When a parent exits Spell to Play with the PIN, the watchdog leaves it closed in that session until
/// the user signs out (or someone else uses the session). It looks after them again from the next sign-in.
/// </summary>
internal sealed class PauseState
{
    private readonly Lock _gate = new();
    private readonly Dictionary<uint, string> _paused = [];

    public void Pause(uint sessionId, string user)
    {
        lock (_gate)
        {
            _paused[sessionId] = user;
        }
    }

    public bool IsPaused(uint sessionId, string user)
    {
        lock (_gate)
        {
            return _paused.TryGetValue(sessionId, out var pausedUser)
                && string.Equals(pausedUser, user, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Called on every check: a pause ends once its session has gone or has a different user.</summary>
    public void KeepOnly(IReadOnlyDictionary<uint, string> activeSessions)
    {
        lock (_gate)
        {
            foreach (var (sessionId, user) in _paused.ToList())
            {
                if (!activeSessions.TryGetValue(sessionId, out var current)
                    || !string.Equals(current, user, StringComparison.OrdinalIgnoreCase))
                {
                    _paused.Remove(sessionId);
                }
            }
        }
    }
}
