using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Duit;

namespace UISeeker
{
    public sealed class UserGuideWindow : Window
    {
        public UserGuideWindow()
        {
            Title = StudioLoc.T("Руководство пользователя — DUItDGUSc", "User Guide — DUItDGUSc");
            Width = 860; Height = 580;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = SolidColorBrush.Parse("#0F1318");

            var nav = new StackPanel { Spacing = 6 };
            var secTitle = new TextBlock { FontSize = 17, FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#38BDF8") };
            var secBody = new TextBlock { FontSize = 13, Foreground = SolidColorBrush.Parse("#E2E8F0"), TextWrapping = TextWrapping.Wrap, LineHeight = 21 };

            var sections = StudioLoc.IsEn ? new List<(string T, string B)>
            {
                ("1. Overview", "DUItDGUSc is an open-source UI-as-Code studio and converter for DWIN DGUS II (T5L) displays.\n\nWorkflow:\n• Design screens in JSON/YAML or via the Visual Grid Editor.\n• Preview 1:1 in the PC simulator and mirror live to a physical DWIN screen over UART/RS-485.\n• Export a ready-to-flash DWIN_SET folder in one click."),
                ("2. Visual Grid & Tabs", "Each screen node supports:\n• Navigation softkeys: Tab1..Tab5 (bottom tabs), L1..L5 (left), R1..R5 (right).\n• Grid layout (Rows × Columns) with RowSpan / ColSpan.\n• Basic DWIN widgets: Text, TagText, ArtisticVar (0..9 LCD), Gauge, Progress, NumInput, Image, SVG, RTC, QR, Slider, Curve."),
                ("3. Live Serial Mirror", "Connect your DWIN T5L display via USB-UART / RS-485 (115200 baud):\n1. Select the COM port in the top bar.\n2. Click 'DWIN Mirror'.\n3. Page switches (0x0084) and VP register updates are sent to the hardware display in real time without reflashing the SD card."),
                ("4. Exporting DWIN_SET", "Click 'Export DGUS II' in the toolbar or 'Export -> Build DWIN_SET' in the top menu.\nGenerated files in DGUS_Project/DWIN_SET:\n• 32.icl — background screen pages\n• 40.icl — state and control sprites\n• 13TouchFile.bin — touch zones and key returns\n• 14ShowFile.bin — variable descriptors\n• 22_Config.bin & vp_binding_map.csv — initial values and MCU register map.")
            } : new List<(string T, string B)>
            {
                ("1. Назначение DUItDGUSc", "DUItDGUSc — открытая студия и конвертер текстовых/сеточных меню в проекты DWIN DGUS II (T5L).\n\nРабочий процесс:\n• Описывайте экраны в JSON/YAML или собирайте в визуальном редакторе сетки.\n• Тестируйте 1:1 в симуляторе и транслируйте на реальный дисплей DWIN по UART/RS-485.\n• Экспортируйте готовую папку DWIN_SET в один клик."),
                ("2. Сетка экрана и вкладки", "Каждый экран поддерживает:\n• Навигационные кнопки: Tab1..Tab5 (нижние вкладки), L1..L5 (слева), R1..R5 (справа).\n• Сетку (Строки × Столбцы) с объединением ячеек (RowSpan / ColSpan).\n• Базовые виджеты DWIN: Text, TagText, ArtisticVar (счётчик 0..9), Gauge, Progress, NumInput, Image, SVG, RTC, QR, Slider, Curve."),
                ("3. Живое зеркало (Live Mirror)", "Подключите дисплей DWIN T5L через USB-UART / RS-485 (115200 бод):\n1. Выберите COM-порт в верхней панели.\n2. Нажмите «Зеркало DWIN».\n3. Переключение страниц (0x0084) и изменение регистров VP передаются на экран в реальном времени без перезаписи SD-карты."),
                ("4. Экспорт в DWIN_SET", "Нажмите «Export DGUS II» на панели редактора или «Экспорт -> Собрать прошивку DWIN_SET».\nВ папке DGUS_Project/DWIN_SET формируются:\n• 32.icl — фоновые страницы экранов\n• 40.icl — атлас спрайтов состояний\n• 13TouchFile.bin — тач-зоны и возврат кодов кнопок\n• 14ShowFile.bin — дескрипторы переменных\n• 22_Config.bin и vp_binding_map.csv — начальные значения и карта VP для МК.")
            };

            void ShowSec(int i) { secTitle.Text = sections[i].T; secBody.Text = sections[i].B; }
            for (int i = 0; i < sections.Count; i++)
            {
                int idx = i;
                var b = new Button { Content = sections[i].T, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 7), Background = SolidColorBrush.Parse("#1E293B"), Foreground = Brushes.White };
                b.Click += (_, _) => ShowSec(idx);
                nav.Children.Add(b);
            }
            ShowSec(0);

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("240,1,*"), RowDefinitions = new RowDefinitions("*,Auto") };
            grid.Children.Add(new Border { Background = SolidColorBrush.Parse("#13171D"), Padding = new Thickness(10), Child = nav });
            var sep = new Border { Background = SolidColorBrush.Parse("#2C3440") }; Grid.SetColumn(sep, 1); grid.Children.Add(sep);
            var body = new StackPanel { Spacing = 10, Margin = new Thickness(18), Children = { secTitle, secBody } };
            var sc = new ScrollViewer { Content = body }; Grid.SetColumn(sc, 2); grid.Children.Add(sc);

            var btnClose = new Button { Content = StudioLoc.T("Закрыть", "Close"), Background = SolidColorBrush.Parse("#005A9E"), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(16, 6) };
            btnClose.Click += (_, _) => Close();
            var foot = new Border { Background = SolidColorBrush.Parse("#161B22"), Padding = new Thickness(12, 8), Child = btnClose };
            Grid.SetRow(foot, 1); Grid.SetColumnSpan(foot, 3); grid.Children.Add(foot);

            Content = grid;
        }
    }
}