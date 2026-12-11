using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace TempMonitor;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        // Native controls (buttons, checkboxes, title bar) follow the Windows light/dark setting.
#pragma warning disable WFO5001
        Application.SetColorMode(SystemColorMode.System);
#pragma warning restore WFO5001
        Application.Run(new MainForm());
    }
}

/// <summary>One line in the table: how to find the sensor and how to show it.</summary>
record Metric(string Label, string Unit, Func<IComputer, ISensor?> Find, double Warn, double Hot);

/// <summary>
/// Design tokens: every color the UI paints comes from here. Values follow GitHub Primer and
/// meet WCAG 2.2 AA (4.5:1) for text on <see cref="Surface"/> and <see cref="Bg"/>.
/// </summary>
sealed record Theme(
    bool IsDark, Color Bg, Color Surface, Color Text, Color Muted, Color Border, Color Accent,
    Color Ok, Color Warn, Color Hot, Color NoticeBg, Color NoticeEdge)
{
    public static readonly Theme Light = new(false,
        Bg: Hex(0xF6F8FA), Surface: Hex(0xFFFFFF), Text: Hex(0x1F2328), Muted: Hex(0x59636E),
        Border: Hex(0xD1D9E0), Accent: Hex(0x0969DA),
        Ok: Hex(0x1A7F37), Warn: Hex(0x9A6700), Hot: Hex(0xCF222E),
        NoticeBg: Hex(0xFFF8C5), NoticeEdge: Hex(0x9A6700));

    public static readonly Theme Dark = new(true,
        Bg: Hex(0x151B23), Surface: Hex(0x1F2630), Text: Hex(0xE6EDF3), Muted: Hex(0x9EA7B3),
        Border: Hex(0x3D444D), Accent: Hex(0x58A6FF),
        Ok: Hex(0x3FB950), Warn: Hex(0xD29922), Hot: Hex(0xFF7B72),
        NoticeBg: Hex(0x2E2614), NoticeEdge: Hex(0xD29922));

    /// <summary>Same scale as the light theme: white text on these passes AA (tray icon).</summary>
    public static Color Badge(double? v, Metric m) =>
        v is null ? Light.Muted : v >= m.Hot ? Light.Hot : v >= m.Warn ? Light.Warn : Light.Ok;

    public Color For(double? v, Metric m) => v is null ? Muted : v >= m.Hot ? Hot : v >= m.Warn ? Warn : Ok;

    public static Theme FromSystem()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0 ? Dark : Light;
        }
        catch { return Light; }
    }

    static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
}

/// <summary>Spacing grid (4 px base, in logical pixels; scale with <c>LogicalToDeviceUnits</c>).</summary>
static class Space
{
    public const int Xs = 4, Sm = 8, Md = 12, Lg = 16, Xl = 24;
    public const int Row = 32, Radius = 8;
}

sealed class MainForm : Form
{
    const int IntervalMs = 1000;
    const string PawnIoCommand = "winget install --id namazso.PawnIO -e";

    readonly Computer _computer = new() { IsCpuEnabled = true, IsGpuEnabled = true };
    readonly SensorTable _table = new();
    readonly Notice _notice = new();
    readonly Label _status = new();
    readonly FlowLayoutPanel _bottom = new();
    readonly CheckBox _logBox = new();
    readonly NotifyIcon _tray = new();
    readonly System.Windows.Forms.Timer _timer = new();
    readonly List<Metric> _metrics;
    readonly double?[] _min;
    readonly double?[] _max;
    StreamWriter? _log;
    string? _openError;
    string? _logFile;
    Theme _theme = Theme.FromSystem();

    /// <summary>The table rows, in display order (index 0 = CPU temp, 4 = GPU temp are used by the tray).</summary>
    internal static List<Metric> CreateMetrics() =>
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

    public MainForm()
    {
        _metrics = CreateMetrics();
        _min = new double?[_metrics.Count];
        _max = new double?[_metrics.Count];

        // Sizes below are logical (96 DPI); ResumeLayout scales them to the monitor's DPI.
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Temp Monitor";
        Icon = AppIcon();
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(540, 500);
        MinimumSize = new Size(460, 440);
        StartPosition = FormStartPosition.CenterScreen;

        _table.Dock = DockStyle.Fill;

        _bottom.Dock = DockStyle.Bottom;
        _bottom.AutoSize = true;
        _bottom.WrapContents = true;
        _bottom.Padding = new Padding(Space.Sm, Space.Xs, Space.Sm, 0);
        var reset = new Button { Text = "Zerar mín/máx", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(Space.Md, Space.Xs + 2, Space.Md, Space.Xs + 2), Margin = new Padding(Space.Xs) };
        reset.Click += (_, _) => { Array.Clear(_min); Array.Clear(_max); };
        var top = new CheckBox { Text = "Sempre no topo", AutoSize = true, Margin = new Padding(Space.Md, Space.Md, 0, 0) };
        top.CheckedChanged += (_, _) => TopMost = top.Checked;
        _logBox.Text = "Gravar CSV";
        _logBox.AutoSize = true;
        _logBox.Margin = new Padding(Space.Md, Space.Md, 0, 0);
        _logBox.CheckedChanged += (_, _) => ToggleLog();
        _bottom.Controls.AddRange([reset, top, _logBox]);

        _status.Dock = DockStyle.Bottom;
        _status.AutoSize = false;
        _status.Height = 32;
        _status.AutoEllipsis = true;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Padding = new Padding(Space.Md, 0, Space.Md, Space.Xs);
        _status.Font = new Font(Font.FontFamily, 9f);

        _notice.Dock = DockStyle.Top;
        _notice.Visible = false;

        // Dock order: last added is laid out first, so the table fills what is left.
        Controls.Add(_table);
        Controls.Add(_notice);
        Controls.Add(_bottom);
        Controls.Add(_status);
        ResumeLayout(false);
        PerformLayout();

        // Tray: shows the CPU temperature as the icon; double-click brings the window back.
        _tray.Visible = true;
        _tray.Text = "Temp Monitor";
        _tray.DoubleClick += (_, _) => ShowFromTray();
        _tray.ContextMenuStrip = new ContextMenuStrip();
        _tray.ContextMenuStrip.Items.Add("Abrir", null, (_, _) => ShowFromTray());
        _tray.ContextMenuStrip.Items.Add("Sair", null, (_, _) => Close());
        Resize += (_, _) => { if (WindowState == FormWindowState.Minimized) Hide(); };

        ApplyTheme(_theme);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        // Open() can throw (no admin rights, missing/blocked driver): keep running with whatever sensors are readable.
        try { _computer.Open(); }
        catch (Exception ex) { _openError = $"Falha ao abrir os sensores: {ex.Message}"; }
        _table.SetSections(
            HardwareName(Cpu) ?? "não detectado",
            HardwareName(Gpus) ?? "não detectada");
        _timer.Interval = IntervalMs;
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        PerformLayout();
        FitHeight();
    }

    /// <summary>Opens tall enough to show every row (and the notice, when there is one) without clipping.</summary>
    void FitHeight()
    {
        int needed = _table.PreferredHeight + (_notice.Visible ? _notice.Height : 0) + _bottom.Height + _status.Height;
        var area = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size(ClientSize.Width, Math.Min(needed, area.Height - (Height - ClientSize.Height)));
    }

    static readonly HardwareType[] Cpu = SensorPicker.Cpu;
    static readonly HardwareType[] Gpus = SensorPicker.Gpus;

    string? HardwareName(HardwareType[] types) =>
        types.Select(t => _computer.Hardware.FirstOrDefault(h => h.HardwareType == t)?.Name).FirstOrDefault(n => n != null);

    static Icon AppIcon()
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("TempMonitor.app.ico");
        return stream != null ? new Icon(stream) : SystemIcons.Application;
    }

    static ISensor? Pick(IComputer c, HardwareType[] types, SensorType sensorType, bool fallbackMax, params string[] names) =>
        SensorPicker.Pick(c.Hardware, types, sensorType, fallbackMax, names);

    void Tick()
    {
        foreach (var hw in _computer.Hardware)
        {
            // A single flaky sensor read (driver hiccup, device removed) must not kill the timer.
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
            double? v = _metrics[i].Find(_computer)?.Value;
            values[i] = v;
            if (v.HasValue)
            {
                _min[i] = Math.Min(_min[i] ?? v.Value, v.Value);
                _max[i] = Math.Max(_max[i] ?? v.Value, v.Value);
            }
        }
        Render(values);

        if (_log != null)
        {
            try { _log.WriteLine(Formatting.CsvRow(DateTime.Now, values)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StopLog($"CSV parado: {ex.Message}"); }
        }
    }

    /// <summary>Pushes the latest readings to the table, notice, status line and tray.</summary>
    void Render(double?[] values)
    {
        _table.SetRows(_metrics.Select((m, i) => new SensorTable.Row(
            Section: i < 4 ? 0 : 1,
            Label: ShortLabel(m.Label),
            Now: Format(values[i], m.Unit),
            Min: Format(_min[i], m.Unit),
            Max: Format(_max[i], m.Unit),
            Value: values[i],
            Metric: m)).ToList());

        double? cpu = values[0];
        double? gpu = values[4];
        if (values.All(v => v is null))
            _notice.ShowMessage(
                "Nenhum sensor encontrado",
                "Não conseguimos ler CPU nem GPU neste PC. Instale o driver PawnIO e abra o app como administrador.",
                "Copiar comando de instalação", CopyPawnIoCommand);
        else if (!cpu.HasValue)
            _notice.ShowMessage(
                "Temperatura do CPU indisponível",
                "O Windows só libera esse sensor com o driver PawnIO instalado e o app rodando como administrador. A GPU continua funcionando.",
                "Copiar comando de instalação", CopyPawnIoCommand);
        else
            _notice.Visible = false;

        _status.Text = _openError ?? (_logFile != null
            ? $"Gravando CSV em {_logFile}"
            : $"Atualizado às {DateTime.Now:HH:mm:ss} · a cada {IntervalMs / 1000}s");
        _tray.Text = $"CPU {Format(cpu, "°C")} · GPU {Format(gpu, "°C")}";
        UpdateTrayIcon(cpu ?? gpu, cpu.HasValue ? _metrics[0] : _metrics[4]);
    }

    /// <summary>"CPU núcleo mais quente" → "Núcleo mais quente" (the section header already says CPU/GPU).</summary>
    static string ShortLabel(string label)
    {
        var s = label.StartsWith("CPU ") || label.StartsWith("GPU ") ? label[4..] : label;
        return s.Length > 0 ? char.ToUpper(s[0], CultureInfo.CurrentCulture) + s[1..] : s;
    }

    bool CopyPawnIoCommand()
    {
        try { Clipboard.SetText(PawnIoCommand); return true; }
        catch (ExternalException) { return false; }
    }

    static string Format(double? v, string unit) => Formatting.Format(v, unit);

    void ApplyTheme(Theme t)
    {
        _theme = t;
        BackColor = t.Bg;
        ForeColor = t.Text;
        _bottom.BackColor = t.Bg;
        _status.BackColor = t.Bg;
        _status.ForeColor = t.Muted;
        _table.Theme = t;
        _notice.Theme = t;
    }

    void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        var t = Theme.FromSystem();
        if (t != _theme) BeginInvoke(() => ApplyTheme(t));
    }

    void UpdateTrayIcon(double? value, Metric m)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            using var brush = new SolidBrush(Theme.Badge(value, m));
            using var shape = SensorTable.RoundRect(new RectangleF(0, 0, 32, 32), 6);
            g.FillPath(brush, shape);
            string text = value.HasValue ? Math.Round(value.Value).ToString("0") : "?";
            using var font = new Font("Segoe UI", text.Length > 2 ? 13f : 18f, FontStyle.Bold, GraphicsUnit.Pixel);
            var size = g.MeasureString(text, font);
            g.DrawString(text, font, Brushes.White, (32 - size.Width) / 2, (32 - size.Height) / 2);
        }
        IntPtr h = bmp.GetHicon();
        var old = _tray.Icon;
        try
        {
            // FromHandle doesn't own the HICON: clone it into an owned icon, then free the original handle.
            using var borrowed = Icon.FromHandle(h);
            _tray.Icon = (Icon)borrowed.Clone();
        }
        finally { DestroyIcon(h); }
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
                _log.WriteLine(Formatting.CsvHeader(_metrics.Select(m => (m.Label, m.Unit))));
                _logFile = file;
                _status.Text = $"Gravando CSV em {file}";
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
            _logFile = null;
        }
    }

    // Disk full, file removed, OneDrive lock...: stop logging instead of crashing the timer.
    void StopLog(string message)
    {
        try { _log?.Dispose(); } catch (Exception) { }
        _log = null;
        _logFile = null;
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
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _timer.Stop();
        _log?.Dispose();
        _log = null;
        _tray.Visible = false;
        _tray.Icon?.Dispose();
        _tray.ContextMenuStrip?.Dispose();
        _tray.Dispose();
        _timer.Dispose();
        try { _computer.Close(); } catch (Exception) { }
        base.OnFormClosed(e);
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
}

/// <summary>
/// The sensor table, painted by hand so it can follow the theme and scale with DPI:
/// column headers, a CPU and a GPU section (with the hardware name), and one row per metric.
/// </summary>
sealed class SensorTable : Control
{
    public sealed record Row(int Section, string Label, string Now, string Min, string Max, double? Value, Metric Metric);

    static readonly string[] SectionTitles = ["CPU", "GPU"];
    string[] _sectionNames = ["", ""];
    List<Row> _rows = [];
    Theme _theme = Theme.Light;
    Font? _bold, _small, _sectionFont;

    public SensorTable()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = "Sensores";
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Theme Theme
    {
        get => _theme;
        set { _theme = value; Invalidate(); }
    }

    public void SetSections(string cpuName, string gpuName)
    {
        _sectionNames = [cpuName, gpuName];
        Invalidate();
    }

    public void SetRows(List<Row> rows)
    {
        _rows = rows;
        // Screen readers get the same content the table paints.
        AccessibleDescription = string.Join("; ", rows.Select(r => $"{SectionTitles[r.Section]} {r.Label}: {r.Now} (mín {r.Min}, máx {r.Max})"));
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        _bold?.Dispose(); _small?.Dispose(); _sectionFont?.Dispose();
        _bold = _small = _sectionFont = null;
        base.OnFontChanged(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _bold?.Dispose(); _small?.Dispose(); _sectionFont?.Dispose(); }
        base.Dispose(disposing);
    }

    int Dp(int logical) => LogicalToDeviceUnits(logical);

    int ContentHeight => Dp(Space.Xl + Space.Sm) + _sectionNames.Length * Dp(Space.Row + Space.Xs) + _rows.Count * Dp(Space.Row) + Dp(Space.Sm);

    /// <summary>Height that shows the whole card, margins included.</summary>
    public int PreferredHeight => Dp(Space.Md) + ContentHeight + Dp(Space.Md);

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = _theme;
        var g = e.Graphics;
        g.Clear(t.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        _bold ??= new Font(Font, FontStyle.Bold);
        _small ??= new Font(Font.FontFamily, Font.Size * 0.85f);
        _sectionFont ??= new Font(Font.FontFamily, Font.Size, FontStyle.Bold);

        int headerH = Dp(Space.Xl + Space.Sm), sectionH = Dp(Space.Row + Space.Xs), rowH = Dp(Space.Row);
        int contentH = ContentHeight;

        var card = new Rectangle(Dp(Space.Md), Dp(Space.Md), Width - 2 * Dp(Space.Md), Math.Min(contentH, Height - Dp(Space.Md)));
        if (card.Width <= 0 || card.Height <= 0) return;
        using (var path = RoundRect(card, Dp(Space.Radius)))
        using (var fill = new SolidBrush(t.Surface))
        using (var edge = new Pen(t.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
            g.SetClip(path);
        }

        int left = card.Left + Dp(Space.Lg), right = card.Right - Dp(Space.Lg);
        var max = new Rectangle(right - Dp(72), 0, Dp(72), 0);
        var min = new Rectangle(max.Left - Dp(72), 0, Dp(72), 0);
        var now = new Rectangle(min.Left - Dp(88), 0, Dp(88), 0);
        int labelLeft = left + Dp(Space.Lg);

        const TextFormatFlags Base = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        const TextFormatFlags Right = Base | TextFormatFlags.Right;
        Rectangle At(Rectangle col, int y, int h) => new(col.Left, y, col.Width, h);

        using var line = new Pen(t.Border);
        int y = card.Top;

        // Column headers.
        TextRenderer.DrawText(g, "Sensor", _small, new Rectangle(left, y, now.Left - left, headerH), t.Muted, Base);
        TextRenderer.DrawText(g, "Agora", _small, At(now, y, headerH), t.Muted, Right);
        TextRenderer.DrawText(g, "Mín", _small, At(min, y, headerH), t.Muted, Right);
        TextRenderer.DrawText(g, "Máx", _small, At(max, y, headerH), t.Muted, Right);
        y += headerH;
        g.DrawLine(line, card.Left, y, card.Right, y);

        for (int s = 0; s < _sectionNames.Length; s++)
        {
            // Section header: "CPU" in bold, hardware name muted next to it.
            var titleSize = TextRenderer.MeasureText(g, SectionTitles[s], _sectionFont, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, SectionTitles[s], _sectionFont, new Rectangle(left, y, titleSize.Width + Dp(Space.Xs), sectionH), t.Text, Base | TextFormatFlags.NoPadding);
            int nameLeft = left + titleSize.Width + Dp(Space.Sm);
            TextRenderer.DrawText(g, _sectionNames[s], _small, new Rectangle(nameLeft, y, right - nameLeft, sectionH), t.Muted, Base);
            y += sectionH;

            var rows = _rows.Where(r => r.Section == s).ToList();
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var state = t.For(r.Value, r.Metric);

                // State dot: same color as the value, so the row reads at a glance.
                int dot = Dp(Space.Sm);
                using (var b = new SolidBrush(state))
                    g.FillEllipse(b, left, y + (rowH - dot) / 2, dot, dot);

                TextRenderer.DrawText(g, r.Label, Font, new Rectangle(labelLeft, y, now.Left - labelLeft, rowH), t.Text, Base);
                TextRenderer.DrawText(g, r.Now, r.Value.HasValue ? _bold : Font, At(now, y, rowH), state, Right);
                TextRenderer.DrawText(g, r.Min, Font, At(min, y, rowH), t.Muted, Right);
                TextRenderer.DrawText(g, r.Max, Font, At(max, y, rowH), t.Muted, Right);
                y += rowH;
                if (i < rows.Count - 1)
                    g.DrawLine(line, labelLeft, y, card.Right - Dp(Space.Lg), y);
            }
            if (s < _sectionNames.Length - 1)
            {
                y += Dp(Space.Xs);
                g.DrawLine(line, card.Left, y, card.Right, y);
            }
        }
        g.ResetClip();
    }
}

/// <summary>Friendly inline notice (title, explanation and one action) shown above the table.</summary>
sealed class Notice : Control
{
    readonly LinkLabel _action = new() { AutoSize = true, LinkBehavior = LinkBehavior.HoverUnderline };
    readonly System.Windows.Forms.Timer _revert = new() { Interval = 2000 };
    string _title = "", _body = "", _actionText = "";
    Func<bool>? _onAction;
    Theme _theme = Theme.Light;
    Font? _bold;

    public Notice()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.Alert;
        Controls.Add(_action);
        _action.LinkClicked += (_, _) =>
        {
            if (_onAction?.Invoke() != true) return;
            _action.Text = "Copiado! Cole no PowerShell como administrador.";
            _revert.Stop(); _revert.Start();
            PerformLayout();
        };
        _revert.Tick += (_, _) => { _revert.Stop(); _action.Text = _actionText; PerformLayout(); };
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Theme Theme
    {
        get => _theme;
        set
        {
            _theme = value;
            BackColor = value.Bg;
            _action.BackColor = value.NoticeBg;
            _action.LinkColor = _action.ActiveLinkColor = _action.VisitedLinkColor = value.Accent;
            Invalidate();
        }
    }

    public void ShowMessage(string title, string body, string actionText, Func<bool> onAction)
    {
        bool changed = title != _title || body != _body;
        _title = title; _body = body; _actionText = actionText; _onAction = onAction;
        AccessibleName = title;
        AccessibleDescription = body;
        if (!_revert.Enabled) _action.Text = actionText;
        Visible = true;
        if (changed) { PerformLayout(); Invalidate(); }
    }

    int Dp(int logical) => LogicalToDeviceUnits(logical);

    Rectangle Box => new(Dp(Space.Md), Dp(Space.Md), Width - 2 * Dp(Space.Md), Height - Dp(Space.Md));
    int TextLeft => Box.Left + Dp(Space.Lg + Space.Xs);
    int TextWidth => Math.Max(1, Box.Right - Dp(Space.Lg) - TextLeft);

    protected override void OnFontChanged(EventArgs e)
    {
        _bold?.Dispose(); _bold = null;
        base.OnFontChanged(e);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _bold ??= new Font(Font, FontStyle.Bold);
        const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int titleH = TextRenderer.MeasureText(_title, _bold, new Size(TextWidth, 0), wrap).Height;
        int bodyH = TextRenderer.MeasureText(_body, Font, new Size(TextWidth, 0), wrap).Height;
        int y = Dp(Space.Md) + Dp(Space.Md) + titleH + Dp(Space.Xs) + bodyH + Dp(Space.Sm);
        _action.Location = new Point(TextLeft - _action.Margin.Left, y);
        int h = y + _action.PreferredHeight + Dp(Space.Md);
        if (Height != h) Height = h;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = _theme;
        var g = e.Graphics;
        g.Clear(t.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _bold ??= new Font(Font, FontStyle.Bold);

        var box = Box;
        using (var path = SensorTable.RoundRect(box, Dp(Space.Radius)))
        using (var fill = new SolidBrush(t.NoticeBg))
        using (var edge = new Pen(t.NoticeEdge))
        {
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
            // Accent bar on the left edge.
            g.SetClip(path);
            using var bar = new SolidBrush(t.NoticeEdge);
            g.FillRectangle(bar, box.Left, box.Top, Dp(Space.Xs), box.Height);
            g.ResetClip();
        }

        const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int y = box.Top + Dp(Space.Md);
        var titleSize = TextRenderer.MeasureText(_title, _bold, new Size(TextWidth, 0), wrap);
        TextRenderer.DrawText(g, _title, _bold, new Rectangle(TextLeft, y, TextWidth, titleSize.Height), t.Text, wrap);
        y += titleSize.Height + Dp(Space.Xs);
        var bodySize = TextRenderer.MeasureText(_body, Font, new Size(TextWidth, 0), wrap);
        TextRenderer.DrawText(g, _body, Font, new Rectangle(TextLeft, y, TextWidth, bodySize.Height), t.Text, wrap);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _bold?.Dispose(); _revert.Dispose(); }
        base.Dispose(disposing);
    }
}
