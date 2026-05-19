using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlanningPoker.Services;

namespace PlanningPoker.Pages;

public class PokerModel : PageModel
{
    private readonly PokerSessionStore _sessionStore;

    public PokerModel(PokerSessionStore sessionStore)
    {
        _sessionStore = sessionStore;
    }

    public string SessionId { get; private set; } = string.Empty;

    public string Nickname { get; private set; } = string.Empty;

    public IReadOnlyList<string> VoteOptions => PokerSessionStore.VoteOptions;

    public IActionResult OnGet(string? sessionId, string? nickname)
    {
        var normalizedSessionId = PokerSessionStore.NormalizeSessionId(sessionId);
        var sanitizedNickname = PokerSessionStore.SanitizeNickname(nickname);

        if (!PokerSessionStore.IsValidSessionId(normalizedSessionId) || string.IsNullOrWhiteSpace(sanitizedNickname))
        {
            return RedirectToPage("/Index");
        }

        SessionId = normalizedSessionId;
        Nickname = sanitizedNickname;
        _sessionStore.EnsureSession(SessionId);

        return Page();
    }
}