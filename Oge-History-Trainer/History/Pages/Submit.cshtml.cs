using History.Models;
using History.Services;
using Microsoft.AspNetCore.Mvc;

namespace History.Pages;

public class SubmitModel : StudentPage
{
    public SubmitModel(Lesson lesson)
        : base(lesson) { }

    public Attempt Work { get; private set; } = null!;
    public int Number { get; private set; }
    public string Ticket => Key;

    public IActionResult OnGet(int number = 1)
    {
        var work = lesson.Read(Key);
        if (work == null)
            return RedirectToPage("/Index", new { expired = true });
        if (work.Completed != null)
            return RedirectToPage("/Result");
        Work = work;
        Number = Math.Clamp(number, 1, 17);
        return Page();
    }

    public IActionResult OnPost(string? ticket)
    {
        if (ticket != Key)
            return RedirectToPage("/Index");
        if (!lesson.Finish(Key))
            return RedirectToPage("/Index", new { expired = true });
        return RedirectToPage("/Result");
    }
}
