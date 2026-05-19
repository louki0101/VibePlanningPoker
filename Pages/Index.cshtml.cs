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
    public string? CreateNickname { get; set; }

    [BindProperty]
    public string? JoinNickname { get; set; }

    [BindProperty]
    public string? SessionId { get; set; }

    public void OnGet()
    {

    }

    public IActionResult OnPostCreate()
    {
        CreateNickname = PokerSessionStore.SanitizeNickname(CreateNickname);

        if (!ValidateCreateNickname())
        {
            return Page();
        }

        var sessionId = _sessionStore.CreateSession();

        return RedirectToPage("/Poker", new { sessionId, nickname = CreateNickname! });
    }

    public IActionResult OnPostJoin()
    {
        JoinNickname = PokerSessionStore.SanitizeNickname(JoinNickname);
        SessionId = PokerSessionStore.NormalizeSessionId(SessionId);

        ValidateJoinFields();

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

        return RedirectToPage("/Poker", new { sessionId = SessionId!, nickname = JoinNickname! });
    }

    private bool ValidateCreateNickname()
    {
        if (string.IsNullOrWhiteSpace(CreateNickname))
        {
            ModelState.AddModelError(nameof(CreateNickname), "Enter a nickname before creating a session.");
        }

        return ModelState.IsValid;
    }

    private void ValidateJoinFields()
    {
        if (string.IsNullOrWhiteSpace(JoinNickname))
        {
            ModelState.AddModelError(nameof(JoinNickname), "Enter a nickname before joining a session.");
        }
    }
}
