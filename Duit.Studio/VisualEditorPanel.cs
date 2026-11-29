using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public partial class VisualEditorPanel : Border
    {
        private readonly ConfigService _configService;
        private readonly MenuNavigator _navigator;
        private readonly Action _onClose;
        private readonly bool _isDesktopDockMode;

        private readonly ComboBox _cbNodes = new() { Width = 120 };
        private readonly TextBox _txtNodeId = new() { Width = 105, PlaceholderText = "ID" };
        private readonly TextBox _txtNodeTitle = new() { Width = 190, PlaceholderText = "Заголовок" };
        private readonly CheckBox _chkIsSubmenu = new() { Content = "⬇ Подменю:", FontSize = 11 };
        private readonly ComboBox _cbParentNode = new() { Width = 115 };
        private readonly NumericUpDown _numRows = new() { Minimum = 1, Maximum = 4, Width = 60, FormatString = "0" };
        private readonly NumericUpDown _numCols = new() { Minimum = 1, Maximum = 4, Width = 60, FormatString = "0" };

        private readonly Border _workspaceHost = new();
        private readonly TextBlock _lblStatusHint = new() { Foreground = SolidColorBrush.Parse("#111916"), FontWeight = FontWeight.SemiBold, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        private Control? _gridEditorView;
        private Button? _btnGraph;
        private bool _isLoadingNode;
        private bool _isGraphView;

        public VisualEditorPanel(ConfigService configService, MenuNavigator navigator, Action onClose, bool isDesktopDockMode = false)
        {
            _configService = configService;
            _navigator = navigator;
            _onClose = onClose;
            _isDesktopDockMode = isDesktopDockMode;

            Background = SolidColorBrush.Parse("#8EA69B");
            BorderBrush = SolidColorBrush.Parse("#111916");
            BorderThickness = new Thickness(2);
            CornerRadius = new CornerRadius(6);
            Padding = new Thickness(10);

            var root = new DockPanel();
            var topBar = BuildTopToolbar();
            DockPanel.SetDock(topBar, Dock.Top);
            root.Children.Add(topBar);

            var footer = BuildFooterBar();
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*, 295") };
            _gridEditorView = BuildScreenEditorColumn();
            _workspaceHost.Child = _gridEditorView;
            body.Children.Add(_workspaceHost);

            var rightPanel = new Border { Background = SolidColorBrush.Parse("#789085"), Padding = new Thickness(8), CornerRadius = new CornerRadius(4), Margin = new Thickness(8, 0, 0, 0) };
            rightPanel.Child = new ScrollViewer { Content = BuildKeyInspectorColumn() };
            Grid.SetColumn(rightPanel, 1);
            body.Children.Add(rightPanel);

            root.Children.Add(body);
            Child = root;

            _cbNodes.SelectionChanged += (_, _) =>
            {
                if (!_isLoadingNode && _cbNodes.SelectedItem is string id)
                {
                    ApplyScreenChanges();
                    _navigator.NavigateTo(id, false);
                    LoadNodeData();
                }
            };
            _numRows.ValueChanged += (_, _) => { if (!_isLoadingNode) { ApplyScreenChanges(); RenderVisualGridPreview(); } };
            _numCols.ValueChanged += (_, _) => { if (!_isLoadingNode) { ApplyScreenChanges(); RenderVisualGridPreview(); } };

            LoadNodeData();
        }

        private Control BuildTopToolbar()
        {
            var topBar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            topBar.Children.Add(new TextBlock { Text = _isDesktopDockMode ? "ДИЗАЙНЕР ПК " : "КОНСТРУКТОР ", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#111916"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 2) });

            _btnGraph = new Button { Content = StudioIcons.Label(StudioIcons.Graph, "Граф"), Padding = new Thickness(7, 3), Margin = new Thickness(0, 0, 4, 2) };
            _btnGraph.Click += (_, _) => ToggleGraphView();
            topBar.Children.Add(_btnGraph);

            var btnAddMain = new Button { Content = "+ Главный", Background = SolidColorBrush.Parse("#8EA69B"), Foreground = Brushes.Black, Padding = new Thickness(7, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnAddMain.Click += (_, _) => { AddNewNode(false); if (_isGraphView) OpenGraph(); };
            topBar.Children.Add(btnAddMain);

            var btnAddSub = new Button { Content = "+ Подменю", Background = SolidColorBrush.Parse("#8EA69B"), Foreground = Brushes.Black, Padding = new Thickness(7, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnAddSub.Click += (_, _) => { AddNewNode(true); if (_isGraphView) OpenGraph(); };
            topBar.Children.Add(btnAddSub);

            var btnLeft = new Button { Content = "◀", Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 2, 2) };
            btnLeft.Click += (_, _) => { MoveCurrentNode(-1); if (_isGraphView) OpenGraph(); };
            topBar.Children.Add(btnLeft);

            var btnRight = new Button { Content = "▶", Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnRight.Click += (_, _) => { MoveCurrentNode(1); if (_isGraphView) OpenGraph(); };
            topBar.Children.Add(btnRight);

            var btnDelScreen = new Button { Content = StudioIcons.Label(StudioIcons.Close, "", 13), Background = SolidColorBrush.Parse("#8B1E1E"), Foreground = Brushes.White, Padding = new Thickness(7, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnDelScreen.Click += (_, _) => { DeleteCurrentNode(); if (_isGraphView) OpenGraph(); };
            topBar.Children.Add(btnDelScreen);

            var btnFromText = new Button { Content = StudioIcons.Label(StudioIcons.TextDoc, "Текст"), Background = SolidColorBrush.Parse("#9AB2A7"), Foreground = Brushes.Black, Padding = new Thickness(7, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnFromText.Click += (_, _) => OpenTextImportDialog();
            topBar.Children.Add(btnFromText);

            var btnUndo = new Button { Content = "↩", Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnUndo.Click += (_, _) => Undo();
            topBar.Children.Add(btnUndo);

            var btnHelp = new Button { Content = StudioIcons.Label(StudioIcons.Help, "", 14), Padding = new Thickness(7, 3), Margin = new Thickness(0, 0, 4, 2) };
            btnHelp.Click += (_, _) => OpenHelpDialog();
            topBar.Children.Add(btnHelp);

var btnAltiumStudio = new Button
{
    Content = "📐 CAD-редактор меню",
    Background = SolidColorBrush.Parse("#7C3AED"),
    Foreground = Brushes.White,
    FontWeight = FontWeight.Bold,
    Padding = new Thickness(8, 3),
    Margin = new Thickness(0, 0, 4, 2)
};
btnAltiumStudio.Click += (_, _) =>
{
    ApplyScreenChanges();
    new Windows.AltiumMenuStudioWindow(_configService, _navigator, () => LoadNodeData()).Show();
};
topBar.Children.Add(btnAltiumStudio);

            if (!_isDesktopDockMode)
            {
                var btnPc = new Button { Content = StudioIcons.Label(StudioIcons.Desktop, "Дизайнер ПК"), Background = SolidColorBrush.Parse("#8EA69B"), Foreground = Brushes.Black, FontWeight = FontWeight.Bold, Padding = new Thickness(8, 3), Margin = new Thickness(4, 0, 0, 2) };
                btnPc.Click += (_, _) => { ApplyScreenChanges(); new UISeeker.DesktopDesignerWindow(_configService, _navigator, () => LoadNodeData()).Show(); };
                topBar.Children.Add(btnPc);
            }

            topBar.Children.Add(_lblStatusHint);
            return topBar;
        }
    }
}
