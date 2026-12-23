using History.Services;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace History.Desktop;

internal sealed class ServerForm : TrainerForm
{
    readonly WebApplication server;
    readonly string teacher;
    readonly Label state = new();
    readonly ListBox addresses = new();
    bool finished, stopping;

    internal ServerForm(WebApplication app, int port) : base("Управление сервером", 492)
    {
        server = app;
        teacher = $"http://127.0.0.1:{port}/teacher.html";
        state.Text = $"Сервер запущен    •    Порт {port}";
        state.ForeColor = Color.DarkGreen;
        Put(state, 30, 65, 500);
        Put(new Label { Text = "Кабинет учителя на этом компьютере" }, 30, 103, 500);
        Put(new TextBox { ReadOnly = true, Text = teacher }, 30, 131, 500);
        Put(new Label { Text = "Адреса для учеников" }, 30, 183, 270);
        var copy = ActionButton("Копировать", 374, 169, 156);
        Put(addresses, 30, 220, 500, 101);
        addresses.Items.AddRange(Classroom.Links);
        copy.Enabled = addresses.Items.Count > 0;
        if (copy.Enabled) addresses.SelectedIndex = 0;
        copy.Click += (_, _) =>
        {
            if (addresses.SelectedItem is not string link) return;
            try { Clipboard.SetText(link); }
            catch (System.Runtime.InteropServices.ExternalException)
            { MessageBox.Show(this, "Буфер обмена занят. Попробуйте ещё раз.", Text); }
        };
        Put(new Label
        {
            Text = copy.Enabled
                ? "Выберите адрес школьной сети. Проверьте подключение с компьютера ученика."
                : "Адрес локальной сети не найден. Подключитесь к сети и перезапустите программу.",
            ForeColor = copy.Enabled ? Color.SlateGray : Color.Firebrick
        }, 30, 325, 500, 62);
        Put(new Label { Text = "До остановки сервера скачайте отчёт Excel." }, 30, 388, 500);
        ActionButton("Открыть кабинет учителя", 30, 426, 264, true).Click += (_, _) => OpenTeacher();
        ActionButton("Остановить сервер", 310, 426, 220).Click += (_, _) => Close();
        FormClosing += ConfirmStop;
        Shown += MonitorServer;
    }

    void OpenTeacher()
    {
        try { Process.Start(new ProcessStartInfo(teacher) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Откройте в браузере " + teacher + Environment.NewLine + ex.Message, Text);
        }
    }

    void ConfirmStop(object? sender, FormClosingEventArgs e)
    {
        if (finished) return;
        e.Cancel = true;
        if (stopping || server.Lifetime.ApplicationStopping.IsCancellationRequested) return;
        if (MessageBox.Show(this,
            "Скачали отчёт Excel? После остановки текущие попытки прервутся, а следующий отчёт начнётся с нуля.",
            "Остановить сервер?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes || finished) return;
        stopping = true;
        state.Text = "Остановка сервера…";
        server.Lifetime.StopApplication();
    }

    async void MonitorServer(object? sender, EventArgs e)
    {
        try
        {
            var shutdown = Task.Run(() => server.WaitForShutdownAsync());
            if (Environment.GetEnvironmentVariable("HISTORY_TEST") != "1") OpenTeacher();
            await shutdown;
        }
        catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, Text); }
        finally
        {
            try { await server.DisposeAsync(); }
            catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, Text); }
            finished = true;
            Close();
        }
    }
}
