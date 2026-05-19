using System.Security.Cryptography;

namespace PlanningPoker.Services;

public sealed class PokerSessionStore
{
    private const int SessionIdLength = 5;
    private static readonly char[] SessionIdAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".ToCharArray();
    private static readonly string[] VoteOptionValues = ["1", "2", "3", "5", "8", "13", "21"];
    private static readonly HashSet<string> AllowedVotes = new(VoteOptionValues, StringComparer.Ordinal);
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, PokerSessionState> _sessions = new(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> VoteOptions => VoteOptionValues;

    public string CreateSession()
    {
        lock (_syncRoot)
        {
            for (var attempt = 0; attempt < 64; attempt++)
            {
                var sessionId = GenerateSessionId();

                if (_sessions.ContainsKey(sessionId))
                {
                    continue;
                }

                _sessions[sessionId] = new PokerSessionState(sessionId);
                return sessionId;
            }
        }

        throw new InvalidOperationException("Unable to generate a unique session ID.");
    }

    public bool SessionExists(string? sessionId)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);

        if (!IsValidSessionId(normalizedSessionId))
        {
            return false;
        }

        lock (_syncRoot)
        {
            return _sessions.ContainsKey(normalizedSessionId);
        }
    }

    public void EnsureSession(string? sessionId)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);

        if (!IsValidSessionId(normalizedSessionId))
        {
            throw new InvalidOperationException("A valid 5-character session ID is required.");
        }

        lock (_syncRoot)
        {
            _ = GetOrCreateSessionNoLock(normalizedSessionId);
        }
    }

    public void UpsertParticipant(string sessionId, string connectionId, string nickname)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);
        var sanitizedNickname = SanitizeNickname(nickname);

        if (!IsValidSessionId(normalizedSessionId))
        {
            throw new InvalidOperationException("A valid 5-character session ID is required.");
        }

        if (string.IsNullOrWhiteSpace(sanitizedNickname))
        {
            throw new InvalidOperationException("A nickname is required.");
        }

        lock (_syncRoot)
        {
            var session = GetOrCreateSessionNoLock(normalizedSessionId);

            if (session.Participants.TryGetValue(connectionId, out var participant))
            {
                participant.Nickname = sanitizedNickname;
                return;
            }

            session.Participants[connectionId] = new PokerParticipantState(connectionId, sanitizedNickname);
        }
    }

    public void SetVote(string sessionId, string connectionId, string vote)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);
        var normalizedVote = vote?.Trim() ?? string.Empty;

        if (!AllowedVotes.Contains(normalizedVote))
        {
            throw new InvalidOperationException("Select a valid vote before submitting.");
        }

        lock (_syncRoot)
        {
            var session = GetOrCreateSessionNoLock(normalizedSessionId);

            if (!session.Participants.TryGetValue(connectionId, out var participant))
            {
                throw new InvalidOperationException("Join the session before voting.");
            }

            participant.Vote = normalizedVote;
        }
    }

    public void RevealVotes(string sessionId)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);

        lock (_syncRoot)
        {
            var session = GetOrCreateSessionNoLock(normalizedSessionId);
            session.IsRevealed = true;
        }
    }

    public void ResetVotes(string sessionId)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);

        lock (_syncRoot)
        {
            var session = GetOrCreateSessionNoLock(normalizedSessionId);
            session.IsRevealed = false;

            foreach (var participant in session.Participants.Values)
            {
                participant.Vote = null;
            }
        }
    }

    public IReadOnlyList<string> RemoveConnection(string connectionId)
    {
        var affectedSessions = new List<string>();

        lock (_syncRoot)
        {
            foreach (var session in _sessions.Values)
            {
                if (session.Participants.Remove(connectionId))
                {
                    affectedSessions.Add(session.SessionId);
                }
            }
        }

        return affectedSessions;
    }

    public PokerSessionSnapshot GetSessionSnapshot(string sessionId)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);

        lock (_syncRoot)
        {
            var session = GetOrCreateSessionNoLock(normalizedSessionId);
            var participants = session.Participants.Values
                .OrderBy(participant => participant.Nickname, StringComparer.OrdinalIgnoreCase)
                .ThenBy(participant => participant.ConnectionId, StringComparer.Ordinal)
                .Select(participant => new PokerParticipantSnapshot(
                    participant.ConnectionId,
                    participant.Nickname,
                    session.IsRevealed ? participant.Vote ?? "—" : participant.Vote is null ? "Waiting" : "Hidden",
                    participant.Vote is not null))
                .ToArray();

            return new PokerSessionSnapshot(session.SessionId, session.IsRevealed, participants);
        }
    }

    public static string NormalizeSessionId(string? sessionId) =>
        string.IsNullOrWhiteSpace(sessionId)
            ? string.Empty
            : sessionId.Trim().ToUpperInvariant();

    public static bool IsValidSessionId(string? sessionId)
    {
        var normalizedSessionId = NormalizeSessionId(sessionId);
        return normalizedSessionId.Length == SessionIdLength && normalizedSessionId.All(SessionIdAlphabet.Contains);
    }

    public static string SanitizeNickname(string? nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            return string.Empty;
        }

        var sanitizedNickname = nickname.Trim();
        return sanitizedNickname.Length <= 32 ? sanitizedNickname : sanitizedNickname[..32];
    }

    private PokerSessionState GetOrCreateSessionNoLock(string sessionId)
    {
        if (_sessions.TryGetValue(sessionId, out var existingSession))
        {
            return existingSession;
        }

        var session = new PokerSessionState(sessionId);
        _sessions[sessionId] = session;
        return session;
    }

    private static string GenerateSessionId()
    {
        Span<char> buffer = stackalloc char[SessionIdLength];

        for (var index = 0; index < buffer.Length; index++)
        {
            buffer[index] = SessionIdAlphabet[RandomNumberGenerator.GetInt32(SessionIdAlphabet.Length)];
        }

        return new string(buffer);
    }

    private sealed class PokerSessionState
    {
        public PokerSessionState(string sessionId)
        {
            SessionId = sessionId;
        }

        public string SessionId { get; }

        public bool IsRevealed { get; set; }

        public Dictionary<string, PokerParticipantState> Participants { get; } = new(StringComparer.Ordinal);
    }

    private sealed class PokerParticipantState
    {
        public PokerParticipantState(string connectionId, string nickname)
        {
            ConnectionId = connectionId;
            Nickname = nickname;
        }

        public string ConnectionId { get; }

        public string Nickname { get; set; }

        public string? Vote { get; set; }
    }
}

public sealed record PokerSessionSnapshot(
    string SessionId,
    bool IsRevealed,
    IReadOnlyList<PokerParticipantSnapshot> Participants);

public sealed record PokerParticipantSnapshot(
    string ConnectionId,
    string Nickname,
    string VoteDisplay,
    bool HasVoted);