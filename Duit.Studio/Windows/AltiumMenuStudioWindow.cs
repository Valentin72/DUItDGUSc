using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Duit.Controls;
using Duit.Widgets;

namespace Duit.Windows
{
    public sealed partial class AltiumMenuStudioWindow : Window
    {
        private readonly ConfigService _configService;
        private readonly MenuNavigator _navigator;
        private readonly Action _onSavedCallback;

        private bool _isSchematicMode;

        private readonly StackPanel _paletteHost = new() { Spacing = 4 };
        private readonly Border _workspaceHost = new() { ClipToBounds = true, Background = SolidColorBrush.Parse("#090D16") };
        private readonly StackPanel _inspectorHost = new() { Spacing = 8 };
        private readonly TextBlock _lblSelectionType = new() { FontWeight = FontWeight.Bold, FontSize = 12, Foreground = SolidColorBrush.Parse("#38BDF8") };
        private readonly TextBlock _lblStatusBanner = new() { FontSize = 11, Foreground = SolidColorBrush.Parse("#FBBF24"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        private readonly ComboBox _cbScreenSelect = new() { Width = 190 };
        private Button? _btnModeToggle;

        private enum SelectionKind { Screen, SoftKey, Widget }
        private SelectionKind _selKind = SelectionKind.Screen;
        private SoftKeyId _selKey = SoftKeyId.L1;
        private WidgetPlacementConfig? _selWidget;

        private PaletteWidgetItem? _armedPaletteItem;
        private WidgetPlacementConfig? _draggingWidget;
        private bool _isResizingWidget;
        private Point _dragStartPos;
        private int _origRow, _origCol, _origRowSpan, _origColSpan;

        private readonly Dictionary<string, Point> _nodePositions = new();
        private (string FromNodeId, SoftKeyId Key)? _wiringSource;
        private Point _wiringCursor;

        private double _zoomScale = 1.0;
        private Point _panOffset = new(0, 0);
        private bool _isPanning;
        private Point _panStartCursor;
        private Point _panStartOffset;

        public AltiumMenuStudioWindow(ConfigService configService, MenuNavigator navigator, Action onSavedCallback)
        {
            _configService = configService;
            _navigator = navigator;
            _onSavedCallback = onSavedCallback;

            Title = "DUIt CAD Studio — Визуальный редактор меню и граф";
            Width = 1440;
            Height = 860;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = SolidColorBrush.Parse("#0F172A");

            var root = new DockPanel { Margin = new Thickness(8) };

            var topBar = BuildTopToolbar();
            DockPanel.SetDock(topBar, Dock.Top);
            root.Children.Add(topBar);

            var mainGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("260,8,*,8,330") };

            var leftBox = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(8) };
            var leftDock = new DockPanel();
            var leftHdr = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 6) };
            leftHdr.Children.Add(new TextBlock { Text = StudioLoc.T("БИБЛИОТЕКА КОМПОНЕНТОВ", "WIDGET LIBRARY"), FontWeight = FontWeight.Bold, FontSize = 11.5, Foreground = SolidColorBrush.Parse("#38BDF8") });
            leftHdr.Children.Add(new TextBlock { Text = StudioLoc.T("Клик по элементу -> клик по ячейке сетки", "Click widget -> click grid cell"), FontSize = 10.5, Foreground = SolidColorBrush.Parse("#94A3B8") });
            DockPanel.SetDock(leftHdr, Dock.Top);
            leftDock.Children.Add(leftHdr);
            leftDock.Children.Add(new ScrollViewer { Content = _paletteHost });
            leftBox.Child = leftDock;
            mainGrid.Children.Add(leftBox);
            var centerBox = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(4) };
            centerBox.Child = _workspaceHost;
            Grid.SetColumn(centerBox, 2);
            mainGrid.Children.Add(centerBox);

            var rightBox = new Border { Background = SolidColorBrush.Parse("#1E293B"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10) };
            var rightDock = new DockPanel();
            var rightHdr = new Border { BorderBrush = SolidColorBrush.Parse("#334155"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, 6), Margin = new Thickness(0, 0, 0, 8), Child = _lblSelectionType };
            DockPanel.SetDock(rightHdr, Dock.Top);
            rightDock.Children.Add(rightHdr);
            rightDock.Children.Add(new ScrollViewer { Content = _inspectorHost });
            rightBox.Child = rightDock;
            Grid.SetColumn(rightBox, 4);
            mainGrid.Children.Add(rightBox);

            root.Children.Add(mainGrid);
            Content = root;

            AttachZoomAndPanHandlers();
            BuildLibrarySidebar();
            RefreshScreenCombo();
            RenderWorkspace();
            RenderInspector();
        }

        public Control DetachWorkspaceRoot()
        {
            var c = Content as Control ?? new TextBlock { Text = "CAD Studio" };
            Content = null;
            return c;
        }

        private void AttachZoomAndPanHandlers()
        {
            _workspaceHost.PointerWheelChanged += (_, e) =>
            {
                double factor = e.Delta.Y > 0 ? 1.1 : 0.9;
                _zoomScale = Math.Clamp(_zoomScale * factor, 0.45, 2.5);
                ApplyCanvasTransform();
                e.Handled = true;
            };

            _workspaceHost.PointerPressed += (_, e) =>
            {
                var props = e.GetCurrentPoint(_workspaceHost).Properties;
                if (props.IsMiddleButtonPressed || props.IsRightButtonPressed)
                {
                    _isPanning = true;
                    _panStartCursor = e.GetPosition(_workspaceHost);
                    _panStartOffset = _panOffset;
                    _workspaceHost.Cursor = new Cursor(StandardCursorType.Hand);
                    e.Handled = true;
                }
            };

            _workspaceHost.PointerMoved += (_, e) =>
            {
                if (!_isPanning) return;
                var cur = e.GetPosition(_workspaceHost);
                _panOffset = new Point(_panStartOffset.X + cur.X - _panStartCursor.X, _panStartOffset.Y + cur.Y - _panStartCursor.Y);
                ApplyCanvasTransform();
            };

            _workspaceHost.PointerReleased += (_, _) =>
            {
                if (_isPanning)
                {
                    _isPanning = false;
                    _workspaceHost.Cursor = Cursor.Default;
                }
            };
        }

        private void ApplyCanvasTransform()
        {
            if (_workspaceHost.Child is not Control child) return;
            child.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            var tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(_zoomScale, _zoomScale));
            tg.Children.Add(new TranslateTransform(_panOffset.X, _panOffset.Y));
            child.RenderTransform = tg;
        }
        private Control BuildTopToolbar()
        {
            var bar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };

            _btnModeToggle = new Button
            {
                Content = "🔀 Mode: Screen Layout",
                Background = SolidColorBrush.Parse("#0284C7"),
                Foreground = Brushes.White,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(10, 5),
                Margin = new Thickness(0, 0, 8, 0)
            };
            _btnModeToggle.Click += (_, _) =>
            {
                _isSchematicMode = !_isSchematicMode;
                _btnModeToggle.Content = _isSchematicMode ? "📐 Mode: Transition Graph" : "🔀 Mode: Screen Layout";
                RenderWorkspace();
            };
            bar.Children.Add(_btnModeToggle);

            bar.Children.Add(new TextBlock { Text = StudioLoc.T("Экран: ", "Screen: "), Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            _cbScreenSelect.SelectionChanged += (_, _) =>
            {
                if (_cbScreenSelect.SelectedItem is string id && id != _navigator.CurrentNode.Id)
                {
                    _navigator.NavigateTo(id, false);
                    _selKind = SelectionKind.Screen;
                    _selWidget = null;
                    RenderWorkspace();
                    RenderInspector();
                }
            };
            bar.Children.Add(_cbScreenSelect);

            var btnAddScreen = new Button { Content = StudioLoc.T("+ Экран", "+ Screen"), Background = SolidColorBrush.Parse("#334155"), Foreground = Brushes.White, Margin = new Thickness(6, 0, 4, 0), Padding = new Thickness(8, 5) };
            btnAddScreen.Click += (_, _) =>
            {
                string newId = string.Concat("Screen.", (_navigator.Config.Nodes.Count + 1).ToString());
                while (_navigator.Config.Nodes.Any(n => n.Id == newId)) newId += "_new";
                var node = new MenuNodeConfig
                {
                    Id = newId,
                    Title = string.Concat("НОВЫЙ ЭКРАН ", (_navigator.Config.Nodes.Count + 1).ToString()),
                    Layout = new ScreenLayoutConfig { Rows = 3, Columns = 3 }
                };
                _navigator.Config.Nodes.Add(node);
                _navigator.NavigateTo(newId, false);
                RefreshScreenCombo();
                _selKind = SelectionKind.Screen;
                RenderWorkspace();
                RenderInspector();
            };
            bar.Children.Add(btnAddScreen);

            var btnDelScreen = new Button { Content = StudioLoc.T("🗑 Удалить экран", "🗑 Delete Screen"), Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 5), Background = SolidColorBrush.Parse("#7F1D1D"), Foreground = Brushes.White };
            btnDelScreen.Click += (_, _) =>
            {
                if (_navigator.Config.Nodes.Count <= 1) return;
                var cur = _navigator.CurrentNode;
                _navigator.Config.Nodes.Remove(cur);
                _navigator.NavigateTo(_navigator.Config.Nodes.First().Id, false);
                RefreshScreenCombo();
                _selKind = SelectionKind.Screen;
                RenderWorkspace();
                RenderInspector();
            };
            bar.Children.Add(btnDelScreen);

            var btnResetView = new Button { Content = "⌖ 100%", Background = SolidColorBrush.Parse("#334155"), Foreground = Brushes.White, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 5) };
            btnResetView.Click += (_, _) => { _zoomScale = 1.0; _panOffset = new Point(0, 0); ApplyCanvasTransform(); };
            bar.Children.Add(btnResetView);

            var btnMermaid = new Button
            {
                Content = StudioLoc.T("📝 Текст / Mermaid", "📝 Text / Mermaid"),
                Background = SolidColorBrush.Parse("#0F766E"),
                Foreground = Brushes.White,
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(10, 5),
                Margin = new Thickness(0, 0, 8, 0)
            };
            btnMermaid.Click += (_, _) => OpenDiagramImportDialog();
            bar.Children.Add(btnMermaid);

            

            var btnSave = new Button
            {
                Content = StudioLoc.T("💾 Сохранить и применить", "💾 Save & Apply"),
                Background = SolidColorBrush.Parse("#16A34A"),
                Foreground = Brushes.White,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(12, 5)
            };
            btnSave.Click += (_, _) =>
            {
                _configService.Save(_navigator.Config);
                _navigator.ReloadConfig(_navigator.Config);
                _onSavedCallback();
                Title = string.Concat("UISeeker CAD Studio — Сохранено (", DateTime.Now.ToString("HH:mm:ss"), ")");
            };
            bar.Children.Add(btnSave);
            var btnExportDgus = new Button
            {
                Content = "📤 Export DGUS II",
                Background = SolidColorBrush.Parse("#0369A1"),
                Foreground = Brushes.White,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(10, 5),
                Margin = new Thickness(8, 0, 0, 0)
            };
            btnExportDgus.Click += async (_, _) => await ExportCurrentToDgusProjectAsync();
            bar.Children.Add(btnExportDgus);
            var btnExportLog = new Button
            {
                Content = StudioLoc.T("📋 Лог", "📋 Log"),
                Background = SolidColorBrush.Parse("#334155"),
                Foreground = Brushes.White,
                Padding = new Thickness(8, 5),
                Margin = new Thickness(4, 0, 0, 0)
            };
            btnExportLog.Click += (_, _) => OpenExportLog();
            bar.Children.Add(btnExportLog);
            bar.Children.Add(_lblStatusBanner);

            return bar;
        }
        private void RefreshScreenCombo()
        {
            _cbScreenSelect.ItemsSource = _navigator.Config.Nodes.Select(n => n.Id).ToList();
            _cbScreenSelect.SelectedItem = _navigator.CurrentNode.Id;
        }

        private void BuildLibrarySidebar()
        {
            _paletteHost.Children.Clear();
            var all = WidgetPaletteCatalog.GetAllItems();
            var groups = all.GroupBy(x => x.IsComposite ? StudioLoc.T("★ КОМПОЗИТНЫЕ", "★ COMPOSITE") : x.Category)
                            .OrderBy(g => g.Key.StartsWith("★") ? 0 : 1);

            foreach (var grp in groups)
            {
                _paletteHost.Children.Add(new TextBlock
                {
                    Text = grp.Key,
                    FontSize = 10.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = SolidColorBrush.Parse(grp.Key.StartsWith("★") ? "#FBBF24" : "#94A3B8"),
                    Margin = new Thickness(2, 6, 0, 2)
                });

                foreach (var item in grp)
                {
                    bool isArmed = _armedPaletteItem?.Key == item.Key;
                    var card = new Border
                    {
                        Background = SolidColorBrush.Parse(isArmed ? "#0284C7" : (item.IsComposite ? "#172554" : "#0F172A")),
                        BorderBrush = SolidColorBrush.Parse(isArmed ? "#FBBF24" : (item.IsComposite ? "#3B82F6" : "#334155")),
                        BorderThickness = new Thickness(isArmed ? 2 : 1.2),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(6, 5),
                        Cursor = new Cursor(StandardCursorType.Hand)
                    };

                    var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    row.Children.Add(WidgetPaletteCatalog.CreateSvgPreview(item.SvgPathData, item.AccentHex, 18));
                    row.Children.Add(new TextBlock
                    {
                        Text = item.RussianTitle,
                        Foreground = Brushes.White,
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 195,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    card.Child = row;

                    var copy = item;
                    card.PointerPressed += (_, e) =>
                    {
                        if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
                        _armedPaletteItem = _armedPaletteItem?.Key == copy.Key ? null : copy;
                        _lblStatusBanner.Text = _armedPaletteItem != null ? string.Concat("Выбран компонент: ", copy.RussianTitle, " — кликните по ячейке сетки") : "";
                        BuildLibrarySidebar();
                        RenderWorkspace();
                    };

                    _paletteHost.Children.Add(card);
                }
            }
        }

        private void RenderWorkspace()
        {
            if (_isSchematicMode)
                RenderSchematicGraphView();
            else
                RenderScreenLayoutView();
            ApplyCanvasTransform();
        }

        private void RenderScreenLayoutView()
        {
            var node = _navigator.CurrentNode;
            var outer = new Border
            {
                Margin = new Thickness(18),
                Padding = new Thickness(10),
                Background = SolidColorBrush.Parse("#0B1120"),
                BorderBrush = SolidColorBrush.Parse(_selKind == SelectionKind.Screen ? "#38BDF8" : "#334155"),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(10)
            };

            outer.PointerPressed += (_, e) =>
            {
                if (e.Source == outer)
                {
                    _selKind = SelectionKind.Screen;
                    _selWidget = null;
                    RenderWorkspace();
                    RenderInspector();
                }
            };

            var shell = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("125,10,*,10,125"),
                RowDefinitions = new RowDefinitions("44,8,*,8,46")
            };
            var polyOverlay = new PolyZoneOverlayControl();
            Grid.SetRowSpan(polyOverlay, 5);
            Grid.SetColumnSpan(polyOverlay, 5);
            shell.Children.Add(polyOverlay);

            var hdr = new Border
            {
                Background = SolidColorBrush.Parse("#1E293B"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 0),
                Child = new TextBlock
                {
                    Text = string.Concat(node.Title, "   [", node.Id, "]"),
                    FontWeight = FontWeight.Bold,
                    FontSize = 14,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            hdr.PointerPressed += (_, _) => { _selKind = SelectionKind.Screen; _selWidget = null; RenderWorkspace(); RenderInspector(); };
            Grid.SetColumnSpan(hdr, 5);
            shell.Children.Add(hdr);

            var keyButtonsMap = new Dictionary<SoftKeyId, Control>();

            var leftKeysPanel = new Grid { RowDefinitions = new RowDefinitions("*,*,*,*,*") };
            var lKeys = new[] { SoftKeyId.L1, SoftKeyId.L2, SoftKeyId.L3, SoftKeyId.L4, SoftKeyId.L5 };
            for (int i = 0; i < 5; i++)
            {
                var k = lKeys.ElementAt(i);
                var btn = BuildSoftKeySlot(node, k);
                keyButtonsMap[k] = btn;
                Grid.SetRow(btn, i);
                leftKeysPanel.Children.Add(btn);
            }
            Grid.SetRow(leftKeysPanel, 2);
            shell.Children.Add(leftKeysPanel);

            var rightKeysPanel = new Grid { RowDefinitions = new RowDefinitions("*,*,*,*,*") };
            var rKeys = new[] { SoftKeyId.R1, SoftKeyId.R2, SoftKeyId.R3, SoftKeyId.R4, SoftKeyId.R5 };
            for (int i = 0; i < 5; i++)
            {
                var k = rKeys.ElementAt(i);
                var btn = BuildSoftKeySlot(node, k);
                keyButtonsMap[k] = btn;
                Grid.SetRow(btn, i);
                rightKeysPanel.Children.Add(btn);
            }
            Grid.SetRow(rightKeysPanel, 2);
            Grid.SetColumn(rightKeysPanel, 4);
            shell.Children.Add(rightKeysPanel);

            var tabsPanel = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*") };
            var tKeys = new[] { SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5 };
            for (int i = 0; i < 5; i++)
            {
                var k = tKeys.ElementAt(i);
                var btn = BuildSoftKeySlot(node, k);
                keyButtonsMap[k] = btn;
                Grid.SetColumn(btn, i);
                tabsPanel.Children.Add(btn);
            }
            Grid.SetRow(tabsPanel, 4);
            Grid.SetColumn(tabsPanel, 2);
            shell.Children.Add(tabsPanel);

            var centerHost = new Grid { Background = SolidColorBrush.Parse("#060911"), ClipToBounds = true };
            var screenGrid = new Grid { Margin = new Thickness(6) };

            int rows = Math.Max(1, node.Layout.Rows);
            int cols = Math.Max(1, node.Layout.Columns);
            for (int r = 0; r < rows; r++) screenGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            for (int c = 0; c < cols; c++) screenGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int rr = r, cc = c;
                    var cell = new Border
                    {
                        Margin = new Thickness(3),
                        Background = SolidColorBrush.Parse("#0F172A"),
                        BorderBrush = SolidColorBrush.Parse(_armedPaletteItem != null ? "#38BDF8" : "#1E293B"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Cursor = new Cursor(StandardCursorType.Hand),
                        Child = new TextBlock
                        {
                            Text = _armedPaletteItem != null ? string.Format("+ Вставить [{0},{1}]", rr, cc) : string.Format("{0},{1}", rr, cc),
                            FontSize = 10,
                            Foreground = SolidColorBrush.Parse(_armedPaletteItem != null ? "#38BDF8" : "#334155"),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    };

                    cell.PointerPressed += (_, e) =>
                    {
                        if (_armedPaletteItem != null)
                        {
                            if (_armedPaletteItem.IsComposite && _armedPaletteItem.CompositeTemplate != null)
                            {
                                var conflicts = WidgetPaletteCatalog.InstantiateCompositeToNode(node, _armedPaletteItem.CompositeTemplate, rr, cc);
                                _lblStatusBanner.Text = conflicts.Count > 0
                                    ? string.Concat("Внимание: перезаписаны софт-клавиши: ", string.Join(", ", conflicts))
                                    : string.Concat("Вставлен полимино-блок: ", _armedPaletteItem.RussianTitle);
                            }
                            else
                            {
                                node.Layout.Widgets.Add(new WidgetPlacementConfig { WidgetType = _armedPaletteItem.Key, Row = rr, Col = cc, RowSpan = 1, ColSpan = 1 });
                                _lblStatusBanner.Text = "";
                            }

                            _armedPaletteItem = null;
                            BuildLibrarySidebar();
                            _selKind = SelectionKind.Screen;
                            RenderWorkspace();
                            RenderInspector();
                        }
                        else
                        {
                            _selKind = SelectionKind.Screen;
                            _selWidget = null;
                            RenderWorkspace();
                            RenderInspector();
                        }
                        e.Handled = true;
                    };

                    Grid.SetRow(cell, r);
                    Grid.SetColumn(cell, c);
                    screenGrid.Children.Add(cell);
                }
            }
            foreach (var w in node.Layout.Widgets.ToList())
            {
                if (w.Parameters.TryGetValue("PolySpacer", out var sp) && sp == "1")
                    continue;

                bool isSel = _selKind == SelectionKind.Widget && _selWidget == w;
                string zoneColor = w.Parameters.TryGetValue("ZoneColor", out var zc) ? zc : "#38BDF8";
                string title = w.Parameters.TryGetValue("Label", out var lbl) && !string.IsNullOrWhiteSpace(lbl)
                    ? lbl
                    : WidgetPaletteCatalog.GetRussianTitle(w.WidgetType);
                string tag = w.Parameters.TryGetValue("Var", out var v) ? v : "";

                var card = new Border
                {
                    Margin = new Thickness(6),
                    Padding = new Thickness(7),
                    CornerRadius = new CornerRadius(6),
                    Background = SolidColorBrush.Parse("#131C2E"),
                    BorderBrush = SolidColorBrush.Parse(isSel ? "#FBBF24" : zoneColor),
                    BorderThickness = new Thickness(isSel ? 2.5 : 1.5),
                    Cursor = new Cursor(StandardCursorType.SizeAll)
                };

                /*var cardGrid = new Grid();
                var info = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold, FontSize = 12, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
                info.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(tag) ? w.WidgetType : string.Concat(w.WidgetType, "  •  [", tag, "]"), FontSize = 10.5, Foreground = SolidColorBrush.Parse("#38BDF8") });
                var cardGrid = new Grid();
                cardGrid.Children.Add(info);*/
				var info = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
                var topLine = new DockPanel();
                if (!string.IsNullOrEmpty(tag))
                {
                    var tagTxt = new TextBlock { Text = string.Concat("[", tag, "]"), FontSize = 9.5, Foreground = SolidColorBrush.Parse("#38BDF8"), VerticalAlignment = VerticalAlignment.Center };
                    DockPanel.SetDock(tagTxt, Dock.Right);
                    topLine.Children.Add(tagTxt);
                }
                topLine.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold, FontSize = 11, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
                info.Children.Add(topLine);
                info.Children.Add(WidgetPaletteCatalog.CreateLiveWidgetPreview(w.WidgetType, w.Parameters, zoneColor));
                var cardGrid = new Grid();
                cardGrid.Children.Add(info);


                var resizeHandle = new Border
                {
                    Width = 14, Height = 14,
                    Background = SolidColorBrush.Parse(isSel ? "#FBBF24" : "#38BDF8"),
                    CornerRadius = new CornerRadius(3),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Cursor = new Cursor(StandardCursorType.BottomRightCorner)
                };
                resizeHandle.PointerPressed += (_, e) =>
                {
                    _selKind = SelectionKind.Widget;
                    _selWidget = w;
                    _isResizingWidget = true;
                    _draggingWidget = w;
                    _dragStartPos = e.GetPosition(screenGrid);
                    _origRowSpan = Math.Max(1, w.RowSpan);
                    _origColSpan = Math.Max(1, w.ColSpan);
                    e.Handled = true;
                };
                cardGrid.Children.Add(resizeHandle);

                card.PointerPressed += (_, e) =>
                {
                    if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
                    _selKind = SelectionKind.Widget;
                    _selWidget = w;
                    _isResizingWidget = false;
                    _draggingWidget = w;
                    _dragStartPos = e.GetPosition(screenGrid);
                    _origRow = w.Row;
                    _origCol = w.Col;
                    RenderInspector();
                    e.Handled = true;
                };

                card.Child = cardGrid;
                Grid.SetRow(card, Math.Clamp(w.Row, 0, rows - 1));
                Grid.SetColumn(card, Math.Clamp(w.Col, 0, cols - 1));
                Grid.SetRowSpan(card, Math.Clamp(Math.Max(1, w.RowSpan), 1, rows - Math.Clamp(w.Row, 0, rows - 1)));
                Grid.SetColumnSpan(card, Math.Clamp(Math.Max(1, w.ColSpan), 1, cols - Math.Clamp(w.Col, 0, cols - 1)));
                screenGrid.Children.Add(card);
            }

            screenGrid.PointerMoved += (_, e) =>
            {
                if (_draggingWidget == null || screenGrid.Bounds.Width <= 10 || screenGrid.Bounds.Height <= 10) return;
                var pos = e.GetPosition(screenGrid);
                double cw = screenGrid.Bounds.Width / cols;
                double ch = screenGrid.Bounds.Height / rows;
                int dCol = (int)Math.Round((pos.X - _dragStartPos.X) / cw);
                int dRow = (int)Math.Round((pos.Y - _dragStartPos.Y) / ch);

                if (_isResizingWidget)
                {
                    int newCs = Math.Clamp(_origColSpan + dCol, 1, cols - _draggingWidget.Col);
                    int newRs = Math.Clamp(_origRowSpan + dRow, 1, rows - _draggingWidget.Row);
                    if (newCs != _draggingWidget.ColSpan || newRs != _draggingWidget.RowSpan)
                    {
                        _draggingWidget.ColSpan = newCs;
                        _draggingWidget.RowSpan = newRs;
                        RenderWorkspace();
                    }
                }
                else
                {
                    int newC = Math.Clamp(_origCol + dCol, 0, cols - Math.Max(1, _draggingWidget.ColSpan));
                    int newR = Math.Clamp(_origRow + dRow, 0, rows - Math.Max(1, _draggingWidget.RowSpan));
                    if (newC != _draggingWidget.Col || newR != _draggingWidget.Row)
                    {
                        _draggingWidget.Col = newC;
                        _draggingWidget.Row = newR;
                        RenderWorkspace();
                    }
                }
            };

            screenGrid.PointerReleased += (_, _) =>
            {
                if (_draggingWidget != null)
                {
                    _draggingWidget = null;
                    _isResizingWidget = false;
                    RenderWorkspace();
                    RenderInspector();
                }
            };

            centerHost.Children.Add(screenGrid);

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var originPt = screenGrid.TranslatePoint(new Point(0, 0), shell);
                double gw = screenGrid.Bounds.Width;
                double gh = screenGrid.Bounds.Height;
                if (!originPt.HasValue || gw <= 10 || gh <= 10) return;

                double ox = originPt.Value.X, oy = originPt.Value.Y;
                double cw = gw / cols, ch = gh / rows;

                var zoneGroups = node.Layout.Widgets
                    .Where(w => w.Parameters.TryGetValue("Zone", out var z) && !string.IsNullOrWhiteSpace(z))
                    .GroupBy(w => w.Parameters["Zone"]);

                var items = new List<PolyZoneOverlayControl.ZoneItem>();
                foreach (var zg in zoneGroups)
                {
                    string zTitle = zg.Select(x => x.Parameters.GetValueOrDefault("ZoneTitle", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
                    string zColor = zg.Select(x => x.Parameters.GetValueOrDefault("ZoneColor", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "#16A34A";
                    string polyKeysRaw = zg.Select(x => x.Parameters.GetValueOrDefault("ZonePolyKeys", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";

                    var rects = new List<Rect>();
                    foreach (var w in zg)
                    {
                        for (int r = w.Row; r < Math.Min(rows, w.Row + Math.Max(1, w.RowSpan)); r++)
                            for (int c = w.Col; c < Math.Min(cols, w.Col + Math.Max(1, w.ColSpan)); c++)
                                rects.Add(new Rect(ox + c * cw + 2, oy + r * ch + 2, cw - 4, ch - 4));
                    }

                    foreach (var keyName in polyKeysRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (Enum.TryParse<SoftKeyId>(keyName, true, out var skId) && keyButtonsMap.TryGetValue(skId, out var btn))
                        {
                            var bPt = btn.TranslatePoint(new Point(0, 0), shell);
                            if (bPt.HasValue && btn.Bounds.Width > 0 && btn.Bounds.Height > 0)
                                rects.Add(new Rect(bPt.Value.X + 2, bPt.Value.Y + 2, btn.Bounds.Width - 4, btn.Bounds.Height - 4));
                        }
                    }

                    items.Add(new PolyZoneOverlayControl.ZoneItem(zg.Key, zTitle, zColor, zColor, false, rects));
                }
                polyOverlay.SetZones(items);
            }, Avalonia.Threading.DispatcherPriority.Loaded);

            Grid.SetRow(centerHost, 2);
            Grid.SetColumn(centerHost, 2);
            shell.Children.Add(centerHost);

            outer.Child = shell;
            _workspaceHost.Child = outer;
        }
        private Control BuildSoftKeySlot(MenuNodeConfig node, SoftKeyId key)
        {
            bool has = node.SoftKeys.TryGetValue(key, out var cfg) && !string.IsNullOrWhiteSpace(cfg.Label);
            bool isSel = _selKind == SelectionKind.SoftKey && _selKey == key;

            string bg = isSel ? "#1D4ED8" : (has ? "#1E293B" : "#0F172A");
            string border = isSel ? "#FBBF24" : (has ? "#38BDF8" : "#334155");

            var btn = new Border
            {
                Margin = new Thickness(2),
                Padding = new Thickness(4),
                Background = SolidColorBrush.Parse(bg),
                BorderBrush = SolidColorBrush.Parse(border),
                BorderThickness = new Thickness(isSel ? 2 : 1.2),
                CornerRadius = new CornerRadius(5),
                Cursor = new Cursor(StandardCursorType.Hand)
            };

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = has ? cfg!.Label.Replace("\\n", " ") : string.Concat("[", key.ToString(), "]"),
                FontSize = 11,
                FontWeight = has ? FontWeight.Bold : FontWeight.Normal,
                Foreground = SolidColorBrush.Parse(has ? "#FFFFFF" : "#64748B"),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });

            if (has && !string.IsNullOrWhiteSpace(cfg!.NavigateTo))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = string.Concat("➔ ", cfg.NavigateTo),
                    FontSize = 9.5,
                    Foreground = SolidColorBrush.Parse("#38BDF8"),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            btn.Child = sp;
            btn.PointerPressed += (_, e) =>
            {
                _selKind = SelectionKind.SoftKey;
                _selKey = key;
                _selWidget = null;
                RenderWorkspace();
                RenderInspector();
                e.Handled = true;
            };
            return btn;
        }

        private void RenderSchematicGraphView()
        {
            var canvas = new Canvas { Background = SolidColorBrush.Parse("#090D16"), Width = 2400, Height = 1600 };
            var nodes = _navigator.Config.Nodes;

            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes.ElementAt(i);
                if (!_nodePositions.ContainsKey(n.Id))
                    _nodePositions[n.Id] = new Point(60 + (i % 3) * 340, 60 + (i / 3) * 290);
            }

            foreach (var src in nodes)
            {
                if (!_nodePositions.TryGetValue(src.Id, out var p1)) continue;
                int keyRow = 0;
                foreach (var kvp in src.SoftKeys)
                {
                    keyRow++;
                    string nav = kvp.Value.NavigateTo ?? "";
                    if (string.IsNullOrWhiteSpace(nav)) continue;
                    var target = nodes.FirstOrDefault(x => x.Id == nav);
                    if (target == null || !_nodePositions.TryGetValue(target.Id, out var p2)) continue;

                    var start = new Point(p1.X + 250, p1.Y + 42 + keyRow * 24);
                    var end = new Point(p2.X, p2.Y + 30);

                    var path = new Avalonia.Controls.Shapes.Path
                    {
                        Stroke = SolidColorBrush.Parse("#38BDF8"),
                        StrokeThickness = 2.2,
                        Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "M {0:F0},{1:F0} C {2:F0},{1:F0} {3:F0},{4:F0} {5:F0},{4:F0}",
                            start.X, start.Y, start.X + 80, end.X - 80, end.Y, end.X))
                    };
                    canvas.Children.Add(path);

                    var arrow = new Ellipse { Width = 8, Height = 8, Fill = SolidColorBrush.Parse("#38BDF8") };
                    Canvas.SetLeft(arrow, end.X - 4);
                    Canvas.SetTop(arrow, end.Y - 4);
                    canvas.Children.Add(arrow);
                }
            }

            if (_wiringSource != null && _nodePositions.TryGetValue(_wiringSource.Value.FromNodeId, out var wp))
            {
                var liveLine = new Line
                {
                    StartPoint = new Point(wp.X + 250, wp.Y + 50),
                    EndPoint = _wiringCursor,
                    Stroke = SolidColorBrush.Parse("#FBBF24"),
                    StrokeThickness = 2,
                    StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 4 }
                };
                canvas.Children.Add(liveLine);
            }

            foreach (var n in nodes)
            {
                var pos = _nodePositions[n.Id];
                bool isCur = n.Id == _navigator.CurrentNode.Id;

                var card = new Border
                {
                    Width = 250,
                    Background = SolidColorBrush.Parse("#1E293B"),
                    BorderBrush = SolidColorBrush.Parse(isCur ? "#FBBF24" : "#38BDF8"),
                    BorderThickness = new Thickness(isCur ? 2.5 : 1.5),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8),
                    Cursor = new Cursor(StandardCursorType.Hand)
                };

                var sp = new StackPanel { Spacing = 4 };
                var titleBar = new TextBlock { Text = string.Concat(n.Title, " (", n.Id, ")"), FontWeight = FontWeight.Bold, Foreground = Brushes.White, FontSize = 12 };
                sp.Children.Add(titleBar);
                sp.Children.Add(new TextBlock { Text = string.Format("Сетка: {0}×{1} | Виджетов: {2}", n.Layout.Rows, n.Layout.Columns, n.Layout.Widgets.Count), FontSize = 10, Foreground = SolidColorBrush.Parse("#94A3B8") });

                foreach (var kvp in n.SoftKeys)
                {
                    var pinRow = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
                    var pinPort = new Border
                    {
                        Width = 14,
                        Height = 14,
                        CornerRadius = new CornerRadius(7),
                        Background = SolidColorBrush.Parse("#38BDF8"),
                        [ToolTip.TipProperty] = "Зажмите и протяните провод к целевому экрану"
                    };
                    DockPanel.SetDock(pinPort, Dock.Right);

                    var nCopy = n;
                    var kCopy = kvp.Key;
                    pinPort.PointerPressed += (_, e) =>
                    {
                        _wiringSource = (nCopy.Id, kCopy);
                        _wiringCursor = e.GetPosition(canvas);
                        e.Handled = true;
                    };

                    pinRow.Children.Add(pinPort);
                    string navSuffix = string.IsNullOrEmpty(kvp.Value.NavigateTo) ? "" : string.Concat(" ➔ ", kvp.Value.NavigateTo);
                    pinRow.Children.Add(new TextBlock
                    {
                        Text = string.Concat("[", kvp.Key.ToString(), "] ", kvp.Value.Label, navSuffix),
                        FontSize = 10.5,
                        Foreground = Brushes.White
                    });
                    sp.Children.Add(pinRow);
                }

                card.Child = sp;
                bool draggingCard = false;
                Point cardDragStart = default;
                Point origPos = pos;

                card.PointerPressed += (_, e) =>
                {
                    if (!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
                    if (_wiringSource != null)
                    {
                        var srcNode = _navigator.Config.Nodes.FirstOrDefault(x => x.Id == _wiringSource.Value.FromNodeId);
                        if (srcNode != null && srcNode.SoftKeys.TryGetValue(_wiringSource.Value.Key, out var sk))
                            sk.NavigateTo = n.Id;
                        _wiringSource = null;
                        RenderWorkspace();
                        RenderInspector();
                        e.Handled = true;
                        return;
                    }

                    _navigator.NavigateTo(n.Id, false);
                    RefreshScreenCombo();
                    _selKind = SelectionKind.Screen;
                    RenderInspector();

                    draggingCard = true;
                    cardDragStart = e.GetPosition(canvas);
                    origPos = _nodePositions[n.Id];
                    e.Handled = true;
                };

                card.PointerMoved += (_, e) =>
                {
                    if (!draggingCard) return;
                    var cur = e.GetPosition(canvas);
                    _nodePositions[n.Id] = new Point(Math.Max(10, origPos.X + cur.X - cardDragStart.X), Math.Max(10, origPos.Y + cur.Y - cardDragStart.Y));
                    RenderSchematicGraphView();
                };

                card.PointerReleased += (_, _) => draggingCard = false;

                Canvas.SetLeft(card, pos.X);
                Canvas.SetTop(card, pos.Y);
                canvas.Children.Add(card);
            }

            canvas.PointerMoved += (_, e) =>
            {
                if (_wiringSource != null)
                {
                    _wiringCursor = e.GetPosition(canvas);
                    RenderSchematicGraphView();
                }
            };
            canvas.PointerReleased += (_, _) =>
            {
                if (_wiringSource != null)
                {
                    _wiringSource = null;
                    RenderSchematicGraphView();
                }
            };

            _workspaceHost.Child = canvas;
            ApplyCanvasTransform();
        }
        private void RenderInspector()
        {
            _inspectorHost.Children.Clear();
            var node = _navigator.CurrentNode;

            if (_selKind == SelectionKind.Screen)
            {
                _lblSelectionType.Text = string.Concat(StudioLoc.T("ЭКРАН: ", "SCREEN: "), node.Id);
                AddTextBox(StudioLoc.T("ID экрана:", "Screen ID:"), node.Id, v => { node.Id = v; RefreshScreenCombo(); RenderWorkspace(); });
                AddTextBox(StudioLoc.T("Заголовок экрана:", "Screen Title:"), node.Title, v => { node.Title = v; RenderWorkspace(); });
                AddTextBox(StudioLoc.T("Родительский экран (ParentNodeId):", "Parent Screen (ParentNodeId):"), node.ParentNodeId ?? "", v => node.ParentNodeId = string.IsNullOrWhiteSpace(v) ? null : v);

                _inspectorHost.Children.Add(new TextBlock { Text = StudioLoc.T("Размерность сетки (Строки × Столбцы):", "Grid Size (Rows × Columns):"), Foreground = SolidColorBrush.Parse("#CBD5E1"), FontSize = 11 });
                var gridRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                var nR = new NumericUpDown { Minimum = 1, Maximum = 8, Value = node.Layout.Rows, Width = 96, FormatString = "0" };
                nR.ValueChanged += (_, _) => { node.Layout.Rows = (int)(nR.Value ?? 3); RenderWorkspace(); };
                var nC = new NumericUpDown { Minimum = 1, Maximum = 8, Value = node.Layout.Columns, Width = 96, FormatString = "0" };
                nC.ValueChanged += (_, _) => { node.Layout.Columns = (int)(nC.Value ?? 3); RenderWorkspace(); };
                gridRow.Children.Add(nR);
                gridRow.Children.Add(new TextBlock { Text = "×", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
                gridRow.Children.Add(nC);
                _inspectorHost.Children.Add(gridRow);
            }
            else if (_selKind == SelectionKind.SoftKey)
            {
                _lblSelectionType.Text = string.Concat("СОФТ-КЛАВИША [", _selKey.ToString(), "]");
                node.SoftKeys.TryGetValue(_selKey, out var sk);

                if (sk == null)
                {
                    var btnBind = new Button { Content = string.Concat("+ Назначить кнопку [", _selKey.ToString(), "]"), Background = SolidColorBrush.Parse("#0284C7"), Foreground = Brushes.White };
                    btnBind.Click += (_, _) =>
                    {
                        node.SoftKeys[_selKey] = new SoftKeyConfig { Label = "Кнопка", Action = "ToggleTag", Param = "PsuEnabled" };
                        RenderWorkspace();
                        RenderInspector();
                    };
                    _inspectorHost.Children.Add(btnBind);
                    return;
                }

                AddTextBox("Подпись на кнопке:", sk.Label, v => { sk.Label = v; RenderWorkspace(); });
                AddTextBox("Действие (ToggleTag / StepTag / SetTag / CycleTag):", sk.Action ?? "", v => sk.Action = v);
                AddTextBox("Параметр (например PsuVoltageSet:+1):", sk.Param ?? "", v => sk.Param = v);

                _inspectorHost.Children.Add(new TextBlock { Text = "Переход на экран (NavigateTo):", Foreground = SolidColorBrush.Parse("#CBD5E1"), FontSize = 11 });
                var navOptions = new List<string> { "", "BACK", "NEXT", "PREV" };
                navOptions.AddRange(_navigator.Config.Nodes.Select(n => n.Id));
                var cbNav = new ComboBox { ItemsSource = navOptions, SelectedItem = sk.NavigateTo ?? "", HorizontalAlignment = HorizontalAlignment.Stretch };
                cbNav.SelectionChanged += (_, _) =>
                {
                    sk.NavigateTo = cbNav.SelectedItem as string;
                    RenderWorkspace();
                };
                _inspectorHost.Children.Add(cbNav);

                AddTextBox("Стиль (Normal / Accent / Active / Danger):", sk.Style ?? "", v => sk.Style = v);
                AddTextBox("Условие подсветки (ActiveWhen):", sk.ActiveWhen ?? "", v => sk.ActiveWhen = v);
                AddTextBox("Подтверждение (ConfirmText):", sk.ConfirmText ?? "", v => sk.ConfirmText = v);

                var btnClear = new Button { Content = "🗑 Очистить кнопку", Background = SolidColorBrush.Parse("#7F1D1D"), Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 0) };
                btnClear.Click += (_, _) =>
                {
                    node.SoftKeys.Remove(_selKey);
                    RenderWorkspace();
                    RenderInspector();
                };
                _inspectorHost.Children.Add(btnClear);
            }
            else if (_selKind == SelectionKind.Widget && _selWidget != null)
            {
                var w = _selWidget;
                _lblSelectionType.Text = string.Concat(StudioLoc.T("ЭЛЕМЕНТ: ", "ELEMENT: "), w.WidgetType);

                AddTextBox(StudioLoc.T("Заголовок (Label):", "Title (Label):"), w.Parameters.GetValueOrDefault("Label", ""), v => { w.Parameters["Label"] = v; RenderWorkspace(); });
                AddTextBox(StudioLoc.T("Modbus Тег (Var):", "Variable / Tag (Var):"), w.Parameters.GetValueOrDefault("Var", ""), v => { w.Parameters["Var"] = v; RenderWorkspace(); });
                AddTextBox(StudioLoc.T("Единицы измерения (Unit):", "Units (Unit):"), w.Parameters.GetValueOrDefault("Unit", ""), v => { w.Parameters["Unit"] = v; RenderWorkspace(); });

                if (w.Parameters.ContainsKey("Zone"))
                {
                    string zId = w.Parameters["Zone"];
                    _inspectorHost.Children.Add(new TextBlock { Text = string.Concat("Кластер Полимино: ", zId), FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#34D399"), Margin = new Thickness(0, 6, 0, 0) });
                    AddTextBox("Заголовок кластера:", w.Parameters.GetValueOrDefault("ZoneTitle", ""), v =>
                    {
                        foreach (var item in node.Layout.Widgets.Where(x => x.Parameters.GetValueOrDefault("Zone", "") == zId))
                            item.Parameters["ZoneTitle"] = v;
                        RenderWorkspace();
                    });
                    AddTextBox("Цвет кластера (HEX):", w.Parameters.GetValueOrDefault("ZoneColor", "#16A34A"), v =>
                    {
                        foreach (var item in node.Layout.Widgets.Where(x => x.Parameters.GetValueOrDefault("Zone", "") == zId))
                            item.Parameters["ZoneColor"] = v;
                        RenderWorkspace();
                    });

                    var btnDelZone = new Button { Content = "🗑 Удалить весь полимино-кластер", Background = SolidColorBrush.Parse("#991B1B"), Foreground = Brushes.White };
                    btnDelZone.Click += (_, _) =>
                    {
                        var zoneWidgets = node.Layout.Widgets.Where(x => x.Parameters.GetValueOrDefault("Zone", "") == zId).ToList();
                        string capturedCsv = zoneWidgets.Select(x => x.Parameters.GetValueOrDefault("ZoneCapturedKeys", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
                        foreach (var keyStr in capturedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            if (Enum.TryParse<SoftKeyId>(keyStr, true, out var skId))
                                node.SoftKeys.Remove(skId);
                        }
                        node.Layout.Widgets.RemoveAll(x => x.Parameters.GetValueOrDefault("Zone", "") == zId);
                        _selKind = SelectionKind.Screen;
                        _selWidget = null;
                        RenderWorkspace();
                        RenderInspector();
                    };
                    _inspectorHost.Children.Add(btnDelZone);
                }

				/*if (w.WidgetType is "Basic.Image"or "Basic.Video")
                {
                    AddTextBox("Путь к картинке (Path):", w.Parameters.GetValueOrDefault("Path", w.Parameters.GetValueOrDefault("Source", "")), v => { w.Parameters["Path"] = v; w.Parameters["Source"] = v; RenderWorkspace(); _onSavedCallback(); });
                    var btnBrowseImg = new Button { Content = "📂 Выбрать файл картинки...", Background = SolidColorBrush.Parse("#0284C7"), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 5) };
                    btnBrowseImg.Click += async (_, _) =>
                    {
                        var top = TopLevel.GetTopLevel(this);
                        if (top == null) return;
                        var files = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                        {
                            Title = "Выберите изображение для виджета",
                            AllowMultiple = false,
                            FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("Изображения") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.svg","*.avi", "*.mp4", "*.gif" } } }
                        });
                        var f = files.FirstOrDefault();
                        if (f != null)
                        {
                            w.Parameters["Path"] = f.Path.LocalPath; w.Parameters["Source"] = f.Path.LocalPath;
                            RenderWorkspace();
                            RenderInspector();
                            _onSavedCallback();
                        }
                    };
                    _inspectorHost.Children.Add(btnBrowseImg);
                }*/
                if (w.WidgetType is "Basic.Image" or "Basic.Animation" or "Basic.Video")
                {
                    AddTextBox(StudioLoc.T("Путь к файлу / папке кадров (Path):", "File / Frames Path (Path):"), w.Parameters.GetValueOrDefault("Path", w.Parameters.GetValueOrDefault("Source", "")), v => { w.Parameters["Path"] = v; w.Parameters["Source"] = v; RenderWorkspace(); _onSavedCallback(); });
                    var btnBrowseImg = new Button { Content = StudioLoc.T("📂 Выбрать файл...", "📂 Browse File..."), Background = SolidColorBrush.Parse("#0284C7"), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 5) };
                    btnBrowseImg.Click += async (_, _) =>
                    {
                        var top = TopLevel.GetTopLevel(this);
                        if (top == null) return;
                        var files = await top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                        {
                            Title = "Выберите медиафайл для виджета",
                            AllowMultiple = false,
                            FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("Медиа и изображения") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.svg", "*.gif", "*.avi", "*.mp4" } } }
                        });
                        var f = files.FirstOrDefault();
                        if (f != null)
                        {
                            w.Parameters["Path"] = f.Path.LocalPath; w.Parameters["Source"] = f.Path.LocalPath;
                            RenderWorkspace();
                            RenderInspector();
                            _onSavedCallback();
                        }
                    };
                    _inspectorHost.Children.Add(btnBrowseImg);
                }
                if (w.WidgetType is "Basic.ScrollText" or "Basic.Text" or "Basic.TextVar" or "Basic.QrCode")
                {
                    AddTextBox("Текст / Содержимое (Text):", w.Parameters.GetValueOrDefault("Text", ""), v => { w.Parameters["Text"] = v; RenderWorkspace(); _onSavedCallback(); });
                }
                if (w.WidgetType == "Basic.BitIcon")
                {
                    AddTextBox("Номер бита слова (Bit 0..15):", w.Parameters.GetValueOrDefault("Bit", "0"), v => { w.Parameters["Bit"] = v; RenderWorkspace(); _onSavedCallback(); });
                }
                if (w.WidgetType == "Basic.Video")
                {
                    AddTextBox("ID видеофайла DWIN (VideoId):", w.Parameters.GetValueOrDefault("VideoId", "0"), v => { w.Parameters["VideoId"] = v; RenderWorkspace(); _onSavedCallback(); });
                }

                var btnDel = new Button { Content = StudioLoc.T("✕ Удалить этот элемент", "✕ Delete Element"), Background = SolidColorBrush.Parse("#7F1D1D"), Foreground = Brushes.White, Margin = new Thickness(0, 6, 0, 0) };
                btnDel.Click += (_, _) =>
                {
                    node.Layout.Widgets.Remove(w);
                    _selKind = SelectionKind.Screen;
                    _selWidget = null;
                    RenderWorkspace();
                    RenderInspector();
                };
                _inspectorHost.Children.Add(btnDel);
            }
        }

        private void OpenDiagramImportDialog()
        {
            var tb = new TextBox
            {
                AcceptsReturn = true,
                FontFamily = "Consolas",
                FontSize = 12,
                Text = MenuTextImporter.Export(_navigator.Config),
                Background = SolidColorBrush.Parse("#0B1120"),
                Foreground = SolidColorBrush.Parse("#E2E8F0")
            };
            var lblErr = new TextBlock { Foreground = SolidColorBrush.Parse("#F87171"), FontSize = 11.5 };
            var btnApply = new Button { Content = "✔ Применить диаграмму (Mermaid / Markdown / DSL)", Background = SolidColorBrush.Parse("#16A34A"), Foreground = Brushes.White, FontWeight = FontWeight.Bold, Padding = new Thickness(12, 6) };
            var btnReplace = new Button { Content = "🔄 Пересобрать всё дерево меню", Background = SolidColorBrush.Parse("#0284C7"), Foreground = Brushes.White, Padding = new Thickness(10, 6) };

            var dlg = new Window
            {
                Title = "DUIt — Импорт / Экспорт диаграммы меню (Mermaid / Markdown / DSL)",
                Width = 780,
                Height = 560,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark,
                Background = SolidColorBrush.Parse("#0F172A")
            };

            void RunImport(bool replaceAll)
            {
                var nodes = MenuTextImporter.ParseSmartDiagram(tb.Text ?? "", out var err);
                if (!string.IsNullOrEmpty(err) || nodes.Count == 0) { lblErr.Text = err ?? "Не найдено ни одного экрана."; return; }
                if (replaceAll)
                {
                    _navigator.Config.Nodes.Clear();
                    _navigator.Config.Nodes.AddRange(nodes);
                    _navigator.Config.InitialNodeId = nodes[0].Id;
                }
                else
                {
                    foreach (var n in nodes)
                    {
                        _navigator.Config.Nodes.RemoveAll(x => x.Id == n.Id);
                        _navigator.Config.Nodes.Add(n);
                    }
                }
                _navigator.NavigateTo(nodes[0].Id, false);
                RefreshScreenCombo();
                RenderWorkspace();
                RenderInspector();
                dlg.Close();
            }

            btnApply.Click += (_, _) => RunImport(false);
            btnReplace.Click += (_, _) => RunImport(true);

            var dock = new DockPanel { Margin = new Thickness(12) };
            var topHint = new TextBlock { Text = "Поддерживаются Mermaid (flowchart TD: A[Экран] -->|L1: Кнопка| B[Подменю]), Markdown-списки (# / -) и DSL:", Foreground = SolidColorBrush.Parse("#CBD5E1"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            DockPanel.SetDock(topHint, Dock.Top);
            dock.Children.Add(topHint);

            var btnToDsl = new Button { Content = "📝 Полный DSL (с действиями)", Padding = new Thickness(8, 6) };
            btnToDsl.Click += (_, _) => tb.Text = MenuTextImporter.Export(_navigator.Config);
            var btnToMmd = new Button { Content = "📊 Граф Mermaid", Padding = new Thickness(8, 6) };
            btnToMmd.Click += (_, _) => tb.Text = MenuTextImporter.ExportToMermaid(_navigator.Config);

            var bot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
            bot.Children.Add(btnApply);
            bot.Children.Add(btnReplace);
            bot.Children.Add(btnToDsl);
            bot.Children.Add(btnToMmd);
            bot.Children.Add(lblErr);
            DockPanel.SetDock(bot, Dock.Bottom);
            dock.Children.Add(bot);

            dock.Children.Add(tb);
            dlg.Content = dock;
            dlg.Show();
        }

        private void AddTextBox(string label, string initialValue, Action<string> onChanged)
        {
            _inspectorHost.Children.Add(new TextBlock { Text = label, Foreground = SolidColorBrush.Parse("#CBD5E1"), FontSize = 11 });
            var tb = new TextBox { Text = initialValue };
            tb.TextChanged += (_, _) => onChanged(tb.Text ?? "");
            _inspectorHost.Children.Add(tb);
        }
    }
}





