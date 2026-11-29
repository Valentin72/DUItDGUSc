using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Duit.Controls
{
    public sealed class PolyZoneOverlayControl : Control
    {
        public sealed record ZoneItem(
            string ZoneId,
            string Title,
            string FillHex,
            string StrokeHex,
            bool IsActive,
            List<Rect> CellRects,
            string? ActiveWhen = null,
            string? ActiveStrokeHex = null);

        private List<ZoneItem> _zones = new();
        public IReadOnlyList<ZoneItem> Zones => _zones;

        public PolyZoneOverlayControl()
        {
            IsHitTestVisible = false;
        }

        public void SetZones(List<ZoneItem> zones)
        {
            _zones = zones;
            InvalidateVisual();
        }

        public void UpdateZoneStates(Func<string?, bool> evaluator)
        {
            bool changed = false;
            var updated = new List<ZoneItem>(_zones.Count);
            foreach (var z in _zones)
            {
                bool act = !string.IsNullOrWhiteSpace(z.ActiveWhen) && evaluator(z.ActiveWhen);
                string targetStroke = act && !string.IsNullOrWhiteSpace(z.ActiveStrokeHex)
                    ? z.ActiveStrokeHex!
                    : z.FillHex;

                if (act != z.IsActive || targetStroke != z.StrokeHex)
                    changed = true;

                updated.Add(z with { IsActive = act, StrokeHex = targetStroke });
            }
            if (changed)
            {
                _zones = updated;
                InvalidateVisual();
            }
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (_zones.Count == 0) return;

            foreach (var z in _zones)
            {
                if (z.CellRects.Count == 0) continue;

                Geometry? combined = null;
                foreach (var r in z.CellRects)
                {
                    var expanded = new Rect(r.X - 6, r.Y - 6, r.Width + 12, r.Height + 12);
                    var rg = new RectangleGeometry(expanded, 10, 10);
                    combined = combined == null
                        ? rg
                        : new CombinedGeometry(GeometryCombineMode.Union, combined, rg);
                }

                if (combined == null) continue;

                Color fillCol, strokeCol;
                try { fillCol = Color.Parse(z.FillHex); } catch { fillCol = Color.Parse("#16A34A"); }
                try { strokeCol = Color.Parse(z.StrokeHex); } catch { strokeCol = fillCol; }

                byte alpha = z.IsActive ? (byte)68 : (byte)36;
                double thickness = z.IsActive ? 3.5 : 2.2;

                var fillBrush = new SolidColorBrush(Color.FromArgb(alpha, fillCol.R, fillCol.G, fillCol.B));
                var borderPen = new Pen(new SolidColorBrush(strokeCol), thickness, lineJoin: PenLineJoin.Round);

                context.DrawGeometry(fillBrush, borderPen, combined);

                if (!string.IsNullOrWhiteSpace(z.Title))
                {
                    var topCell = z.CellRects.OrderBy(c => c.Y).ThenBy(c => c.X).First();
                    var ft = new FormattedText(
                        z.Title,
                        System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        new Typeface("Segoe UI", FontStyle.Normal, FontWeight.Bold),
                        11,
                        Brushes.White);

                    var badgeRect = new Rect(topCell.X + 8, Math.Max(2, topCell.Y - 4), ft.Width + 14, 18);
                    context.DrawRectangle(new SolidColorBrush(strokeCol), null, badgeRect, 5, 5);
                    context.DrawText(ft, new Point(badgeRect.X + 7, badgeRect.Y + 2));
                }
            }
        }
    }
}

