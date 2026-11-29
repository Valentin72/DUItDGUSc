using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Duit
{
    public partial class VisualEditorPanel
    {
        private SoftKeyId? _editingKey = null;
        private bool _isLoadingKey;
        private readonly WrapPanel _keyMapPanel = new() { Margin = new Thickness(0, 2, 0, 4) };
        private readonly TextBlock _lblSelectedKey = new() { FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#111916") };
        private readonly TextBox _txtKeyLabel = new() { PlaceholderText = "Текст на кнопке (можно с \\n)" };
        private readonly ComboBox _cbKeyNav = new() { Width = 275 };
        private readonly ComboBox _cbKeyAction = new() { Width = 275 };
        private readonly TextBox _txtKeyParam = new() { PlaceholderText = "Параметр команды (напр. 0, 1.0)" };
        private readonly ComboBox _cbKeyStyle = new() { Width = 140, ItemsSource = new[] { "", "Active", "Accent" } };
        private readonly TextBox _txtKeyActiveWhen = new() { PlaceholderText = "Условие подсветки (Terminal==0)" }; private readonly TextBox _txtKeyEnabledWhen = new() { PlaceholderText = "Условие доступности (PsuEnabled==0)" };

        private StackPanel BuildKeyInspectorColumn()
        {
            var sp = new StackPanel { Spacing = 5, Margin = new Thickness(0, 2, 0, 0) };
            sp.Children.Add(new TextBlock { Text = "2. КАРТА КНОПОК ЭКРАНА", FontWeight = FontWeight.Bold, Foreground = SolidColorBrush.Parse("#111916") });
            sp.Children.Add(_keyMapPanel);
            sp.Children.Add(_lblSelectedKey);

            var presetRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
            void AddNavPreset(string btnTitle, string defaultLabel, string navTarget, string style, string bgHex)
            {
                var b = new Button { Content = btnTitle, FontSize = 10.5, Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 4, 4), Background = SolidColorBrush.Parse(bgHex), Foreground = Brushes.Black };
                b.Click += (_, _) =>
                {
                    if (_editingKey is null) { _lblStatusHint.Text = "⚠ Сначала выберите кнопку в карте!"; return; }
                    _isLoadingKey = true;
                    _txtKeyLabel.Text = defaultLabel; _cbKeyNav.SelectedItem = navTarget;
                    _cbKeyAction.SelectedItem = ""; _cbKeyStyle.SelectedItem = style;
                    _isLoadingKey = false; SaveCurrentKeyBinding();
                };
                presetRow.Children.Add(b);
            }

            AddNavPreset("◀ Назад (BACK)", "◀ Назад", "BACK", "Active", "#8EA69B");
            AddNavPreset("◀ Пред. (PREV)", "◀ Пред.", "PREV", "Active", "#8EA69B");
            AddNavPreset("Далее ▶ (NEXT)", "Далее ▶", "NEXT", "Accent", "#8EA69B");

            var btnClear = new Button { Content = StudioIcons.Label(StudioIcons.Close, "Очистить", 12), FontSize = 10.5, Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 4, 4), Background = SolidColorBrush.Parse("#8B1E1E"), Foreground = Brushes.White };
            btnClear.Click += (_, _) => { PushUndo(); if (_editingKey is SoftKeyId rk) { _navigator.CurrentNode.SoftKeys.Remove(rk); SelectSoftKey(rk); } };
            presetRow.Children.Add(btnClear);

            var btnTabsMain = new Button { Content = StudioIcons.Label(StudioIcons.TabsMain, "Tab: Главные", 12), FontSize = 10.5, Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 4, 4) };
            btnTabsMain.Click += (_, _) => { AutoBindTabs(false); RenderKeyMap(); };
            presetRow.Children.Add(btnTabsMain);

            var btnTabsSub = new Button { Content = StudioIcons.Label(StudioIcons.TabsSub, "Tab: Подменю", 12), FontSize = 10.5, Padding = new Thickness(6, 3), Margin = new Thickness(0, 0, 4, 4) };
            btnTabsSub.Click += (_, _) => { AutoBindTabs(true); RenderKeyMap(); };
            presetRow.Children.Add(btnTabsSub);
            sp.Children.Add(presetRow);

            sp.Children.Add(new TextBlock { Text = "Подпись на кнопке:", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916") });
            sp.Children.Add(_txtKeyLabel);
            sp.Children.Add(new TextBlock { Text = "Переход на экран:", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916") });
            sp.Children.Add(_cbKeyNav);

            sp.Children.Add(new TextBlock { Text = "Команда виджета / прибора:", FontSize = 11, Foreground = SolidColorBrush.Parse("#111916") });
            _cbKeyAction.ItemsSource = new CommandRegistry(new InstrumentState(new PcEmulatorTransport())).AllCommands.Select(c => $"{c.Id} — {c.Description}").Prepend("").ToList();
            sp.Children.Add(_cbKeyAction); sp.Children.Add(_txtKeyParam);

            var styleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            styleRow.Children.Add(new TextBlock { Text = "Стиль:", VerticalAlignment = VerticalAlignment.Center, FontSize = 11 });
            styleRow.Children.Add(_cbKeyStyle);
            sp.Children.Add(styleRow); sp.Children.Add(_txtKeyActiveWhen); sp.Children.Add(_txtKeyEnabledWhen);

            _txtKeyLabel.TextChanged += (_, _) => { if (!_isLoadingKey && !_isLoadingNode) SaveCurrentKeyBinding(); };
            _txtKeyParam.TextChanged += (_, _) => { if (!_isLoadingKey && !_isLoadingNode) SaveCurrentKeyBinding(); };
            _txtKeyActiveWhen.TextChanged += (_, _) => { if (!_isLoadingKey && !_isLoadingNode) SaveCurrentKeyBinding(); }; _txtKeyEnabledWhen.TextChanged += (_, _) => { if (!_isLoadingKey && !_isLoadingNode) SaveCurrentKeyBinding(); };
            _cbKeyAction.SelectionChanged += (_, _) => { if (!_isLoadingKey && !_isLoadingNode) SaveCurrentKeyBinding(); };
            _cbKeyStyle.SelectionChanged += (_, _) => { if (!_isLoadingKey && !_isLoadingNode) SaveCurrentKeyBinding(); };
            _cbKeyNav.SelectionChanged += (_, _) =>
            {
                if (_isLoadingKey || _isLoadingNode) return;
                if (_cbKeyNav.SelectedItem is string target && !string.IsNullOrEmpty(target) && string.IsNullOrWhiteSpace(_txtKeyLabel.Text))
                {
                    var tNode = _navigator.Config.Nodes.FirstOrDefault(n => n.Id == target);
                    _isLoadingKey = true;
                    _txtKeyLabel.Text = target == "BACK" ? "◀ Назад" : (target == "PREV" ? "◀ Пред." : (target == "NEXT" ? "Далее ▶" : (tNode?.Title ?? target)));
                    _isLoadingKey = false;
                }
                SaveCurrentKeyBinding();
            };
            SelectSoftKey(null);
            return sp;
        }
        private void RenderKeyMap()
        {
            _keyMapPanel.Children.Clear();
            var node = _navigator.CurrentNode;
            foreach (var key in Enum.GetValues<SoftKeyId>())
            {
                bool has = node.SoftKeys.TryGetValue(key, out var cfg);
                bool isNav = has && !string.IsNullOrEmpty(cfg?.NavigateTo);
                bool isSel = _editingKey == key;

                string bg = isSel ? "#0A4B8F" : (isNav ? "#9AB2A7" : (has ? "#A3B9AF" : "#8EA69B"));
                string border = isSel ? "#111916" : (isNav ? "#8EA69B" : "#8EA69B");
                string shortTxt = !has ? $"{key}" : (isNav ? $"{key}→{cfg!.NavigateTo!.Split('.').Last()}" : $"{key}:{cfg!.Label.Replace("\n", " ")}");
                if (shortTxt.Length > 11) shortTxt = shortTxt.Substring(0, 11);

                var btn = new Button
                {
                    Content = shortTxt, FontSize = 10, Padding = new Thickness(5, 2), Margin = new Thickness(2),
                    Background = SolidColorBrush.Parse(bg), BorderBrush = SolidColorBrush.Parse(isSel ? "#0A4B8F" : "#2A3B34"), BorderThickness = new Thickness(isSel ? 1.5 : 1),
                    Foreground = SolidColorBrush.Parse(isSel ? "#FFFFFF" : "#111916")
                };
                var kCopy = key;
                btn.Click += (_, _) => SelectSoftKey(_editingKey == kCopy ? null : kCopy);
                _keyMapPanel.Children.Add(btn);
            }
        }

        private void LoadNodeData()
        {
            if (_isLoadingNode) return;
            _isLoadingNode = true;
            try
            {
                var node = _navigator.CurrentNode;
                var allIds = _navigator.Config.Nodes.Select(n => n.Id).ToList();
                _cbNodes.ItemsSource = allIds; _cbNodes.SelectedItem = node.Id;
                bool hasParent = !string.IsNullOrEmpty(node.ParentNodeId);
                _chkIsSubmenu.IsChecked = hasParent; _cbParentNode.IsEnabled = hasParent;
                _cbParentNode.ItemsSource = allIds.Where(id => id != node.Id).Prepend("").ToList();
                _cbParentNode.SelectedItem = node.ParentNodeId ?? "";
                _txtNodeId.Text = node.Id; _txtNodeTitle.Text = node.Title;
                _numRows.Value = node.Layout.Rows; _numCols.Value = node.Layout.Columns;
				SyncConfigMetaFields();
                _cbKeyNav.ItemsSource = allIds.Prepend("PREV").Prepend("NEXT").Prepend("BACK").Prepend("").ToList();
                RenderVisualGridPreview(); SelectSoftKey(_editingKey);
            }
            finally { _isLoadingNode = false; }
        }

        private void ApplyScreenChanges()
        {
            var node = _navigator.CurrentNode;
            node.Title = _txtNodeTitle.Text ?? node.Title;
            node.ParentNodeId = (_chkIsSubmenu.IsChecked == true && !string.IsNullOrWhiteSpace(_cbParentNode.SelectedItem as string)) ? _cbParentNode.SelectedItem as string : null;
            node.Layout.Rows = (int)(_numRows.Value ?? 1); node.Layout.Columns = (int)(_numCols.Value ?? 1);
        }

        private void RenameCurrentNode()
        {
            string oldId = _navigator.CurrentNode.Id, newId = (_txtNodeId.Text ?? "").Trim();
            if (string.IsNullOrEmpty(newId) || oldId == newId || _navigator.Config.Nodes.Any(n => n.Id == newId)) return;
            _navigator.CurrentNode.Id = newId;
            if (_navigator.Config.InitialNodeId == oldId) _navigator.Config.InitialNodeId = newId;
            foreach (var n in _navigator.Config.Nodes)
            {
                if (n.ParentNodeId == oldId) n.ParentNodeId = newId;
                foreach (var k in n.SoftKeys.Values) if (k.NavigateTo == oldId) k.NavigateTo = newId;
            }
            LoadNodeData();
        }

        private void AddNewNode(bool asSubmenu = false)
        {
            if (asSubmenu && _editingKey is null) { _lblStatusHint.Text = "⚠ Выберите кнопку в карте справа!"; return; }
            _lblStatusHint.Text = "";
            var parentNode = _navigator.CurrentNode;
            string newId = asSubmenu ? $"{parentNode.Id}.Sub{_navigator.Config.Nodes.Count + 1}" : $"Screen.{_navigator.Config.Nodes.Count + 1}";
            string title = asSubmenu ? $"ПОДМЕНЮ {_navigator.Config.Nodes.Count + 1}" : $"ЭКРАН {_navigator.Config.Nodes.Count + 1}";
            var newNode = new MenuNodeConfig { Id = newId, Title = title, ParentNodeId = asSubmenu ? parentNode.Id : null, Layout = new() { Rows = 2, Columns = 2 } };
            newNode.SoftKeys[SoftKeyId.L5] = new SoftKeyConfig { Label = asSubmenu ? "◀ Назад" : "◀ Пред.", NavigateTo = asSubmenu ? "BACK" : "PREV", Style = "Active" };
            if (!asSubmenu) newNode.SoftKeys[SoftKeyId.R5] = new SoftKeyConfig { Label = "Далее ▶", NavigateTo = "NEXT", Style = "Accent" };
            if (asSubmenu && _editingKey is SoftKeyId targetKey) parentNode.SoftKeys[targetKey] = new SoftKeyConfig { Label = title, NavigateTo = newId, Style = "Active" };
            _editingKey = null; _navigator.Config.Nodes.Add(newNode); _navigator.NavigateTo(newId, false); LoadNodeData();
        }

        private void MoveCurrentNode(int dir)
        {
            var list = _navigator.Config.Nodes; int idx = list.IndexOf(_navigator.CurrentNode), target = idx + dir;
            if (idx < 0 || target < 0 || target >= list.Count) return;
            var item = list.ElementAt(idx); list.RemoveAt(idx); list.Insert(target, item); LoadNodeData();
        }

        private void DeleteCurrentNode()
        {
            if (_navigator.Config.Nodes.Count <= 1) return;
            _navigator.Config.Nodes.Remove(_navigator.CurrentNode); _editingKey = null;
            _navigator.NavigateTo(_navigator.Config.Nodes.First().Id, false); LoadNodeData();
        }

        private void AutoBindTabs(bool onlyChildren)
        {
            var tabs = new[] { SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5 };
            var targets = onlyChildren ? _navigator.Config.Nodes.Where(n => n.ParentNodeId == _navigator.CurrentNode.Id).ToList() : _navigator.Config.Nodes.Where(n => string.IsNullOrEmpty(n.ParentNodeId)).ToList();
            for (int i = 0; i < tabs.Length; i++)
            {
                var tk = tabs.ElementAt(i);
                if (i < targets.Count) { var t = targets.ElementAt(i); _navigator.CurrentNode.SoftKeys[tk] = new SoftKeyConfig { Label = t.Title.Length > 14 ? t.Id.Split('.').Last().ToUpper() : t.Title, NavigateTo = t.Id, ActiveWhen = $"Node=={t.Id}" }; }
                else _navigator.CurrentNode.SoftKeys.Remove(tk);
            }
        }

        public void SelectSoftKey(SoftKeyId key) => SelectSoftKey((SoftKeyId?)key);
        public void SelectSoftKey(SoftKeyId? key)
        {
            _isLoadingKey = true;
            try
            {
                _editingKey = key;
                if (key is SoftKeyId k)
                {
                    _lblStatusHint.Text = ""; _lblSelectedKey.Text = $"Редактируем кнопку: [{k}]";
                    var cfg = _navigator.GetKeyBinding(k); _txtKeyLabel.Text = cfg?.Label ?? "";
                    string foundAct = ""; foreach (var item in _cbKeyAction.Items) if (item?.ToString()?.StartsWith($"{cfg?.Action} ") == true) { foundAct = item.ToString()!; break; }
                    _cbKeyAction.SelectedItem = foundAct; _txtKeyParam.Text = cfg?.Param ?? "";
                    _cbKeyNav.SelectedItem = cfg?.NavigateTo ?? ""; _cbKeyStyle.SelectedItem = cfg?.Style ?? ""; _txtKeyActiveWhen.Text = cfg?.ActiveWhen ?? ""; _txtKeyEnabledWhen.Text = cfg?.EnabledWhen ?? "";
                }
                else
                {
                    _lblSelectedKey.Text = "Кнопка не выбрана (кликните в карте)";
                    _txtKeyLabel.Text = ""; _cbKeyAction.SelectedItem = ""; _txtKeyParam.Text = "";
                    _cbKeyNav.SelectedItem = ""; _cbKeyStyle.SelectedItem = ""; _txtKeyActiveWhen.Text = ""; _txtKeyEnabledWhen.Text = "";
                }
                RenderKeyMap();
            }
            finally { _isLoadingKey = false; }
        }

        private void SaveCurrentKeyBinding()
        {
            if (_editingKey is not SoftKeyId editK) return;
            string lbl = _txtKeyLabel.Text ?? "", nav = _cbKeyNav.SelectedItem as string ?? "", rawAct = _cbKeyAction.SelectedItem as string ?? "";
            string? actId = string.IsNullOrWhiteSpace(rawAct) ? null : rawAct.Split(' ').First();
            if (string.IsNullOrWhiteSpace(lbl) && string.IsNullOrWhiteSpace(nav) && string.IsNullOrWhiteSpace(actId)) { _navigator.CurrentNode.SoftKeys.Remove(editK); RenderKeyMap(); return; }
            if (string.IsNullOrWhiteSpace(lbl)) lbl = !string.IsNullOrWhiteSpace(nav) ? (nav == "BACK" ? "◀ Назад" : nav.Split('.').Last()) : (actId ?? editK.ToString());
            _navigator.CurrentNode.SoftKeys[editK] = new SoftKeyConfig { Label = lbl, Action = actId, Param = string.IsNullOrWhiteSpace(_txtKeyParam.Text) ? null : _txtKeyParam.Text, NavigateTo = string.IsNullOrWhiteSpace(nav) ? null : nav, Style = string.IsNullOrWhiteSpace(_cbKeyStyle.SelectedItem as string) ? null : _cbKeyStyle.SelectedItem as string, ActiveWhen = string.IsNullOrWhiteSpace(_txtKeyActiveWhen.Text) ? null : _txtKeyActiveWhen.Text, EnabledWhen = string.IsNullOrWhiteSpace(_txtKeyEnabledWhen.Text) ? null : _txtKeyEnabledWhen.Text };
            RenderKeyMap();
        }
    }
}



