using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Duit.Widgets;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private void PlaceWidgetAt(int r, int c)
        {
            if (_selectedPaletteItem == null) return;

            if (_selectedPaletteItem.IsComposite && _selectedPaletteItem.CompositeTemplate is CompositeTemplateDto tpl)
            {
                var node = _navigator.CurrentNode;
                var layout = node.Layout;
                string zoneId = $"{tpl.Name}_{DateTime.Now:HHmmss}";
                string polyKeysCsv = tpl.PolySoftKeys.Count > 0 ? string.Join(",", tpl.PolySoftKeys) : "";
                var covered = new HashSet<(int, int)>();

                void ApplyZoneMeta(Dictionary<string, string> prms, bool first)
                {
                    prms["Zone"] = zoneId;
                    prms["ZoneColor"] = string.IsNullOrWhiteSpace(tpl.ZoneColor) ? "#16A34A" : tpl.ZoneColor;
                    if (first && !string.IsNullOrWhiteSpace(tpl.Title)) prms["ZoneTitle"] = tpl.Title;
                    if (first && !string.IsNullOrEmpty(polyKeysCsv)) prms["ZonePolyKeys"] = polyKeysCsv;
                    if (!string.IsNullOrWhiteSpace(tpl.ActiveWhen)) prms["ZoneActiveWhen"] = tpl.ActiveWhen;
                    if (!string.IsNullOrWhiteSpace(tpl.ActiveStrokeColor)) prms["ZoneActiveStroke"] = tpl.ActiveStrokeColor;
                }

                bool isFirst = true;
                foreach (var child in tpl.Widgets)
                {
                    int cr = r + (child.Cell.Length > 0 ? child.Cell.First() : 0);
                    int cc = c + (child.Cell.Length > 1 ? child.Cell.Skip(1).First() : 0);
                    int rs = Math.Max(1, child.Span.Length > 0 ? child.Span.First() : 1);
                    int cs = Math.Max(1, child.Span.Length > 1 ? child.Span.Skip(1).First() : 1);

                    if (cr + rs > layout.Rows) { layout.Rows = cr + rs; _numRows.Value = layout.Rows; }
                    if (cc + cs > layout.Columns) { layout.Columns = cc + cs; _numCols.Value = layout.Columns; }

                    for (int dr = 0; dr < rs; dr++)
                        for (int dc = 0; dc < cs; dc++)
                            covered.Add((cr - r + dr, cc - c + dc));

                    var prms = new Dictionary<string, string>();
                    if (child.Params != null)
                        foreach (var kv in child.Params)
                            prms[kv.Key] = (kv.Value.StartsWith("@") && tpl.Defaults.TryGetValue(kv.Value.Substring(1), out var d)) ? d : kv.Value;

                    ApplyZoneMeta(prms, isFirst);
                    isFirst = false;

                    var placed = new WidgetPlacementConfig { WidgetType = child.Type, Row = cr, Col = cc, RowSpan = rs, ColSpan = cs, Parameters = prms };
                    layout.Widgets.Add(placed);
                    _selectedWidget = placed;
                }

                foreach (var cell in tpl.ActiveCells)
                {
                    if (cell.Length < 2) continue;
                    int lr = cell.First(), lc = cell.Skip(1).First();
                    if (covered.Contains((lr, lc))) continue;
                    int cr = r + lr, cc = c + lc;
                    if (cr >= layout.Rows) { layout.Rows = cr + 1; _numRows.Value = layout.Rows; }
                    if (cc >= layout.Columns) { layout.Columns = cc + 1; _numCols.Value = layout.Columns; }

                    var spPrms = new Dictionary<string, string> { ["PolySpacer"] = "1" };
                    ApplyZoneMeta(spPrms, isFirst);
                    isFirst = false;
                    layout.Widgets.Add(new WidgetPlacementConfig { WidgetType = "Basic.Box", Row = cr, Col = cc, RowSpan = 1, ColSpan = 1, Parameters = spPrms });
                }

                foreach (var kv in tpl.SoftKeys)
                {
                    node.SoftKeys[kv.Key] = new SoftKeyConfig
                    {
                        Label = kv.Value.Label,
                        Action = kv.Value.Action,
                        Param = kv.Value.Param,
                        NavigateTo = kv.Value.NavigateTo,
                        Style = kv.Value.Style,
                        ActiveWhen = kv.Value.ActiveWhen,
                        EnabledWhen = kv.Value.EnabledWhen
                    };
                }

                if (tpl.SoftKeys.Count > 0) LoadNodeData();
                else RenderVisualGridPreview();
                return;
            }

            var w = new WidgetPlacementConfig { WidgetType = _selectedPaletteItem.Key, Row = r, Col = c };
            _navigator.CurrentNode.Layout.Widgets.Add(w);
            _selectedWidget = w;
            RenderVisualGridPreview();
        }

        private void OpenSaveCompositeWidgetDialog()
        {
            var tbName = new TextBox { PlaceholderText = "Латинский ID (напр. MyRelayBlock)", Text = "CustomBlock" };
            var tbTitle = new TextBox { PlaceholderText = "Русское название в палитре", Text = "Мой блок" };
            var btnSave = new Button { Content = "💾 Сохранить в YAML", Background = SolidColorBrush.Parse("#8EA69B"), Foreground = Brushes.Black, Padding = new Thickness(12, 5) };
            var btnCancel = new Button { Content = "Отмена", Padding = new Thickness(10, 5) };

            var sp = new StackPanel { Spacing = 8, Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock { Text = "Сохранить текущую сетку как композитный виджет:", FontWeight = FontWeight.Bold });
            sp.Children.Add(tbName);
            sp.Children.Add(tbTitle);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
            row.Children.Add(btnSave); row.Children.Add(btnCancel);
            sp.Children.Add(row);

            var dlg = new Window { Title = "Дизайнер виджетов (Экспорт в YAML)", Width = 400, Height = 200, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = sp };
            btnCancel.Click += (_, _) => dlg.Close();
            btnSave.Click += (_, _) =>
            {
                string nm = (tbName.Text ?? "").Trim();
                string tt = (tbTitle.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(nm))
                {
                    WidgetPaletteCatalog.SaveCompositeTemplate(nm, string.IsNullOrEmpty(tt) ? nm : tt, _navigator.CurrentNode.Layout);
                    RebuildPaletteCards();
                    _lblStatusHint.Text = $"✔ Виджет '{tt}' сохранен в widgets/composite/";
                }
                dlg.Close();
            };
            if (TopLevel.GetTopLevel(this) is Window owner) dlg.ShowDialog(owner);
        }

        private void RenderWidgetProps()
        {
            _widgetPropsBox.Children.Clear();
            if (_selectedWidget is null || !_navigator.CurrentNode.Layout.Widgets.Contains(_selectedWidget))
            {
                _widgetPropsBox.Children.Add(new TextBlock { Text = "Кликните по виджету в сетке для настройки его параметров", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916") });
                return;
            }

            var w = _selectedWidget;
            if (w.WidgetType == "Basic.Text")
            {
                w.Parameters.TryGetValue("Text", out var t); w.Parameters.TryGetValue("FontSize", out var fs); w.Parameters.TryGetValue("Color", out var col);
                var tb = new TextBox { Width = 180, Text = t ?? "Текстовый блок" };
                var tbFs = new TextBox { Width = 50, Text = fs ?? "18" };
                var tbCol = new TextBox { Width = 80, Text = col ?? "#111916" };
                tb.TextChanged += (_, _) => w.Parameters["Text"] = tb.Text ?? "";
                tbFs.TextChanged += (_, _) => w.Parameters["FontSize"] = tbFs.Text ?? "18";
                tbCol.TextChanged += (_, _) => w.Parameters["Color"] = tbCol.Text ?? "#111916";
                _widgetPropsBox.Children.Add(tb); _widgetPropsBox.Children.Add(tbFs); _widgetPropsBox.Children.Add(tbCol);
            }
            else if (w.WidgetType == "Basic.Image")
            {
                w.Parameters.TryGetValue("Path", out var p);
                var lbl = new TextBlock { Text = string.IsNullOrEmpty(p) ? "Файл не выбран" : System.IO.Path.GetFileName(p), VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Width = 160 };
                var btnImg = new Button { Content = "🖼 Выбрать картинку...", Padding = new Thickness(8, 3) };
                btnImg.Click += async (_, _) =>
                {
                    var top = TopLevel.GetTopLevel(this); if (top is null) return;
                    var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Выберите изображение", AllowMultiple = false, FileTypeFilter = new[] { FilePickerFileTypes.ImageAll } });
                    if (files.Count > 0) { w.Parameters["Path"] = files.First().Path.LocalPath; lbl.Text = files.First().Name; }
                };
                _widgetPropsBox.Children.Add(btnImg); _widgetPropsBox.Children.Add(lbl);
            }
            else if (w.WidgetType == "Basic.Gauge" || w.WidgetType == "Basic.SpinBox")
            {
                w.Parameters.TryGetValue("Var", out var vName); w.Parameters.TryGetValue("Max", out var maxStr);
                var tbVar = new TextBox { Width = 110, Text = vName ?? "Voltage", PlaceholderText = "Тег" };
                var tbMax = new TextBox { Width = 60, Text = maxStr ?? "250", PlaceholderText = "Max" };
                tbVar.TextChanged += (_, _) => w.Parameters["Var"] = tbVar.Text ?? "";
                tbMax.TextChanged += (_, _) => w.Parameters["Max"] = tbMax.Text ?? "250";
                _widgetPropsBox.Children.Add(tbVar); _widgetPropsBox.Children.Add(tbMax);
            }
			            else if (w.WidgetType == "Multimeter.Single")
            {
                w.Parameters.TryGetValue("Mode", out var modeStr);
                w.Parameters.TryGetValue("Decimals", out var decStr);
                var cbMode = new ComboBox
                {
                    Width = 140,
                    ItemsSource = new[] { "Voltage", "Current", "Freq", "Impedance", "PowerP", "PowerQ", "Phase" },
                    SelectedItem = string.IsNullOrEmpty(modeStr) ? "Voltage" : modeStr
                };
                var tbDec = new TextBox { Width = 45, Text = string.IsNullOrEmpty(decStr) ? "2" : decStr, PlaceholderText = "Знак." };
                cbMode.SelectionChanged += (_, _) => { if (cbMode.SelectedItem is string s) w.Parameters["Mode"] = s; };
                tbDec.TextChanged += (_, _) => w.Parameters["Decimals"] = tbDec.Text ?? "2";

                _widgetPropsBox.Children.Add(new TextBlock { Text = "Режим:", VerticalAlignment = VerticalAlignment.Center, FontSize = 11 });
                _widgetPropsBox.Children.Add(cbMode);
                _widgetPropsBox.Children.Add(new TextBlock { Text = "Знаков:", VerticalAlignment = VerticalAlignment.Center, FontSize = 11 });
                _widgetPropsBox.Children.Add(tbDec);
            }
            else if (w.WidgetType == "Basic.TagText")
            {
                w.Parameters.TryGetValue("Label", out var lblStr);
                w.Parameters.TryGetValue("Var", out var varStr);
                w.Parameters.TryGetValue("Unit", out var unitStr);
                w.Parameters.TryGetValue("States", out var stStr);

                var tbLbl = new TextBox { Width = 120, Text = lblStr ?? "Параметр", PlaceholderText = "Подпись" };
                var tbVar = new TextBox { Width = 100, Text = varStr ?? "Frequency", PlaceholderText = "Тег" };
                var tbUnit = new TextBox { Width = 48, Text = unitStr ?? "", PlaceholderText = "Ед." };
                var tbStates = new TextBox { Width = 160, Text = stStr ?? "", PlaceholderText = "States (через запятую)" };

                tbLbl.TextChanged += (_, _) => w.Parameters["Label"] = tbLbl.Text ?? "";
                tbVar.TextChanged += (_, _) => w.Parameters["Var"] = tbVar.Text ?? "";
                tbUnit.TextChanged += (_, _) => w.Parameters["Unit"] = tbUnit.Text ?? "";
                tbStates.TextChanged += (_, _) =>
                {
                    if (string.IsNullOrWhiteSpace(tbStates.Text)) w.Parameters.Remove("States");
                    else w.Parameters["States"] = tbStates.Text;
                };

                _widgetPropsBox.Children.Add(tbLbl);
                _widgetPropsBox.Children.Add(tbVar);
                _widgetPropsBox.Children.Add(tbUnit);
                _widgetPropsBox.Children.Add(tbStates);
            }
            else
            {
                _widgetPropsBox.Children.Add(new TextBlock { Text = $"Выбран: {WidgetPaletteCatalog.GetRussianTitle(w.WidgetType)}", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916") });
            }
        }
    }
}
