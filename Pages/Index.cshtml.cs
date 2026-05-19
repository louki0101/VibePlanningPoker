using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlanningPoker.Services;

namespace PlanningPoker.Pages;

public class IndexModel : PageModel
{
    private readonly PokerSessionStore _sessionStore;

    public IndexModel(PokerSessionStore sessionStore)
    {
        _sessionStore = sessionStore;
    }

    [BindProperty]
    public string Nickname { get; set; } = string.Empty;

    [BindProperty]
    public string SessionId { get; set; } = string.Empty;

    public void OnGet()
    {

    }

    public IActionResult OnPostCreate()
    {
        Nickname = PokerSessionStore.SanitizeNickname(Nickname);

        if (!ValidateNickname())
        {
            return Page();
        }

        var sessionId = _sessionStore.CreateSession();

        return RedirectToPage("/Poker", new { sessionId, nickname = Nickname });
    }

    public IActionResult OnPostJoin()
    {
        Nickname = PokerSessionStore.SanitizeNickname(Nickname);
        SessionId = PokerSessionStore.NormalizeSessionId(SessionId);

        ValidateNickname();

        if (!PokerSessionStore.IsValidSessionId(SessionId))
        {
            ModelState.AddModelError(nameof(SessionId), "Enter a valid 5-character SessionID.");
        }
        else if (!_sessionStore.SessionExists(SessionId))
        {
            ModelState.AddModelError(nameof(SessionId), "That poker session does not exist yet.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        return RedirectToPage("/Poker", new { sessionId = SessionId, nickname = Nickname });
    }

    private bool ValidateNickname()
    {
        if (string.IsNullOrWhiteSpace(Nickname))
        {
            ModelState.AddModelError(nameof(Nickname), "Enter a nickname before creating or joining a session.");
        }

        return ModelState.IsValid;
    }
}
