using System.Text.RegularExpressions;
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
        name = name?.Trim(' ');
        // Пробелы и одиночные дефисы допустимы только между частями имени.
        const string pattern = @"\A[A-Za-zА-Яа-яЁё]+(?:(?: +|-)[A-Za-zА-Яа-яЁё]+)*\z";
        if (string.IsNullOrEmpty(name) || name.Length > 80 || !Regex.IsMatch(name, pattern))
        {
            Error = "Введите до 80 символов. Используйте русские или латинские буквы, пробелы и дефисы между словами. Например, Иванова-Сидорова Анна.";
            return Page();
        }
        if (grade is not ("9А" or "9Б" or "9В"))
        {
            Error = "Выберите класс.";
            return Page();
        }
        string device = Request.Cookies["device"] ?? Guid.NewGuid().ToString();
        SetCookie("device", device);
        SetCookie("work", lesson.Start(device, name, grade));
        return RedirectToPage("/Test");
    }
}
