using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Duit
{
    public static class MenuTextImporter
    {
        public static AppUiConfiguration Parse(string rawText)
        {
            var cfg = new AppUiConfiguration();
            var stack = new List<(int Indent, MenuNodeConfig Node)>();
            var lines = rawText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            bool hasExplicitTabs = false;

            foreach (var rawLine in lines)
            {
                //if (string.IsNullOrWhiteSpace(rawLine) || rawLine.TrimStart().StartsWith("#")) continue;
                
				if (string.IsNullOrWhiteSpace(rawLine)) continue;
				string trimmed = rawLine.Trim();
				if (trimmed.StartsWith("#"))
				{
					var meta = trimmed.TrimStart('#').Trim();
					foreach (var part in meta.Split('|'))
					{
						var kv = part.Split(':', 2);
						if (kv.Length != 2) continue;
						string k = kv[0].Trim(), v = kv[1].Trim();
						if (k.Equals("Device", StringComparison.OrdinalIgnoreCase)) cfg.DeviceName = v;
						else if (k.Equals("Header", StringComparison.OrdinalIgnoreCase)) cfg.HeaderStatusTemplate = v;
					}
					continue;
				}

				
				int indent = rawLine.TakeWhile(c => c == ' ' || c == '\t').Count();
                string line = rawLine.Trim();

                // 1. Строка описания кнопки текущего экрана: * [R2] ПУСК | Action=TogglePsu | Style=Accent
                if (line.StartsWith("*"))
                {
                    var targetNode = stack.LastOrDefault().Node;
                    if (targetNode == null) continue;
                    ParseKeyLine(targetNode, line.TrimStart('*').Trim(), ref hasExplicitTabs);
                    continue;
                }

                // 2. Строка экрана: [КнопкаВхода] Название | 2x2 | Виджеты
                var parts = line.Split('|').Select(p => p.Trim()).ToArray();
                string head = parts[0];

                SoftKeyId? explicitKey = null;
                var m = Regex.Match(head, @"^\[([A-Za-z0-9]+)\]\s*(.+)$");
                if (m.Success)
                {
                    if (Enum.TryParse<SoftKeyId>(m.Groups[1].Value, true, out var parsedKey))
                        explicitKey = parsedKey;
                    head = m.Groups[2].Value.Trim();
                }

                while (stack.Count > 0 && stack.Last().Indent >= indent)
                    stack.RemoveAt(stack.Count - 1);

                var parent = stack.Count > 0 ? stack.Last().Node : null;
                string nodeId = parent == null ? $"Main.{cfg.Nodes.Count + 1}" : $"{parent.Id}.S{cfg.Nodes.Count + 1}";

                int rows = 1, cols = 1;
                if (parts.Length > 1 && Regex.IsMatch(parts[1], @"^\d+[xх]\d+$", RegexOptions.IgnoreCase))
                {
                    var rc = Regex.Split(parts[1], @"[xх]", RegexOptions.IgnoreCase);
                    rows = Math.Clamp(int.Parse(rc[0]), 1, 4);
                    cols = Math.Clamp(int.Parse(rc[1]), 1, 4);
                }

                var widgets = ParseWidgets(parts.Length > 2 ? parts[2] : "", head, ref rows, ref cols);
				var node = new MenuNodeConfig
				{
					Id = nodeId,
					Title = head.ToUpper().Replace("\\N", "\\n"),
					ParentNodeId = parent?.Id,
					Layout = new ScreenLayoutConfig { Rows = rows, Columns = cols, Widgets = widgets }
				};


                if (parent != null)
                {
                    node.SoftKeys[SoftKeyId.R5] = new SoftKeyConfig { Label = "◀ Назад", NavigateTo = "BACK", Style = "Active" };
                    var candidates = new[] { SoftKeyId.L1, SoftKeyId.L2, SoftKeyId.L3, SoftKeyId.L4, SoftKeyId.L5, SoftKeyId.R1, SoftKeyId.R2, SoftKeyId.R3, SoftKeyId.R4 };
                    var targetKey = explicitKey ?? candidates.FirstOrDefault(k => !parent.SoftKeys.ContainsKey(k));
                    parent.SoftKeys[targetKey] = new SoftKeyConfig { Label = head, NavigateTo = nodeId, Style = "Active" };
                }

                cfg.Nodes.Add(node);
                stack.Add((indent, node));
            }


			var roots = cfg.Nodes.Where(n => string.IsNullOrEmpty(n.ParentNodeId)).Take(5).ToList();
            var tabIds = new[] { SoftKeyId.Tab1, SoftKeyId.Tab2, SoftKeyId.Tab3, SoftKeyId.Tab4, SoftKeyId.Tab5 };
            foreach (var n in cfg.Nodes)
            {
                bool isSubWithCustomTabs = !string.IsNullOrEmpty(n.ParentNodeId) && n.SoftKeys.Keys.Any(k => k.ToString().StartsWith("Tab"));
                if (isSubWithCustomTabs)
                {
                    if (!n.SoftKeys.ContainsKey(SoftKeyId.Tab5))
                        n.SoftKeys[SoftKeyId.Tab5] = new SoftKeyConfig { Label = "⬅ Назад\n(Разделы)", NavigateTo = n.ParentNodeId, Style = "Active" };
                    continue;
                }

                for (int i = 0; i < roots.Count; i++)
                {
                    if (!n.SoftKeys.ContainsKey(tabIds[i]))
                    {
                        n.SoftKeys[tabIds[i]] = new SoftKeyConfig
                        {
                            Label = roots[i].Title,
                            NavigateTo = roots[i].Id,
                            Style = n.Id == roots[i].Id ? "Active" : null,
                            ActiveWhen = $"Node=={roots[i].Id}"
                        };
                    }
                }
            }


            if (cfg.Nodes.Count > 0) cfg.InitialNodeId = cfg.Nodes[0].Id;
            return cfg;
        }

        private static void ParseKeyLine(MenuNodeConfig node, string text, ref bool hasExplicitTabs)
        {
            var parts = text.Split('|').Select(p => p.Trim()).ToArray();
            var m = Regex.Match(parts[0], @"^\[([A-Za-z0-9]+)\]\s*(.*)$");
            if (!m.Success || !Enum.TryParse<SoftKeyId>(m.Groups[1].Value, true, out var keyId)) return;
            if (keyId.ToString().StartsWith("Tab")) hasExplicitTabs = true;

            var sk = new SoftKeyConfig { Label = string.IsNullOrEmpty(m.Groups[2].Value) ? keyId.ToString() : m.Groups[2].Value };
            foreach (var opt in parts.Skip(1))
            {
                var kv = opt.Split('=', 2);
                if (kv.Length != 2) continue;
                string k = kv[0].Trim().ToLowerInvariant(), v = kv[1].Trim();
                if (k == "action")
                {
                    var ap = v.Split(':', 2);
                    sk.Action = ap[0];
                    if (ap.Length > 1) sk.Param = ap[1];
                }
                else if (k == "nav") sk.NavigateTo = v;
                else if (k == "style") sk.Style = v;
                else if (k == "when") sk.ActiveWhen = v; else if (k == "confirm") sk.ConfirmText = v; else if (k == "enabledwhen") sk.EnabledWhen = v;
            }
            node.SoftKeys[keyId] = sk;
        }

       /* private static List<WidgetPlacementConfig> ParseWidgets(string raw, string title, ref int rows, ref int cols)
        {
            var list = new List<WidgetPlacementConfig>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                list.Add(new WidgetPlacementConfig
                {
                    WidgetType = "Basic.Text", Row = 0, Col = 0, RowSpan = rows, ColSpan = cols,
                    Parameters = new Dictionary<string, string> { ["Text"] = title, ["FontSize"] = "22", ["Color"] = "#E0E6ED" }
                });
                return list;
            }

            var items = new List<string>(); int depth = 0, start = 0; for (int idx = 0; idx <= raw.Length; idx++) { if (idx < raw.Length && raw.ElementAt(idx) == '(') depth++; else if (idx < raw.Length && raw.ElementAt(idx) == ')') depth--; else if ((idx == raw.Length || raw.ElementAt(idx) == ',') && depth == 0) { var s = raw.Substring(start, idx - start).Trim(); if (s.Length > 0) items.Add(s); start = idx + 1; } }
            if (rows == 1 && cols == 1 && items.Count > 1) cols = Math.Min(4, items.Count);

            for (int i = 0; i < items.Count; i++)
            {
                var wParts = items[i].Split('(', 2);
                string wType = wParts[0].Trim();
                var prms = new Dictionary<string, string>();
                if (wParts.Length > 1)
                {
                    foreach (var pair in wParts[1].TrimEnd(')').Split(';'))
                    {
                        var kv = pair.Split('=', 2);
                        if (kv.Length == 2) prms[kv[0].Trim()] = kv[1].Trim();
                    }
                }
                list.Add(new WidgetPlacementConfig { WidgetType = wType, Row = (i / cols) % rows, Col = i % cols, Parameters = prms });
            }
            return list;
        }*/
		        private static List<WidgetPlacementConfig> ParseWidgets(string raw, string title, ref int rows, ref int cols)
        {
            var list = new List<WidgetPlacementConfig>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                list.Add(new WidgetPlacementConfig
                {
                    WidgetType = "Basic.Text", Row = 0, Col = 0, RowSpan = rows, ColSpan = cols,
                    Parameters = new Dictionary<string, string> { ["Text"] = title, ["FontSize"] = "22", ["Color"] = "#E0E6ED" }
                });
                return list;
            }

            var items = new List<string>();
            int depth = 0, start = 0;
            for (int idx = 0; idx <= raw.Length; idx++)
            {
                if (idx < raw.Length && raw[idx] == '(') depth++;
                else if (idx < raw.Length && raw[idx] == ')') depth--;
                else if ((idx == raw.Length || raw[idx] == ',') && depth == 0)
                {
                    var s = raw.Substring(start, idx - start).Trim();
                    if (s.Length > 0) items.Add(s);
                    start = idx + 1;
                }
            }
            if (rows == 1 && cols == 1 && items.Count > 1) cols = Math.Min(4, items.Count);

            for (int i = 0; i < items.Count; i++)
            {
                var wParts = items[i].Split('(', 2);
                string wType = wParts[0].Trim();
                var prms = new Dictionary<string, string>();
                if (wParts.Length > 1)
                {
                    foreach (var pair in wParts[1].TrimEnd(')').Split(';'))
                    {
                        var kv = pair.Split('=', 2);
                        if (kv.Length == 2) prms[kv[0].Trim()] = kv[1].Trim();
                    }
                }

                int wRow = prms.TryGetValue("Row", out var rStr) && int.TryParse(rStr, out var rVal) ? rVal : (i / cols) % rows;
                int wCol = prms.TryGetValue("Col", out var cStr) && int.TryParse(cStr, out var cVal) ? cVal : i % cols;
                int wRowSpan = prms.TryGetValue("RowSpan", out var rsStr) && int.TryParse(rsStr, out var rsVal) ? rsVal : 1;
                int wColSpan = prms.TryGetValue("ColSpan", out var csStr) && int.TryParse(csStr, out var csVal) ? csVal : 1;

                list.Add(new WidgetPlacementConfig
                {
                    WidgetType = wType,
                    Row = wRow,
                    Col = wCol,
                    RowSpan = wRowSpan,
                    ColSpan = wColSpan,
                    Parameters = prms
                });
            }
            return list;
        }

		public static string Export(AppUiConfiguration cfg)
        {
            var lines = new List<string>();
			var metaParts = new List<string>();
			if (!string.IsNullOrWhiteSpace(cfg.DeviceName)) metaParts.Add($"Device: {cfg.DeviceName}");
			if (!string.IsNullOrWhiteSpace(cfg.HeaderStatusTemplate)) metaParts.Add($"Header: {cfg.HeaderStatusTemplate}");
			if (metaParts.Count > 0)
			{
				lines.Add("# " + string.Join(" | ", metaParts));
				lines.Add("");
			}

            var byId = cfg.Nodes.ToDictionary(n => n.Id);
            var children = cfg.Nodes.ToLookup(n => n.ParentNodeId ?? "");

            void WriteNode(MenuNodeConfig node, int depth, SoftKeyId? enterKey)
            {
                string indent = new string(' ', depth * 2);
                string keyTag = enterKey.HasValue ? $"[{enterKey.Value}] " : "";
                string grid = $"{node.Layout.Rows}x{node.Layout.Columns}";

                var wList = new List<string>();
                foreach (var w in node.Layout.Widgets)
                {
                    if (w.Parameters.Count == 0)
                    {
                        wList.Add(w.WidgetType);
                    }
                    else
                    {
                        string prms = string.Join(";", w.Parameters.Select(kv => $"{kv.Key}={kv.Value}"));
                        wList.Add($"{w.WidgetType}({prms})");
                    }
                }

                string widgetsStr = wList.Count > 0 ? string.Join(", ", wList) : "";
                lines.Add($"{indent}{keyTag}{node.Title} | {grid}{(string.IsNullOrEmpty(widgetsStr) ? "" : " | " + widgetsStr)}");

                var kids = children[node.Id].ToList();
                var childKeyMap = new Dictionary<string, SoftKeyId>();

                foreach (var kv in node.SoftKeys)
                {
                    var k = kv.Key;
                    var sk = kv.Value;

                    // Пропускаем авто-вкладки Tab1..Tab5, если они ведут на корневые экраны
                    //if (k.ToString().StartsWith("Tab") && sk.ActiveWhen?.StartsWith("Node==") == true)
                      //  continue;
					// Пропускаем авто-вкладки Tab1..Tab5 только если их подпись совпадает с заголовком корневого экрана
					if (k.ToString().StartsWith("Tab") && sk.ActiveWhen?.StartsWith("Node==") == true
						&& !string.IsNullOrEmpty(sk.NavigateTo) && byId.TryGetValue(sk.NavigateTo, out var targetRoot)
						&& string.Equals(sk.Label, targetRoot.Title, StringComparison.OrdinalIgnoreCase))
						continue;

                    // Пропускаем авто-кнопку Назад на R5 у подменю
                    if (depth > 0 && k == SoftKeyId.R5 && sk.NavigateTo == "BACK" && string.IsNullOrEmpty(sk.Action))
                        continue;
					// Пропускаем авто-кнопку Назад на Tab5 у подменю с кастомными вкладками
                    if (depth > 0 && k == SoftKeyId.Tab5 && sk.NavigateTo == node.ParentNodeId && string.IsNullOrEmpty(sk.Action))
                        continue;
                    // Если кнопка ведёт в прямое подменю — запомним её для заголовка подменю
                    if (!string.IsNullOrEmpty(sk.NavigateTo) && kids.Any(c => c.Id == sk.NavigateTo) && string.IsNullOrEmpty(sk.Action))
                    {
                        childKeyMap[sk.NavigateTo] = k;
                        continue;
                    }

                    var opts = new List<string>();
                    if (!string.IsNullOrEmpty(sk.Action))
                        opts.Add(string.IsNullOrEmpty(sk.Param) ? $"Action={sk.Action}" : $"Action={sk.Action}:{sk.Param}");
                    if (!string.IsNullOrEmpty(sk.NavigateTo))
                        opts.Add($"Nav={sk.NavigateTo}");
                    if (!string.IsNullOrEmpty(sk.Style))
                        opts.Add($"Style={sk.Style}");
                    if (!string.IsNullOrEmpty(sk.ActiveWhen))
                        opts.Add($"When={sk.ActiveWhen}");
                    if (!string.IsNullOrEmpty(sk.EnabledWhen))
                        opts.Add($"EnabledWhen={sk.EnabledWhen}");
                    if (!string.IsNullOrEmpty(sk.ConfirmText))
                        opts.Add($"Confirm={sk.ConfirmText}");

                    string lbl = (sk.Label ?? "").Replace("\r\n", "\\n").Replace("\n", "\\n");
                    string optStr = opts.Count > 0 ? " | " + string.Join(" | ", opts) : "";
                    lines.Add($"{indent}  * [{k}] {lbl}{optStr}");
                }

                foreach (var kid in kids)
                {
                    SoftKeyId? ek = childKeyMap.TryGetValue(kid.Id, out var foundK) ? foundK : null;
                    WriteNode(kid, depth + 1, ek);
                }
            }

            foreach (var root in children[""])
            {
                WriteNode(root, 0, null);
                lines.Add("");
            }

            return string.Join("\r\n", lines).TrimEnd();
        }

            public static string ExportToMermaid(AppUiConfiguration cfg)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("flowchart TD");
            string SafeId(string id) => Regex.Replace(id, @"[^A-Za-z0-9_.]", "_");
            foreach (var n in cfg.Nodes)
            {
                string lbl = (n.Title ?? n.Id).Replace("\"", "'").Replace("\r\n", " ").Replace("\n", " ");
                sb.AppendLine($"  {SafeId(n.Id)}[\"{n.Id}: {lbl}\"]");
            }
            foreach (var n in cfg.Nodes)
            {
                foreach (var kv in n.SoftKeys)
                {
                    string nav = kv.Value.NavigateTo ?? "";
                    if (string.IsNullOrWhiteSpace(nav) || nav is "BACK" or "NEXT" or "PREV") continue;
                    var target = cfg.Nodes.FirstOrDefault(x => x.Id.Equals(nav, StringComparison.OrdinalIgnoreCase));
                    if (target == null) continue;
                    string klbl = (kv.Value.Label ?? kv.Key.ToString()).Replace("\"", "'").Replace("\r\n", " ").Replace("\n", " ");
                    sb.AppendLine($"  {SafeId(n.Id)} -->|\"{kv.Key}: {klbl}\"| {SafeId(target.Id)}");
                }
            }
            return sb.ToString().TrimEnd();
        }

        public static List<MenuNodeConfig> ParseSmartDiagram(string rawText, out string? error)
        {
            error = null;
            var allLines = rawText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (allLines.Length == 0) { error = "Пустой текст диаграммы."; return new(); }

            // Очищаем декоративные разделители и комментарии (кроме # Device:)
            var cleaned = new List<string>();
            foreach (var raw in allLines)
            {
                string tr = raw.Trim();
                if (string.IsNullOrWhiteSpace(tr)) continue;
                if (tr.StartsWith("//") || tr.StartsWith(";")) continue;
                if (Regex.IsMatch(tr, @"^[=\-_#*~]{3,}$")) continue;
                if (tr.StartsWith("#"))
                {
                    if (tr.StartsWith("# Device:", StringComparison.OrdinalIgnoreCase) || tr.StartsWith("# Header:", StringComparison.OrdinalIgnoreCase))
                        cleaned.Add(tr);
                    continue;
                }
                cleaned.Add(raw);
            }

            if (cleaned.Count == 0) { error = "После удаления комментариев не осталось ни одной строки."; return new(); }
            string first = cleaned.First().Trim();

            if (first.StartsWith("flowchart", StringComparison.OrdinalIgnoreCase) || first.StartsWith("graph", StringComparison.OrdinalIgnoreCase))
            {
                var nodesMap = new Dictionary<string, MenuNodeConfig>(StringComparer.OrdinalIgnoreCase);
                MenuNodeConfig GetOrCreate(string rawId, string? title = null)
                {
                    string cleanId = rawId.Trim();
                    string cleanTitle = string.IsNullOrWhiteSpace(title) ? cleanId : title.Trim().Trim('"');
                    if (cleanTitle.Contains(':'))
                    {
                        var sp = cleanTitle.Split(':', 2);
                        if (!sp.First().Contains(' ')) { cleanId = sp.First().Trim(); cleanTitle = sp.Last().Trim(); }
                    }
                    if (!nodesMap.TryGetValue(cleanId, out var node))
                    {
                        node = new MenuNodeConfig
                        {
                            Id = cleanId,
                            Title = cleanTitle.ToUpperInvariant(),
                            Layout = new ScreenLayoutConfig { Rows = 3, Columns = 3 }
                        };
                        nodesMap[cleanId] = node;
                    }
                    else if (!string.IsNullOrWhiteSpace(title))
                        node.Title = cleanTitle.ToUpperInvariant();
                    return node;
                }

                var edgeRx = new Regex(@"^([A-Za-z0-9_.-]+)(?:\[([^\]]+)\])?\s*-->\s*(?:\|([^|]+)\|)?\s*([A-Za-z0-9_.-]+)(?:\[([^\]]+)\])?$");
                var nodeRx = new Regex(@"^([A-Za-z0-9_.-]+)\[([^\]]+)\]$");

                foreach (var l in cleaned.Skip(1))
                {
                    string t = l.Trim().TrimEnd(';');
                    if (string.IsNullOrWhiteSpace(t) || t.StartsWith("%%")) continue;
                    var em = edgeRx.Match(t);
                    if (em.Success)
                    {
                        var src = GetOrCreate(em.Groups[1].Value, em.Groups[2].Value);
                        var dst = GetOrCreate(em.Groups[4].Value, em.Groups[5].Value);
                        dst.ParentNodeId ??= src.Id;
                        string edgeLbl = em.Groups[3].Value.Trim().Trim('"');
                        SoftKeyId? chosenKey = null;
                        if (edgeLbl.Contains(':'))
                        {
                            var kp = edgeLbl.Split(':', 2);
                            if (Enum.TryParse<SoftKeyId>(kp.First().Trim(), true, out var parsed)) { chosenKey = parsed; edgeLbl = kp.Last().Trim(); }
                        }
                        var cands = new[] { SoftKeyId.L1, SoftKeyId.L2, SoftKeyId.L3, SoftKeyId.L4, SoftKeyId.L5, SoftKeyId.R1, SoftKeyId.R2, SoftKeyId.R3, SoftKeyId.R4 };
                        var key = chosenKey ?? cands.FirstOrDefault(k => !src.SoftKeys.ContainsKey(k));
                        src.SoftKeys[key] = new SoftKeyConfig { Label = string.IsNullOrEmpty(edgeLbl) ? dst.Title : edgeLbl, NavigateTo = dst.Id, Style = "Active" };
                        if (!dst.SoftKeys.ContainsKey(SoftKeyId.R5))
                            dst.SoftKeys[SoftKeyId.R5] = new SoftKeyConfig { Label = "◀ Назад", NavigateTo = "BACK", Style = "Active" };
                        continue;
                    }
                    var nm = nodeRx.Match(t);
                    if (nm.Success) GetOrCreate(nm.Groups[1].Value, nm.Groups[2].Value);
                }
                return nodesMap.Values.ToList();
            }

            bool looksLikeDsl = cleaned.Any(x => x.Contains('|') || Regex.IsMatch(x, @"\[(L|R|Tab)[1-5]\]", RegexOptions.IgnoreCase));
            if (!looksLikeDsl && cleaned.Any(x => x.TrimStart().StartsWith("- ")))
            {
                var dslLines = new List<string>();
                foreach (var l in cleaned)
                {
                    string tr = l.TrimStart();
                    if (tr.StartsWith("- ")) dslLines.Add("  " + tr.Substring(2).Trim());
                    else dslLines.Add(l);
                }
                return Parse(string.Join("\r\n", dslLines)).Nodes;
            }

            return Parse(string.Join("\r\n", cleaned)).Nodes;
        }
    }
}