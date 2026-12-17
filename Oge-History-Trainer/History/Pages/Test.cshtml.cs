using History.Models;
using History.Services;
using Microsoft.AspNetCore.Mvc;

namespace History.Pages;

public class TestModel : StudentPage
{
    public TestModel(Lesson lesson)
        : base(lesson) { }

    public Attempt Work { get; private set; } = null!;
    public int Number { get; private set; }
    public string? Error { get; private set; }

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

    // Каждая кнопка сообщает, на какой номер перейти после сохранения ответа.
    public IActionResult OnPost(int current, int target, string? answer, string? ticket)
    {
        if (ticket != Key || current < 1 || current > 17)
            return RedirectToPage("/Index");
        string value = AnswerChecker.Normalize(answer ?? "");
        if (value.Length > 32 || value.Any(char.IsControl))
        {
            Error = "Ответ не сохранён. Допустимо до 32 символов.";
            return OnGet(current);
        }
        lesson.Save(Key, current, value);
        if (target == 18)
            return RedirectToPage("/Submit", new { number = current });
        if (target < 1 || target > 17)
            target = current;
        // После перенаправления F5 обновляет страницу без повторной отправки формы.
        return RedirectToPage("/Test", new { number = target });
    }

    public string Ticket => Key;
}
