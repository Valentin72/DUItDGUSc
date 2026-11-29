using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private Control BuildScreenEditorColumn()
        {
            var col = new DockPanel(); var topFields = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 4) };
            topFields.Children.Add(new TextBlock { Text = "1. ПАРАМЕТРЫ ЭКРАНА И СЕТКИ", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#111916") });

            var r1 = new WrapPanel { Orientation = Orientation.Horizontal };
            var btnRen = new Button { Content = StudioIcons.Label(StudioIcons.Edit, "", 13), Padding = new Thickness(6, 3), Margin = new Thickness(4, 0) };
            btnRen.Click += (_, _) => RenameCurrentNode();

            _chkIsSubmenu.IsCheckedChanged += (_, _) =>
            {
                if (_isLoadingNode) return;
                bool sub = _chkIsSubmenu.IsChecked == true;
                _cbParentNode.IsEnabled = sub;
                if (!sub) _cbParentNode.SelectedItem = "";
                else if (string.IsNullOrEmpty(_cbParentNode.SelectedItem as string))
                    _cbParentNode.SelectedItem = _navigator.Config.Nodes.FirstOrDefault(n => n.Id != _navigator.CurrentNode.Id)?.Id ?? "";
                ApplyScreenChanges();
            };
            _cbParentNode.SelectionChanged += (_, _) => { if (!_isLoadingNode) ApplyScreenChanges(); };

            r1.Children.Add(_cbNodes);
            r1.Children.Add(_txtNodeId);
            r1.Children.Add(btnRen);
            r1.Children.Add(_chkIsSubmenu);
            r1.Children.Add(_cbParentNode);
            topFields.Children.Add(r1);

            var r2 = new WrapPanel { Orientation = Orientation.Horizontal };
            r2.Children.Add(_txtNodeTitle);
            r2.Children.Add(new TextBlock { Text = " Сетка: ", VerticalAlignment = VerticalAlignment.Center });
            r2.Children.Add(_numRows);
            r2.Children.Add(new TextBlock { Text = " x ", VerticalAlignment = VerticalAlignment.Center });
            r2.Children.Add(_numCols);

            var btnLayoutMode = new Button
            {
                Content = StudioIcons.Label(StudioIcons.FreePos, "Свободный (X,Y)"),
                FontSize = 11,
                Padding = new Thickness(8, 3),
                Margin = new Thickness(8, 0, 6, 0),
                Background = SolidColorBrush.Parse("#8EA69B"),
                Foreground = Brushes.Black
            };
            btnLayoutMode.Click += (_, _) =>
            {
                var l = _navigator.CurrentNode.Layout;
                l.Mode = l.Mode == "Free" ? "Grid" : "Free";
                btnLayoutMode.Content = l.Mode == "Free" ? StudioIcons.Label(StudioIcons.Grid, "В сетку (Grid)") : StudioIcons.Label(StudioIcons.FreePos, "Свободный (X,Y)");
                RenderVisualGridPreview();
            };
            r2.Children.Add(btnLayoutMode);
            r2.Children.Add(BuildDisplaySizeSelector());
            topFields.Children.Add(r2); DockPanel.SetDock(topFields, Dock.Top); col.Children.Add(topFields);

            col.Children.Add(BuildGridPreviewArea());
            return col;
        }

        private void OpenGraph()
        {
            _workspaceHost.Child = new MenuGraphCanvas(_navigator.Config, _navigator.CurrentNode.Id, id =>
            {
                _navigator.NavigateTo(id, false);
                _isGraphView = false;
                if (_btnGraph != null) _btnGraph.Content = StudioIcons.Label(StudioIcons.Graph, "Граф");
                _workspaceHost.Child = _gridEditorView;
                LoadNodeData();
            });
        }

        private void ToggleGraphView()
        {
            _isGraphView = !_isGraphView;
            if (_btnGraph != null) _btnGraph.Content = _isGraphView ? StudioIcons.Label(StudioIcons.Grid, "Сетка") : StudioIcons.Label(StudioIcons.Graph, "Граф");
            if (_isGraphView) { ApplyScreenChanges(); OpenGraph(); }
            else { _workspaceHost.Child = _gridEditorView; LoadNodeData(); }
        }

        private async Task OpenJsonAsync()
        {
            var top = TopLevel.GetTopLevel(this); if (top is null) return;
            string profDir = Path.Combine(AppContext.BaseDirectory, "profiles");
            Directory.CreateDirectory(profDir);
            var startFolder = await top.StorageProvider.TryGetFolderFromPathAsync(profDir);

            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Загрузить профиль меню (profiles/*.json)",
                SuggestedStartLocation = startFolder,
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("JSON UI") { Patterns = new[] { "*.json" } } }
            });
            if (files.Count == 0) return;
            string json = await File.ReadAllTextAsync(files.First().Path.LocalPath);
            var opts = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
            var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(json, opts);
            if (cfg != null && cfg.Nodes.Count > 0) { _configService.Save(cfg); _navigator.ReloadConfig(cfg); LoadNodeData(); if (_isGraphView) OpenGraph(); }
        }

        private async Task SaveJsonAsAsync()
        {
            var top = TopLevel.GetTopLevel(this); if (top is null) return;
            ApplyScreenChanges();
            string profDir = Path.Combine(AppContext.BaseDirectory, "profiles");
            Directory.CreateDirectory(profDir);
            var startFolder = await top.StorageProvider.TryGetFolderFromPathAsync(profDir);

            string safeName = string.Concat((_navigator.Config.DeviceName ?? "profile").Select(c => char.IsLetterOrDigit(c) ? c : '_'));
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Сохранить профиль меню в profiles/",
                SuggestedStartLocation = startFolder,
                DefaultExtension = "json",
                SuggestedFileName = $"{safeName}.json",
                FileTypeChoices = new[] { new FilePickerFileType("JSON UI") { Patterns = new[] { "*.json" } } }
            });
            if (file is null) return;
            var opts = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() } };
            await File.WriteAllTextAsync(file.Path.LocalPath, JsonSerializer.Serialize(_navigator.Config, opts));
        }

    }
}
