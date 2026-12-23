using System.IO;
using History.Services;
using History.Desktop;
using Microsoft.AspNetCore.DataProtection;
using Forms = System.Windows.Forms;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        bool desktop = args.Contains("--teacher") ||
            (args.Length == 0 && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")));
        try
        {
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "bank.json")) &&
                Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot", "img")))
                Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "1");
            if (args.Contains("--check") || args.Contains("--validate"))
            {
                var generator = new TestGenerator("bank.json");
                Console.WriteLine($"Возможных вариантов: {generator.Count}");
                if (args.Contains("--check")) Checks.Run();
                return 0;
            }
            if (!desktop)
            {
                BuildServer(args).Run();
                return 0;
            }
            Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2);
            Forms.Application.EnableVisualStyles();
            Forms.Application.SetCompatibleTextRenderingDefault(false);
            using var setup = new PortSelectionForm(() => BuildServer(args));
            if (setup.ShowDialog() == Forms.DialogResult.OK)
            {
                using var monitor = new ServerForm(setup.Server!, setup.Port);
                Forms.Application.Run(monitor);
            }
            return 0;
        }
        catch (Exception ex)
        {
            if (desktop) Forms.MessageBox.Show(ex.GetBaseException().Message, "Ошибка запуска");
            else Console.Error.WriteLine(ex);
            return 1;
        }
    }

    static WebApplication BuildServer(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args.Where(a => a != "--teacher").ToArray());
        builder.Services.AddRazorPages();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddSingleton(new Lesson(new TestGenerator("bank.json"), "results"));
        var app = builder.Build();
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
        return app;
    }
}
