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
    string? _openError;
    Font? _bold;

    public MainForm()
    {
        _metrics =
        [
            // Names cover Intel ("CPU Package", "Core Max") and AMD Ryzen ("Core (Tctl/Tdie)", "Package").
            new("CPU temperatura (package)", "°C", c => Pick(c, Cpu, SensorType.Temperature, true, "CPU Package", "Core (Tctl/Tdie)", "Core (Tctl)", "Core (Tdie)", "Core Max", "Core Average"), 80, 92),
            new("CPU núcleo mais quente", "°C", c => Pick(c, Cpu, SensorType.Temperature, true, "Core Max", "CCDs Max (Tdie)", "Core (Tctl/Tdie)"), 85, 95),
            new("CPU uso", "%", c => Pick(c, Cpu, SensorType.Load, false, "CPU Total"), 70, 90),
            new("CPU consumo", "W", c => Pick(c, Cpu, SensorType.Power, false, "CPU Package", "Package"), 45, 80),
            new("GPU temperatura", "°C", c => Pick(c, Gpus, SensorType.Temperature, true, "GPU Core"), 75, 85),
            new("GPU hot spot", "°C", c => Pick(c, Gpus, SensorType.Temperature, false, "GPU Hot Spot"), 85, 100),
            new("GPU uso", "%", c => Pick(c, Gpus, SensorType.Load, false, "GPU Core", "D3D 3D"), 70, 90),
            new("GPU consumo", "W", c => Pick(c, Gpus, SensorType.Power, false, "GPU Package", "GPU Power", "GPU Core"), 80, 120),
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

        try
        {
            _computer.Open();
        }
        catch (Exception ex)
        {
            // No admin rights or missing/blocked driver: keep running with whatever sensors are readable.
            _openError = ex.Message;
        }
        _timer.Interval = IntervalMs;
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();
    }

    static readonly HardwareType[] Cpu = [HardwareType.Cpu];

    // Dedicated GPUs first, so a laptop with NVIDIA/AMD + integrated graphics shows the dedicated one.
    static readonly HardwareType[] Gpus = [HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel];

    /// <summary>
    /// Finds a sensor by name, trying each hardware type in order. With <paramref name="fallbackMax"/>,
    /// when no name matches it takes the hottest sensor of that kind (covers chips with unknown names).
    /// </summary>
    static ISensor? Pick(IComputer c, HardwareType[] types, SensorType sensorType, bool fallbackMax, params string[] names)
    {
        foreach (var type in types)
        {
            var sensors = c.Hardware.Where(h => h.HardwareType == type)
                .SelectMany(h => h.Sensors.Concat(h.SubHardware.SelectMany(s => s.Sensors)))
                .Where(s => s.SensorType == sensorType && s.Value.HasValue)
                // Without the PawnIO driver, CPU power reads as a fake 0 W: treat it as missing.
                .Where(s => sensorType != SensorType.Power || s.Value > 0)
                // Intel's "Distance to TjMax" is a margin, not a temperature.
                .Where(s => !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var name in names)
            {
                var hit = sensors.FirstOrDefault(s => s.Name == name);
                if (hit != null) return hit;
            }
            if (fallbackMax && sensors.Count > 0)
                return sensors.MaxBy(s => s.Value);
        }
        return null;
    }

    void Tick()
    {
        foreach (var hw in _computer.Hardware)
        {
            // One failing sensor (driver hiccup, device removed) must not kill the whole app.
            try
            {
                hw.Update();
                foreach (var sub in hw.SubHardware) sub.Update();
            }
            catch (Exception) { }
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
        _status.Text = _openError != null
            ? $"Falha ao abrir os sensores: {_openError}"
            : cpu.HasValue
            ? $"Atualiza a cada {IntervalMs / 1000}s · {DateTime.Now:HH:mm:ss}"
            : "Sem temperatura do CPU: instale o driver PawnIO (veja o README) e rode como admin.";
        _tray.Text = $"CPU {Format(cpu, "°C")} · GPU {Format(gpu, "°C")}";
        UpdateTrayIcon(cpu ?? gpu, cpu.HasValue ? _metrics[0] : _metrics[4]);

        if (_log != null)
        {
            try
            {
                _log.WriteLine(string.Join(',', [DateTime.Now.ToString("s"), .. values.Select(v => v?.ToString("0.0", CultureInfo.InvariantCulture) ?? "")]));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StopLog($"CSV parado: {ex.Message}");
            }
        }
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
            if (_log != null) return;
            try
            {
                var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(docs)) throw new IOException("pasta Documentos não encontrada");
                var dir = Path.Combine(docs, "TempMonitor");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"temps-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
                // CreateNew: never overwrite or follow an existing file with the same name.
                _log = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
                _log.WriteLine(string.Join(',', ["time", .. _metrics.Select(m => $"\"{m.Label} ({m.Unit})\"")]));
                _status.Text = $"Gravando em {file}";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                StopLog($"Não foi possível gravar o CSV: {ex.Message}");
            }
        }
        else
        {
            _log?.Dispose();
            _log = null;
        }
    }

    void StopLog(string message)
    {
        try { _log?.Dispose(); } catch (Exception) { }
        _log = null;
        _logBox.Checked = false; // re-enters ToggleLog, which is a no-op now that _log is null
        _status.Text = message;
        // The status line is rewritten every tick, so also tell the user explicitly.
        MessageBox.Show(this, message, "Temp Monitor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
