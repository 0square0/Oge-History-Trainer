using History.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();

var generator = new TestGenerator("bank.json");
Console.WriteLine($"Возможных вариантов: {generator.Count}");
if (args.Contains("--validate"))
    return;

var app = builder.Build();
app.MapRazorPages();
app.Run();
