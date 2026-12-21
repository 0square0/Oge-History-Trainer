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

    public bool TeacherView { get; private set; }

    public IActionResult OnGetReview(int seat, long time, bool errors = false)
    {
        if (!Classroom.Teacher(HttpContext))
            return NotFound();

        // Если за место сел другой ученик, старая ссылка не должна открыть его работу.
        if (!lesson.Summary().TryGetValue(seat, out var attempt)
            || attempt.Completed is not TestResult result || result.Time.Ticks != time)
            return NotFound();

        TeacherView = true;
        Work = result;
        Errors = errors;
        return Page();
    }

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
