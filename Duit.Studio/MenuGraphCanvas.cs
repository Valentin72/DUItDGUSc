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
    public partial class MenuGraphCanvas : Border
    {
        private readonly Canvas _canvas = new() { Width = 2600, Height = 1600, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Background = SolidColorBrush.Parse("#8EA69B") };
        private readonly TranslateTransform _pan = new(24, 24);
        private readonly ScaleTransform _zoom = new(1, 1);
        private readonly AppUiConfiguration _config;
        private readonly string _currentNodeId;
        private readonly Action<string> _onNodeClicked;
        private readonly Dictionary<string, Point> _nodePos = new();
        private readonly Dictionary<string, List<string>> _childrenMap = new();
        private readonly HashSet<string> _expandedIds = new();
        private readonly HashSet<string> _visibleIds = new();
        private Point? _panStart;
        private const double CardW = 220, CardH = 104;

        public MenuGraphCanvas(AppUiConfiguration config, string currentNodeId, Action<string> onNodeClicked)
        {
            _config = config.Nodes.Count > 0 ? config : DefaultUiPresets.CreateCombinedInstrumentPreset();
            _currentNodeId = currentNodeId; _onNodeClicked = onNodeClicked;
            Background = SolidColorBrush.Parse("#8EA69B"); ClipToBounds = true;

            var group = new TransformGroup(); group.Children.Add(_zoom); group.Children.Add(_pan);
            _canvas.RenderTransform = group;
            _canvas.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute);
            Child = _canvas;

            PointerPressed += (_, e) => { if (e.Source == this || e.Source == _canvas) _panStart = e.GetPosition(this); };
            PointerReleased += (_, _) => _panStart = null;
            PointerMoved += (_, e) => { if (_panStart is Point s) { var c = e.GetPosition(this); _pan.X += c.X - s.X; _pan.Y += c.Y - s.Y; _panStart = c; } };
            PointerWheelChanged += (_, e) => { double s = Math.Clamp(_zoom.ScaleX + (e.Delta.Y > 0 ? 0.1 : -0.1), 0.35, 1.8); _zoom.ScaleX = _zoom.ScaleY = s; };

            BuildHierarchy(); ExpandPathTo(_currentNodeId); RecalculateLayout(); RenderGraph();
        }

        private void BuildHierarchy()
        {
            _childrenMap.Clear();
            var nodes = _config.Nodes; var byId = nodes.ToDictionary(n => n.Id);
            foreach (var n in nodes) _childrenMap[n.Id] = new List<string>();
            foreach (var n in nodes)
                if (!string.IsNullOrEmpty(n.ParentNodeId) && _childrenMap.ContainsKey(n.ParentNodeId))
                    _childrenMap[n.ParentNodeId].Add(n.Id);
        }

        private void ExpandPathTo(string targetId)
        {
            string? cur = targetId; int g = 0;
            while (!string.IsNullOrEmpty(cur) && g++ < 20)
            {
                var p = _childrenMap.FirstOrDefault(kv => kv.Value.Contains(cur)).Key;
                if (string.IsNullOrEmpty(p)) break;
                _expandedIds.Add(p); cur = p;
            }
        }

        private void RecalculateLayout()
        {
            _nodePos.Clear(); _visibleIds.Clear();
            var childSet = new HashSet<string>(_childrenMap.Values.SelectMany(x => x));
            double curX = 20;
            foreach (var root in _config.Nodes.Where(n => !childSet.Contains(n.Id))) { curX += LayoutSubtree(root.Id, curX, 20) + 60; }
        }

                        private double LayoutSubtree(string id, double x, double y)
        {
            _visibleIds.Add(id);
            _nodePos[id] = new Point(x, y);
            var kids = _childrenMap.TryGetValue(id, out var l) ? l : new List<string>();
            if (kids.Count == 0 || !_expandedIds.Contains(id)) return CardW;

            double cy = y + CardH + 36;
            double maxW = CardW;
            foreach (var kid in kids)
            {
                double startY = cy;
                double w = LayoutSubtree(kid, x + 36, startY);
                maxW = Math.Max(maxW, w + 36);
                double maxChildY = _visibleIds
                    .Where(v => _nodePos.TryGetValue(v, out var pt) && pt.Y >= startY && pt.X >= x + 36)
                    .Select(v => _nodePos[v].Y)
                    .DefaultIfEmpty(startY)
                    .Max();
                cy = maxChildY + CardH + 36;
            }
            return maxW;
        }
    }
}
