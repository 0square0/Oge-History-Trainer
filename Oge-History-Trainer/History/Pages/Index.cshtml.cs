using History.Services;
using Microsoft.AspNetCore.Mvc;

namespace History.Pages;

public class IndexModel : StudentPage
{
    public IndexModel(Lesson lesson)
        : base(lesson) { }

    public bool Started { get; private set; }
    public string? Error { get; private set; }

    public void OnGet(bool expired = false)
    {
        Started = lesson.Read(Key) is { Completed: null };
        if (expired)
            Error = "Время работы истекло или сервер перезапущен. Начните заново.";
    }

    public IActionResult OnPost(string? name, string? grade)
    {
        if (lesson.Read(Key) is { Completed: null })
            return RedirectToPage("/Test");
        if (
            string.IsNullOrWhiteSpace(name)
            || name.Length > 80
            || name.Any(char.IsControl)
            || grade is not ("9А" or "9Б" or "9В")
        )
        {
            Error = "Укажите фамилию, имя и класс.";
            return Page();
        }
        string device = Request.Cookies["device"] ?? Guid.NewGuid().ToString();
        SetCookie("device", device);
        SetCookie("work", lesson.Start(device, name.Trim(), grade));
        return RedirectToPage("/Test");
    }
}
