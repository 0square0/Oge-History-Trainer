using History.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace History.Pages;

// Общие свойства страниц ученика. В браузере сохраняются только идентификаторы.
public abstract class StudentPage : PageModel
{
    protected readonly Lesson lesson;
    protected string Key => Request.Cookies["work"] ?? "";

    protected StudentPage(Lesson lesson)
    {
        this.lesson = lesson;
    }

    protected void SetCookie(string name, string value)
    {
        Response.Cookies.Append(
            name,
            value,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
            }
        );
    }
}
