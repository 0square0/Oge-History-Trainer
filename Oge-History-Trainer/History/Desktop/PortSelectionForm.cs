using System.IO;
using History.Services;
using System.Drawing;
using System.Windows.Forms;
using System.Text.Json;

namespace History.Desktop;

internal class TrainerForm : Form
{
    protected TrainerForm(string title, int height)
    {
        Text = "ОГЭ по истории • " + title;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;
        ForeColor = Color.FromArgb(26, 40, 76);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, height);
        if (File.Exists("wwwroot/favicon.ico"))
            Icon = new Icon("wwwroot/favicon.ico", 32, 32);
        var heading = Put(new Label { Text = title, Font = new Font("Segoe UI", 16, FontStyle.Bold) },
            28, 19, 505, 40);
        heading.ForeColor = Color.MidnightBlue;
    }

    protected T Put<T>(T c, int x, int y, int w, int h = 30) where T : Control
    {
        c.SetBounds(x, y, w, h);
        Controls.Add(c);
        return c;
    }

    protected Button ActionButton(string text, int x, int y, int width, bool primary = false)
    {
        var b = Put(new Button { Text = text, FlatStyle = FlatStyle.Flat }, x, y, width, 42);
        b.BackColor = primary ? Color.MidnightBlue : Color.AliceBlue;
        b.ForeColor = primary ? Color.White : Color.MidnightBlue;
        b.FlatAppearance.BorderSize = 0;
        return b;
    }
}

internal sealed class PortSelectionForm : TrainerForm
{
    internal WebApplication? Server { get; private set; }
    internal int Port { get; private set; }
    readonly Func<WebApplication> create;
    readonly RadioButton auto = new() { Text = "Автоматический выбор порта", Checked = true };
    readonly RadioButton single = new() { Text = "Указать порт вручную" };
    readonly RadioButton range = new() { Text = "Диапазон портов" };
    readonly ComboBox preset = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox number = Field("80"), low = Field("50"), high = Field("100");
    readonly CheckBox remember = new() { Text = "Запомнить настройки на этом компьютере" };
    readonly Label status = new() { ForeColor = Color.Firebrick };
    readonly Button start, exit;
    CancellationTokenSource? pending;
    static readonly string Settings = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OgeHistoryTrainer", "ports.json");
    static readonly (int First, int Last)[] Ranges = [(50, 100), (5000, 5100), (5197, 5246)];

    static TextBox Field(string value)
    {
        var box = new TextBox { Text = value, MaxLength = 10 };
        box.KeyPress += (_, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar);
        return box;
    }

    internal PortSelectionForm(Func<WebApplication> factory) : base("Настройка сервера", 452)
    {
        create = factory;
        Put(auto, 30, 66, 500);
        Put(new Label { Text = "Сначала 80, затем 50–100 и 5197–5246.", ForeColor = Color.SlateGray },
            51, 98, 480);
        Put(single, 30, 137, 250);
        Put(number, 308, 138, 220);
        Put(range, 30, 186, 250);
        Put(preset, 308, 187, 220);
        foreach (var r in Ranges) preset.Items.Add($"{r.First}–{r.Last}");
        preset.Items.Add("Свой диапазон");
        preset.SelectedIndex = 0;
        Put(new Label { Text = "От" }, 52, 237, 40);
        Put(low, 95, 233, 140);
        Put(new Label { Text = "До" }, 310, 237, 43);
        Put(high, 357, 233, 171);
        Put(remember, 30, 279, 500);
        Put(status, 30, 315, 500, 65);
        start = ActionButton("Запустить сервер", 288, 388, 240, true);
        exit = ActionButton("Выход", 30, 388, 122);
        AcceptButton = start;
        CancelButton = exit;
        start.Click += Start;
        exit.Click += (_, _) => Close();
        FormClosing += (_, e) =>
        {
            if (pending == null) return;
            e.Cancel = true;
            pending.Cancel();
        };
        single.CheckedChanged += (_, _) => RefreshFields();
        range.CheckedChanged += (_, _) => RefreshFields();
        preset.SelectedIndexChanged += (_, _) =>
        {
            if (preset.SelectedIndex >= 0 && preset.SelectedIndex < Ranges.Length)
            {
                var r = Ranges[preset.SelectedIndex];
                low.Text = r.First.ToString();
                high.Text = r.Last.ToString();
            }
            RefreshFields();
        };
        Restore();
        RefreshFields();
    }

    void RefreshFields()
    {
        number.Enabled = single.Checked;
        preset.Enabled = range.Checked;
        low.Enabled = high.Enabled = range.Checked && preset.SelectedIndex == Ranges.Length;
    }

    void Restore()
    {
        if (!File.Exists(Settings)) return;
        try
        {
            var a = JsonSerializer.Deserialize<int[]>(File.ReadAllText(Settings));
            if (a == null || a.Length != 5 || a[0] is < 0 or > 2 ||
                a[1] < 0 || a[1] > Ranges.Length || a.Skip(2).Any(x => x is < 1 or > 65535)) return;
            number.Text = a[2].ToString();
            low.Text = a[3].ToString();
            high.Text = a[4].ToString();
            preset.SelectedIndex = a[1];
            if (a[0] == 1) single.Checked = true;
            if (a[0] == 2) range.Checked = true;
            remember.Checked = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { status.Text = "Не удалось прочитать настройки. Выберите порт заново."; }
    }

    static int ReadPort(TextBox field)
    {
        if (!ushort.TryParse(field.Text, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var port) || port == 0)
            throw new ArgumentException("Введите целое число от 1 до 65535.");
        return port;
    }

    async void Start(object? sender, EventArgs e)
    {
        if (pending != null) return;
        WebApplication? app = null;
        using var cancel = new CancellationTokenSource();
        try
        {
            int mode = single.Checked ? 1 : range.Checked ? 2 : 0;
            int port = mode == 1 ? ReadPort(number) : 80;
            int first = mode == 2 ? ReadPort(low) : 50;
            int last = mode == 2 ? ReadPort(high) : 100;
            if (last < first) throw new ArgumentException("Начало диапазона больше конца.");
            IEnumerable<int> ports = mode switch
            {
                1 => new[] { port },
                2 => Enumerable.Range(first, last - first + 1),
                _ => Classroom.AutomaticPorts()
            };
            pending = cancel;
            foreach (Control c in Controls) c.Enabled = c == exit || c == status;
            status.Text = "Проверка порта и запуск сервера…";
            exit.Text = "Отмена";
            await Task.Run(async () =>
            {
                app = create();
                Port = Classroom.Configure(app, ports, cancel.Token);
                await app.StartAsync(cancel.Token);
            });
            cancel.Token.ThrowIfCancellationRequested();
            try
            {
                if (remember.Checked)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Settings)!);
                    File.WriteAllText(Settings, JsonSerializer.Serialize(
                        new[] { mode, preset.SelectedIndex, port, first, last }));
                }
                else if (File.Exists(Settings)) File.Delete(Settings);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { MessageBox.Show(this, "Не удалось обновить настройки на диске.", Text); }
            Server = app;
        }
        catch (Exception ex)
        {
            status.Text = cancel.IsCancellationRequested ? "Запуск отменён." : ex.GetBaseException().Message;
            if (app != null)
            {
                try { await app.DisposeAsync(); }
                catch (Exception error) { status.Text = error.GetBaseException().Message; }
            }
        }
        finally
        {
            pending = null;
            foreach (Control c in Controls) c.Enabled = true;
            exit.Text = "Выход";
            RefreshFields();
        }
        if (Server != null) DialogResult = DialogResult.OK;
    }
}
