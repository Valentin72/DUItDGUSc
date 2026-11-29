using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Duit.Widgets
{
    internal static class Wp
    {
        public static string Get(WidgetPlacementConfig? cfg, string k, string d) =>
            cfg != null && cfg.Parameters.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : d;
    }

    public sealed class NumInputWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly TextBlock _val = new() { FontSize = 20, FontWeight = FontWeight.Bold, FontFamily = new FontFamily("Consolas"), Foreground = SolidColorBrush.Parse("#00E676"), HorizontalAlignment = HorizontalAlignment.Center };
        private InstrumentState? _st; private BareMetalTelemetry _tel;
        public string WidgetTitle => "Numeric Input"; public Control View => this;
        public NumInputWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg; Margin = new Thickness(4); Padding = new Thickness(8, 4); Background = SolidColorBrush.Parse("#111827"); BorderBrush = SolidColorBrush.Parse("#38BDF8"); BorderThickness = new Thickness(1.5); CornerRadius = new CornerRadius(6);
            string lbl = Wp.Get(_cfg, "Label", "Ввод"), u = Wp.Get(_cfg, "Unit", "");
            var sp = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(u) ? $"⌨ {lbl}" : $"⌨ {lbl} ({u})", FontSize = 11, Foreground = SolidColorBrush.Parse("#94A3B8"), HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(_val); Child = sp; PointerPressed += (_, _) => OpenPad();
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { _tel = d; int f = Math.Clamp(int.TryParse(Wp.Get(_cfg, "FracDigits", "2"), out var x) ? x : 2, 0, 5); _val.Text = (_st?.GetTag(Wp.Get(_cfg, "Var", "PsuVoltageSet"), 0, _tel) ?? 0).ToString($"F{f}", CultureInfo.InvariantCulture); }
        private async void OpenPad()
        {
            if (_st == null || TopLevel.GetTopLevel(this) is not Window owner) return;
            string tag = Wp.Get(_cfg, "Var", "PsuVoltageSet");
            double mn = double.TryParse(Wp.Get(_cfg, "Min", "0"), NumberStyles.Any, CultureInfo.InvariantCulture, out var a) ? a : 0;
            double mx = double.TryParse(Wp.Get(_cfg, "Max", "1000"), NumberStyles.Any, CultureInfo.InvariantCulture, out var b) ? b : 1000;
            var win = new Window { Title = $"{Wp.Get(_cfg, "Label", tag)} [{mn}..{mx}]", Width = 270, Height = 330, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = SolidColorBrush.Parse("#0F172A") };
            var tb = new TextBox { Text = _val.Text, FontSize = 20, FontFamily = new FontFamily("Consolas"), HorizontalContentAlignment = HorizontalAlignment.Right, Margin = new Thickness(6) };
            var g = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(6) }; g.Children.Add(tb);
            var pad = new UniformGrid { Columns = 3, Rows = 4 };
            foreach (var k in new[] { "7", "8", "9", "4", "5", "6", "1", "2", "3", ".", "0", "⌫" })
            {
                var btn = new Button { Content = k, FontSize = 16, FontWeight = FontWeight.Bold, Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
                btn.Click += (_, _) => tb.Text = k == "⌫" ? ((tb.Text?.Length ?? 0) > 0 ? tb.Text![..^1] : "") : (tb.Text ?? "") + k;
                pad.Children.Add(btn);
            }
            Grid.SetRow(pad, 1); g.Children.Add(pad);
            var ok = new Button { Content = "✔ ОК", Background = SolidColorBrush.Parse("#16A34A"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(4) };
            ok.Click += (_, _) => { if (double.TryParse((tb.Text ?? "").Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) _st.SetTag(tag, Math.Clamp(v, mn, mx)); win.Close(); };
            Grid.SetRow(ok, 2); g.Children.Add(ok); win.Content = g; await win.ShowDialog(owner);
        }
    }
    public sealed class DragSliderWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Slider _sl = new() { Minimum = 0, Maximum = 100 };
        private readonly TextBlock _hdr = new() { FontSize = 12, Foreground = SolidColorBrush.Parse("#E2E8F0") };
        private InstrumentState? _st; private bool _busy;
        public string WidgetTitle => "Touch Slider"; public Control View => this;
        public DragSliderWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg; Margin = new Thickness(4); Padding = new Thickness(8, 4); Background = SolidColorBrush.Parse("#111827"); BorderBrush = SolidColorBrush.Parse("#334155"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(6);
            _sl.Minimum = double.TryParse(Wp.Get(_cfg, "Min", "0"), NumberStyles.Any, CultureInfo.InvariantCulture, out var a) ? a : 0;
            _sl.Maximum = double.TryParse(Wp.Get(_cfg, "Max", "100"), NumberStyles.Any, CultureInfo.InvariantCulture, out var b) ? b : 100;
            var sp = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(_hdr); sp.Children.Add(_sl); Child = sp;
            _sl.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty && !_busy && _st != null) _st.SetTag(Wp.Get(_cfg, "Var", "PsuVoltageSet"), Math.Round(_sl.Value, 2)); };
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { string tag = Wp.Get(_cfg, "Var", "PsuVoltageSet"); double v = _st?.GetTag(tag, _sl.Minimum, d) ?? _sl.Minimum; _hdr.Text = $"{Wp.Get(_cfg, "Label", tag)}: {v:F1} {Wp.Get(_cfg, "Unit", "")}".Trim(); _busy = true; _sl.Value = Math.Clamp(v, _sl.Minimum, _sl.Maximum); _busy = false; }
    }

    public sealed class RtcClockWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly TextBlock _t = new() { FontSize = 18, FontWeight = FontWeight.Bold, FontFamily = new FontFamily("Consolas"), Foreground = SolidColorBrush.Parse("#38BDF8"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        public string WidgetTitle => "RTC Clock"; public Control View => this;
        public RtcClockWidget(WidgetPlacementConfig? cfg) { _cfg = cfg; Margin = new Thickness(4); Child = _t; Tick(); var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (_, _) => Tick(); tm.Start(); }
        private void Tick() { try { _t.Text = DateTime.Now.ToString(Wp.Get(_cfg, "Format", "dd.MM.yyyy  HH:mm:ss")); } catch { _t.Text = DateTime.Now.ToString("dd.MM.yyyy  HH:mm:ss"); } }
        public void Initialize(InstrumentState s, IDeviceTransport t) { } public void UpdateTelemetry(BareMetalTelemetry d) { }
    }

    public sealed class QrCodeWidget : Border, IInstrumentWidget
    {
        public string WidgetTitle => "QR Code"; public Control View => this;
        public QrCodeWidget(WidgetPlacementConfig? cfg)
        {
            Margin = new Thickness(4); string p = Wp.Get(cfg, "Text", "https://duit.local");
            var sp = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var box = new Border { Width = 72, Height = 72, Background = Brushes.White, CornerRadius = new CornerRadius(4), Padding = new Thickness(4) };
            var ug = new UniformGrid { Rows = 7, Columns = 7 }; int h = p.GetHashCode();
            for (int r = 0; r < 7; r++) for (int c = 0; c < 7; c++) ug.Children.Add(new Border { Background = ((r < 2 && c < 2) || (r < 2 && c > 4) || (r > 4 && c < 2) || (((h >> ((r * 7 + c) % 31)) & 1) == 1)) ? Brushes.Black : Brushes.White });
            box.Child = ug; sp.Children.Add(box); sp.Children.Add(new TextBlock { Text = p, FontSize = 10, Foreground = SolidColorBrush.Parse("#94A3B8"), HorizontalAlignment = HorizontalAlignment.Center }); Child = sp;
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { } public void UpdateTelemetry(BareMetalTelemetry d) { }
    }

    public sealed class TextVarWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg; private readonly TextBlock _v = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = SolidColorBrush.Parse("#E2E8F0"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; private InstrumentState? _st;
        public string WidgetTitle => "TextVar"; public Control View => this;
        public TextVarWidget(WidgetPlacementConfig? cfg) { _cfg = cfg; Margin = new Thickness(4); Child = _v; _v.Text = Wp.Get(_cfg, "Text", "ГОТОВ"); }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { string tag = Wp.Get(_cfg, "Var", ""); if (!string.IsNullOrEmpty(tag) && _st != null) _v.Text = $"{Wp.Get(_cfg, "Label", tag)}: {_st.GetTag(tag, 0, d):F0}"; }
    }

    public sealed class AnimationWidget : Border, IInstrumentWidget
    {
        private readonly Image _img = new() { Stretch = Stretch.Uniform }; private readonly List<Bitmap> _fr = new(); private int _i;
        public string WidgetTitle => "Animation"; public Control View => this;
        public AnimationWidget(WidgetPlacementConfig? cfg)
        {
            Margin = new Thickness(4); string p = Wp.Get(cfg, "Path", Wp.Get(cfg, "Source", "")); int ms = Math.Clamp(int.TryParse(Wp.Get(cfg, "IntervalMs", "150"), out var x) ? x : 150, 30, 5000);
            if (Directory.Exists(p)) foreach (var f in Directory.GetFiles(p).Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f)) try { _fr.Add(new Bitmap(f)); } catch { }
            else if (File.Exists(p)) try { _fr.Add(new Bitmap(p)); } catch { }
            if (_fr.Count > 0) { _img.Source = _fr.First(); Child = _img; if (_fr.Count > 1) { var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; tm.Tick += (_, _) => { _i = (_i + 1) % _fr.Count; _img.Source = _fr[_i]; }; tm.Start(); } }
            else { BorderBrush = SolidColorBrush.Parse("#FB7185"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(4); Child = new TextBlock { Text = "🎬 Анимация / GIF\n(укажите GIF или папку кадров)", Foreground = SolidColorBrush.Parse("#FDA4AF"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center }; }
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { } public void UpdateTelemetry(BareMetalTelemetry d) { }
    }
	    public sealed class VideoWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Image _screen = new() { Stretch = Stretch.Uniform };
        private readonly List<Bitmap> _frames = new();
        private readonly DispatcherTimer _timer = new();
        private readonly TextBlock _status = new() { FontSize = 11, Foreground = SolidColorBrush.Parse("#94A3B8"), HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Button _btnPlay = new() { Content = "▶ Воспроизвести", Padding = new Thickness(10, 4), Background = SolidColorBrush.Parse("#0284C7"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center };
        private InstrumentState? _st;
        private bool _playing;
        private int _frameIdx;

        public string WidgetTitle => "Video Player";
        public Control View => this;

        public VideoWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg;
            Margin = new Thickness(4);
            Padding = new Thickness(6);
            Background = SolidColorBrush.Parse("#090D16");
            BorderBrush = SolidColorBrush.Parse("#38BDF8");
            BorderThickness = new Thickness(1.5);
            CornerRadius = new CornerRadius(6);

            string path = Wp.Get(_cfg, "Path", Wp.Get(_cfg, "Source", ""));
            string vidId = Wp.Get(_cfg, "VideoId", "42");
            string fileLabel = string.IsNullOrWhiteSpace(path) ? string.Concat("ICL #", vidId) : Path.GetFileName(path);

            LoadPreviewFrames(path);

            var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
            if (_frames.Count > 0)
            {
                _screen.Source = _frames[0];
                grid.Children.Add(_screen);
            }
            else
            {
                var ph = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                ph.Children.Add(new TextBlock { Text = string.Concat("🎥 ВИДЕО: ", fileLabel), FontSize = 13, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#38BDF8"), HorizontalAlignment = HorizontalAlignment.Center });
                ph.Children.Add(_status);
                grid.Children.Add(ph);
            }

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            bar.Children.Add(_btnPlay);
            if (_frames.Count > 0) bar.Children.Add(_status);
            Grid.SetRow(bar, 1);
            grid.Children.Add(bar);
            Child = grid;

            _status.Text = _frames.Count > 0 ? $"Кадров: {_frames.Count}" : "Остановлено (DWIN 0x5A0A)";
            _timer.Interval = TimeSpan.FromMilliseconds(45);
            _timer.Tick += (_, _) =>
            {
                if (!_playing || _frames.Count == 0) return;
                _frameIdx = (_frameIdx + 1) % _frames.Count;
                _screen.Source = _frames[_frameIdx];
            };
            _btnPlay.Click += (_, _) => TogglePlay();
        }

        private void LoadPreviewFrames(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                if (Directory.Exists(path))
                {
                    foreach (var f in Directory.GetFiles(path).Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f).Take(120))
                        _frames.Add(new Bitmap(f));
                    return;
                }
                if (!File.Exists(path)) return;
                if (path.EndsWith(".icl", StringComparison.OrdinalIgnoreCase))
                {
                    // Читаем JPEG-кадры напрямую из DWIN DGUS_3 .icl
                    byte[] data = File.ReadAllBytes(path);
                    for (int i = 0; i < data.Length - 4 && _frames.Count < 120; i++)
                    {
                        if (data[i] == 0xFF && data[i + 1] == 0xD8 && data[i + 2] == 0xFF)
                        {
                            int end = i + 3;
                            while (end < data.Length - 1 && !(data[end] == 0xFF && data[end + 1] == 0xD9)) end++;
                            if (end < data.Length - 1)
                            {
                                using var ms = new MemoryStream(data, i, end + 2 - i);
                                _frames.Add(new Bitmap(ms));
                                i = end + 1;
                            }
                        }
                    }
                    return;
                }
                string tmp = Path.Combine(Path.GetTempPath(), "duit_prev_" + Math.Abs(path.GetHashCode()));
                if (!Directory.Exists(tmp) || Directory.GetFiles(tmp, "f_*.jpg").Length == 0)
                {
                    Directory.CreateDirectory(tmp);
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = File.Exists(@"dist\ffmpeg.exe") ? @"dist\ffmpeg.exe" : "ffmpeg",
                        Arguments = $"-y -i \"{path}\" -vf \"fps=15,scale=480:-1\" -t 8 -q:v 6 \"{Path.Combine(tmp, "f_%03d.jpg")}\"",
                        UseShellExecute = false, CreateNoWindow = true
                    };
                    using var p = System.Diagnostics.Process.Start(psi);
                    p?.WaitForExit(8000);
                }
                if (Directory.Exists(tmp))
                    foreach (var f in Directory.GetFiles(tmp, "f_*.jpg").OrderBy(f => f).Take(120))
                        _frames.Add(new Bitmap(f));
            }
            catch { }
        }

        private void TogglePlay()
        {
            _playing = !_playing;
            string tag = Wp.Get(_cfg, "Var", "");
            if (!string.IsNullOrEmpty(tag) && _st != null)
                _st.SetTag(tag, _playing ? 1 : 0);
            if (_playing) _timer.Start(); else _timer.Stop(); ushort vidId = ushort.TryParse(Wp.Get(_cfg, "VideoId", "42"), out var idv) ? idv : (ushort)42; UISeeker.MainWindow.DwinMirror.SyncVideo(0x6000, _playing, vidId);
            _btnPlay.Content = _playing ? "⏹ Стоп" : "▶ Воспроизвести";
            _btnPlay.Background = SolidColorBrush.Parse(_playing ? "#DC2626" : "#0284C7");
            _status.Text = _playing ? $"Воспроизведение ({_frames.Count} кадр.)..." : "Остановлено (DWIN 0x5A0A)";
        }

        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }

        public void UpdateTelemetry(BareMetalTelemetry d)
        {
            string tag = Wp.Get(_cfg, "Var", "");
            if (string.IsNullOrEmpty(tag) || _st == null) return;
            bool active = _st.GetTag(tag, 0, d) > 0.5;
            if (active != _playing)
            {
                _playing = active;
                if (_playing) _timer.Start(); else _timer.Stop(); ushort vidId = ushort.TryParse(Wp.Get(_cfg, "VideoId", "42"), out var idv) ? idv : (ushort)42; UISeeker.MainWindow.DwinMirror.SyncVideo(0x6000, _playing, vidId);
                _btnPlay.Content = _playing ? "⏹ Стоп" : "▶ Воспроизвести";
                _btnPlay.Background = SolidColorBrush.Parse(_playing ? "#DC2626" : "#0284C7");
                _status.Text = _playing ? $"Воспроизведение ({_frames.Count} кадр.)..." : "Остановлено (DWIN 0x5A0A)";
            }
        }
    }

    public sealed class ScrollTextWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Canvas _canvas = new() { ClipToBounds = true, Height = 26 };
        private readonly TextBlock _lbl = new() { FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = SolidColorBrush.Parse("#FBBF24") };
        private InstrumentState? _st;
        private double _x;
        public string WidgetTitle => "Scroll Text"; public Control View => this;
        public ScrollTextWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg; Margin = new Thickness(4); Padding = new Thickness(6, 2); Background = SolidColorBrush.Parse("#0B1120"); BorderBrush = SolidColorBrush.Parse("#334155"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(4);
            _lbl.Text = Wp.Get(_cfg, "Text", Wp.Get(_cfg, "Label", "Бегущая строка состояния прибора..."));
            _canvas.Children.Add(_lbl); Child = _canvas;
            int spd = Math.Clamp(int.TryParse(Wp.Get(_cfg, "Speed", "3"), out var s) ? s : 3, 1, 10);
            var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            tm.Tick += (_, _) => { double hostW = _canvas.Bounds.Width > 10 ? _canvas.Bounds.Width : 240; double txtW = _lbl.Bounds.Width > 10 ? _lbl.Bounds.Width : _lbl.Text!.Length * 8.5; _x -= spd * 0.8; if (_x < -txtW) _x = hostW; Canvas.SetLeft(_lbl, _x); Canvas.SetTop(_lbl, 3); };
            tm.Start();
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { string tag = Wp.Get(_cfg, "Var", ""); if (!string.IsNullOrEmpty(tag) && _st != null) _lbl.Text = $"{Wp.Get(_cfg, "Text", Wp.Get(_cfg, "Label", tag))}: {_st.GetTag(tag, 0, d):F1}"; }
    }

    public sealed class BitIconWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Border _lamp = new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = SolidColorBrush.Parse("#334155"), BorderBrush = SolidColorBrush.Parse("#64748B"), BorderThickness = new Thickness(1.5) };
        private readonly TextBlock _stateTxt = new() { FontSize = 11, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#94A3B8"), VerticalAlignment = VerticalAlignment.Center };
        private InstrumentState? _st;
        public string WidgetTitle => "Bit Icon"; public Control View => this;
        public BitIconWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg; Margin = new Thickness(4); Padding = new Thickness(8, 4); Background = SolidColorBrush.Parse("#111827"); BorderBrush = SolidColorBrush.Parse("#334155"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(6);
            int bit = Math.Clamp(int.TryParse(Wp.Get(_cfg, "Bit", "0"), out var b) ? b : 0, 0, 15);
            var sp = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = $"{Wp.Get(_cfg, "Label", Wp.Get(_cfg, "Var", $"Bit {bit}"))} [b{bit}]", FontSize = 11, Foreground = SolidColorBrush.Parse("#CBD5E1"), HorizontalAlignment = HorizontalAlignment.Center });
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(_lamp); row.Children.Add(_stateTxt); sp.Children.Add(row); Child = sp; _stateTxt.Text = "0 (ВЫКЛ)";
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { if (_st == null) return; int bit = Math.Clamp(int.TryParse(Wp.Get(_cfg, "Bit", "0"), out var b) ? b : 0, 0, 15); bool on = (((int)Math.Round(_st.GetTag(Wp.Get(_cfg, "Var", "FaultFlags"), 0, d)) >> bit) & 1) == 1; _lamp.Background = SolidColorBrush.Parse(on ? "#22C55E" : "#334155"); _lamp.BorderBrush = SolidColorBrush.Parse(on ? "#86EFAC" : "#64748B"); _stateTxt.Text = on ? "1 (ВКЛ)" : "0 (ВЫКЛ)"; _stateTxt.Foreground = SolidColorBrush.Parse(on ? "#4ADE80" : "#94A3B8"); }
    }

    public sealed class DialWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly Avalonia.Controls.Shapes.Line _needle = new() { StartPoint = new Point(60, 60), EndPoint = new Point(60, 18), Stroke = SolidColorBrush.Parse("#EF4444"), StrokeThickness = 3 };
        private readonly TextBlock _valTxt = new() { FontSize = 13, FontWeight = FontWeight.Bold, FontFamily = new FontFamily("Consolas"), Foreground = SolidColorBrush.Parse("#38BDF8"), HorizontalAlignment = HorizontalAlignment.Center };
        private InstrumentState? _st;
        public string WidgetTitle => "Dial Rotation"; public Control View => this;
        public DialWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg; Margin = new Thickness(4); Padding = new Thickness(6); Background = SolidColorBrush.Parse("#111827"); BorderBrush = SolidColorBrush.Parse("#334155"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(6);
            string lbl = Wp.Get(_cfg, "Label", Wp.Get(_cfg, "Var", "Dial")), u = Wp.Get(_cfg, "Unit", "");
            var cnv = new Canvas { Width = 120, Height = 85, HorizontalAlignment = HorizontalAlignment.Center };
            cnv.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 96, Height = 96, Stroke = SolidColorBrush.Parse("#475569"), StrokeThickness = 4, [Canvas.LeftProperty] = 12.0, [Canvas.TopProperty] = 12.0 });
            cnv.Children.Add(_needle);
            cnv.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 10, Height = 10, Fill = SolidColorBrush.Parse("#F8FAFC"), [Canvas.LeftProperty] = 55.0, [Canvas.TopProperty] = 55.0 });
            var sp = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(u) ? lbl : $"{lbl} ({u})", FontSize = 11, Foreground = SolidColorBrush.Parse("#CBD5E1"), HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(cnv); sp.Children.Add(_valTxt); Child = sp; _valTxt.Text = "0.0";
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { if (_st == null) return; double v = _st.GetTag(Wp.Get(_cfg, "Var", "Voltage"), 0, d); double mn = double.TryParse(Wp.Get(_cfg, "Min", "0"), NumberStyles.Any, CultureInfo.InvariantCulture, out var a) ? a : 0; double mx = double.TryParse(Wp.Get(_cfg, "Max", "100"), NumberStyles.Any, CultureInfo.InvariantCulture, out var b) ? b : 100; double a0 = double.TryParse(Wp.Get(_cfg, "AngleStart", "-135"), NumberStyles.Any, CultureInfo.InvariantCulture, out var s0) ? s0 : -135; double a1 = double.TryParse(Wp.Get(_cfg, "AngleEnd", "135"), NumberStyles.Any, CultureInfo.InvariantCulture, out var s1) ? s1 : 135; double ratio = Math.Clamp((v - mn) / Math.Max(0.0001, mx - mn), 0.0, 1.0); double rad = (a0 + ratio * (a1 - a0) - 90.0) * Math.PI / 180.0; _needle.EndPoint = new Point(60 + 40 * Math.Cos(rad), 60 + 40 * Math.Sin(rad)); _valTxt.Text = v.ToString("F1", CultureInfo.InvariantCulture); }
    }

    public sealed class BasicGraphicWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly TextBlock _info = new() { FontSize = 11, FontFamily = new FontFamily("Consolas"), Foreground = SolidColorBrush.Parse("#38BDF8"), HorizontalAlignment = HorizontalAlignment.Center };
        private InstrumentState? _st;
        public string WidgetTitle => "Basic Graphic"; public Control View => this;
        public BasicGraphicWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg; Margin = new Thickness(4); Padding = new Thickness(6); Background = SolidColorBrush.Parse("#090D16"); BorderBrush = SolidColorBrush.Parse("#22C55E"); BorderThickness = new Thickness(1.5); CornerRadius = new CornerRadius(6);
            string mode = Wp.Get(_cfg, "Mode", "2"); string modeName = mode switch { "1" => "Линия", "3" => "Заливка", "4" => "Окружность", _ => "Прямоугольник" };
            var sp = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = $"📐 {Wp.Get(_cfg, "Label", "Графика 0x5A21")} ({modeName})", FontSize = 11.5, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#4ADE80"), HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(_info); Child = sp; _info.Text = "DWIN VP Canvas";
        }
        public void Initialize(InstrumentState s, IDeviceTransport t) { _st = s; UpdateTelemetry(default); }
        public void UpdateTelemetry(BareMetalTelemetry d) { string tag = Wp.Get(_cfg, "Var", ""); if (!string.IsNullOrEmpty(tag) && _st != null) _info.Text = $"{tag} = {_st.GetTag(tag, 0, d):F0}"; }
    }
}