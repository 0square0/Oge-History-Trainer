using History.Models;
using History.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace History.Pages;

public class TeacherModel : PageModel
{
    private readonly Lesson lesson;
    private readonly IHostApplicationLifetime lifetime;
    public Dictionary<int, Attempt> Seats { get; private set; } = new();
    public int Places => Math.Max(15, Seats.Keys.DefaultIfEmpty(0).Max());
    public int[] Correct { get; } = new int[17];
    public int Done { get; private set; }
    public string Average { get; private set; } = "—";
    public bool Confirm { get; private set; }
    public bool Stopped { get; private set; }

    public TeacherModel(Lesson lesson, IHostApplicationLifetime lifetime)
    {
        this.lesson = lesson;
        this.lifetime = lifetime;
    }

    public IActionResult OnGet(bool confirm = false)
    {
        if (!Classroom.Teacher(HttpContext))
            return NotFound();
        Confirm = confirm;
        Seats = lesson.Summary();
        int sum = 0;
        foreach (var work in Seats.Values)
        {
            var result = work.Completed;
            if (result == null)
                continue;
            Done++;
            sum += result.Score;
            for (int i = 0; i < 17; i++)
                if (result.Correct[i])
                    Correct[i]++;
        }
        if (Done > 0)
            Average = ((double)sum / Done).ToString(
                "F1",
                new System.Globalization.CultureInfo("ru-RU")
            );
        return Page();
    }

    public IActionResult OnGetExcel()
    {
        if (!Classroom.Teacher(HttpContext))
            return NotFound();
        return File(
            lesson.Export(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "History.xlsx"
        );
    }

    // Razor Pages проверяет защитный токен формы. Сначала отдаём страницу, затем останавливаем сервер.
    public IActionResult OnPostStop()
    {
        if (!Classroom.Teacher(HttpContext))
            return NotFound();
        Stopped = true;
        Response.OnCompleted(() =>
        {
            lifetime.StopApplication();
            return Task.CompletedTask;
        });
        return Page();
    }
}
