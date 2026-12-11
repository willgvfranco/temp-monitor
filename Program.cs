using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace TempMonitor;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

/// <summary>One line in the table: how to find the sensor and how to show it.</summary>
record Metric(string Label, string Unit, Func<IComputer, ISensor?> Find, double Warn, double Hot);

sealed class MainForm : Form
{
    const int IntervalMs = 1000;

    readonly Computer _computer = new() { IsCpuEnabled = true, IsGpuEnabled = true };
    readonly ListView _list = new();
    readonly Label _status = new();
    readonly CheckBox _logBox = new();
    readonly NotifyIcon _tray = new();
    readonly System.Windows.Forms.Timer _timer = new();
    readonly List<Metric> _metrics;
    readonly double?[] _min;
    readonly double?[] _max;
    StreamWriter? _log;
    Font? _bold;

    public MainForm()
    {
        _metrics =
        [
            new("CPU temperatura (package)", "°C", c => Pick(c, HardwareType.Cpu, SensorType.Temperature, "CPU Package", "Core Max", "Core Average"), 80, 92),
            new("CPU núcleo mais quente", "°C", c => Pick(c, HardwareType.Cpu, SensorType.Temperature, "Core Max"), 85, 95),
            new("CPU uso", "%", c => Pick(c, HardwareType.Cpu, SensorType.Load, "CPU Total"), 70, 90),
            new("CPU consumo", "W", c => Pick(c, HardwareType.Cpu, SensorType.Power, "CPU Package"), 45, 80),
            new("GPU temperatura", "°C", c => Pick(c, HardwareType.GpuNvidia, SensorType.Temperature, "GPU Core"), 75, 85),
            new("GPU hot spot", "°C", c => Pick(c, HardwareType.GpuNvidia, SensorType.Temperature, "GPU Hot Spot"), 85, 100),
            new("GPU uso", "%", c => Pick(c, HardwareType.GpuNvidia, SensorType.Load, "GPU Core"), 70, 90),
            new("GPU consumo", "W", c => Pick(c, HardwareType.GpuNvidia, SensorType.Power, "GPU Package", "GPU Power"), 80, 120),
        ];
        _min = new double?[_metrics.Count];
        _max = new double?[_metrics.Count];

        Text = "Temp Monitor";
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(520, 330);
        MinimumSize = new Size(420, 280);
        StartPosition = FormStartPosition.CenterScreen;

        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.Dock = DockStyle.Fill;
        _list.Columns.Add("Sensor", 220);
        _list.Columns.Add("Agora", 90, HorizontalAlignment.Right);
        _list.Columns.Add("Mín", 80, HorizontalAlignment.Right);
        _list.Columns.Add("Máx", 80, HorizontalAlignment.Right);
        foreach (var m in _metrics)
            _list.Items.Add(new ListViewItem([m.Label, "…", "", ""]) { UseItemStyleForSubItems = false });

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
        var reset = new Button { Text = "Zerar mín/máx", AutoSize = true };
        reset.Click += (_, _) => { Array.Clear(_min); Array.Clear(_max); };
        var top = new CheckBox { Text = "Sempre no topo", AutoSize = true, Margin = new Padding(12, 6, 0, 0) };
        top.CheckedChanged += (_, _) => TopMost = top.Checked;
        _logBox.Text = "Gravar CSV";
        _logBox.AutoSize = true;
        _logBox.Margin = new Padding(12, 6, 0, 0);
        _logBox.CheckedChanged += (_, _) => ToggleLog();
        bottom.Controls.AddRange([reset, top, _logBox]);

        _status.Dock = DockStyle.Bottom;
        _status.AutoSize = false;
        _status.Height = 24;
        _status.ForeColor = Color.DimGray;
        _status.Padding = new Padding(6, 0, 6, 0);

        Controls.Add(_list);
        Controls.Add(_status);
        Controls.Add(bottom);

        // Tray: shows the CPU temperature as the icon; double-click brings the window back.
        _tray.Visible = true;
        _tray.Text = "Temp Monitor";
        _tray.DoubleClick += (_, _) => ShowFromTray();
        _tray.ContextMenuStrip = new ContextMenuStrip();
        _tray.ContextMenuStrip.Items.Add("Abrir", null, (_, _) => ShowFromTray());
        _tray.ContextMenuStrip.Items.Add("Sair", null, (_, _) => Close());
        Resize += (_, _) => { if (WindowState == FormWindowState.Minimized) Hide(); };

        _computer.Open();
        _timer.Interval = IntervalMs;
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();
    }

    static ISensor? Pick(IComputer c, HardwareType type, SensorType sensorType, params string[] names)
    {
        var sensors = c.Hardware.Where(h => h.HardwareType == type)
            .SelectMany(h => h.Sensors.Concat(h.SubHardware.SelectMany(s => s.Sensors)))
            .Where(s => s.SensorType == sensorType)
            // Without the PawnIO driver, CPU power reads as a fake 0 W: treat it as missing.
            .Where(s => sensorType != SensorType.Power || s.Value > 0)
            .ToList();
        foreach (var name in names)
        {
            var hit = sensors.FirstOrDefault(s => s.Name == name && s.Value.HasValue);
            if (hit != null) return hit;
        }
        return null;
    }

    void Tick()
    {
        foreach (var hw in _computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware) sub.Update();
        }

        var values = new double?[_metrics.Count];
        for (int i = 0; i < _metrics.Count; i++)
        {
            var m = _metrics[i];
            double? v = m.Find(_computer)?.Value;
            values[i] = v;
            if (v.HasValue)
            {
                _min[i] = Math.Min(_min[i] ?? v.Value, v.Value);
                _max[i] = Math.Max(_max[i] ?? v.Value, v.Value);
            }

            var item = _list.Items[i];
            item.SubItems[1].Text = Format(v, m.Unit);
            item.SubItems[1].ForeColor = v >= m.Hot ? Color.Firebrick : v >= m.Warn ? Color.DarkOrange : Color.SeaGreen;
            item.SubItems[1].Font = _bold ??= new Font(Font, FontStyle.Bold);
            item.SubItems[2].Text = Format(_min[i], m.Unit);
            item.SubItems[3].Text = Format(_max[i], m.Unit);
        }

        double? cpu = values[0];
        double? gpu = values[4];
        _status.Text = cpu.HasValue
            ? $"Atualiza a cada {IntervalMs / 1000}s · {DateTime.Now:HH:mm:ss}"
            : "Sem temperatura do CPU: instale o driver PawnIO (veja o README) e rode como admin.";
        _tray.Text = $"CPU {Format(cpu, "°C")} · GPU {Format(gpu, "°C")}";
        UpdateTrayIcon(cpu ?? gpu, cpu.HasValue ? _metrics[0] : _metrics[4]);

        if (_log != null)
            _log.WriteLine(string.Join(',', [DateTime.Now.ToString("s"), .. values.Select(v => v?.ToString("0.0", CultureInfo.InvariantCulture) ?? "")]));
    }

    static string Format(double? v, string unit) => v.HasValue ? $"{v.Value:0} {unit}" : "—";

    void UpdateTrayIcon(double? value, Metric m)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var bg = value >= m.Hot ? Color.Firebrick : value >= m.Warn ? Color.DarkOrange : Color.SeaGreen;
            using var brush = new SolidBrush(value.HasValue ? bg : Color.Gray);
            g.FillRectangle(brush, 0, 0, 32, 32);
            string text = value.HasValue ? Math.Round(value.Value).ToString("0") : "?";
            using var font = new Font("Segoe UI", text.Length > 2 ? 13f : 18f, FontStyle.Bold, GraphicsUnit.Pixel);
            var size = g.MeasureString(text, font);
            g.DrawString(text, font, Brushes.White, (32 - size.Width) / 2, (32 - size.Height) / 2);
        }
        IntPtr h = bmp.GetHicon();
        var old = _tray.Icon;
        _tray.Icon = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        old?.Dispose();
    }

    void ToggleLog()
    {
        if (_logBox.Checked)
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TempMonitor");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"temps-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            _log = new StreamWriter(file) { AutoFlush = true };
            _log.WriteLine(string.Join(',', ["time", .. _metrics.Select(m => $"\"{m.Label} ({m.Unit})\"")]));
            _status.Text = $"Gravando em {file}";
        }
        else
        {
            _log?.Dispose();
            _log = null;
        }
    }

    void ShowFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _log?.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _computer.Close();
        base.OnFormClosed(e);
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
}
