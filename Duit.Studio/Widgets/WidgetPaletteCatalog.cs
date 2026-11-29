using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Layout;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Duit.Widgets
{
    public record PaletteWidgetItem(
        string Key,
        string RawTitle,
        string Category,
        string SvgPathData,
        string AccentHex,
                bool IsComposite = false,
        CompositeTemplateDto? CompositeTemplate = null
    )
    {
                        public string RussianTitle => !StudioLoc.IsEn ? RawTitle : RawTitle switch
        {
            "Текстовый блок" => "Text Block",
            "Картинка / Схема" => "Image / Diagram",
            "Ползунок / Шкала (0..100%)" => "Progress Bar (0..100%)",
            "Рамка / Контейнер" => "Frame / Container",
            _ when RawTitle.Contains("LCD") => "Large LCD Counter (0..9)",
            "Индикатор состояний" => "State Indicator",
            "Круговая шкала" => "Arc Gauge",
            "Векторная схема (SVG)" => "Vector Diagram (SVG)",
            "Уставка с +/- (SpinBox)" => "Encoder SpinBox (+/-)",
            "Кнопка DWIN (Touch)" => "DWIN Touch Button",
            "Ввод с клавиатуры (NumInput)" => "Numeric Input",
            "Сенсорный ползунок (Touch)" => "Touch Slider (Touch)",
            "Часы и дата (RTC)" => "Clock & Date (RTC)",
            "QR-код (Паспорт / URL)" => "QR Code (Passport / URL)",
            "Динамический текст (TextVar)" => "Dynamic Text (TextVar)",
            "Анимация / GIF / Кадры" => "Animation / GIF / Frames",
            "Видеоплеер AVI (Video)" => "AVI Video Player (Video)",
            "Бегущая строка (ScrollText)" => "Scrolling Text (ScrollText)",
            "Стрелочный прибор (Dial)" => "Analog Dial (Dial)",
            "Битовый индикатор (BitIcon)" => "Bit Indicator (BitIcon)",
            "Динамическая графика (Graphic)" => "Dynamic Graphic (Graphic)",
            "Осциллограф / График (Curve)" => "Waveform / Chart (Curve)",
            "Форма уставок" => "Settings Form",
            "Мультиметр: Один параметр" => "Single Parameter Meter",
            _ => RawTitle
        };
    }

	public class CompositeTemplateDto
    {
        public string Name { get; set; } = "";
        public string Title { get; set; } = "";
        public string Grid { get; set; } = "3x3";
        public string ZoneColor { get; set; } = "#16A34A";
        public string ActiveWhen { get; set; } = "";
        public string ActiveStrokeColor { get; set; } = "#22C55E";
        public List<int[]> ActiveCells { get; set; } = new();
        public List<SoftKeyId> PolySoftKeys { get; set; } = new();
        public Dictionary<string, string> Defaults { get; set; } = new();
        public Dictionary<SoftKeyId, SoftKeyConfig> SoftKeys { get; set; } = new();
        public List<CompositeChildDto> Widgets { get; set; } = new();
    }


    public class CompositeChildDto
    {
        public string Type { get; set; } = "";
        public int[] Cell { get; set; } = new[] { 0, 0 };
        public int[] Span { get; set; } = Array.Empty<int>();
        public Dictionary<string, string>? Params { get; set; }
    }

    public static class WidgetPaletteCatalog
    {
        public static readonly string[] DwinPrimitiveKeys =
        {
            "Basic.ArtisticVar",
            "Basic.SpinBox",
            "Basic.Progress",
            "Basic.Curve",
            "Basic.Button",
            "Basic.IconVar",
            "Basic.TagText",
            "Basic.Gauge",
            "Basic.Text",
            "Basic.Svg",
            "Basic.NumInput",
            "Basic.DragSlider",
            "Basic.Clock",
            "Basic.QrCode",
            "Basic.TextVar",
            "Basic.Animation",
			"Basic.Video",
            "Basic.ScrollText",
			"Basic.BitIcon",
            "Basic.Dial",
            "Basic.Graphic",

        };

        private static readonly Dictionary<string, (string Title, string Cat, string Svg, string Color)> Meta = new()
        {
            ["Basic.TagText"] = ("Ячейка значения / режима", StudioLoc.T("Базовые", "Basic"), "M4 6h16v3H4V6zm0 6h10v6H4v-6zm12 0h4v6h-4v-6z", "#38BDF8"),
            ["Basic.Button"] = ("Кнопка DWIN (Touch)", StudioLoc.T("Базовые", "Basic"), "M4 7h16v10H4V7zm3 4v2h10v-2H7z", "#F59E0B"),
            ["Basic.Curve"] = ("Осциллограф / График (Curve)", StudioLoc.T("Базовые", "Basic"), "M2 12h3l3-7 4 14 4-10 3 3h3", "#00E676"),
            ["Multimeter.Single"] = ("Мультиметр: Один параметр", StudioLoc.T("Приборы", "Instruments"), "M3 5h18v14H3V5zm4 5v4h10v-4H7z", "#00E676"),
            ["Basic.Text"] = ("Текстовый блок", StudioLoc.T("Базовые", "Basic"), "M4 6h16v2H4zm0 5h16v2H4zm0 5h10v2H4z", "#E0E6ED"),
            ["Basic.Image"] = (StudioLoc.T("Картинка / Схема", "Image / Diagram"), StudioLoc.T("Базовые", "Basic"), "M21 19V5c0-1.1-.9-2-2-2H5c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h14c1.1 0 2-.9 2-2zM8.5 13.5l2.5 3.01L14.5 12l4.5 6H5l3.5-4.5z", "#7C9388"),
            ["Basic.Progress"] = ("Ползунок / Шкала (0..100%)", StudioLoc.T("Базовые", "Basic"), "M2 9h20v6H2V9zm2 2v2h10v-2H4z", "#69F0AE"),
            ["Basic.Box"] = ("Рамка / Контейнер", StudioLoc.T("Базовые", "Basic"), "M3 3h18v18H3V3zm2 2v14h14V5H5z", "#90A4AE"),
            ["Basic.ArtisticVar"] = ("Большой LCD счетчик (0..9)", StudioLoc.T("Базовые", "Basic"), "M4 5h4v14H4V5zm6 0h4v14h-4V5zm6 0h4v14h-4V5z", "#8EA69B"),
            ["Basic.IconVar"] = ("Индикатор состояний", StudioLoc.T("Базовые", "Basic"), "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm-1 14l-4-4 1.4-1.4L11 13.2l5.6-5.6L18 9l-7 7z", "#FFD166"),
            ["Basic.Gauge"] = ("Круговая шкала", StudioLoc.T("Базовые", "Basic"), "M12 4a8 8 0 0 0-8 8h2a6 6 0 1 1 12 0h2a8 8 0 0 0-8-8zm0 4l-3 5h6l-3-5z", "#7C9388"),
            ["Basic.SpinBox"] = ("Уставка с +/- (SpinBox)", StudioLoc.T("Базовые", "Basic"), "M7 10l5-5 5 5H7zm10 4l-5 5-5-5h10z", "#FFD166"),
            ["Basic.Svg"] = ("Векторная схема (SVG)", StudioLoc.T("Базовые", "Basic"), "M12 2L2 7l10 5 10-5-10-5zm0 13l-10-5v6l10 5 10-5v-6l-10 5z", "#38BDF8"),
            ["Basic.NumInput"] = ("Ввод с клавиатуры (NumInput)", StudioLoc.T("Базовые", "Basic"), "M4 5h16v14H4V5zm3 3v2h2V8H7zm4 0v2h2V8h-2zm4 0v2h2V8h-2zm-8 4v2h2v-2H7zm4 0v2h2v-2h-2zm4 0v2h2v-2h-2z", "#F59E0B"),
            ["Basic.DragSlider"] = ("Сенсорный ползунок (Touch)", StudioLoc.T("Базовые", "Basic"), "M2 11h20v2H2v-2zm8-4h4v10h-4V7z", "#34D399"),
            ["Basic.Clock"] = ("Часы и дата (RTC)", StudioLoc.T("Базовые", "Basic"), "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm1 11H8v-2h3V6h2v7z", "#60A5FA"),
            ["Basic.QrCode"] = ("QR-код (Паспорт / URL)", StudioLoc.T("Базовые", "Basic"), "M3 3h8v8H3V3zm2 2v4h4V5H5zm8-2h8v8h-8V3zm2 2v4h4V5h-4zM3 13h8v8H3v-8zm2 2v4h4v-4H5zm10 0h2v2h-2v-2zm2 2h2v2h-2v-2zm-2 2h2v2h-2v-2zm4-4h2v6h-2v-6z", "#E2E8F0"),
            ["Basic.TextVar"] = ("Динамический текст (TextVar)", StudioLoc.T("Базовые", "Basic"), "M4 5h16v4H4V5zm2 6h12v2H6v-2zm0 4h8v2H6v-2z", "#A78BFA"),
            ["Basic.Animation"] = ("Анимация / GIF / Кадры", StudioLoc.T("Базовые", "Basic"), "M4 4h16v16H4V4zm6 4v8l6-4-6-4z", "#FB7185"),
            ["Basic.Video"] = ("Видеоплеер AVI (Video)", StudioLoc.T("Базовые", "Basic"), "M17 10.5V7c0-.55-.45-1-1-1H4c-.55 0-1 .45-1 1v10c0 .55.45 1 1 1h12c.55 0 1-.45 1-1v-3.5l4 4v-11l-4 4z", "#38BDF8"),
            ["Basic.ScrollText"] = ("Бегущая строка (ScrollText)", StudioLoc.T("Базовые", "Basic"), "M3 7h18v2H3V7zm0 4h14l-2.5-2.5L16 7l5 5-5 5-1.5-1.5L17 13H3v-2zm0 4h18v2H3v-2z", "#FBBF24"),
			["Basic.Dial"] = ("Стрелочный прибор (Dial)", StudioLoc.T("Базовые", "Basic"), "M12 3a9 9 0 1 0 9 9 9 9 0 0 0-9-9zm0 2a7 7 0 0 1 6.32 4H16v2h3.92A7 7 0 1 1 12 5zm3.5 3.5L11 11.5l1.5 1.5 3-4.5z", "#EF4444"),
            ["Basic.BitIcon"] = ("Битовый индикатор (BitIcon)", StudioLoc.T("Базовые", "Basic"), "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 5a5 5 0 1 1 0 10 5 5 0 0 1 0-10z", "#4ADE80"),
            ["Basic.Graphic"] = ("Динамическая графика (Graphic)", StudioLoc.T("Базовые", "Basic"), "M3 3h8v8H3V3zm10 4a4 4 0 1 1 0 8 4 4 0 0 1 0-8zM3 14h18v7H3v-7z", "#4ADE80"),
            ["Oscilloscope.LeCroy"] = ("Осциллограф LeCroy", StudioLoc.T("Приборы", "Instruments"), "M2 12h3l3-7 4 14 4-10 3 3h3", "#FFB000"),
            ["Multimeter.MainLcd"] = ("Мультиметр: Главный LCD", StudioLoc.T("Приборы", "Instruments"), "M3 5h18v14H3V5zm3 4v6h12V9H6z", "#8EA69B"),
            ["Multimeter.SlotGrid"] = ("Мультиметр: 4 слота", StudioLoc.T("Приборы", "Instruments"), "M4 4h7v7H4V4zm9 0h7v7h-7V4zM4 13h7v7H4v-7zm9 0h7v7h-7v-7z", "#7C9388"),
            ["PowerSupply.Control"] = ("Блок питания (U / I)", StudioLoc.T("Приборы", "Instruments"), "M13 3h-2v10h2V3zm4.83 2.17l-1.42 1.42A6.92 6.92 0 0 1 19 12c0 3.87-3.13 7-7 7s-7-3.13-7-7c0-2.05.88-3.9 2.29-5.18L5.88 5.4A8.96 8.96 0 0 0 3 12a9 9 0 0 0 18 0c0-2.74-1.23-5.18-3.17-6.83z", "#69F0AE"),
            ["Oscilloscope.Waveform"] = ("Осциллограф", StudioLoc.T("Приборы", "Instruments"), "M2 12h3l3-7 4 14 4-10 3 3h3", "#8EA69B"),
            ["RelayTester.Controls"] = ("Тестер реле", StudioLoc.T("Приборы", "Instruments"), "M19 3H5c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h14c1.1 0 2-.9 2-2V5c0-1.1-.9-2-2-2zm-7 14l-5-5h3V8h4v4h3l-5 5z", "#FF8A65"),
            ["Settings.Form"] = ("Форма уставок", StudioLoc.T("Приборы", "Instruments"), "M4 6h16v3H4V6zm0 5h16v3H4v-3zm0 5h16v3H4v-3z", "#90A4AE"),
            ["Protocol.Table"] = ("Таблица протокола", StudioLoc.T("Приборы", "Instruments"), "M3 4h18v16H3V4zm2 4v3h14V8H5zm0 5v5h14v-5H5z", "#7C9388"),
            ["Manual.Source"] = ("Ручной: Источник", StudioLoc.T("Приборы", "Instruments"), "M12 3v18m-7-7l7 7 7-7", "#7C9388"),
            ["Manual.Trip"] = ("Ручной: Срабатывание", StudioLoc.T("Приборы", "Instruments"), "M12 2L2 22h20L12 2zm0 6l6 12H6l6-12z", "#FF8A65"),
            ["Manual.Time"] = ("Секундомер / Время", StudioLoc.T("Приборы", "Instruments"), "M12 2a10 10 0 1 0 10 10A10 10 0 0 0 12 2zm1 11h-5V7h2v4h3z", "#7C9388"),
            ["Analyzer.HarmonicsBar"] = ("Спектр гармоник H1..15", StudioLoc.T("Приборы", "Instruments"), "M3 19h3V5H3v14zm5 0h3V11H8v8zm5 0h3V8h-3v11zm5 0h3v-5h-3v5z", "#00E676"),
        };

        public static List<PaletteWidgetItem> GetAllItems()
        {
            EnsureBuiltInComposites();
            var list = new List<PaletteWidgetItem>();
            foreach (var desc in WidgetRegistry.AvailableWidgets)
            {
                if (Meta.TryGetValue(desc.Key, out var m))
                    list.Add(new PaletteWidgetItem(desc.Key, m.Title, m.Cat, m.Svg, m.Color));
                else
                    list.Add(new PaletteWidgetItem(desc.Key, desc.DisplayName, "Прочие", "M4 4h16v16H4z", "#90A4AE"));
            }

            if (!list.Any(x => x.Key == "Basic.Button"))
                list.Add(new PaletteWidgetItem("Basic.Button", Meta["Basic.Button"].Title, StudioLoc.T("Базовые", "Basic"), Meta["Basic.Button"].Svg, Meta["Basic.Button"].Color));
            if (!list.Any(x => x.Key == "Basic.Curve"))
                list.Add(new PaletteWidgetItem("Basic.Curve", Meta["Basic.Curve"].Title, StudioLoc.T("Базовые", "Basic"), Meta["Basic.Curve"].Svg, Meta["Basic.Curve"].Color));

            foreach (var tpl in LoadCompositeTemplates())
            {
                list.Add(new PaletteWidgetItem(
                    $"Composite.{tpl.Name}",
                    tpl.Title,
                    "Композитные",
                    "M3 3h8v8H3V3zm10 0h8v8h-8V3zM3 13h18v8H3v-8z",
                    string.IsNullOrWhiteSpace(tpl.ZoneColor) ? "#16A34A" : tpl.ZoneColor,
                    IsComposite: true,
                    CompositeTemplate: tpl
                ));
            }
            return list;
        }

        public static List<PaletteWidgetItem> GetDwinPrimitiveItems()
        {
            return DwinPrimitiveKeys.Select(k =>
            {
                var m = Meta.TryGetValue(k, out var val) ? val : (k, StudioLoc.T("Базовые", "Basic"), "M4 4h16v16H4z", "#38BDF8");
                return new PaletteWidgetItem(k, m.Item1, m.Item2, m.Item3, m.Item4);
            }).ToList();
        }

        public static string GetRussianTitle(string widgetType) =>
            Meta.TryGetValue(widgetType, out var m) ? m.Title : widgetType;
        public static Control CreateSvgPreview(string pathData, string hexColor, double size = 22)
        {
            return new Viewbox
            {
                Width = size,
                Height = size,
                Child = new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse(pathData),
                    Fill = SolidColorBrush.Parse(hexColor),
                    Width = 24,
                    Height = 24
                }
            };
        }

                public static void EnsureBuiltInComposites() { }

        public static List<CompositeTemplateDto> LoadCompositeTemplates()
        {
            EnsureBuiltInComposites();
            var result = new List<CompositeTemplateDto>();
            string[] candidates = { "widgets/composite", System.IO.Path.Combine(AppContext.BaseDirectory, "widgets/composite") };
            string? dir = candidates.FirstOrDefault(Directory.Exists);
            if (dir == null) return result;

            var des = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
            foreach (var file in Directory.GetFiles(dir, "*.yaml"))
            {
                try
                {
                    var dto = des.Deserialize<CompositeTemplateDto>(File.ReadAllText(file));
                    if (dto != null && !string.IsNullOrWhiteSpace(dto.Name)) result.Add(dto);
                }
                catch { }
            }
            return result;
        }

        public static void SaveCompositeTemplate(CompositeTemplateDto dto)
        {
            Directory.CreateDirectory("widgets/composite");
            var ser = new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull | DefaultValuesHandling.OmitEmptyCollections)
                .Build();

            string safeFile = string.Concat(dto.Name.Select(c => char.IsLetterOrDigit(c) ? c : '_')).ToLowerInvariant();
            File.WriteAllText(System.IO.Path.Combine("widgets/composite", $"{safeFile}.yaml"), ser.Serialize(dto));
        }

        public static void SaveCompositeTemplate(string name, string title, ScreenLayoutConfig layout)
        {
            var dto = new CompositeTemplateDto
            {
                Name = name,
                Title = title,
                Grid = $"{layout.Rows}x{layout.Columns}"
            };

            foreach (var w in layout.Widgets)
            {
                dto.Widgets.Add(new CompositeChildDto
                {
                    Type = w.WidgetType,
                    Cell = new[] { w.Row, w.Col },
                    Span = (w.RowSpan > 1 || w.ColSpan > 1) ? new[] { w.RowSpan, w.ColSpan } : Array.Empty<int>(),
                    Params = w.Parameters.Count > 0 ? new Dictionary<string, string>(w.Parameters) : null
                });
            }
            SaveCompositeTemplate(dto);
        }

        public static (int Rows, int Cols) ParseGrid(string grid)
        {
            var parts = (grid ?? "3x3").ToLowerInvariant().Split('x');
            int r = int.TryParse(parts.ElementAtOrDefault(0), out var rv) ? Math.Clamp(rv, 1, 8) : 3;
            int c = int.TryParse(parts.ElementAtOrDefault(1), out var cv) ? Math.Clamp(cv, 1, 8) : 3;
            return (r, c);
        }

	           public static List<SoftKeyId> InstantiateCompositeToNode(MenuNodeConfig node, CompositeTemplateDto tpl, int anchorRow, int anchorCol)
        {
            var conflicts = new List<SoftKeyId>();
            var (tRows, tCols) = ParseGrid(tpl.Grid);
            node.Layout.Rows = Math.Max(node.Layout.Rows, anchorRow + tRows);
            node.Layout.Columns = Math.Max(node.Layout.Columns, anchorCol + tCols);

            string zoneId = string.Concat(tpl.Name, "_", Guid.NewGuid().ToString("N").AsSpan(0, 6));
            string zoneColor = string.IsNullOrWhiteSpace(tpl.ZoneColor) ? "#16A34A" : tpl.ZoneColor;
            string polyKeysCsv = string.Join(",", tpl.PolySoftKeys);
            string capturedKeysCsv = string.Join(",", tpl.SoftKeys.Keys);
            string activeWhen = tpl.ActiveWhen ?? "";
            string activeColor = string.IsNullOrWhiteSpace(tpl.ActiveStrokeColor) ? "#22C55E" : tpl.ActiveStrokeColor;

            void ApplyZoneMeta(Dictionary<string, string> p)
            {
                p["Zone"] = zoneId;
                p["ZoneTitle"] = tpl.Title;
                p["ZoneColor"] = zoneColor;
                if (!string.IsNullOrEmpty(polyKeysCsv)) p["ZonePolyKeys"] = polyKeysCsv;
                if (!string.IsNullOrEmpty(capturedKeysCsv)) p["ZoneCapturedKeys"] = capturedKeysCsv;
                if (!string.IsNullOrEmpty(activeWhen)) p["ZoneActiveWhen"] = activeWhen;
                if (!string.IsNullOrEmpty(activeColor)) p["ZoneActiveColor"] = activeColor;
            }

            var covered = new HashSet<(int, int)>();
            foreach (var child in tpl.Widgets)
            {
                int r0 = child.Cell.ElementAtOrDefault(0);
                int c0 = child.Cell.ElementAtOrDefault(1);
                int rs = Math.Max(1, child.Span.ElementAtOrDefault(0));
                int cs = Math.Max(1, child.Span.ElementAtOrDefault(1));

                var pars = child.Params != null ? new Dictionary<string, string>(child.Params) : new Dictionary<string, string>();
                ApplyZoneMeta(pars);

                node.Layout.Widgets.Add(new WidgetPlacementConfig
                {
                    WidgetType = child.Type,
                    Row = anchorRow + r0,
                    Col = anchorCol + c0,
                    RowSpan = rs,
                    ColSpan = cs,
                    Parameters = pars
                });

                for (int rr = r0; rr < r0 + rs; rr++)
                    for (int cc = c0; cc < c0 + cs; cc++)
                        covered.Add((rr, cc));
            }

            foreach (var cell in tpl.ActiveCells)
            {
                if (cell.Length < 2) continue;
                int cr = cell.ElementAt(0);
                int cc = cell.ElementAt(1);
                if (covered.Contains((cr, cc))) continue;

                var pars = new Dictionary<string, string> { ["PolySpacer"] = "1" };
                ApplyZoneMeta(pars);

                node.Layout.Widgets.Add(new WidgetPlacementConfig
                {
                    WidgetType = "Basic.Box",
                    Row = anchorRow + cr,
                    Col = anchorCol + cc,
                    RowSpan = 1,
                    ColSpan = 1,
                    Parameters = pars
                });
            }

            foreach (var kvp in tpl.SoftKeys)
            {
                if (node.SoftKeys.TryGetValue(kvp.Key, out var existing) && !string.IsNullOrWhiteSpace(existing.Label))
                    conflicts.Add(kvp.Key);

                node.SoftKeys[kvp.Key] = new SoftKeyConfig
                {
                    Label = kvp.Value.Label,
                    Action = kvp.Value.Action,
                    Param = kvp.Value.Param,
                    NavigateTo = kvp.Value.NavigateTo,
                    Style = kvp.Value.Style,
                    ActiveWhen = kvp.Value.ActiveWhen,
                    EnabledWhen = kvp.Value.EnabledWhen,
                    ConfirmText = kvp.Value.ConfirmText
                };
            }
            return conflicts;
        }
        public static Control CreateLiveWidgetPreview(string widgetType, Dictionary<string, string>? parameters, string fallbackColor = "#38BDF8")
        {
            var p = parameters ?? new Dictionary<string, string>();
            string GetP(string k, string def) => p.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v : def;
            string unit = GetP("Unit", "");
            string tag = GetP("Var", "");

            switch (widgetType)
            {
                case "Basic.ArtisticVar":
                {
                    int intD = Math.Clamp(int.TryParse(GetP("IntDigits", "3"), out var id) ? id : 3, 1, 6);
                    string sample = string.Concat(new string('0', intD), ".00", string.IsNullOrEmpty(unit) ? "" : string.Concat(" ", unit));
                    return new Border
                    {
                        Background = SolidColorBrush.Parse("#060A12"),
                        BorderBrush = SolidColorBrush.Parse("#1E293B"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(6, 3),
                        Child = new TextBlock
                        {
                            Text = sample,
                            FontFamily = new FontFamily("Consolas"),
                            FontWeight = FontWeight.Bold,
                            FontSize = 16,
                            Foreground = SolidColorBrush.Parse("#00E676"),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    };
                }
                case "Basic.SpinBox":
                {
                    string min = GetP("Min", "0");
                    string max = GetP("Max", "100");
                    var g = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*,24"), Height = 26 };
                    g.Children.Add(new Border { Background = SolidColorBrush.Parse("#334155"), CornerRadius = new CornerRadius(3), Child = new TextBlock { Text = "−", Foreground = Brushes.White, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
                    var mid = new Border { Background = SolidColorBrush.Parse("#060A12"), Margin = new Thickness(3, 0), CornerRadius = new CornerRadius(3), Child = new TextBlock { Text = string.Concat(min, "..", max, " ", unit), FontSize = 10.5, FontFamily = new FontFamily("Consolas"), Foreground = SolidColorBrush.Parse("#FBBF24"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                    Grid.SetColumn(mid, 1);
                    g.Children.Add(mid);
                    var plus = new Border { Background = SolidColorBrush.Parse("#334155"), CornerRadius = new CornerRadius(3), Child = new TextBlock { Text = "+", Foreground = Brushes.White, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                    Grid.SetColumn(plus, 2);
                    g.Children.Add(plus);
                    return g;
                }
                case "Basic.Progress":
                {
                    var track = new Border { Height = 14, Background = SolidColorBrush.Parse("#060A12"), BorderBrush = SolidColorBrush.Parse("#334155"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(2) };
                    track.Child = new Border { Width = 75, HorizontalAlignment = HorizontalAlignment.Left, Background = SolidColorBrush.Parse("#22C55E"), CornerRadius = new CornerRadius(5) };
                    return track;
                }
                case "Basic.Curve":
                {
                    var scope = new Border { Height = 36, Background = SolidColorBrush.Parse("#050811"), BorderBrush = SolidColorBrush.Parse("#1E293B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(4) };
                    scope.Child = new Viewbox
                    {
                        Stretch = Stretch.Fill,
                        Child = new Avalonia.Controls.Shapes.Path
                        {
                            Data = Geometry.Parse("M 0,15 Q 15,0 30,15 T 60,15 T 90,15 T 120,15"),
                            Stroke = SolidColorBrush.Parse("#00E676"),
                            StrokeThickness = 2,
                            Width = 120,
                            Height = 30
                        }
                    };
                    return scope;
                }
                case "Basic.Button":
                {
                    string st = GetP("Style", "Accent").ToLowerInvariant();
                    string bg = st == "active" ? "#16A34A" : (st == "danger" ? "#DC2626" : "#0284C7");
                    return new Border
                    {
                        Height = 26,
                        Background = SolidColorBrush.Parse(bg),
                        CornerRadius = new CornerRadius(4),
                        Child = new TextBlock { Text = GetP("Label", "ПУСК"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    };
                }
                case "Basic.IconVar":
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 6 };
                    row.Children.Add(new Border { Padding = new Thickness(6, 2), CornerRadius = new CornerRadius(3), Background = SolidColorBrush.Parse("#334155"), Child = new TextBlock { Text = "ОТКЛ", FontSize = 9.5, Foreground = SolidColorBrush.Parse("#94A3B8") } });
                    row.Children.Add(new Border { Padding = new Thickness(6, 2), CornerRadius = new CornerRadius(3), Background = SolidColorBrush.Parse("#16A34A"), Child = new TextBlock { Text = "ВКЛ", FontSize = 9.5, FontWeight = FontWeight.Bold, Foreground = Brushes.White } });
                    return row;
                }
                case "Basic.Gauge":
                    return CreateSvgPreview("M12 4a8 8 0 0 0-8 8h2a6 6 0 1 1 12 0h2a8 8 0 0 0-8-8zm0 4l-3 5h6l-3-5z", "#F59E0B", 28);
                default:
                {
                    string svg = Meta.TryGetValue(widgetType, out var m) ? m.Svg : "M4 6h16v3H4V6zm0 6h10v6H4v-6z";
                    var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 6 };
                    row.Children.Add(CreateSvgPreview(svg, fallbackColor, 18));
                    row.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(tag) ? "0.00" : string.Concat("[", tag, "]"), FontFamily = new FontFamily("Consolas"), FontSize = 11, Foreground = SolidColorBrush.Parse("#CBD5E1"), VerticalAlignment = VerticalAlignment.Center });
                    return row;
                }
            }
        }

    }
}

