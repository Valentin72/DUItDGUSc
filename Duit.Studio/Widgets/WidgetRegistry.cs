using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Duit.Widgets
{
    public record WidgetDescriptor(string Key, string DisplayName, Func<WidgetPlacementConfig?, IInstrumentWidget> Factory);

    public sealed class BasicControlWidget : Border, IInstrumentWidget
    {
        public string WidgetTitle { get; }
        public Control View => this;
        public BasicControlWidget(string title, Control content) { WidgetTitle = title; Child = content; }
        public void Initialize(InstrumentState state, IDeviceTransport transport) { }
        public void UpdateTelemetry(BareMetalTelemetry data) { }
    }

    public sealed class ArtisticVariableWidget : Border, IInstrumentWidget
    {
        private readonly WidgetPlacementConfig? _cfg;
        private readonly StackPanel _digitsRow = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        private readonly Dictionary<char, Bitmap?> _sprites = new();
        private InstrumentState? _state;
        private BareMetalTelemetry _lastTel;
        private string _lastFormatted = "";

        public string WidgetTitle => "Artistic Variable (Counter)";
        public Control View => this;

        public ArtisticVariableWidget(WidgetPlacementConfig? cfg)
        {
            _cfg = cfg;
            Margin = new Thickness(4);
            Child = _digitsRow;
            LoadSprites();
            RenderNumber(12.34);
        }

        public void Initialize(InstrumentState state, IDeviceTransport transport) { _state = state; UpdateTelemetry(default); }

        public void UpdateTelemetry(BareMetalTelemetry data)
        {
            _lastTel = data;
            string varName = GetParam("Var", "Voltage");
            double val = ReadNumericValue(varName);
            RenderNumber(val);
        }

        private string GetParam(string key, string def) =>
            _cfg != null && _cfg.Parameters.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : def;

        private double ReadNumericValue(string name) => _state?.GetTag(name, 0.0, _lastTel) ?? 0.0;
        private void LoadSprites()
        {
            _sprites.Clear();
            string folder = GetParam("Folder", "");
            if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder)) return;

            for (char c = '0'; c <= '9'; c++)
                TryLoadSprite(c, System.IO.Path.Combine(folder, $"{c}.png"));
            TryLoadSprite('.', System.IO.Path.Combine(folder, "dot.png"));
            TryLoadSprite('-', System.IO.Path.Combine(folder, "minus.png"));
        }

        private void TryLoadSprite(char ch, string path)
        {
            if (System.IO.File.Exists(path)) _sprites[ch] = new Bitmap(path);
        }

        private void RenderNumber(double val)
        {
            int intDigits = Math.Clamp(int.TryParse(GetParam("IntDigits", "3"), out var id) ? id : 3, 1, 10);
            int fracDigits = Math.Clamp(int.TryParse(GetParam("FracDigits", "2"), out var fd) ? fd : 2, 0, 6);
            bool padZeros = GetParam("PadZeros", "1") == "1";
            double h = Math.Clamp(double.TryParse(GetParam("DigitHeight", "54"), out var dh) ? dh : 54, 18, 180);

            bool neg = val < 0;
            double abs = Math.Abs(val);
            string fmt = fracDigits > 0 ? $"F{fracDigits}" : "F0";
            string raw = abs.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);

            int dotIdx = raw.IndexOf('.');
            string rawInt = dotIdx >= 0 ? raw.Substring(0, dotIdx) : raw;
            string rawFrac = dotIdx >= 0 ? raw.Substring(dotIdx + 1) : "";

            string intPart = padZeros ? rawInt.PadLeft(intDigits, '0') : rawInt.PadLeft(intDigits, ' ');
            string full = (neg ? "-" : "") + intPart + (fracDigits > 0 && rawFrac.Length > 0 ? "." + rawFrac : "");

            if (full == _lastFormatted) return;
            _lastFormatted = full;

            _digitsRow.Children.Clear();
            foreach (char ch in full)
            {
                if (_sprites.TryGetValue(ch, out var bmp) && bmp != null)
                {
                    _digitsRow.Children.Add(new Image { Source = bmp, Height = h, Stretch = Stretch.Uniform });
                }
                else
                {
                    bool isDot = ch == '.';
                    _digitsRow.Children.Add(new Border
                    {
                        Width = isDot ? h * 0.28 : h * 0.62,
                        Height = h,
                        Background = SolidColorBrush.Parse(ch == ' ' ? "Transparent" : "#161E27"),
                        BorderBrush = SolidColorBrush.Parse(ch == ' ' ? "Transparent" : "#2B394A"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Child = new TextBlock
                        {
                            Text = ch.ToString(),
                            FontSize = h * 0.68,
                            FontWeight = FontWeight.Bold,
                            FontFamily = new FontFamily("Consolas"),
                            Foreground = SolidColorBrush.Parse("#00E676"),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    });
                }
            }
        }
    }

    public static class WidgetRegistry
    {
        private static readonly Dictionary<string, WidgetDescriptor> _descriptors = new();
        public static IEnumerable<WidgetDescriptor> AvailableWidgets => _descriptors.Values;

        public static void Register(string key, string displayName, Func<IInstrumentWidget> factory) =>
            _descriptors[key] = new WidgetDescriptor(key, displayName, _ => factory());

        public static void RegisterBasic(string key, string displayName, Func<WidgetPlacementConfig?, Control> builder) =>
            _descriptors[key] = new WidgetDescriptor(key, displayName, cfg => new BasicControlWidget(displayName, builder(cfg)));

        public static IInstrumentWidget Create(string key, InstrumentState state, IDeviceTransport transport, WidgetPlacementConfig? cfg = null)
        {
            var widget = _descriptors.TryGetValue(key, out var desc) ? desc.Factory(cfg) : new PlaceholderWidget(key);
            widget.Initialize(state, transport);
            return widget;
        }

		public static void RegisterDefaults()
        {
            // Базовые виджеты
            RegisterBasic("Basic.Text", "Базовый: Текстовый блок", BuildBasicText);
            RegisterBasic("Basic.Image", "Базовый: Картинка / Схема", BuildBasicImage);
            RegisterBasic("Basic.Progress", "Базовый: Шкала / Прогресс", BuildBasicProgress);
            RegisterBasic("Basic.Box", "Базовый: Пустая рамка / Отступ", _ => new Border { BorderBrush = SolidColorBrush.Parse("#2B394A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(4) });
            _descriptors["Basic.ArtisticVar"] = new WidgetDescriptor("Basic.ArtisticVar", "Базовый: Artistic Variable (Счетчик 0..9)", cfg => new ArtisticVariableWidget(cfg));
            _descriptors["Basic.IconVar"] = new WidgetDescriptor("Basic.IconVar", "Базовый: Иконка состояний (Bit/Var Icon)", cfg => new IconVariableWidget(cfg));
            _descriptors["Basic.Gauge"] = new WidgetDescriptor("Basic.Gauge", "Базовый: Аналоговая шкала (Arc Gauge)", cfg => new AnalogGaugeWidget(cfg));
            _descriptors["Basic.Svg"] = new WidgetDescriptor("Basic.Svg", "Базовый: Векторная схема (SVG)", cfg => new SvgMimicWidget(cfg));
            _descriptors["Basic.SpinBox"] = new WidgetDescriptor("Basic.SpinBox", "Базовый: Уставка энкодера (SpinBox)", cfg => new EncoderSpinBoxWidget(cfg));
            RegisterBasic("Basic.Button", "Базовый: Кнопка DWIN (Touch)", BuildBasicButton);
            _descriptors["Basic.NumInput"] = new WidgetDescriptor("Basic.NumInput", "Базовый: Ввод числа с клавиатуры (NumInput)", cfg => new NumInputWidget(cfg));
            _descriptors["Basic.DragSlider"] = new WidgetDescriptor("Basic.DragSlider", "Базовый: Сенсорный ползунок (DragSlider)", cfg => new DragSliderWidget(cfg));
            _descriptors["Basic.Clock"] = new WidgetDescriptor("Basic.Clock", "Базовый: Часы и дата (RTC Clock)", cfg => new RtcClockWidget(cfg));
            _descriptors["Basic.QrCode"] = new WidgetDescriptor("Basic.QrCode", "Базовый: QR-код (QrCode)", cfg => new QrCodeWidget(cfg));
            _descriptors["Basic.TextVar"] = new WidgetDescriptor("Basic.TextVar", "Базовый: Динамический текст (TextVar)", cfg => new TextVarWidget(cfg));
            _descriptors["Basic.Animation"] = new WidgetDescriptor("Basic.Animation", "Базовый: Анимация / GIF (Animation)", cfg => new AnimationWidget(cfg));
			_descriptors["Basic.Video"] = new WidgetDescriptor("Basic.Video", "Базовый: Видеоплеер AVI (Video)", cfg => new VideoWidget(cfg));
			_descriptors["Basic.ScrollText"] = new WidgetDescriptor("Basic.ScrollText", "Базовый: Бегущая строка (ScrollText)", cfg => new ScrollTextWidget(cfg));
            _descriptors["Basic.Dial"] = new WidgetDescriptor("Basic.Dial", "Базовый: Стрелочный прибор (Dial 0x5A04)", cfg => new DialWidget(cfg));
            _descriptors["Basic.BitIcon"] = new WidgetDescriptor("Basic.BitIcon", "Базовый: Битовый индикатор (BitIcon 0..15)", cfg => new BitIconWidget(cfg));
            _descriptors["Basic.Graphic"] = new WidgetDescriptor("Basic.Graphic", "Базовый: Динамическая графика (Graphic 0x5A21)", cfg => new BasicGraphicWidget(cfg));

            // РЗА, CPC 100 и РЕТОМ-21/25

            // Приборы, осциллографы и калибровка
            Register("Settings.Form", "Уставки: Форма параметров (ПОДАЧА)", () => new SettingsFormWidget());
			_descriptors["Multimeter.Single"] = new WidgetDescriptor("Multimeter.Single", "Мультиметр: Один крупный параметр (U/I/Z/P)", cfg => new SingleMeterWidget(cfg));
			_descriptors["Basic.TagText"] = new WidgetDescriptor("Basic.TagText", "Базовый: Ячейка значения или режима", cfg => new TagTextWidget(cfg));

        }


        private static Control BuildBasicText(WidgetPlacementConfig? cfg)
        {
            string text = "Текстовый блок", color = "#E0E6ED", fsStr = "18";
            cfg?.Parameters.TryGetValue("Text", out text!);
            cfg?.Parameters.TryGetValue("Color", out color!);
            cfg?.Parameters.TryGetValue("FontSize", out fsStr!);
            double fs = double.TryParse(fsStr, out var v) ? v : 18;
            string resolvedText = string.IsNullOrEmpty(text)
                ? "Текстовый блок"
                : text.Replace("\\n", "\n").Replace("\\N", "\n");

            return new Border
            {
                Padding = new Thickness(8),
                Child = new TextBlock
                {
                    Text = resolvedText,
                    FontSize = fs,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = SolidColorBrush.Parse(string.IsNullOrEmpty(color) ? "#E0E6ED" : color),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
        }


        private static Control BuildBasicImage(WidgetPlacementConfig? cfg)
        {
            string? path = null; cfg?.Parameters.TryGetValue("Path", out path);
            if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                return new Image { Source = new Bitmap(path), Stretch = Stretch.Uniform, Margin = new Thickness(4) };
            return new Border { BorderBrush = SolidColorBrush.Parse("#37474F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(4), Child = new TextBlock { Text = "🖼 Картинка\n(выберите файл в конструкторе)", Foreground = SolidColorBrush.Parse("#90A4AE"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center } };
        }

        private static Control BuildBasicProgress(WidgetPlacementConfig? cfg)
        {
            string lbl = "Прогресс", valStr = "65";
            cfg?.Parameters.TryGetValue("Label", out lbl!);
            cfg?.Parameters.TryGetValue("Value", out valStr!);
            double val = double.TryParse(valStr, out var v) ? v : 65;
            var sp = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12) };
            sp.Children.Add(new TextBlock { Text = $"{(string.IsNullOrEmpty(lbl) ? "Прогресс" : lbl)}: {val:F0}%", Foreground = Brushes.White, FontSize = 14 });
            sp.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100, Value = val, Height = 18 });
            return sp;
        }
		private static Control BuildBasicButton(WidgetPlacementConfig? cfg)
        {
            string lbl = "КНОПКА";
            string style = "Accent";
            string action = "";
            string param = "";
            cfg?.Parameters.TryGetValue("Label", out lbl!);
            cfg?.Parameters.TryGetValue("Style", out style!);
            cfg?.Parameters.TryGetValue("Action", out action!);
            cfg?.Parameters.TryGetValue("Param", out param!);

            string bgHex = style?.ToLowerInvariant() switch
            {
                "active" => "#16A34A",
                "danger" => "#DC2626",
                _ => "#0284C7"
            };

            var btn = new Button
            {
                Content = string.IsNullOrWhiteSpace(lbl) ? "КНОПКА" : lbl.Replace("\\n", "\n"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4),
                Background = SolidColorBrush.Parse(bgHex),
                Foreground = Brushes.White,
                FontWeight = FontWeight.Bold,
                CornerRadius = new CornerRadius(6)
            };

            btn.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(action) || string.IsNullOrWhiteSpace(param)) return;
                if (TopLevel.GetTopLevel(btn)?.DataContext is InstrumentState st)
                {
                    if (action.Equals("ToggleTag", StringComparison.OrdinalIgnoreCase))
                        st.SetTag(param, st.GetTag(param, 0) > 0.5 ? 0 : 1);
                    else if (action.Equals("StepTag", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = param.Split(':');
                        if (parts.Length == 2 && double.TryParse(parts[1], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double delta))
                            st.SetTag(parts[0], st.GetTag(parts[0], 0) + delta);
                    }
                    else if (action.Equals("SetTag", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = param.Split('=');
                        if (parts.Length == 2 && double.TryParse(parts[1], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                            st.SetTag(parts[0], val);
                    }
                }
            };
            return btn;
        }
    }
}




