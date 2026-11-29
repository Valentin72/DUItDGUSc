using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using UISeeker;

namespace Duit.Windows
{
    public sealed class ThemeEditorWindow : Window
    {
        private readonly Action<string>? _onApplyDevice;
        private readonly Action<string>? _onApplyWorkbench;
        private readonly Action? _onListChanged;

        private readonly ComboBox _cbBase = new() { Width = 190 };
        private readonly TextBox _txtName = new() { Width = 190, PlaceholderText = "Имя темы" };
        private readonly CheckBox _chkLight = new() { Content = "Светлая тема", Foreground = Brushes.White };
        private readonly StackPanel _fieldsHost = new() { Spacing = 8 };
        private readonly Dictionary<string, TextBox> _colorInputs = new();

        public ThemeEditorWindow(Action<string>? onApplyDevice = null, Action<string>? onApplyWorkbench = null, Action? onListChanged = null)
        {
            _onApplyDevice = onApplyDevice;
            _onApplyWorkbench = onApplyWorkbench;
            _onListChanged = onListChanged;

            Title = "DUIt — Редактор цветовых тем (8 базовых цветов)";
            Width = 680;
            Height = 490;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
            Background = SolidColorBrush.Parse("#0F172A");

            var root = new DockPanel { Margin = new Thickness(12) };
            var topBar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            topBar.Children.Add(new TextBlock { Text = "Основа: ", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            _cbBase.SelectionChanged += (_, _) => { if (_cbBase.SelectedItem is string sel) LoadPaletteToFields(sel, ThemeManager.GetPalette(sel)); };
            topBar.Children.Add(_cbBase);
            topBar.Children.Add(new TextBlock { Text = "  Имя: ", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            topBar.Children.Add(_txtName);
            _chkLight.Margin = new Thickness(10, 0, 0, 0);
            topBar.Children.Add(_chkLight);
            DockPanel.SetDock(topBar, Dock.Top);
            root.Children.Add(topBar);

            var footer = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var btnDev = new Button { Content = "📱 На прибор", Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 6) };
            btnDev.Click += (_, _) => { var nm = SaveCurrent(); _onApplyDevice?.Invoke(nm); };
            var btnWb = new Button { Content = "🖥 На студию ПК", Background = SolidColorBrush.Parse("#0F766E"), Foreground = Brushes.White, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 6) };
            btnWb.Click += (_, _) => { var nm = SaveCurrent(); _onApplyWorkbench?.Invoke(nm); };
            var btnSave = new Button { Content = "💾 Сохранить", Background = SolidColorBrush.Parse("#16A34A"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(12, 6) };
            btnSave.Click += (_, _) => { var nm = SaveCurrent(); Title = $"Сохранено: {nm}"; };
            var btnDel = new Button { Content = "🗑 Удалить", Background = SolidColorBrush.Parse("#991B1B"), Foreground = Brushes.White, Padding = new Thickness(10, 6) };
            btnDel.Click += (_, _) => { string nm = (_txtName.Text ?? "").Trim(); if (ThemeManager.DeleteCustomTheme(nm)) { RefreshThemeList(ThemeManager.CurrentThemeName); _onListChanged?.Invoke(); Title = $"Удалена: {nm}"; } };

            footer.Children.Add(btnDev); footer.Children.Add(btnWb); footer.Children.Add(btnSave); footer.Children.Add(btnDel);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            root.Children.Add(new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12), Child = _fieldsHost });
            Content = root;

            BuildColorRows();
            RefreshThemeList(ThemeManager.CurrentThemeName);
        }
        private void BuildColorRows()
        {
            var defs = new (string Key, string Label)[]
            {
                ("WinBg", "1. Фон окна и рамки (WinBg)"),
                ("HeaderBg", "2. Фон шапки и панелей (HeaderBg)"),
                ("ScreenBg", "3. Фон рабочего экрана (ScreenBg)"),
                ("CardBg", "4. Фон карточек виджетов (CardBg)"),
                ("KeyBg", "5. Фон кнопки (KeyBg)"),
                ("KeyActiveBg", "6. Активный акцент / выделение (KeyActiveBg)"),
                ("KeyAccentBg", "7. Вторичный акцент (KeyAccentBg)"),
                ("PrimaryInk", "8. Основной текст и цифры (PrimaryInk)")
            };
            _fieldsHost.Children.Clear();
            foreach (var (key, label) in defs)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("290,130,36") };
                row.Children.Add(new TextBlock { Text = label, Foreground = SolidColorBrush.Parse("#E2E8F0"), FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
                var tb = new TextBox { Text = "#000000", FontFamily = "Consolas", FontSize = 12.5 };
                var swatch = new Border { Width = 28, Height = 26, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Margin = new Thickness(8, 0, 0, 0), Background = Brushes.Black };
                tb.TextChanged += (_, _) => { if (Color.TryParse(tb.Text, out var c)) swatch.Background = new SolidColorBrush(c); };
                Grid.SetColumn(tb, 1); Grid.SetColumn(swatch, 2);
                row.Children.Add(tb); row.Children.Add(swatch);
                _colorInputs[key] = tb;
                _fieldsHost.Children.Add(row);
            }
        }

        private void RefreshThemeList(string selectName)
        {
            var all = ThemeManager.GetAllThemeNames();
            _cbBase.ItemsSource = all;
            _cbBase.SelectedItem = all.FirstOrDefault(x => x.Equals(selectName, StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault();
        }

        private void LoadPaletteToFields(string name, SkinPalette p)
        {
            _txtName.Text = name;
            _chkLight.IsChecked = p.IsLightTheme;
            void Set(string k, string v) { if (_colorInputs.TryGetValue(k, out var tb)) tb.Text = v; }
            Set("WinBg", p.WinBg); Set("HeaderBg", p.HeaderBg); Set("ScreenBg", p.ScreenBg);
            Set("CardBg", p.CardBg); Set("KeyBg", p.KeyBg); Set("KeyActiveBg", p.KeyActiveBg);
            Set("KeyAccentBg", p.KeyAccentBg); Set("PrimaryInk", p.PrimaryInk);
        }

        private string SaveCurrent()
        {
            string nm = (_txtName.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(nm)) nm = "CustomTheme";
            bool isLight = _chkLight.IsChecked == true;
            string G(string k, string fb) => (_colorInputs.TryGetValue(k, out var tb) && Color.TryParse(tb.Text, out _)) ? tb.Text!.Trim() : fb;

            string win = G("WinBg", "#121417"), hdr = G("HeaderBg", "#1A1F26"), scr = G("ScreenBg", "#181C22");
            string card = G("CardBg", "#13171D"), key = G("KeyBg", "#1E242B"), act = G("KeyActiveBg", "#005A9E");
            string acc = G("KeyAccentBg", "#243B2C"), ink = G("PrimaryInk", "#00E676");
            string brd = isLight ? "#64748B" : "#334155";
            string inv = isLight ? "#FFFFFF" : "#0F172A";

            var pal = new SkinPalette(
                isLight, win, hdr, brd, act, ink, scr, brd,
                key, ink, brd, act, inv, act, acc, isLight ? ink : "#FFFFFF", brd,
                win, ink, brd, card, ink, act
            );
            ThemeManager.SaveCustomTheme(nm, pal);
            RefreshThemeList(nm);
            _onListChanged?.Invoke();
            return nm;
        }
    }
}