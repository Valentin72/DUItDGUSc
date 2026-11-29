using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private void OpenTextImportDialog()
        {
            string singleScreenSample =
                "НОВЫЙ ЭКРАН | 2x2 | Basic.ArtisticVar(Var=Voltage), Basic.Gauge(Var=Voltage;Max=300), Basic.SpinBox(Label=Уставка;Var=UmaxLimit;Max=300), Basic.TagText(Var=NetState)" +
                "  * [R2] ПУСК / СТОП | Action=TogglePsu | Style=Active | When=PsuEnabled==true\r\n" +
                "  * [L1] Сброс | Action=ToggleHold";

            string currentMenuText = MenuTextImporter.Export(_navigator.Config);

            var rbAddScreen = new RadioButton { Content = "➕ Добавить экран(ы) в текущее меню", GroupName = "ImportMode" };
            var rbReplaceAll = new RadioButton { Content = "🔄 Заменить всё меню целиком", IsChecked = true, GroupName = "ImportMode" };

            var tb = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.NoWrap,
                Height = 230,
                Width = 580,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Text = currentMenuText
            };


            rbAddScreen.IsCheckedChanged += (_, _) => { if (rbAddScreen.IsChecked == true) tb.Text = singleScreenSample; };
            rbReplaceAll.IsCheckedChanged += (_, _) => { if (rbReplaceAll.IsChecked == true) tb.Text = currentMenuText; };

            var btnCopy = new Button { Content = "📋 Копировать", Padding = new Thickness(10, 5) };
            btnCopy.Click += (_, _) =>
            {
                tb.SelectAll();
                tb.Copy();
            };

            var btnClear = new Button { Content = "🗑 Очистить", Padding = new Thickness(10, 5) };
            btnClear.Click += (_, _) => tb.Text = "";

            var btnApply = new Button { Content = "⚡ Применить", Background = SolidColorBrush.Parse("#8EA69B"), Foreground = Brushes.Black, FontWeight = FontWeight.Bold, Padding = new Thickness(14, 5) };
            var btnCancel = new Button { Content = "Отмена", Padding = new Thickness(10, 5) };

            var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
            modeRow.Children.Add(rbAddScreen);
            modeRow.Children.Add(rbReplaceAll);

            var sp = new StackPanel { Spacing = 8, Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock { Text = "Генерация экранов из текста (Формат: [Кнопка] Заголовок | РядыxКолонки | Виджеты):", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#111916") });
            sp.Children.Add(modeRow);
            sp.Children.Add(tb);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
            row.Children.Add(btnCopy);
            row.Children.Add(btnClear);
            row.Children.Add(btnApply);
            row.Children.Add(btnCancel);
            sp.Children.Add(row);

            var dlg = new Window { Title = "Генератор экранов и меню из текста", Width = 620, Height = 385, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = sp };
            btnCancel.Click += (_, _) => dlg.Close();
            btnApply.Click += (_, _) =>
            {
                var parsed = MenuTextImporter.Parse(tb.Text ?? "");
                PushUndo();

                if (rbReplaceAll.IsChecked == true)
                {
                    if (parsed.Nodes.Count == 0)
                    {
                        parsed.InitialNodeId = "Main.1";
                        parsed.Nodes.Add(new MenuNodeConfig
                        {
                            Id = "Main.1",
                            Title = "НОВЫЙ ЭКРАН",
                            Layout = new ScreenLayoutConfig { Rows = 1, Columns = 1 }
                        });
                    }
                    else
                    {
                        parsed.ScreenWidth = _navigator.Config.ScreenWidth;
                        parsed.ScreenHeight = _navigator.Config.ScreenHeight;
                        //parsed.DeviceName = _navigator.Config.DeviceName;
                    }

                    _configService.Save(parsed);
                    _navigator.ReloadConfig(parsed);
                    _lblStatusHint.Text = $"✔ Меню заменено (экранов: {parsed.Nodes.Count})";
                }
                else if (parsed.Nodes.Count > 0)
                {
                    int baseIdx = _navigator.Config.Nodes.Count + 1;
                    var idMap = parsed.Nodes.ToDictionary(n => n.Id, n => $"Screen.{baseIdx++}");
                    foreach (var n in parsed.Nodes)
                    {
                        n.Id = idMap[n.Id];
                        if (!string.IsNullOrEmpty(n.ParentNodeId) && idMap.TryGetValue(n.ParentNodeId, out var newP))
                            n.ParentNodeId = newP;
                        foreach (var sk in n.SoftKeys.Values)
                            if (!string.IsNullOrEmpty(sk.NavigateTo) && idMap.TryGetValue(sk.NavigateTo, out var newNav))
                                sk.NavigateTo = newNav;
                        _navigator.Config.Nodes.Add(n);
                    }
                    var firstNew = parsed.Nodes.First().Id;
                    _navigator.NavigateTo(firstNew, false);
                    _lblStatusHint.Text = $"✔ Добавлено экранов: {parsed.Nodes.Count}";
                }

                LoadNodeData();
                if (_isGraphView) OpenGraph();
                dlg.Close();
            };

            if (TopLevel.GetTopLevel(this) is Window owner) dlg.ShowDialog(owner);
        }
    }
}
