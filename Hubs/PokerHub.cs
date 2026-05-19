using Microsoft.AspNetCore.SignalR;
using PlanningPoker.Services;

namespace PlanningPoker.Hubs;

public sealed class PokerHub : Hub
{
    private readonly PokerSessionStore _sessionStore;

    public PokerHub(PokerSessionStore sessionStore)
    {
        _sessionStore = sessionStore;
    }

    public async Task JoinSession(string sessionId, string nickname)
    {
        var normalizedSessionId = ValidateSessionId(sessionId);
        var sanitizedNickname = PokerSessionStore.SanitizeNickname(nickname);

        if (string.IsNullOrWhiteSpace(sanitizedNickname))
        {
            throw new HubException("A nickname is required.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, normalizedSessionId);
        _sessionStore.EnsureSession(normalizedSessionId);
        _sessionStore.UpsertParticipant(normalizedSessionId, Context.ConnectionId, sanitizedNickname);

        await BroadcastSession(normalizedSessionId);
    }

    public async Task SubmitVote(string sessionId, string vote)
    {
        var normalizedSessionId = ValidateSessionId(sessionId);

        try
        {
            _sessionStore.SetVote(normalizedSessionId, Context.ConnectionId, vote);
        }
        catch (InvalidOperationException exception)
        {
            throw new HubException(exception.Message);
        }

        await BroadcastSession(normalizedSessionId);
    }

    public async Task RevealVotes(string sessionId)
    {
        var normalizedSessionId = ValidateSessionId(sessionId);
        _sessionStore.RevealVotes(normalizedSessionId);
        await BroadcastSession(normalizedSessionId);
    }

    public async Task ResetVotes(string sessionId)
    {
        var normalizedSessionId = ValidateSessionId(sessionId);
        _sessionStore.ResetVotes(normalizedSessionId);
        await BroadcastSession(normalizedSessionId);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var affectedSessions = _sessionStore.RemoveConnection(Context.ConnectionId);

        foreach (var sessionId in affectedSessions)
        {
            await BroadcastSession(sessionId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private static string ValidateSessionId(string sessionId)
    {
        var normalizedSessionId = PokerSessionStore.NormalizeSessionId(sessionId);

        if (!PokerSessionStore.IsValidSessionId(normalizedSessionId))
        {
            throw new HubException("A valid 5-character SessionID is required.");
        }

        return normalizedSessionId;
    }

    private Task BroadcastSession(string sessionId) =>
        Clients.Group(sessionId).SendAsync("SessionUpdated", _sessionStore.GetSessionSnapshot(sessionId));
}