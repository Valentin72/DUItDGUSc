using System.Collections.Generic;
using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Duit;
using Duit.Widgets;

namespace UISeeker
{
    public partial class MainWindow
    {
        private Duit.Controls.PolyZoneOverlayControl? _activePolyOverlay;


        private void BindSoftKeyButtons()
        {
            _keyButtons[SoftKeyId.L1] = BtnL1; _keyButtons[SoftKeyId.L2] = BtnL2;
            _keyButtons[SoftKeyId.L3] = BtnL3; _keyButtons[SoftKeyId.L4] = BtnL4;
            _keyButtons[SoftKeyId.L5] = BtnL5;
            _keyButtons[SoftKeyId.R1] = BtnR1; _keyButtons[SoftKeyId.R2] = BtnR2;
            _keyButtons[SoftKeyId.R3] = BtnR3; _keyButtons[SoftKeyId.R4] = BtnR4;
            _keyButtons[SoftKeyId.R5] = BtnR5;
            _keyButtons[SoftKeyId.Tab1] = BtnTab1; _keyButtons[SoftKeyId.Tab2] = BtnTab2;
            _keyButtons[SoftKeyId.Tab3] = BtnTab3; _keyButtons[SoftKeyId.Tab4] = BtnTab4;
            _keyButtons[SoftKeyId.Tab5] = BtnTab5;

            foreach (var kvp in _keyButtons)
            {
                var keyId = kvp.Key;
                kvp.Value.Click += (_, _) => HandleSoftKey(keyId);
            }
        }

        private void HandleSoftKey(SoftKeyId key)
        {
            if (this.Content is Panel rootP && InstrumentOverlays.HandleSoftKeyWhileOpen(rootP, key))
                return;

            if (_isDesignMode && EditorOverlayHost.Content is VisualEditorPanel editor)
            {
                editor.SelectSoftKey(key);
                return;
            }
            var binding = _navigator.GetKeyBinding(key);
            if (binding != null && !string.IsNullOrWhiteSpace(binding.EnabledWhen) && !EvaluateCondition(binding.EnabledWhen))
                return;

            _lastPressedSoftKey = key;
            _navigator.PressKey(key);
            SyncCurrentScreenToDwin();
        }

        private void ApplyResponsiveLayout()
        {
            var cfg = _configService.CurrentConfig;
            string dev = string.IsNullOrWhiteSpace(cfg.DeviceName) ? "DUItDGUSc" : cfg.DeviceName;
            TxtDeviceName.Text = dev;
            Title = $"{dev} | DUIt HMI";

            bool compact = cfg.ScreenHeight <= 500 || Height <= 500;
            RootShellGrid.ColumnDefinitions = new ColumnDefinitions(compact ? "112,*,112" : "140,*,140");
            RootShellGrid.RowDefinitions = new RowDefinitions(compact ? "52,*,42" : "60,*,52");

            double keyFont = compact ? 10.5 : 12.0;
            foreach (var b in new[] { BtnL1, BtnL2, BtnL3, BtnL4, BtnL5, BtnR1, BtnR2, BtnR3, BtnR4, BtnR5, BtnTab1, BtnTab2, BtnTab3, BtnTab4, BtnTab5 })
            {
                b.FontSize = keyFont;
                b.Padding = new Thickness(compact ? 3 : 6, compact ? 1 : 3);
            }
        }

        private void RenderCurrentNode()
        {
            if (WindowState != WindowState.FullScreen)
            {
                Width = Math.Clamp(_navigator.Config.ScreenWidth, 480, 1920);
                Height = Math.Clamp(_navigator.Config.ScreenHeight, 272, 1200);
            }

            ApplyResponsiveLayout();
            var node = _navigator.CurrentNode;
            TxtNodeTitle.Text = node.Title.Replace("\\n", " ").Replace("\n", " ");
//TxtNodeTitle.Text = node.Title;

            _activeWidgets.Clear();
            ScreenHostGrid.Children.Clear();
            ScreenHostGrid.RowDefinitions.Clear();
            ScreenHostGrid.ColumnDefinitions.Clear();

            int rows = Math.Max(1, node.Layout.Rows);
            int cols = Math.Max(1, node.Layout.Columns);

            for (int r = 0; r < rows; r++) ScreenHostGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            for (int c = 0; c < cols; c++) ScreenHostGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            Canvas? freeCanvas = null;

            foreach (var wCfg in node.Layout.Widgets)
            {
                var widget = WidgetRegistry.Create(wCfg.WidgetType, _state, _transport, wCfg);
                _activeWidgets.Add(widget);
                var view = widget.View;

                if (wCfg.X.HasValue || wCfg.Y.HasValue || node.Layout.Mode.Equals("Free", StringComparison.OrdinalIgnoreCase))
                {
                    if (freeCanvas == null)
                    {
                        freeCanvas = new Canvas { ClipToBounds = true };
                        Grid.SetRowSpan(freeCanvas, rows);
                        Grid.SetColumnSpan(freeCanvas, cols);
                        ScreenHostGrid.Children.Add(freeCanvas);
                    }
                    Canvas.SetLeft(view, wCfg.X ?? 20);
                    Canvas.SetTop(view, wCfg.Y ?? 20);
                    view.Width = wCfg.Width ?? 220;
                    view.Height = wCfg.Height ?? 140;
                    freeCanvas.Children.Add(view);
                }
                else
                {
                    Grid.SetRow(view, Math.Clamp(wCfg.Row, 0, rows - 1));
                    Grid.SetColumn(view, Math.Clamp(wCfg.Col, 0, cols - 1));
                    Grid.SetRowSpan(view, Math.Clamp(wCfg.RowSpan, 1, rows));
                    Grid.SetColumnSpan(view, Math.Clamp(wCfg.ColSpan, 1, cols));
                    ScreenHostGrid.Children.Add(view);
                }
            }
			if (_activePolyOverlay != null)
			{
				RootShellGrid.Children.Remove(_activePolyOverlay);
				_activePolyOverlay = null;
			}

			var zoneGroups = node.Layout.Widgets
				.Where(w => w.Parameters.TryGetValue("Zone", out var z) && !string.IsNullOrWhiteSpace(z))
				.GroupBy(w => w.Parameters["Zone"])
				.ToList();

			if (zoneGroups.Count > 0)
			{
				var polyOverlay = new Duit.Controls.PolyZoneOverlayControl();
				Grid.SetRowSpan(polyOverlay, 3);
				Grid.SetColumnSpan(polyOverlay, 3);
				RootShellGrid.Children.Insert(0, polyOverlay);
				_activePolyOverlay = polyOverlay;

				Avalonia.Threading.Dispatcher.UIThread.Post(() =>
				{
					var originPt = ScreenHostGrid.TranslatePoint(new Point(0, 0), RootShellGrid);
					double gw = ScreenHostGrid.Bounds.Width;
					double gh = ScreenHostGrid.Bounds.Height;
					if (!originPt.HasValue || gw <= 10 || gh <= 10) return;

					double ox = originPt.Value.X, oy = originPt.Value.Y;
					double cw = gw / cols, ch = gh / rows;

					var items = new System.Collections.Generic.List<Duit.Controls.PolyZoneOverlayControl.ZoneItem>();
					foreach (var zg in zoneGroups)
					{
						string title = zg.Select(x => x.Parameters.GetValueOrDefault("ZoneTitle", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
						string fillCol = zg.Select(x => x.Parameters.GetValueOrDefault("ZoneColor", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "#16A34A";
						string activeWhen = zg.Select(x => x.Parameters.GetValueOrDefault("ZoneActiveWhen", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
						string activeCol = zg.Select(x => x.Parameters.GetValueOrDefault("ZoneActiveColor", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "#22C55E";
						string polyKeysRaw = zg.Select(x => x.Parameters.GetValueOrDefault("ZonePolyKeys", "")).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";

						var rects = new System.Collections.Generic.List<Rect>();
						foreach (var w in zg)
						{
							for (int r = w.Row; r < Math.Min(rows, w.Row + Math.Max(1, w.RowSpan)); r++)
								for (int c = w.Col; c < Math.Min(cols, w.Col + Math.Max(1, w.ColSpan)); c++)
									rects.Add(new Rect(ox + c * cw + 2, oy + r * ch + 2, cw - 4, ch - 4));
						}

						foreach (var keyName in polyKeysRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
						{
							if (Enum.TryParse<SoftKeyId>(keyName, true, out var skId) && _keyButtons.TryGetValue(skId, out var btn))
							{
								var bPt = btn.TranslatePoint(new Point(0, 0), RootShellGrid);
								if (bPt.HasValue && btn.Bounds.Width > 0 && btn.Bounds.Height > 0)
									rects.Add(new Rect(bPt.Value.X + 2, bPt.Value.Y + 2, btn.Bounds.Width - 4, btn.Bounds.Height - 4));
							}
						}

						bool isAct = !string.IsNullOrWhiteSpace(activeWhen) && EvaluateCondition(activeWhen);
						string curStroke = isAct ? activeCol : fillCol;
						items.Add(new Duit.Controls.PolyZoneOverlayControl.ZoneItem(zg.Key, title, fillCol, curStroke, isAct, rects, activeWhen, activeCol));
					}
					polyOverlay.SetZones(items);
				}, Avalonia.Threading.DispatcherPriority.Loaded);
			}

            RefreshSoftKeyStates();
            ResetFocusOnScreen();
            SyncCurrentScreenToDwin();
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ThemeManager.ApplyToTree(ScreenHostGrid), Avalonia.Threading.DispatcherPriority.Loaded);
        }

        /*private void RefreshSoftKeyStates()
        {
            foreach (var kvp in _keyButtons)
            {
                var btn = kvp.Value;
                var binding = _navigator.GetKeyBinding(kvp.Key);

                btn.Classes.Remove("active");
                btn.Classes.Remove("accent");
                btn.Classes.Remove("design");

                if (_isDesignMode)
                {
                    btn.IsVisible = true;
                    btn.IsEnabled = true;
                    btn.Classes.Add("design");
                    btn.Content = binding != null ? $"{binding.Label.Replace("\\n", "\n").Replace("\\N", "\n")}\n[{kvp.Key}]" : $"[{kvp.Key}]";
                    continue;
                }

                if (binding == null)
                {
                    btn.IsVisible = true;
                    btn.IsEnabled = false;
                    btn.Content = "";
                    continue;
                }

                btn.IsVisible = true;
                btn.IsEnabled = string.IsNullOrWhiteSpace(binding.EnabledWhen) || EvaluateCondition(binding.EnabledWhen);
                //btn.Content = binding.Label.Replace("\\n", "\n");
				btn.Content = binding.Label.Replace("\\n", "\n").Replace("\\N", "\n");

                bool isCondActive = EvaluateCondition(binding.ActiveWhen);
                if (isCondActive || binding.Style?.Equals("Active", StringComparison.OrdinalIgnoreCase) == true)
                    btn.Classes.Add("active");
                else if (binding.Style?.Equals("Accent", StringComparison.OrdinalIgnoreCase) == true)
                    btn.Classes.Add("accent");
            }
        }*/
        private static readonly System.Text.RegularExpressions.Regex InlineEnumRegex =
    new(@"\{([A-Za-z0-9_]+):([^}]+)\}", System.Text.RegularExpressions.RegexOptions.Compiled);

        private object BuildSoftKeyContent(string rawLabel, bool isBtnActive = false, bool isBtnAccent = false)
        {
            string text = rawLabel.Replace("\\n", "\n").Replace("\\N", "\n");
            if (text.Contains("{OutRangeIdx:") && _state.GetTag("IsDc", 0) > 0.5)
                text = text.Replace("10В/50В/100В/200В/300В", "14В/70В/140В/280В/420В");

            var m = InlineEnumRegex.Match(text);
            if (!m.Success) return text;

            string tag = m.Groups[1].Value;
            string[] options = m.Groups[2].Value.Split('/');
            int activeIdx = Math.Clamp((int)Math.Round(_state.GetTag(tag, 0)), 0, Math.Max(0, options.Length - 1));

            var pal = ThemeManager.CurrentPalette;
            string bgHex = isBtnActive ? pal.KeyActiveBg : (isBtnAccent ? pal.KeyAccentBg : pal.KeyBg);
            var (inkHex, mutedHex) = ThemeManager.GetContrastPair(bgHex);
            var inkBrush = Avalonia.Media.SolidColorBrush.Parse(isBtnActive || isBtnAccent ? inkHex : pal.PrimaryInk);
            var mutedBrush = Avalonia.Media.SolidColorBrush.Parse(mutedHex);

            var tb = new TextBlock
            {
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                TextAlignment = Avalonia.Media.TextAlignment.Center,
                LineHeight = 14,
                Foreground = inkBrush
            };

            string prefix = text[..m.Index];
            if (!string.IsNullOrEmpty(prefix))
                tb.Inlines!.Add(new Avalonia.Controls.Documents.Run(prefix) { FontWeight = Avalonia.Media.FontWeight.Bold, Foreground = inkBrush });

            for (int i = 0; i < options.Length; i++)
            {
                bool isAct = i == activeIdx;
                tb.Inlines!.Add(new Avalonia.Controls.Documents.Run(options[i])
                {
                    FontWeight = isAct ? Avalonia.Media.FontWeight.ExtraBold : Avalonia.Media.FontWeight.Normal,
                    Foreground = isAct ? inkBrush : mutedBrush
                });
                if (i < options.Length - 1)
                    tb.Inlines!.Add(new Avalonia.Controls.Documents.Run("; ") { Foreground = mutedBrush });
            }

            string suffix = text[(m.Index + m.Length)..];
            if (!string.IsNullOrEmpty(suffix))
                tb.Inlines!.Add(new Avalonia.Controls.Documents.Run(suffix) { Foreground = inkBrush });

            return tb;
        }

        private void RefreshSingleSoftKey(SoftKeyId keyId)
        {
            if (_isDesignMode || !_keyButtons.TryGetValue(keyId, out var btn)) return;
            var binding = _navigator.GetKeyBinding(keyId);
            if (binding == null) return;
            bool isCondActive = EvaluateCondition(binding.ActiveWhen);
            bool isBtnActive = isCondActive || binding.Style?.Equals("Active", StringComparison.OrdinalIgnoreCase) == true;
            bool isBtnAccent = !isBtnActive && binding.Style?.Equals("Accent", StringComparison.OrdinalIgnoreCase) == true;
            btn.Content = BuildSoftKeyContent(binding.Label, isBtnActive, isBtnAccent);
        }

        private void RefreshSoftKeyStates()
        {
            foreach (var kvp in _keyButtons)
            {
                var btn = kvp.Value;
                var binding = _navigator.GetKeyBinding(kvp.Key);

                btn.Classes.Remove("active");
                btn.Classes.Remove("accent");
                btn.Classes.Remove("design");

                if (_isDesignMode)
                {
                    btn.IsVisible = true;
                    btn.IsEnabled = true;
                    btn.Classes.Add("design");
                    btn.Content = binding != null ? $"{binding.Label.Replace("\\n", "\n").Replace("\\N", "\n")}\n[{kvp.Key}]" : $"[{kvp.Key}]";
                    continue;
                }

                if (binding == null)
                {
                    btn.IsVisible = true;
                    btn.IsEnabled = false;
                    btn.Content = "";
                    continue;
                }

                btn.IsVisible = true;
                btn.IsEnabled = string.IsNullOrWhiteSpace(binding.EnabledWhen) || EvaluateCondition(binding.EnabledWhen);
                btn.Content = BuildSoftKeyContent(binding.Label);

                bool isCondActive = EvaluateCondition(binding.ActiveWhen);
                if (isCondActive || binding.Style?.Equals("Active", StringComparison.OrdinalIgnoreCase) == true)
                    btn.Classes.Add("active");
                else if (binding.Style?.Equals("Accent", StringComparison.OrdinalIgnoreCase) == true)
                    btn.Classes.Add("accent");
            }
			_activePolyOverlay?.UpdateZoneStates(EvaluateCondition);

        }

        private bool EvaluateCondition(string? expr) =>
            ConditionEvaluator.Evaluate(expr, _state, _navigator.CurrentNode.Id, _transport.LatestTelemetry);

        private void OpenVisualEditor()
        {
            var ed = new VisualEditorPanel(_configService, _navigator, () =>
            {
                _isDesignMode = false;
                EditorOverlayHost.IsVisible = false;
                RenderCurrentNode();
            });
            EditorOverlayHost.Content = ed;
            ThemeManager.ApplyToEditor(EditorOverlayHost);
        }

    }
}

