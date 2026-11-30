using Duit;
namespace Duit.DwinKit;

public sealed partial class DwinConv
{
    private void Keys(MenuNodeConfig node, ushort pid, List<IDgusRec> show, List<IDgusRec> touch, SkiaSharp.SKCanvas cv)
    {
        var polyKeys = new HashSet<SoftKeyId>(); foreach (var w in node.Layout.Widgets) if (w.Parameters.TryGetValue("ZonePolyKeys", out var pk)) foreach (var nm in pk.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) if (Enum.TryParse<SoftKeyId>(nm, true, out var sk)) polyKeys.Add(sk);
        var roots = Nodes.Where(n => string.IsNullOrEmpty(n.ParentNodeId)).Take(5).ToList();
        float uiScale = Math.Clamp(Width / 580f, 1.0f, 1.85f);
        var tabs = new[] { SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5 };
        foreach (var (key, r) in KeyRects(node))
        {
            int ti = Array.IndexOf(tabs, key);
            if (ti >= 0 && !node.SoftKeys.ContainsKey(key) && ti < roots.Count && string.IsNullOrEmpty(node.ParentNodeId))
            {
                bool isCur = roots.ElementAt(ti).Id == node.Id || roots.ElementAt(ti).Id == node.ParentNodeId;
                touch.Add(new Touch00PageSwitch { Page = pid, Target = PageIdx[roots.ElementAt(ti).Id],
                    X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
                DrawBox(cv, r.X1, r.Y1, r.X2, r.Y2, isCur ? "#E11D48" : Theme.CardBg, Theme.PrimaryInk, 1.8f);
                DrawText(cv, roots.ElementAt(ti).Title, r.X1, r.Y1, r.X2, r.Y2, isCur ? Theme.CardBg : Theme.PrimaryInk, 8.5f * uiScale, true);
                continue;
            }
            if (!node.SoftKeys.TryGetValue(key, out var sk) || string.IsNullOrWhiteSpace(sk.Label.Replace("\u25B6", ">").Replace("\u25C0", "<")))
                continue;

            string st = sk.Style?.ToString() ?? "";
            bool isActiveTab = ti >= 0 && !string.IsNullOrWhiteSpace(sk.NavigateTo) && ResolveNav(node, sk.NavigateTo) == pid;
            var (bg, fg) = isActiveTab || st == "Active" ? (Theme.KeyActiveBg, Theme.KeyActiveFg)
                : st == "Accent" ? (Theme.KeyAccentBg, Theme.KeyAccentFg)
                : st == "Danger" ? ("#DC2626", Theme.CardBg)
                : (Theme.CardBg, Theme.PrimaryInk);

            if (polyKeys.Contains(key) && string.IsNullOrEmpty(st)) { bg = Theme.CardBg; fg = Theme.PrimaryInk; } DrawBox(cv, r.X1, r.Y1, r.X2, r.Y2, bg, Theme.PrimaryInk, 1.8f);
            if (TryEmitDynamicModeKey(node, pid, key, r, sk, bg, fg, polyKeys.Contains(key), show, touch))
            {
                if (_lastModeKeyZeroJpeg != null)
                {
                    using var skBmp = SkiaSharp.SKBitmap.Decode(_lastModeKeyZeroJpeg);
                    // sprite drawn by Show00VariableIcon
                }
                continue;
            }
            string lblClean = sk.Label.Replace("\u25B6", ">").Replace("\u25C0", "<").Replace("\\N", "\n").Replace("\\n", "\n");
            DrawWrappedText(cv, lblClean, r.X1 + 2, r.Y1 + 2, r.X2 - 2, r.Y2 - 2, fg, (lblClean.Length > 24 ? 7.2f : 8.5f) * uiScale, true);
            if (!string.IsNullOrWhiteSpace(sk.NavigateTo))
            {
                touch.Add(new Touch00PageSwitch { Page = pid, Target = ResolveNav(node, sk.NavigateTo),
                    X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
                continue;
            }
            AddKeyAction(node, pid, r, sk.Action ?? "", sk.Param ?? "", touch);
        }
    }

    private void AddKeyAction(MenuNodeConfig node, ushort pid, Rect r, string act, string prm, List<IDgusRec> touch)
    {
        if (act.Equals("StepTag", StringComparison.OrdinalIgnoreCase) && prm.Contains(':'))
        {
            var kv = prm.Split(':', 2);
            var (vp, sc) = Tag(kv.ElementAt(0).Trim(), node.Id);
            if (double.TryParse(kv.ElementAt(1).Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var stVal))
            {
                short mn = _regs.TryGetValue(kv.ElementAt(0).Trim(), out var rg) ? RawS(rg.Min, sc) : (short)0;
                short mx = _regs.TryGetValue(kv.ElementAt(0).Trim(), out var rg2) ? RawS(rg2.Max, sc) : (short)30000;
                touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, Up = stVal >= 0, Loop = false, Step = RawU(Math.Abs(stVal), sc), Min = mn, Max = mx, X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
            }
        }
        else if (act.Equals("SetTag", StringComparison.OrdinalIgnoreCase) && prm.Contains('='))
        {
            var kv = prm.Split('=', 2);
            var (vp, sc) = Tag(kv.ElementAt(0).Trim(), node.Id);
            if (double.TryParse(kv.ElementAt(1).Trim(), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var val))
                touch.Add(new TouchFE05KeyReturn { Page = pid, Vp = vp, KeyCode = RawU(val, sc),
                    X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
        }
        else if (act.Equals("SetTerminal", StringComparison.OrdinalIgnoreCase))
        {
            var (vp, _) = Tag("Terminal", node.Id);
            ushort code = ushort.TryParse(prm.Trim(), out var v) ? v : (ushort)0;
            touch.Add(new TouchFE05KeyReturn { Page = pid, Vp = vp, KeyCode = code,
                X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
        }
        else if (act.Equals("ToggleTag", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("TogglePsu", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("ToggleMode", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("CycleAcDc", StringComparison.OrdinalIgnoreCase))
        {
            string t = !string.IsNullOrWhiteSpace(prm) ? prm.Trim()
                : (act.Equals("CycleAcDc", StringComparison.OrdinalIgnoreCase) ? "IsDc" : "PsuEnabled");
            var (vp, _) = Tag(t, node.Id);
            touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, Up = true, Loop = true,
                Step = 1, Min = 0, Max = 1, X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
        }
        else if (act.Equals("CycleTag", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("CycleRange", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("CycleSlots", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("CyclePhasePair", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("CycleDetector", StringComparison.OrdinalIgnoreCase))
        {
            var kv = prm.Split(':', 2);
            string defTag = act.Equals("CycleSlots", StringComparison.OrdinalIgnoreCase) ? "ProfileId" : "Terminal";
            string t = !string.IsNullOrWhiteSpace(kv.ElementAt(0)) && !int.TryParse(kv.ElementAt(0), out _) ? kv.ElementAt(0).Trim() : defTag;
            int n = kv.Length > 1 && int.TryParse(kv.ElementAt(1), out var x) ? x : 3;
            var (vp, _) = Tag(t, node.Id);
            touch.Add(new TouchFE02Incremental { Page = pid, Vp = vp, Up = true, Loop = true,
                Step = 1, Min = 0, Max = (short)(n - 1), X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
        }
        else if (act.Equals("LogProtocol", StringComparison.OrdinalIgnoreCase) ||
                 act.Equals("RelayStartTrip", StringComparison.OrdinalIgnoreCase))
        {
            string defTag = act.Equals("RelayStartTrip", StringComparison.OrdinalIgnoreCase) ? "RampEnable" : "TestProgress";
            string t = !string.IsNullOrWhiteSpace(prm) ? prm.Trim() : defTag;
            var (vp, _) = Tag(t, node.Id);
            touch.Add(new TouchFE05KeyReturn { Page = pid, Vp = vp, KeyCode = 1,
                X1 = r.X1, Y1 = r.Y1, X2 = r.X2, Y2 = r.Y2 });
        }
    }

    private ushort ResolveNav(MenuNodeConfig cur, string nav) => nav switch
    {
        "BACK" => !string.IsNullOrEmpty(cur.ParentNodeId) && PageIdx.TryGetValue(cur.ParentNodeId, out var p) ? p : (ushort)0,
        "NEXT" => (ushort)((Nodes.IndexOf(cur) + 1) % Nodes.Count),
        "PREV" => (ushort)((Nodes.IndexOf(cur) - 1 + Nodes.Count) % Nodes.Count),
        _ => PageIdx.TryGetValue(nav, out var t) ? t : (ushort)0
    };
}






