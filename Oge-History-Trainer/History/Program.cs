using History.Services;

// --teacher открывает браузер учителя. Обычный запуск принимает адрес через --urls.
Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "1");
bool teacherMode = args.Contains("--teacher");
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--teacher").ToArray());
builder.Services.AddRazorPages();

// Все страницы используют один журнал и одну очередь заданий для всего класса.
var generator = new TestGenerator("bank.json");
Console.WriteLine($"Возможных вариантов: {generator.Count}");
if (args.Contains("--validate"))
    return;
if (args.Contains("--check"))
{
    Checks.Run();
    return;
}

var journal = new Lesson(generator, "results");
builder.Services.AddSingleton(journal);
var app = builder.Build();
Classroom.Setup(app, teacherMode);

// Банк с ответами и результаты находятся за пределами публичной папки wwwroot.
app.UseStaticFiles();
app.Use(
    async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-cache, no-store";
        context.Response.Headers["Content-Security-Policy"] =
            "script-src 'none'; frame-ancestors 'none'; form-action 'self'";
        await next();
    }
);
app.MapRazorPages();
app.Run();
