using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public partial class MenuGraphCanvas
    {
        private void RenderGraph()
        {
            _canvas.Children.Clear();
            var visible = _config.Nodes.Where(n => _visibleIds.Contains(n.Id)).ToList();

            foreach (var src in visible)
            {
                var p1 = _nodePos[src.Id];
                var grouped = src.SoftKeys.Where(kv => !string.IsNullOrEmpty(kv.Value.NavigateTo) && !(kv.Value.ActiveWhen?.StartsWith("Node==") == true))
                    .GroupBy(kv => kv.Value.NavigateTo == "BACK" ? src.ParentNodeId : kv.Value.NavigateTo);

                foreach (var edge in grouped)
                {
                    if (string.IsNullOrEmpty(edge.Key) || !_nodePos.TryGetValue(edge.Key, out var p2) || edge.Key == src.Id) continue;

                    bool isBack = edge.Any(kv => kv.Value.NavigateTo == "BACK") || p2.X < p1.X - 10;
                    bool isVert = Math.Abs(p2.Y - p1.Y) > 60 && Math.Abs(p2.X - p1.X) < 120;
                    var stroke = SolidColorBrush.Parse(isBack ? "#FF8A65" : (isVert ? "#69F0AE" : "#8EA69B"));

                    var pts = new List<Point>();
                    Point badgeCenter;

                    if (isVert)
                    {
                        if (!isBack)
                        {
                            // Магистраль вниз от левого края родителя -> отвод в левый край своего подменю
                            double busX = p1.X + 14;
                            Point s = new(busX, p1.Y + CardH);
                            Point e = new(p2.X, p2.Y + CardH * 0.36);
                            pts.AddRange(new[] { s, new Point(busX, e.Y), e });
                            badgeCenter = new Point((busX + e.X) / 2.0, e.Y);
                        }
                        else
                        {
                            // Возврат из левого края подменю -> вверх в родителя
                            double busX = p2.X + 26;
                            Point s = new(p1.X, p1.Y + CardH * 0.72);
                            Point e = new(busX, p2.Y + CardH);
                            pts.AddRange(new[] { s, new Point(busX, s.Y), e });
                            badgeCenter = new Point((s.X + busX) / 2.0, s.Y);
                        }
                    }
                    else if (!isBack)
                    {
                        Point s = new(p1.X + CardW, p1.Y + 34);
                        Point e = new(p2.X, p2.Y + 34);
                        double midX = (s.X + e.X) / 2.0;
                        pts.AddRange(new[] { s, new Point(midX, s.Y), new Point(midX, e.Y), e });
                        badgeCenter = new Point(midX, (s.Y + e.Y) / 2.0);
                    }
                    else
                    {
                        Point s = new(p1.X + CardW / 2.0, p1.Y + CardH);
                        Point e = new(p2.X + CardW / 2.0, p2.Y + CardH);
                        double bottomY = Math.Max(s.Y, e.Y) + 28;
                        pts.AddRange(new[] { s, new Point(s.X, bottomY), new Point(e.X, bottomY), e });
                        badgeCenter = new Point((s.X + e.X) / 2.0, bottomY);
                    }

                    _canvas.Children.Add(new Polyline
                    {
                        Points = new AvaloniaList<Point>(pts),
                        Stroke = stroke,
                        StrokeThickness = isBack ? 1.6 : 2.2,
                        StrokeDashArray = isBack ? new AvaloniaList<double> { 5, 3 } : null
                    });

                    var prevPt = pts.ElementAt(pts.Count - 2);
                    var endPt = pts.Last();
                    double a = Math.Atan2(endPt.Y - prevPt.Y, endPt.X - prevPt.X);
                    _canvas.Children.Add(new Polygon
                    {
                        Points = new AvaloniaList<Point> { endPt, new(endPt.X - 8 * Math.Cos(a - 0.4), endPt.Y - 8 * Math.Sin(a - 0.4)), new(endPt.X - 8 * Math.Cos(a + 0.4), endPt.Y - 8 * Math.Sin(a + 0.4)) },
                        Fill = stroke
                    });

                    // Кружок / пилюля с условием перехода (кнопка или триггер)
                    string condText = string.Join("/", edge.Select(k => string.IsNullOrEmpty(k.Value.ActiveWhen) ? k.Key.ToString() : $"{k.Key}:{k.Value.ActiveWhen}"));
                    var pill = new Border
                    {
                        Background = SolidColorBrush.Parse("#8EA69B"),
                        BorderBrush = stroke,
                        BorderThickness = new Thickness(1.5),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(7, 2),
                        Child = new TextBlock { Text = condText, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = stroke }
                    };
                    Canvas.SetLeft(pill, badgeCenter.X - 18);
                    Canvas.SetTop(pill, badgeCenter.Y - 11);
                    _canvas.Children.Add(pill);
                }
            }

            foreach (var node in visible)
            {
                var p = _nodePos[node.Id];
                var kids = _childrenMap[node.Id]; bool hasKids = kids.Count > 0, isExp = _expandedIds.Contains(node.Id);
                var header = new DockPanel();
                header.Children.Add(new TextBlock { Text = node.Id, FontWeight = FontWeight.Bold, FontSize = 11.5, Foreground = SolidColorBrush.Parse("#7C9388"), VerticalAlignment = VerticalAlignment.Center });
                if (hasKids)
                {
                    var btn = new Button { Content = isExp ? $"− {kids.Count}" : $"+ {kids.Count}", FontSize = 10, FontWeight = FontWeight.Bold, Padding = new Thickness(6, 1), Background = SolidColorBrush.Parse(isExp ? "#8EA69B" : "#8EA69B"), Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Right };
                    DockPanel.SetDock(btn, Dock.Right);
                    string idCopy = node.Id;
                    btn.Click += (_, e) => { e.Handled = true; if (!_expandedIds.Remove(idCopy)) _expandedIds.Add(idCopy); RecalculateLayout(); RenderGraph(); };
                    header.Children.Add(btn);
                }

                var stack = new StackPanel { Spacing = 3 };
                stack.Children.Add(header);
                stack.Children.Add(new TextBlock { Text = node.Title, FontSize = 11, Foreground = SolidColorBrush.Parse("#111916"), TextTrimming = TextTrimming.CharacterEllipsis });
                stack.Children.Add(new TextBlock { Text = node.Layout.Widgets.Count == 0 ? "Нет виджетов" : string.Join(", ", node.Layout.Widgets.Select(w => w.WidgetType.Split('.').Last())), FontSize = 10, Foreground = SolidColorBrush.Parse("#90A4AE"), TextTrimming = TextTrimming.CharacterEllipsis });
                stack.Children.Add(new TextBlock { Text = hasKids ? (isExp ? "▼ Подменю раскрыто" : "▶ Нажмите '+'") : $"Кнопок: {node.SoftKeys.Count}", FontSize = 10, Foreground = SolidColorBrush.Parse(hasKids ? "#FFD166" : "#80CBC4") });

                var card = new Border { Width = CardW, Height = CardH, Padding = new Thickness(9), Background = SolidColorBrush.Parse("#8EA69B"), BorderBrush = SolidColorBrush.Parse(node.Id == _currentNodeId ? "#8EA69B" : "#7C9388"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(6), Cursor = new Cursor(StandardCursorType.Hand), Child = stack };
                AttachCardInteractions(card, node.Id);
                Canvas.SetLeft(card, p.X); Canvas.SetTop(card, p.Y);
                _canvas.Children.Add(card);
            }
        }

        private void AttachCardInteractions(Border card, string nodeId)
        {
            Point? dragStart = null; Point cardOrig = default; bool moved = false;
            card.PointerPressed += (_, e) => { if (e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) { dragStart = e.GetPosition(_canvas); cardOrig = _nodePos[nodeId]; moved = false; e.Pointer.Capture(card); e.Handled = true; } };
            card.PointerMoved += (_, e) => { if (dragStart is Point s) { var d = e.GetPosition(_canvas) - s; if (Math.Abs(d.X) > 4 || Math.Abs(d.Y) > 4) moved = true; if (moved) { var np = new Point(Math.Max(0, cardOrig.X + d.X), Math.Max(0, cardOrig.Y + d.Y)); _nodePos[nodeId] = np; Canvas.SetLeft(card, np.X); Canvas.SetTop(card, np.Y); } } };
            card.PointerReleased += (_, e) => { if (dragStart != null) { dragStart = null; e.Pointer.Capture(null); if (!moved) _onNodeClicked(nodeId); else RenderGraph(); } };
        }
    }
}


