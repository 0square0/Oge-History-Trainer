using History.Models;
using History.Services;
using Microsoft.AspNetCore.Mvc;

namespace History.Pages;

public class ResultModel : StudentPage
{
    public ResultModel(Lesson lesson)
        : base(lesson) { }

    public TestResult Work { get; private set; } = null!;
    public bool Errors { get; private set; }

    public IActionResult OnGet(bool errors = false)
    {
        var result = lesson.Read(Key)?.Completed;
        if (result == null)
            return RedirectToPage("/Index");
        Work = result;
        Errors = errors;
        return Page();
    }
}
