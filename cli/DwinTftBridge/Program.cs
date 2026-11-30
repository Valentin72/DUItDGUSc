using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;

namespace DwinTftBridge;

internal static class Program
{
    private const BindingFlags AllInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static ushort ExtractColor565(string details)
    {
        foreach (var pt in details.Split(','))
        {
            var kv = pt.Trim().Split('=');
            if (kv.Length == 2 && kv.ElementAt(0).Trim() == "Color")
            {
                try { var c = ColorTranslator.FromHtml(kv.ElementAt(1).Trim()); return (ushort)(((c.R >> 3) << 11) | ((c.G >> 2) << 5) | (c.B >> 3)); } catch { }
            }
        }
        return 0x07E0;
    }

    private static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("РСЃРїРѕР»СЊР·РѕРІР°РЅРёРµ: DwinTftBridge <DGUS_Project_dir> [DwinTerminal.dll_path]");
            return 1;
        }

        string projectDir = Path.GetFullPath(args.ElementAt(0));
        string csvPath = Path.Combine(projectDir, "vp_binding_map.csv");
        string templateTft = Path.Combine(projectDir, "DWprj.tft");
        string tftDir = Path.Combine(projectDir, "TFT");
        string dllPath = args.Length > 1 && File.Exists(args.ElementAt(1))
            ? args.ElementAt(1)
            : @"C:\Projects\DGUS_V7647\DwinTerminal.dll";

        if (!File.Exists(dllPath) || !File.Exists(csvPath) || !File.Exists(templateTft))
        {
            Console.Error.WriteLine("РќРµ РЅР°Р№РґРµРЅС‹ DwinTerminal.dll, vp_binding_map.csv РёР»Рё DWprj.tft");
            return 1;
        }

        Directory.SetCurrentDirectory(Path.GetDirectoryName(dllPath)!);
        var asm = Assembly.LoadFrom(dllPath);
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
            e.Name.StartsWith("DwinTerminal", StringComparison.OrdinalIgnoreCase) ? asm : null;
        var bf = new BinaryFormatter();
        TftSizeSynchronizer.SyncFromHmi(projectDir, templateTft, bf);

        var rows = File.ReadAllLines(csvPath).Skip(1)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Split(';'))
            .Where(p => p.Length >= 7)
            .ToList();

        var tftFiles = Directory.GetFiles(tftDir, "*.tft").OrderBy(f => f).ToList();
        for (int p = 0; p < tftFiles.Count; p++)
        {
            object doc;
            using (var fs = File.OpenRead(templateTft))
                doc = bf.Deserialize(fs);

            int scrW = (int)GetField(doc, "_width");
            int scrH = (int)GetField(doc, "_height");

            SetPropOrField(doc, "ImageIndex", (ushort)p);
            SetField(doc, "_name", Path.GetFileNameWithoutExtension(tftFiles.ElementAt(p)));

            object itemsList = GetField(doc, "_items");
            MethodInfo addMethod = itemsList.GetType().GetMethod("Add")!;

            var pageRows = rows.Where(r => int.TryParse(r.ElementAt(0), out int pid) && pid == p).ToList();
            int idx = 0;
            foreach (var r in pageRows)
            {
                string kind = r.ElementAt(2);
                string tag = r.ElementAt(3);
                ushort vp = Convert.ToUInt16(r.ElementAt(4).Replace("0x", ""), 16);
                var coords = r.ElementAt(5).Split(',').Select(int.Parse).ToArray();
                int x1 = coords.ElementAt(0), y1 = coords.ElementAt(1), x2 = coords.ElementAt(2), y2 = coords.ElementAt(3);
                string details = r.ElementAt(6);

                object drawRect = BuildDrawRect(asm, (ushort)p, idx++, scrW, scrH, kind, tag, vp, x1, y1, x2, y2, details);
                if (drawRect != null)
                {
                    SetField(drawRect, "Parent", itemsList);
                    addMethod.Invoke(itemsList, new[] { drawRect });
                }
            }

            using (var fs = File.Create(tftFiles.ElementAt(p)))
                bf.Serialize(fs, doc);
        }

        Console.WriteLine($"[OK] РљРѕРЅС‚СЂРѕР»С‹ DGUS Tool Р·Р°РїРёСЃР°РЅС‹ РІ {tftFiles.Count} С„Р°Р№Р»РѕРІ .tft ({rows.Count} СЌР»РµРјРµРЅС‚РѕРІ)");
        return 0;
    }

    private static object BuildDrawRect( Assembly asm, ushort pageId, int index, int scrW, int scrH,
        string kind, string tag, ushort vp, int x1, int y1, int x2, int y2, string details)
    {
        Type rectType = asm.GetType("BizDraw.Objects.DrawRectangle")!;
        object rectObj = Activator.CreateInstance(rectType)!;

        int w = Math.Max(10, x2 - x1);
        int h = Math.Max(10, y2 - y1);
        SetField(rectObj, "rectangle", new Rectangle(x1, y1, w, h));
        SetField(rectObj, "bounding", Rectangle.Empty);
        SetField(rectObj, "_ScreenSize", new Point(scrW, scrH));
        SetField(rectObj, "_xZoom", -1);
        SetField(rectObj, "_yZoom", -1);
        SetField(rectObj, "_nBianhao", index);
        SetField(rectObj, "color", Color.Black);
        SetField(rectObj, "Bcolor", Color.Blue);
        SetField(rectObj, "penWidth", 1);

        object cfgObj = null;
        if (kind == "DataVar")
        {
            SetField(rectObj, "_13Type", 106);
            Type t = asm.GetType("BizDraw.ConfigShow.DataTextShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            SetPropOrField(cfgObj, "Var_Position", MakeCpoint(asm, x1, y1));
            SetPropOrField(cfgObj, "Color", ExtractColor565(details));
            SetPropOrField(cfgObj, "FontSize", (byte)12);
            SetField(cfgObj, "_N_Int", (byte)3);
            SetField(cfgObj, "_N_Dot", (byte)2);
            SetPropOrField(cfgObj, "DataConfig", "0");
            SetPropOrField(cfgObj, "DataLen", 3);
        }
		else if (kind == "ArtisticVar")
        {
            SetField(rectObj, "_13Type", 108);
            Type t = asm.GetType("BizDraw.ConfigShow.ArtTextShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            SetPropOrField(cfgObj, "Var_Position", MakeCpoint(asm, x1, y1));
            ushort icon0Val = 0; foreach (var pt in details.Split(',')) { var kv2 = pt.Trim().Split('='); if (kv2.Length == 2 && kv2.ElementAt(0) == "Icon0") ushort.TryParse(kv2.ElementAt(1), out icon0Val); } SetPropOrField(cfgObj, "Icon0", icon0Val);
            SetPropOrField(cfgObj, "Icon_lib", (byte)40);
            byte nInt = 3, nDot = 2;
            foreach (var part in details.Split(','))
            {
                var kv = part.Trim().Split('=');
                if (kv.Length == 2 && kv.ElementAt(0) == "Int" && byte.TryParse(kv.ElementAt(1), out var vi)) nInt = vi;
                if (kv.Length == 2 && kv.ElementAt(0) == "Frac" && byte.TryParse(kv.ElementAt(1), out var vf)) nDot = vf;
            }
            SetPropOrField(cfgObj, "N_Int", nInt);
            SetPropOrField(cfgObj, "N_Dot", nDot);
            SetPropOrField(cfgObj, "VarType", (byte)(nDot > 0 ? 5 : 1));
            SetPropOrField(cfgObj, "TxtAlign", (byte)0);
            SetPropOrField(cfgObj, "BackMode", (byte)0);
            SetPropOrField(cfgObj, "ICONLight", (byte)0); SetPropOrField(cfgObj, "Color", ExtractColor565(details)); SetPropOrField(cfgObj, "TextColor", "FFFF");
        }
		else if (kind == "IconVar")
		{
			SetField(rectObj, "_13Type", 100);
			Type t = asm.GetType("BizDraw.ConfigShow.IconShow")!;
			cfgObj = Activator.CreateInstance(t)!;
			InitShowBase(cfgObj, pageId, tag);
			SetPropOrField(cfgObj, "Var_Point", vp);
			SetPropOrField(cfgObj, "VarStrPoint", vp.ToString("X4"));
			SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
			SetPropOrField(cfgObj, "Var_Position", MakeCpoint(asm, x1, y1));
			ushort vMin = 0, vMax = 2; ushort iMin = 12, iMax = 14; byte lib = 40;
			foreach (var part in details.Split(','))
			{
				var kv = part.Trim().Split('=');
				if (kv.Length != 2) continue;
				string k = kv.ElementAt(0).Trim(), v = kv.ElementAt(1).Trim();
				if (k == "VMin" && ushort.TryParse(v, out var a)) vMin = a;
				if (k == "VMax" && ushort.TryParse(v, out var b)) vMax = b;
				if (k == "IconMin" && ushort.TryParse(v, out var c)) iMin = c;
				if (k == "IconMax" && ushort.TryParse(v, out var d)) iMax = d;
				if (k == "Lib" && byte.TryParse(v, out var e)) lib = e;
			}
			SetPropOrField(cfgObj, "V_Min", vMin);
			SetPropOrField(cfgObj, "V_Max", vMax);
			SetPropOrField(cfgObj, "Icon_Min", iMin); SetPropOrField(cfgObj, "Icon0", iMin); SetPropOrField(cfgObj, "Icon0", iMin);
			SetPropOrField(cfgObj, "Icon_Max", iMax);
			SetPropOrField(cfgObj, "Icon_lib", lib);
			SetPropOrField(cfgObj, "Lib_Id", lib); SetPropOrField(cfgObj, "Icon_File", (short)lib); SetPropOrField(cfgObj, "IconFile", lib.ToString());
		}
        else if (kind == "Slider")
        {
            SetField(rectObj, "_13Type", 102);
            Type t = asm.GetType("BizDraw.ConfigShow.SlideShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            short sMin = 0, sMax = 100; ushort sIc = 14; foreach (var pt in details.Split(',')) { var kv = pt.Trim().Split('='); if (kv.Length==2 && kv[0]=="VMin") short.TryParse(kv[1], out sMin); if (kv.Length==2 && kv[0]=="VMax") short.TryParse(kv[1], out sMax); if (kv.Length==2 && kv[0]=="Icon") ushort.TryParse(kv[1], out sIc); } SetPropOrField(cfgObj, "V_Begin", sMin); SetPropOrField(cfgObj, "V_End", sMax);
            SetPropOrField(cfgObj, "X_Begin", (ushort)x1);
            SetPropOrField(cfgObj, "X_End", (ushort)x2);
            SetPropOrField(cfgObj, "Y", (ushort)y1);
            SetPropOrField(cfgObj, "Icon_Id", sIc);
            SetPropOrField(cfgObj, "Icon_lib", (byte)40);
        }
        else if (kind == "Dial")
        {
            SetField(rectObj, "_13Type", 104);
            Type t = asm.GetType("BizDraw.ConfigShow.IconRotationShow") ?? asm.GetType("BizDraw.ConfigShow.IconShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            short dMin = 0, dMax = 100, dA1 = -135, dA2 = 135; ushort dIc = 15; foreach (var pt in details.Split(',')) { var kv = pt.Trim().Split('='); if (kv.Length==2 && kv[0]=="VMin") short.TryParse(kv[1], out dMin); if (kv.Length==2 && kv[0]=="VMax") short.TryParse(kv[1], out dMax); if (kv.Length==2 && kv[0]=="A1") short.TryParse(kv[1], out dA1); if (kv.Length==2 && kv[0]=="A2") short.TryParse(kv[1], out dA2); if (kv.Length==2 && kv[0]=="Icon") ushort.TryParse(kv[1], out dIc); } SetPropOrField(cfgObj, "Var_Position", MakeCpoint(asm, (x1 + x2) / 2, (y1 + y2) / 2)); SetPropOrField(cfgObj, "V_Begin", dMin); SetPropOrField(cfgObj, "V_End", dMax); SetPropOrField(cfgObj, "Angle_Begin", dA1); SetPropOrField(cfgObj, "Angle_End", dA2); SetPropOrField(cfgObj, "Icon_Id", dIc);
            SetPropOrField(cfgObj, "Icon_lib", (byte)40);
        }
        else if (kind == "QrCode")
        {
            SetField(rectObj, "_13Type", 106);
            Type t = asm.GetType("BizDraw.ConfigShow.QrCodeShow") ?? asm.GetType("BizDraw.ConfigShow.DataTextShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            SetPropOrField(cfgObj, "Var_Position", MakeCpoint(asm, x1, y1));
        }
        else if (kind == "Curve")
        {
            SetField(rectObj, "_13Type", 110);
            Type t = asm.GetType("BizDraw.ConfigShow.ChartShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Chart_Area_Start", MakeCpoint(asm, x1, y1));
            SetPropOrField(cfgObj, "Chart_Area_End", MakeCpoint(asm, x2, y2));
            SetPropOrField(cfgObj, "Y_Central", (ushort)((y1 + y2) / 2));
            SetPropOrField(cfgObj, "VD_Central", (ushort)2048);
            SetPropOrField(cfgObj, "Color", ExtractColor565(details));
            SetPropOrField(cfgObj, "MUL_Y", (ushort)256);
            SetPropOrField(cfgObj, "Move_Dir", (byte)1);
            SetPropOrField(cfgObj, "Dis_HOR", (byte)2);
            SetPropOrField(cfgObj, "Pixel_Scale", (byte)1);
        }
		        else if (kind == "Video")
        {
            SetField(rectObj, "_13Type", 129);
            Type t = asm.GetType("BizDraw.ConfigShow.VideoShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "VP_video", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            SetPropOrField(cfgObj, "ShowPosition", MakeCpoint(asm, x1, y1));
            SetPropOrField(cfgObj, "Width", (ushort)Math.Max(16, x2 - x1));
            SetPropOrField(cfgObj, "Height", (ushort)Math.Max(16, y2 - y1));
            ushort iclId = 42; byte fps = 23, vType = 1;
            foreach (var part in details.Split(','))
            {
                var kv = part.Trim().Split('=');
                if (kv.Length != 2) continue;
                string k = kv[0].Trim(), v = kv[1].Trim();
                if (k == "IclId" && ushort.TryParse(v, out var idV)) iclId = idV;
                if (k == "Fps" && byte.TryParse(v, out var fpsV)) fps = fpsV;
                if (k == "Loop" && byte.TryParse(v, out var lpV)) vType = lpV;
            }
            SetPropOrField(cfgObj, "FPS_video", fps);
            SetPropOrField(cfgObj, "Type", vType);
            SetPropOrField(cfgObj, "ICL_id", iclId);
            SetPropOrField(cfgObj, "WAE_id", (ushort)0);
        }
        else if (kind == "RtcClock")
        {
            SetField(rectObj, "_13Type", 109);
            Type t = asm.GetType("BizDraw.ConfigShow.RtcTextShow")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitShowBase(cfgObj, pageId, tag);
            SetPropOrField(cfgObj, "Var_Position", MakeCpoint(asm, x1, y1));
            SetPropOrField(cfgObj, "Color", ExtractColor565(details));
            SetPropOrField(cfgObj, "TextColor", "FFFF"); SetPropOrField(cfgObj, "Text_Color", "FFFF"); SetPropOrField(cfgObj, "FontSize", (byte)16);
            SetPropOrField(cfgObj, "String_Uint", "Y-M-D H:M:S");
        }
        else if (kind == "DataInput")
        {
            SetField(rectObj, "_13Type", 1);
            Type t = asm.GetType("BizDraw.ConfigInput.VarInput")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitInputBase(asm, cfgObj, pageId, tag, x1, y1, x2, y2);
            SetField(cfgObj, "ConstCode", (byte)254);
            SetField(cfgObj, "byt", new byte[48]);
            SetField(cfgObj, "_Tp_Code", (ushort)65024);
            SetPropOrField(cfgObj, "VarPoint", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            byte nInt = 4, nDot = 2; short kbPage = 9;
            foreach (var part in details.Split(',')) {
                var kv = part.Trim().Split('=');
                if (kv.Length != 2) continue;
                if (kv[0].Trim() == "Int" && byte.TryParse(kv[1].Trim(), out var vi)) nInt = vi;
                if (kv[0].Trim() == "Frac" && byte.TryParse(kv[1].Trim(), out var vf)) nDot = vf;
                if (kv[0].Trim() == "KbPage" && short.TryParse(kv[1].Trim(), out var kp)) kbPage = kp;
            }
            SetPropOrField(cfgObj, "Var_Type", (byte)0);
            SetPropOrField(cfgObj, "N_Int", nInt); SetPropOrField(cfgObj, "N_Dot", nDot);
            int kw0 = Math.Min(360, scrW - 40), kh0 = Math.Min(280, scrH - 40); int kx0 = (scrW - kw0) / 2, ky0 = (scrH - kh0) / 2; SetPropOrField(cfgObj, "InShowPoint", MakeCpoint(asm, kx0 + 24, ky0 - 50));
            SetPropOrField(cfgObj, "InShowColor", ExtractColor565(details));
            SetPropOrField(cfgObj, "Lib_Id", (byte)0); SetPropOrField(cfgObj, "Font_Hor", (byte)16);
            int kw = Math.Min(360, scrW - 40), kh = Math.Min(280, scrH - 40);
            int kx1 = (scrW - kw) / 2, ky1 = (scrH - kh) / 2;
            SetPropOrField(cfgObj, "KB_Source", (byte)1); SetPropOrField(cfgObj, "Hide_En", (byte)1); SetPropOrField(cfgObj, "Return_Set", (byte)1);
            SetPropOrField(cfgObj, "Pic_KB", kbPage);
            SetPropOrField(cfgObj, "Area_KB_Start", MakeCpoint(asm, kx1, ky1));
            SetPropOrField(cfgObj, "Area_KB_End", MakeCpoint(asm, kx1 + kw, ky1 + kh));
            SetPropOrField(cfgObj, "Area_KB_Positon", MakeCpoint(asm, kx1, ky1));
            int dx = (x1 + x2) / 2 - 24, dy = (y1 + y2) / 2 - 8;
            SetField(cfgObj, "_DisPosition", $"{dx},{dy}");
            SetField(cfgObj, "_Area_KB_SPositon", $"{kx1},{ky1}");
            SetField(cfgObj, "_Area_KB_EPositon", $"{kx1 + kw},{ky1 + kh}");
            SetField(cfgObj, "_Key_DisPosition", $"{kx1},{ky1}");
        }
        else if (kind == "KbKey")
        {
            SetField(rectObj, "_13Type", 6);
            Type t = asm.GetType("BizDraw.ConfigInput.KeyCodeReturn")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitInputBase(asm, cfgObj, pageId, tag, x1, y1, x2, y2);
            SetField(cfgObj, "_Tp_Code", (ushort)64773);
            SetPropOrField(cfgObj, "BaseTouch", true);
            SetPropOrField(cfgObj, "Var_Point", (ushort)0);
            SetField(cfgObj, "_VarStrPoint", "0000");
            ushort kc = 0;
            foreach (var part in details.Split(',')) {
                var kv = part.Trim().Split('=');
                if (kv.Length == 2 && kv[0].Trim() == "KeyCode") kc = Convert.ToUInt16(kv[1].Trim().Replace("0x", ""), 16);
            }
            SetPropOrField(cfgObj, "Key_Code", kc);
            SetField(cfgObj, "_KeyValue", kc.ToString("X4"));
        }
        else if (kind == "TouchPage")
{
            SetField(rectObj, "_13Type", 6);
            Type t = asm.GetType("BizDraw.ConfigInput.KeyCodeReturn")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitInputBase(asm, cfgObj, pageId, tag, x1, y1, x2, y2);
            SetField(cfgObj, "_Tp_Code", (ushort)64773);
            SetPropOrField(cfgObj, "BaseTouch", true);
            ushort target = ushort.TryParse(details.Replace("-> Page", "").Trim(), out var tp) ? tp : (ushort)0;
            SetPropOrField(cfgObj, "Pic_Next", (short)target);
        }
        else if (kind == "TouchKey")
        {
            SetField(rectObj, "_13Type", 7);
            Type t = asm.GetType("BizDraw.ConfigInput.KeyCodeReturn")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitInputBase(asm, cfgObj, pageId, tag, x1, y1, x2, y2);
            SetField(cfgObj, "_Tp_Code", (ushort)64773);
            SetPropOrField(cfgObj, "BaseTouch", false);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            ushort kc = ushort.TryParse(details.Replace("SetVal=", "").Trim(), out var k) ? k : (ushort)0;
            SetPropOrField(cfgObj, "Key_Code", kc);
            SetField(cfgObj, "_KeyValue", kc.ToString("X4"));
        }
        else if (kind == "TouchInc")
        {
            SetField(rectObj, "_13Type", 3);
            Type t = asm.GetType("BizDraw.ConfigInput.IncManager")!;
            cfgObj = Activator.CreateInstance(t)!;
            InitInputBase(asm, cfgObj, pageId, tag, x1, y1, x2, y2);
            SetField(cfgObj, "_Tp_Code", (ushort)64770);
            SetField(cfgObj, "bbt", new byte[32]);
            SetPropOrField(cfgObj, "DataLen", 2);
            SetPropOrField(cfgObj, "Var_Point", vp);
            SetField(cfgObj, "_VarStrPoint", vp.ToString("X4"));
            SetPropOrField(cfgObj, "Adj_Mode", (byte)(details.StartsWith("+") ? 1 : 0));
            SetPropOrField(cfgObj, "Adj_Step", (ushort)1);
            SetPropOrField(cfgObj, "V_Min", (short)0);
            ushort stepVal = 1; short minVal = 0, maxVal = 1000;
            var mRange = System.Text.RegularExpressions.Regex.Match(details, @"([+-]?\d+)\s*\[(-?\d+)\.\.(-?\d+)\]");
            if (mRange.Success)
            {
                var gs = mRange.Groups.OfType<System.Text.RegularExpressions.Group>().ToArray();
                if (int.TryParse(gs.ElementAt(1).Value, out var stParsed)) stepVal = (ushort)Math.Abs(stParsed);
                short.TryParse(gs.ElementAt(2).Value, out minVal);
                short.TryParse(gs.ElementAt(3).Value, out maxVal);
            }
            SetPropOrField(cfgObj, "Adj_Step", stepVal);
            SetPropOrField(cfgObj, "V_Min", minVal);
            SetPropOrField(cfgObj, "V_Max", maxVal);
            SetPropOrField(cfgObj, "Over_Limit", (byte)1);
            SetPropOrField(cfgObj, "OverLimit", (byte)1);
            SetPropOrField(cfgObj, "Return_Mode", (byte)1); SetPropOrField(cfgObj, "Key_Mode", (byte)1);
        }

        if (cfgObj == null) return null;
        SetField(rectObj, "configObject", cfgObj);
        return rectObj;
    }

    private static void InitShowBase(object cfg, ushort pageId, string name)
    {
        SetField(cfg, "_VarDescAddress", "FFFF");
        SetPropOrField(cfg, "Desc_Point", (ushort)65535);
        SetPropOrField(cfg, "Pic_Id", pageId);
        SetPropOrField(cfg, "Var_Name", name);
        SetPropOrField(cfg, "Sp_Mode", true);
        SetField(cfg, "Data", new byte[32]);
    }

    private static void InitInputBase(Assembly asm, object cfg, ushort pageId, string name, int x1, int y1, int x2, int y2)
    {
        SetField(cfg, "ConstByte", (byte)254);
        SetField(cfg, "_Touch_Area", $"{x1},{y1},{x2},{y2}");
        SetField(cfg, "tp_code", (ushort)65280);
        SetPropOrField(cfg, "Pic_Id", (short)pageId);
        SetPropOrField(cfg, "Var_Name", name);
        SetPropOrField(cfg, "AreaStart", MakeCpoint(asm, x1, y1));
        SetPropOrField(cfg, "AreaEnd", MakeCpoint(asm, x2, y2));
        SetPropOrField(cfg, "Pic_Next", (short)-1);
        SetPropOrField(cfg, "Pic_On", (short)-1);
    }

    private static object MakeCpoint(Assembly asm, int x, int y)
    {
        Type cpType = asm.GetType("BizDraw.ConfigInput.Cpoint")!;
        object cp = Activator.CreateInstance(cpType)!;
        SetField(cp, "X", (ushort)Math.Max(0, x));
        SetField(cp, "Y", (ushort)Math.Max(0, y));
        return cp;
    }

    private static object GetField(object obj, string name)
    {
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, AllInstance);
            if (f != null) return f.GetValue(obj)!;
        }
        throw new MissingFieldException(obj.GetType().FullName, name);
    }

    private static void SetField(object obj, string name, object val)
    {
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, AllInstance);
            if (f != null) { f.SetValue(obj, val); return; }
        }
    }

    private static void SetPropOrField(object obj, string name, object val)
    {
        var p = obj.GetType().GetProperty(name, AllInstance);
        if (p != null && p.CanWrite) { p.SetValue(obj, val); return; }
        SetField(obj, $"<{name}>k__BackingField", val);
        SetField(obj, name, val);
    }
}








