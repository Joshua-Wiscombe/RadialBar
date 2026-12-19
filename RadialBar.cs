// RadialBar: hold the middle mouse button to open a circular launcher at the cursor.
// Builds with the C# compiler that ships with Windows (see build.cmd). No dependencies.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RadialBar
{
    // ------------------------------------------------------------------ native
    static class Native
    {
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int CX, CY; public SIZE(int x, int y) { CX = x; CY = y; } }
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public int type; public InputUnion U; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight; public ushort biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr hMod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern short VkKeyScan(char ch);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr mon, int type, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern uint SearchPath(string path, string file, string ext, int len, StringBuilder buf, IntPtr filePart);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool altTab);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int size, ref BITMAP bm);
        [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr dc, IntPtr hbm, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint usage);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dstDc, ref POINT dst, ref SIZE size, IntPtr srcDc, ref POINT src, int key, ref BLENDFUNCTION blend, int flags);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [DllImport("winmm.dll")] public static extern bool PlaySound(IntPtr data, IntPtr hmod, uint flags);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, out bool value, uint winIni);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        public static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);
    }

    static class Logger
    {
        public static string PathName;
        static readonly object gate = new object();
        public static void Log(string msg)
        {
            if (PathName == null) return;
            try { lock (gate) File.AppendAllText(PathName, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n"); }
            catch { }
        }
    }

    // ------------------------------------------------------------------ reading the settings files
    // A small JSON reader. It also accepts // comments and a comma after the last entry, since these files are edited by hand.
    static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i);
            Skip(s, ref i);
            if (i < s.Length) throw Err(s, i, "unexpected text after the end");
            return v;
        }
        static Exception Err(string s, int i, string what)
        {
            int line = 1;
            for (int k = 0; k < i && k < s.Length; k++) if (s[k] == '\n') line++;
            return new Exception("line " + line + ": " + what);
        }
        static void Skip(string s, ref int i)
        {
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n' || ch == '\uFEFF') i++;
                else if (ch == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; }
                else break;
            }
        }
        static bool Word(string s, int i, string w) { return i + w.Length <= s.Length && string.CompareOrdinal(s, i, w, 0, w.Length) == 0; }
        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw Err(s, i, "the file ends too early");
            char ch = s[i];
            if (ch == '{')
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                i++;
                while (true)
                {
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    if (i >= s.Length || s[i] != '"') throw Err(s, i, "expected a name in quotes");
                    string key = Str(s, ref i);
                    Skip(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw Err(s, i, "expected : after \"" + key + "\"");
                    i++;
                    d[key] = Value(s, ref i);
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw Err(s, i, "expected , or } after \"" + key + "\"");
                }
            }
            if (ch == '[')
            {
                List<object> l = new List<object>();
                i++;
                while (true)
                {
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    l.Add(Value(s, ref i));
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw Err(s, i, "expected , or ] in a list");
                }
            }
            if (ch == '"') return Str(s, ref i);
            if (Word(s, i, "true")) { i += 4; return true; }
            if (Word(s, i, "false")) { i += 5; return false; }
            if (Word(s, i, "null")) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            double num;
            if (i == st || !double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out num)) throw Err(s, st, "unexpected character " + s[st]);
            return num;
        }
        static string Str(string s, ref int i)
        {
            int open = i++;
            StringBuilder b = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw Err(s, open, "a quote is never closed");
                char ch = s[i++];
                if (ch == '"') return b.ToString();
                if (ch != '\\') { b.Append(ch); continue; }
                if (i >= s.Length) throw Err(s, open, "a quote is never closed");
                ch = s[i++];
                if (ch == 'n') b.Append('\n');
                else if (ch == 't') b.Append('\t');
                else if (ch == 'r') b.Append('\r');
                else if (ch == 'b') b.Append('\b');
                else if (ch == 'f') b.Append('\f');
                else if (ch == 'u' && i + 4 <= s.Length) { b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; }
                else b.Append(ch);
            }
        }
        public static string Quote(string s)
        {
            StringBuilder b = new StringBuilder("\"");
            foreach (char ch in s ?? "")
            {
                if (ch == '"' || ch == '\\') b.Append('\\').Append(ch);
                else if (ch < ' ') b.Append("\\u" + ((int)ch).ToString("x4"));
                else b.Append(ch);
            }
            return b.Append('"').ToString();
        }
    }

    // ------------------------------------------------------------------ config
    class Step { public string Kind; public string Target; public string Args; public string Value; public int Ms; public bool ForceNew; }

    class Item
    {
        public string Label = "";
        public string IconSpec, GlyphSpec;
        public List<Step> Steps = new List<Step>();
        public List<Item> Outer = new List<Item>();
        public Bitmap Icon;     // app / file icon
        public bool Plate;      // dark icons get a light tile behind them so they stay visible
        public string Glyph;    // or a symbol drawn from an icon font
        public float Weight = 1f;   // how wide an outer option is next to its neighbours
        public float Shift;         // how far, in degrees, this item's outer options are turned round the ring
        public bool IsVolume;       // an outer option that is a volume slider
        public bool IsNowPlaying;   // shows what is playing instead of a fixed name
        public bool IsMute;         // a Mute item: reads "Unmute" while the sound is muted
        public bool IsOutputs;      // a placeholder that becomes one option for each connected sound output
        public string OutputId;     // an option that switches to this sound output
        public bool ShowsOutput;    // a main item that switches sound output: it is named after the output in use
        public string FirstTarget()
        {
            foreach (Step s in Steps) if (s.Kind == "open") return s.Target;
            return null;
        }
    }

    class Config
    {
        public int HoldMs = 70;
        public bool Instant = true;   // moving right after pressing opens the menu at once
        public int MovePx = 10;
        public double Scale = 1.0;
        public int ReactivateMs = 15000;   // how long a triple middle-click keeps RadialBar on inside an excluded app
        public Color Accent = Color.Empty;   // empty = clear glass highlight; set a colour to tint it
        public bool Sounds = true;
        public double Volume = 0.6;
        // How the glass looks and moves. 0.5 is the designed look; 0 is none of it and 1 is twice as much.
        public double Blur = 0.5, Tint = 0.5, Bend = 0.5, Light = 0.5, Liquid = 0.5;
        public double Opacity = 1.0;   // 0.3 to 1
        public double Speed = 1.0;     // how fast things move: 0.4 to 2.5
        public int Trigger = 1;        // the button that opens the menu: 1 middle, 2 back, 3 forward
        public int ToggleButton = 0;   // the button that switches RadialBar on and off: 0 the same one, 1 to 3 as above, -1 none
        public int ToggleClicks = 3;   // how many quick clicks of it: 2 or 3
        public bool UsesMedia, UsesVolume;

        public static string SettingsPath(string menuPath) { return Path.Combine(Path.GetDirectoryName(menuPath), "settings.json"); }
        public static string ButtonName(int b) { return b == 2 ? "back" : b == 3 ? "forward" : "middle"; }
        static int Button(string name, int def)
        {
            name = (name ?? "").Trim().ToLowerInvariant();
            return name == "middle" ? 1 : name == "back" || name == "x1" ? 2 : name == "forward" || name == "x2" ? 3 : def;
        }
        static double Unit(Dictionary<string, object> d, string k, double def, double lo, double hi) { return Math.Max(lo, Math.Min(hi, N(d, k, def))); }

        public Config Clone()
        {
            Config c = (Config)MemberwiseClone();
            c.Exclude = new HashSet<string>(Exclude, StringComparer.OrdinalIgnoreCase);
            return c;
        }

        // Everything the settings window can change (the items on the ring are not part of it).
        public void CopyTunablesFrom(Config o)
        {
            HoldMs = o.HoldMs; Instant = o.Instant; Scale = o.Scale; ReactivateMs = o.ReactivateMs; Sounds = o.Sounds; Volume = o.Volume;
            Blur = o.Blur; Tint = o.Tint; Bend = o.Bend; Light = o.Light; Liquid = o.Liquid; Opacity = o.Opacity; Speed = o.Speed;
            Trigger = o.Trigger; ToggleButton = o.ToggleButton; ToggleClicks = o.ToggleClicks;
            Exclude = new HashSet<string>(o.Exclude, StringComparer.OrdinalIgnoreCase);
        }

        // The settings window keeps its choices in settings.json, next to menu.json. Anything in it wins over menu.json.
        public static void SaveSettings(string menuPath, Config c)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            StringBuilder b = new StringBuilder("{\r\n");
            b.Append("  \"scale\": " + c.Scale.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"blur\": " + c.Blur.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"tint\": " + c.Tint.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"bend\": " + c.Bend.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"light\": " + c.Light.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"opacity\": " + c.Opacity.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"liquid\": " + c.Liquid.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"speed\": " + c.Speed.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"holdMs\": " + c.HoldMs + ",\r\n");
            b.Append("  \"instant\": " + (c.Instant ? "true" : "false") + ",\r\n");
            b.Append("  \"sounds\": " + (c.Sounds ? "true" : "false") + ",\r\n");
            b.Append("  \"volume\": " + c.Volume.ToString("0.###", inv) + ",\r\n");
            b.Append("  \"button\": \"" + ButtonName(c.Trigger) + "\",\r\n");
            b.Append("  \"toggleButton\": \"" + (c.ToggleButton < 0 ? "none" : c.ToggleButton == 0 ? "same" : ButtonName(c.ToggleButton)) + "\",\r\n");
            b.Append("  \"toggleClicks\": " + c.ToggleClicks + ",\r\n");
            b.Append("  \"reactivateSeconds\": " + (c.ReactivateMs / 1000) + ",\r\n");
            List<string> apps = new List<string>();
            foreach (string a in c.Exclude) apps.Add(Json.Quote(a));
            apps.Sort(StringComparer.OrdinalIgnoreCase);
            b.Append("  \"excludeApps\": [" + string.Join(", ", apps.ToArray()) + "]\r\n}\r\n");
            File.WriteAllText(SettingsPath(menuPath), b.ToString());
        }
        public HashSet<string> Exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<Item> Items = new List<Item>();

        static string S(Dictionary<string, object> d, string k)
        {
            object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;
        }
        static double N(Dictionary<string, object> d, string k, double def)
        {
            object v; if (!d.TryGetValue(k, out v) || v == null) return def;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; }
        }
        static bool B(Dictionary<string, object> d, string k)
        {
            object v; return d.TryGetValue(k, out v) && v is bool && (bool)v;
        }
        static IEnumerable List(Dictionary<string, object> d, string k)
        {
            object v; if (!d.TryGetValue(k, out v) || v == null || v is string) return new object[0];
            IEnumerable e = v as IEnumerable; return e ?? new object[0];
        }
        public static string NormApp(string name)
        {
            name = (name ?? "").Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            return name;
        }

        public static Config Load(string path)
        {
            string json = File.ReadAllText(path);
            Dictionary<string, object> root = Json.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new Exception("menu.json must start with { and end with }");
            string extra = SettingsPath(path);
            if (File.Exists(extra))
            {
                try
                {
                    Dictionary<string, object> over = Json.Parse(File.ReadAllText(extra)) as Dictionary<string, object>;
                    if (over != null) foreach (KeyValuePair<string, object> kv in over) if (kv.Key != "items") root[kv.Key] = kv.Value;
                }
                catch (Exception ex) { Logger.Log("settings.json was not used: " + ex.Message); }
            }
            Config c = new Config();
            c.Blur = Unit(root, "blur", 0.5, 0, 1); c.Tint = Unit(root, "tint", 0.5, 0, 1); c.Bend = Unit(root, "bend", 0.5, 0, 1);
            c.Light = Unit(root, "light", 0.5, 0, 1); c.Liquid = Unit(root, "liquid", 0.5, 0, 1);
            c.Opacity = Unit(root, "opacity", 1, 0.3, 1); c.Speed = Unit(root, "speed", 1, 0.4, 2.5);
            c.Trigger = Button(S(root, "button"), 1);
            string tb = (S(root, "toggleButton") ?? "same").Trim().ToLowerInvariant();
            c.ToggleButton = tb == "none" || tb == "never" || tb == "off" ? -1 : Button(tb, 0);
            if (c.ToggleButton == c.Trigger) c.ToggleButton = 0;
            c.ToggleClicks = (int)N(root, "toggleClicks", 3) == 2 ? 2 : 3;
            c.HoldMs = Math.Max(0, Math.Min(1500, (int)N(root, "holdMs", 70)));
            object iv;
            if (root.TryGetValue("instant", out iv) && iv is bool) c.Instant = (bool)iv;
            c.MovePx = Math.Max(2, Math.Min(60, (int)N(root, "moveTolerancePx", 10)));
            c.Scale = Math.Max(0.5, Math.Min(2.5, N(root, "scale", 1.0)));
            c.ReactivateMs = (int)(Math.Max(1, Math.Min(600, N(root, "reactivateSeconds", 15))) * 1000);
            object sv;
            if (root.TryGetValue("sounds", out sv) && sv is bool) c.Sounds = (bool)sv;
            c.Volume = Math.Max(0, Math.Min(1, N(root, "volume", 0.6)));
            string accent = S(root, "accent");
            if (!string.IsNullOrEmpty(accent)) { try { c.Accent = ColorTranslator.FromHtml(accent); } catch { } }
            foreach (object o in List(root, "excludeApps")) { string n = NormApp(Convert.ToString(o)); if (n.Length > 0) c.Exclude.Add(n); }
            foreach (object o in List(root, "items"))
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                Item it = ParseItem(d);
                foreach (object oo in List(d, "outer"))
                {
                    Dictionary<string, object> od = oo as Dictionary<string, object>;
                    if (od == null) continue;
                    Item sub = ParseItem(od);
                    if (sub.IsOutputs)
                    {
                        // A size on the list of sound outputs is the size of each output in it.
                        int at = it.Outer.Count;
                        AudioSwitch.AddOutputs(it.Outer, it);
                        if (od.ContainsKey("size")) for (int k = at; k < it.Outer.Count; k++) it.Outer[k].Weight = sub.Weight;
                    }
                    else it.Outer.Add(sub);
                }
                c.Items.Add(it);
            }
            if (c.Items.Count > 12) c.Items.RemoveRange(12, c.Items.Count - 12);
            foreach (Item it in c.Items)
            {
                ResolveVisual(it, null);
                foreach (Item o in it.Outer) ResolveVisual(o, it.FirstTarget());
            }
            foreach (Item it in c.Items)
            {
                if (it.IsNowPlaying) c.UsesMedia = true;
                if (it.IsMute || it.ShowsOutput) c.UsesVolume = true;
                foreach (Item o in it.Outer) { if (o.IsNowPlaying) c.UsesMedia = true; if (o.IsVolume || o.IsMute || o.OutputId != null) c.UsesVolume = true; }
            }
            return c;
        }

        static Item ParseItem(Dictionary<string, object> d)
        {
            Item it = new Item();
            it.Label = S(d, "label") ?? "";
            it.IconSpec = S(d, "icon");
            it.GlyphSpec = S(d, "glyph");
            bool any = false;
            foreach (object o in List(d, "steps"))
            {
                Dictionary<string, object> sd = o as Dictionary<string, object>;
                if (sd != null) { AddSteps(it.Steps, sd); any = true; }
            }
            if (!any) AddSteps(it.Steps, d);
            if (it.Steps.Count == 1 && it.Steps[0].Kind == "keys" && string.Equals((it.Steps[0].Value ?? "").Trim(), "mute", StringComparison.OrdinalIgnoreCase)
                && string.Equals(it.Label.Trim(), "Mute", StringComparison.OrdinalIgnoreCase)) it.IsMute = true;
            if (B(d, "outputs")) it.IsOutputs = true;
            if (it.Steps.Count > 0 && it.Steps[0].Kind == "audio") it.ShowsOutput = true;
            if (B(d, "volume")) { it.IsVolume = true; it.Weight = 2f; if (string.IsNullOrEmpty(it.GlyphSpec)) it.GlyphSpec = "volume"; }
            if (B(d, "nowPlaying")) { it.IsNowPlaying = true; it.Weight = 1.4f; }
            it.Shift = (float)Math.Max(-90, Math.Min(90, N(d, "shift", 0)));
            double size = N(d, "size", 0);
            if (size > 0) it.Weight = (float)Math.Max(0.6, Math.Min(4, size));
            return it;
        }

        static void AddSteps(List<Step> list, Dictionary<string, object> d)
        {
            // The video downloader is built in now. A menu that still points at the old helper script gets the window too.
            if (d.ContainsKey("download") || S(d, "open").EndsWith("download-video.cmd", StringComparison.OrdinalIgnoreCase)) { list.Add(new Step { Kind = "download" }); return; }
            if (d.ContainsKey("open")) list.Add(new Step { Kind = "open", Target = S(d, "open"), Args = S(d, "args"), ForceNew = B(d, "new") });
            if (d.ContainsKey("keys")) list.Add(new Step { Kind = "keys", Value = S(d, "keys") });
            if (d.ContainsKey("text")) list.Add(new Step { Kind = "text", Value = S(d, "text") });
            if (d.ContainsKey("wait")) list.Add(new Step { Kind = "wait", Ms = (int)N(d, "wait", 0) });
            if (d.ContainsKey("screenshot")) list.Add(new Step { Kind = "screenshot", Value = S(d, "screenshot") });
            if (d.ContainsKey("audio"))
            {
                // One name switches to that sound output; several names switch to the next one in the list.
                List<string> names = new List<string>();
                if (d["audio"] is string) names.Add((string)d["audio"]);
                else foreach (object o in List(d, "audio")) names.Add(Convert.ToString(o));
                list.Add(new Step { Kind = "audio", Value = string.Join("|", names.ToArray()) });
            }
        }

        static bool IsUrl(string s) { return s != null && s.IndexOf("://", StringComparison.Ordinal) > 0; }

        static void ResolveVisual(Item it, string parentTarget)
        {
            if (!string.IsNullOrEmpty(it.IconSpec)) { it.Icon = Icons.Load(it.IconSpec); if (it.Icon != null) { it.Plate = Icons.IsDark(it.Icon); return; } }
            if (!string.IsNullOrEmpty(it.GlyphSpec)) { it.Glyph = Glyphs.Resolve(it.GlyphSpec); return; }
            if (it.Steps.Count == 0) return;
            Step first = it.Steps[0];
            if (first.Kind == "open")
            {
                string t = first.Target ?? "";
                if (IsUrl(t)) { it.Glyph = Glyphs.Resolve("globe"); return; }
                if (parentTarget != null && string.Equals(t, parentTarget, StringComparison.OrdinalIgnoreCase))
                {
                    it.Glyph = Glyphs.Resolve(IsUrl(first.Args) ? "globe" : "window");
                    return;
                }
                it.Icon = Icons.Load(t);
                if (it.Icon == null) it.Glyph = Glyphs.Resolve("window");
                else it.Plate = Icons.IsDark(it.Icon);
            }
            else it.Glyph = Glyphs.Resolve(first.Kind == "audio" ? "volume" : first.Kind == "download" ? "download" : "keyboard");
        }
    }

    static class Glyphs
    {
        static readonly Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) {
            {"plus",0xE710},{"globe",0xE774},{"folder",0xE8B7},{"download",0xE896},{"video",0xE714},{"camera",0xE722},
            {"keyboard",0xE765},{"window",0xE8A7},{"search",0xE721},{"play",0xE768},{"pause",0xE769},{"next",0xE893},
            {"prev",0xE892},{"mute",0xE74F},{"volume",0xE767},{"message",0xE8BD},{"copy",0xE8C8},{"paste",0xE77F},
            {"settings",0xE713},{"desktop",0xE7F4},{"mail",0xE715},{"page",0xE7C3},{"taskview",0xE7C4},{"cut",0xE8C6},
            {"lock",0xE72E},{"star",0xE734},{"link",0xE71B},{"delete",0xE74D},{"refresh",0xE72C},{"library",0xE8F1},
            {"terminal",0xE756},{"headphones",0xE7F6},{"speaker",0xE7F5},{"monitor",0xE7F4},{"circle",0xEA3A},{"pen",0xE70F},{"crop",0xE7A8},{"code",0xE943},{"photo",0xE91B},{"close",0xE711},{"home",0xE80F},{"send",0xE724}
        };
        public static List<string> Names() { return new List<string>(map.Keys); }
        public static string Resolve(string spec)
        {
            int code;
            if (map.TryGetValue(spec, out code)) return char.ConvertFromUtf32(code);
            if (spec.Length == 4 && int.TryParse(spec, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) return char.ConvertFromUtf32(code);
            return spec;
        }
        public static bool IsIconFont(string g) { return g.Length == 1 && g[0] >= 0xE000 && g[0] <= 0xF8FF; }
    }

    static class Icons
    {
        public static string ResolvePath(string spec)
        {
            string p = Environment.ExpandEnvironmentVariables(spec ?? "").Trim();
            if (p.Length == 0) return p;
            if (p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || p.IndexOf("://", StringComparison.Ordinal) > 0) return p;
            try
            {
                if (Path.IsPathRooted(p)) return p;
                StringBuilder sb = new StringBuilder(520);
                if (Native.SearchPath(null, p, p.IndexOf('.') < 0 ? ".exe" : null, sb.Capacity, sb, IntPtr.Zero) > 0) return sb.ToString();
            }
            catch { }
            return p;
        }

        public static Bitmap Load(string spec)
        {
            try
            {
                string p = ResolvePath(spec);
                if (p.Length == 0 || p.IndexOf("://", StringComparison.Ordinal) > 0) return null;
                string ext = "";
                try { ext = Path.GetExtension(p).ToLowerInvariant(); } catch { }
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                {
                    using (Bitmap src = new Bitmap(p)) return new Bitmap(src);
                }
                Guid iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
                Native.IShellItemImageFactory f;
                if (Native.SHCreateItemFromParsingName(p, IntPtr.Zero, ref iid, out f) != 0 || f == null) return null;
                IntPtr hbm;
                int hr = f.GetImage(new Native.SIZE(64, 64), 0x4, out hbm);   // icon only
                Marshal.ReleaseComObject(f);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                try { return FromHBitmap(hbm); } finally { Native.DeleteObject(hbm); }
            }
            catch (Exception ex) { Logger.Log("icon failed for " + spec + ": " + ex.Message); return null; }
        }

        // True when the visible part of an icon is nearly black, which would vanish on the dark menu.
        public static bool IsDark(Bitmap b)
        {
            try
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] px = new byte[d.Stride * b.Height];
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
                double lum = 0, weight = 0;
                int solid = 0;
                for (int i = 0; i + 3 < px.Length; i += 4)
                {
                    double a = px[i + 3] / 255.0;
                    if (a < 0.1) continue;
                    if (a > 0.5) solid++;
                    lum += a * (0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2]);
                    weight += a;
                }
                // An icon that fills most of its square is a badge of its own (a black disc with a silver mark, say):
                // it already stands out, and a white tile behind it would spoil it.
                if (solid > 0.62 * (px.Length / 4)) return false;
                return weight > 0 && lum / weight < 48;
            }
            catch { return false; }
        }

        static Bitmap FromHBitmap(IntPtr hbm)
        {
            Native.BITMAP bm = new Native.BITMAP();
            Native.GetObject(hbm, Marshal.SizeOf(typeof(Native.BITMAP)), ref bm);
            int w = bm.bmWidth, h = bm.bmHeight;
            Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER();
            bi.biSize = 40; bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            byte[] px = new byte[w * h * 4];
            IntPtr dc = Native.GetDC(IntPtr.Zero);
            Native.GetDIBits(dc, hbm, 0, (uint)h, px, ref bi, 0);
            Native.ReleaseDC(IntPtr.Zero, dc);
            bool anyAlpha = false;
            for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { anyAlpha = true; break; }
            if (!anyAlpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(px, 0, d.Scan0, px.Length);
            b.UnlockBits(d);
            return b;
        }
    }

    // ------------------------------------------------------------------ drawing + hit testing
    // A critically damped spring: it glides to its target with no overshoot and can be re-aimed mid-flight.
    struct Spring
    {
        public float X, V;
        public void Step(float target, float response, float dt)
        {
            if (response <= 0.001f) { X = target; V = 0; return; }
            float w = 6.2832f / response, c1 = X - target, c2 = V + w * c1, e = (float)Math.Exp(-w * dt);
            X = target + (c1 + c2 * dt) * e;
            V = (c2 - w * (c1 + c2 * dt)) * e;
        }
        public bool Settled(float target, float eps) { return Math.Abs(X - target) < eps && Math.Abs(V) < eps * 10; }

        // A looser spring that overshoots a little and wobbles to rest, the way liquid does.
        // damping 1 = no wobble at all; lower = more.
        public void Bounce(float target, float response, float damping, float dt)
        {
            if (response <= 0.001f) { X = target; V = 0; return; }
            float w = 6.2832f / response;
            int n = Math.Max(1, (int)Math.Ceiling(dt / 0.002f));
            float h = dt / n;
            for (int i = 0; i < n; i++) { V += (-w * w * (X - target) - 2 * damping * w * V) * h; X += V * h; }
        }
    }

    // Everything that moves. Owned by the drawing thread.
    class Anim
    {
        public Spring Open, LensAngle, LensAlpha, LensPop, PushX, PushY, CenterHot, SelX, SelY, SubX, SubY;
        public float Vol = -1f;   // the system volume to show on a slider, 0 to 1
        public float PointerDX, PointerDY, S = 1f;   // where the pointer is from the middle, and the screen scale
        public Spring[] Item, Fan;
        public Spring[][] Sub;
        public bool Closing, Selected, HasPointer, RestSettled;
        public float PointerAngle;
        int lastHover = -1, lastSub = -1;

        // How big the whole menu is drawn right now: it grows in on opening, and on closing it
        // swells slightly after a pick or shrinks away after a cancel.
        public float Scale()
        {
            float open = Math.Max(0f, Math.Min(1.1f, Open.X));
            return Closing ? (Selected ? 1f + 0.05f * (1 - open) : 1f - 0.10f * (1 - open)) : 0.80f + 0.20f * open;
        }

        public Anim(Config c)
        {
            int n = c.Items.Count;
            Item = new Spring[n]; Fan = new Spring[n]; Sub = new Spring[n][];
            for (int i = 0; i < n; i++) Sub[i] = new Spring[c.Items[i].Outer.Count];
            LensPop.X = 1f;
        }

        // Moves everything one frame toward where the pointer says it should be. Returns true once nothing is moving.
        public bool Step(Config c, int hover, int sub, bool closing, float dt, bool snap)
        {
            float k = snap ? 0f : (float)(1.0 / c.Speed);
            float liq = (float)(c.Liquid * 2);
            float tOpen = closing ? 0f : 1f;
            Open.Step(tOpen, (closing ? 0.12f : 0.17f) * k, dt);
            bool openSettled = Open.Settled(tOpen, 0.002f), settled = true;

            // The middle bubble stays where it is, but the pointer pushes its edge outward like a finger in a
            // drop of water: fully while the pointer is inside it, slightly once the pointer is out on the ring.
            float tx = 0, ty = 0, thot = 0;
            float pd = (float)Math.Sqrt(PointerDX * PointerDX + PointerDY * PointerDY);
            if (pd > 0.5f)
            {
                float m = hover < 0 ? Math.Min(1f, pd / (30f * S)) * 0.22f * liq : 0.09f * liq;
                tx = PointerDX / pd * m; ty = PointerDY / pd * m;
                if (hover < 0 && pd > 3f * S && !closing) thot = 1;
            }
            PushX.Bounce(tx, 0.34f * k, 0.42f, dt); PushY.Bounce(ty, 0.34f * k, 0.42f, dt);
            CenterHot.Bounce(thot, 0.30f * k, 0.48f, dt);   // it swells with a small wobble rather than just growing
            settled &= PushX.Settled(tx, 0.002f) && PushY.Settled(ty, 0.002f) && CenterHot.Settled(thot, 0.003f);

            // The same for whatever is selected: the highlight on the ring, and the outer option you are on.
            float sx = 0, sy = 0, ux = 0, uy = 0;
            if (hover >= 0 && hover < c.Items.Count && !closing)
            {
                double ia = (-90 + hover * 360.0 / c.Items.Count) * Math.PI / 180;
                float ir = (Renderer.RI0 + Renderer.RI1) / 2 * S;
                float dx = PointerDX - (float)Math.Cos(ia) * ir, dy = PointerDY - (float)Math.Sin(ia) * ir;
                float dd = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dd > 0.5f) { float m = Math.Min(1f, dd / (42f * S)) * 0.12f * liq; sx = dx / dd * m; sy = dy / dd * m; }
                if (sub >= 0 && sub < c.Items[hover].Outer.Count)
                {
                    float a0, a1;
                    Renderer.Span(c, hover, sub, out a0, out a1);
                    double oa = (a0 + a1) / 2 * Math.PI / 180;
                    float or = (Renderer.RO0 + Renderer.RO1) / 2 * S;
                    dx = PointerDX - (float)Math.Cos(oa) * or; dy = PointerDY - (float)Math.Sin(oa) * or;
                    dd = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dd > 0.5f) { float m = Math.Min(1f, dd / (44f * S)) * 0.10f * liq; ux = dx / dd * m; uy = dy / dd * m; }
                }
            }
            SelX.Bounce(sx, 0.34f * k, 0.42f, dt); SelY.Bounce(sy, 0.34f * k, 0.42f, dt);
            SubX.Bounce(ux, 0.34f * k, 0.42f, dt); SubY.Bounce(uy, 0.34f * k, 0.42f, dt);
            settled &= SelX.Settled(sx, 0.002f) && SelY.Settled(sy, 0.002f) && SubX.Settled(ux, 0.002f) && SubY.Settled(uy, 0.002f);

            bool reached = hover != lastHover || sub != lastSub;
            int n = c.Items.Count;
            float step = 360f / n;
            if (hover >= 0 && hover < n)
            {
                float target = -90 + hover * step;
                if (LensAlpha.X < 0.05f) { LensAngle.X = target; LensAngle.V = 0; }
                else
                {
                    target += 360f * (float)Math.Round((LensAngle.X - target) / 360f);   // take the short way round
                    LensAngle.Step(target, 0.15f * k, dt);
                    settled &= LensAngle.Settled(target, 0.05f);
                }
                if (reached && !snap) { LensPop.X = 0.55f; LensPop.V = 0; }   // the highlight re-inflates on each new item
            }
            lastHover = hover; lastSub = sub;
            LensPop.Bounce(1f, 0.26f * k, 0.5f, dt);
            settled &= LensPop.Settled(1f, 0.004f);
            float tLens = hover >= 0 ? (sub >= 0 ? 0.45f : 1f) : 0f;
            LensAlpha.Step(tLens, 0.11f * k, dt);
            settled &= LensAlpha.Settled(tLens, 0.003f);
            for (int i = 0; i < n; i++)
            {
                float ti = i == hover ? (sub >= 0 ? 0.35f : 1f) : 0f, tf = i == hover ? 1f : 0f;
                Item[i].Bounce(ti, 0.22f * k, 0.62f, dt);
                if (tf > 0) Fan[i].Bounce(tf, 0.24f * k, 0.66f, dt); else Fan[i].Step(tf, 0.14f * k, dt);
                settled &= Item[i].Settled(ti, 0.003f) && Fan[i].Settled(tf, 0.003f);
                for (int j = 0; j < Sub[i].Length; j++)
                {
                    float ts = i == hover && j == sub ? 1f : 0f;
                    Sub[i][j].Step(ts, 0.11f * k, dt);
                    settled &= Sub[i][j].Settled(ts, 0.003f);
                }
            }
            RestSettled = settled;
            return settled && openSettled;
        }
    }

    static class Renderer
    {
        // All sizes are in pixels at 100% scaling.
        public const float R0 = 30;      // dead zone: let go here to cancel
        public const float RI0 = 40;     // inner ring
        public const float RI1 = 138;
        public const float RO0 = 147;    // outer ring
        public const float RO1 = 234;
        public const float PAD = 16;
        public static readonly object IconGate = new object();   // app icons are shared by the menu and the settings preview
        public const float MINSUB = 25;  // the angle an ordinary outer option gets, in degrees

        public static int SizeFor(float s) { return ((int)Math.Ceiling(2 * (RO1 + PAD) * s) + 3) / 4 * 4; }

        static float Mod(float a, float m) { a %= m; return a < 0 ? a + m : a; }
        public static float Norm(float a) { a = Mod(a + 180, 360) - 180; return a; }
        static float Units(Item it) { float u = 0; foreach (Item o in it.Outer) u += o.Weight; return u; }
        public static float Fan(Config c, int i)
        {
            return Math.Min(360f, Math.Max(360f / c.Items.Count, Units(c.Items[i]) * MINSUB));
        }
        // The slice of the fan that outer option j of item i takes up, in degrees.
        public static void Span(Config c, int i, int j, out float a0, out float a1)
        {
            Item it = c.Items[i];
            float fan = Fan(c, i), units = Units(it), at = -90 + i * 360f / c.Items.Count - fan / 2 + it.Shift;
            a0 = at; a1 = at;
            for (int k = 0; k <= j && k < it.Outer.Count; k++) { a0 = at; at += fan * it.Outer[k].Weight / units; a1 = at; }
        }
        // Which end of a slice counts as "more" for a slider: the end that is higher on the screen, or further right.
        public static float LouderSign(float a0, float a1)
        {
            double s0 = Math.Sin(a0 * Math.PI / 180), s1 = Math.Sin(a1 * Math.PI / 180);
            if (Math.Abs(s0 - s1) > 0.05) return s1 < s0 ? 1f : -1f;
            return Math.Cos(a1 * Math.PI / 180) > Math.Cos(a0 * Math.PI / 180) ? 1f : -1f;
        }
        static int SubIndex(float rel, float fan, Item it)
        {
            float units = Units(it), at = -fan / 2;
            for (int j = 0; j < it.Outer.Count; j++) { at += fan * it.Outer[j].Weight / units; if (rel < at) return j; }
            return it.Outer.Count - 1;
        }

        // Pushes a shape's edge outward on the side facing (pushX, pushY) and draws it in slightly elsewhere,
        // the way a drop of liquid gives when it is nudged. Returns the shape to draw (the one passed in is used up).
        public static GraphicsPath Liquify(GraphicsPath src, float cx, float cy, float pushX, float pushY)
        {
            float push = (float)Math.Sqrt(pushX * pushX + pushY * pushY);
            if (push < 0.003f || src.PointCount < 3) return src;
            src.Flatten(null, 0.2f);
            PointF[] pts = src.PathPoints;
            double dir = Math.Atan2(pushY, pushX);
            for (int i = 0; i < pts.Length; i++)
            {
                float dx = pts[i].X - cx, dy = pts[i].Y - cy;
                float lobe = 0.5f + 0.5f * (float)Math.Cos(Math.Atan2(dy, dx) - dir);
                float k = 1f + push * (lobe * lobe - 0.22f);
                pts[i] = new PointF(cx + dx * k, cy + dy * k);
            }
            GraphicsPath p = new GraphicsPath();
            p.AddPolygon(pts);
            src.Dispose();
            return p;
        }

        public static void Hit(Config c, float s, float dx, float dy, ref int hover, ref int sub)
        {
            int n = c.Items.Count;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (n == 0 || dist < R0 * s) { hover = -1; sub = -1; return; }
            float ang = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
            float step = 360f / n;
            bool far = dist > (RI1 + 4) * s;
            // While you are out in the outer ring, the open fan keeps the pointer even where it overlaps its neighbours.
            if (far && hover >= 0 && hover < n && c.Items[hover].Outer.Count > 0)
            {
                float rel = Norm(ang - (-90 + hover * step) - c.Items[hover].Shift);
                float fan = Fan(c, hover);
                if (Math.Abs(rel) <= fan / 2) { sub = SubIndex(rel, fan, c.Items[hover]); return; }
            }
            int idx = (int)(Mod(ang + 90 + step / 2, 360) / step);
            if (idx >= n) idx = n - 1;
            hover = idx; sub = -1;
            if (far && c.Items[idx].Outer.Count > 0)
                sub = SubIndex(Norm(ang - (-90 + idx * step) - c.Items[idx].Shift), Fan(c, idx), c.Items[idx]);
        }

        public static GraphicsPath Annulus(float c, float r0, float r1)
        {
            GraphicsPath p = new GraphicsPath(FillMode.Alternate);
            p.AddEllipse(c - r1, c - r1, 2 * r1, 2 * r1);
            if (r0 > 0) p.AddEllipse(c - r0, c - r0, 2 * r0, 2 * r0);
            return p;
        }

        static void CornerArc(GraphicsPath p, float c, float radius, float angleDeg, float cr, float start, float sweep)
        {
            double a = angleDeg * Math.PI / 180;
            float x = c + (float)Math.Cos(a) * radius, y = c + (float)Math.Sin(a) * radius;
            p.AddArc(x - cr, y - cr, 2 * cr, 2 * cr, start, sweep);
        }

        // A slice of a ring with soft corners: the shape of the selection lens and of each outer option.
        public static GraphicsPath RoundedSector(float c, float r0, float r1, float a0, float a1, float halfGap, float cr)
        {
            float sweep = a1 - a0;
            if (sweep >= 359.9f) return Annulus(c, r0, r1);
            cr = Math.Min(cr, (r1 - r0) / 2 - 0.5f);
            if (cr < 0.75f) cr = 0.75f;
            float d0 = 0, d1 = 0;
            for (int tries = 0; tries < 14; tries++)
            {
                double s0 = (cr + halfGap) / (r0 + cr), s1 = (cr + halfGap) / Math.Max(1f, r1 - cr);
                d0 = (float)(Math.Asin(Math.Min(1, s0)) * 180 / Math.PI);
                d1 = (float)(Math.Asin(Math.Min(1, s1)) * 180 / Math.PI);
                if (2 * d0 < sweep * 0.92f && 2 * d1 < sweep * 0.92f) break;
                cr *= 0.8f;
            }
            GraphicsPath p = new GraphicsPath();
            p.AddArc(c - r1, c - r1, 2 * r1, 2 * r1, a0 + d1, sweep - 2 * d1);
            CornerArc(p, c, r1 - cr, a1 - d1, cr, a1 - d1, 90 + d1);
            CornerArc(p, c, r0 + cr, a1 - d0, cr, a1 + 90, 90 - d0);
            p.AddArc(c - r0, c - r0, 2 * r0, 2 * r0, a1 - d0, -(sweep - 2 * d0));
            CornerArc(p, c, r0 + cr, a0 + d0, cr, a0 + d0 + 180, 90 - d0);
            CornerArc(p, c, r1 - cr, a0 + d1, cr, a0 - 90, 90 + d1);
            p.CloseFigure();
            return p;
        }

        static uint Mix(uint a, uint b, uint f)
        {
            uint g = 256 - f;
            uint rb = (((a & 0x00FF00FFu) * g + (b & 0x00FF00FFu) * f) >> 8) & 0x00FF00FFu;
            uint ag = (((a >> 8) & 0x00FF00FFu) * g + ((b >> 8) & 0x00FF00FFu) * f) & 0xFF00FF00u;
            return rb | ag;
        }

        // Copies one square frame into another, zoomed about its centre, smoothly, using every processor core.
        // This is what makes the open and close zoom cheap: the system's own picture scaling took 20 ms a frame.
        public static unsafe void ScaleBlit(IntPtr src, IntPtr dst, int n, float k)
        {
            float c = n / 2f;
            long step = (long)(65536f / k);
            long start = (long)(((0.5f - c) / k + c - 0.5f) * 65536f);
            System.Threading.Tasks.Parallel.For(0, n, delegate(int y)
            {
                uint* d = (uint*)((byte*)dst + (long)y * n * 4);
                long v = start + y * step;
                int y0 = (int)(v >> 16);
                if (v < 0 || y0 >= n - 1) { for (int x = 0; x < n; x++) d[x] = 0; return; }
                uint fy = (uint)((v >> 8) & 0xFF);
                uint* p = (uint*)((byte*)src + (long)y0 * n * 4);
                uint* q = p + n;
                long u = start;
                for (int x = 0; x < n; x++, u += step)
                {
                    int x0 = (int)(u >> 16);
                    if (u < 0 || x0 >= n - 1) { d[x] = 0; continue; }
                    uint a = p[x0], b = p[x0 + 1], e = q[x0], f = q[x0 + 1];
                    if ((a | b | e | f) == 0) { d[x] = 0; continue; }
                    uint fx = (uint)((u >> 8) & 0xFF);
                    d[x] = Mix(Mix(a, b, fx), Mix(e, f, fx), fy);
                }
            });
        }

        public static Font MakeFont(string family, float px, string fallback)
        {
            Font f = new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel);
            if (fallback != null && !string.Equals(f.Name, family, StringComparison.OrdinalIgnoreCase))
            {
                f.Dispose();
                f = new Font(fallback, px, FontStyle.Regular, GraphicsUnit.Pixel);
            }
            return f;
        }

        // True when Windows is set to show no animations: then everything snaps instead of gliding.
        public static bool ReduceMotion()
        {
            try { bool on; return Native.SystemParametersInfo(0x1042, 0, out on, 0) && !on; }
            catch { return false; }
        }

        public static Bitmap Capture(int left, int top, int size)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(left, top, 0, 0, new Size(size, size));
            return b;
        }

        public static void BoxBlur(float[] a, int w, int h, int rad)
        {
            float[] t = new float[a.Length];
            float inv = 1f / (2 * rad + 1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0;
                    for (int k = -rad; k <= rad; k++) { int xx = x + k; if (xx < 0) xx = 0; else if (xx >= w) xx = w - 1; sum += a[y * w + xx]; }
                    t[y * w + x] = sum * inv;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0;
                    for (int k = -rad; k <= rad; k++) { int yy = y + k; if (yy < 0) yy = 0; else if (yy >= h) yy = h - 1; sum += t[yy * w + x]; }
                    a[y * w + x] = sum * inv;
                }
        }

        // A small pill shown next to the pointer for a moment.
        public static Bitmap Toast(Config cfg, float s, string text)
        {
            using (Font f = MakeFont("Segoe UI Semibold", 12.5f * s, "Segoe UI"))
            {
                SizeF sz;
                using (Bitmap probe = new Bitmap(1, 1))
                using (Graphics g0 = Graphics.FromImage(probe)) sz = g0.MeasureString(text, f);
                int h = (int)Math.Ceiling(34 * s), w = (int)Math.Ceiling(sz.Width + 46 * s);
                Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                using (GraphicsPath pill = new GraphicsPath())
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(238, 30, 30, 34)))
                using (SolidBrush dot = new SolidBrush(cfg.Accent.IsEmpty ? Color.FromArgb(255, 120, 220, 150) : Color.FromArgb(255, cfg.Accent)))
                using (SolidBrush white = new SolidBrush(Color.FromArgb(240, 240, 244)))
                using (Pen border = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, s)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float d = h - 2;
                    pill.AddArc(1, 1, d, d, 90, 180);
                    pill.AddArc(w - 1 - d, 1, d, d, 270, 180);
                    pill.CloseFigure();
                    g.FillPath(bg, pill);
                    g.DrawPath(border, pill);
                    float r = 4.5f * s;
                    g.FillEllipse(dot, 16 * s - r, h / 2f - r, 2 * r, 2 * r);
                    g.DrawString(text, f, white, 27 * s, (h - f.GetHeight(g)) / 2f - 0.5f * s);
                }
                return bmp;
            }
        }
    }

    // One opening of the menu: the glass made from what is behind it, and how to draw a frame.
    sealed class GlassSession : IDisposable
    {
        readonly Config cfg;
        readonly float s, c;
        readonly int n;
        Bitmap glass, baseLayer;
        TextureBrush tex;
        readonly Font label, glyphBig, glyphSmall, symBig, symSmall, bigText;
        readonly Item live = new Item();
        readonly string glyphPlay = Glyphs.Resolve("play"), glyphPause = Glyphs.Resolve("pause"), glyphMute = Glyphs.Resolve("mute"), glyphSound = Glyphs.Resolve("volume");

        // A Mute item says what a press will do right now: "Unmute" while the sound is muted.
        Item MuteLook()
        {
            bool muted = AudioSwitch.Muted == 1;
            live.Label = muted ? "Unmute" : "Mute";
            live.Glyph = muted ? glyphSound : glyphMute;
            live.Icon = null; live.Plate = false;
            return live;
        }
        // An option for a sound output shows a tick while that output is the one in use.
        readonly string glyphTick = char.ConvertFromUtf32(0xE73E);
        Item OutputLook(Item it)
        {
            if (it.OutputId == null || it.OutputId != AudioSwitch.DefaultId) return it;
            live.Label = it.Label; live.Glyph = glyphTick; live.Icon = null; live.Plate = false;
            return live;
        }
        float skewIcon, skewLabel;   // how far the picture and the name sit from an option's middle, to follow a tilted option

        // The left and right edge of a shape at one height.
        static bool SpanAt(GraphicsPath p, float y, out float x0, out float x1)
        {
            x0 = float.MaxValue; x1 = float.MinValue;
            using (GraphicsPath f = (GraphicsPath)p.Clone())
            {
                f.Flatten(null, 0.5f);
                PointF[] pts = f.PathPoints;
                for (int i = 0; i < pts.Length; i++)
                {
                    PointF a = pts[i], b = pts[(i + 1) % pts.Length];
                    if ((a.Y <= y) == (b.Y <= y)) continue;
                    float x = a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                }
            }
            return x1 > x0;
        }
        readonly StringFormat centerFmt, textFmt, wrapFmt;
        readonly float lightMul, rimMul;
        readonly Dictionary<Bitmap, Bitmap> iconsBig = new Dictionary<Bitmap, Bitmap>(), iconsSmall = new Dictionary<Bitmap, Bitmap>();

        // App icons are stored large. Shrinking them once here, instead of on every frame, keeps frames cheap.
        void Prescale(Item it, bool small)
        {
            Dictionary<Bitmap, Bitmap> cache = small ? iconsSmall : iconsBig;
            if (it.Icon == null || cache.ContainsKey(it.Icon)) return;
            int d = Math.Max(8, (int)Math.Ceiling((small ? 23f * 1.10f : 32f * 1.15f) * s));
            Bitmap b = new Bitmap(d, d, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(it.Icon, new Rectangle(0, 0, d, d), 0, 0, it.Icon.Width, it.Icon.Height, GraphicsUnit.Pixel, ia);
            }
            cache[it.Icon] = b;
        }

        public GlassSession(Config cfg, float scale, Bitmap backdrop)
        {
            this.cfg = cfg; s = scale; n = backdrop.Width; c = n / 2f;
            lightMul = (float)(cfg.Light * 2); rimMul = 0.45f + 0.55f * lightMul;
            label = Renderer.MakeFont("Segoe UI Semibold", 11.5f * s, "Segoe UI");
            glyphBig = Renderer.MakeFont("Segoe Fluent Icons", 27f * s, "Segoe MDL2 Assets");
            glyphSmall = Renderer.MakeFont("Segoe Fluent Icons", 20f * s, "Segoe MDL2 Assets");
            symBig = Renderer.MakeFont("Segoe UI Symbol", 23f * s, null);
            symSmall = Renderer.MakeFont("Segoe UI Symbol", 17f * s, null);
            bigText = Renderer.MakeFont("Segoe UI Semibold", 19f * s, "Segoe UI");
            centerFmt = new StringFormat(StringFormat.GenericTypographic);
            centerFmt.Alignment = StringAlignment.Center; centerFmt.LineAlignment = StringAlignment.Center;
            centerFmt.FormatFlags |= StringFormatFlags.NoClip;
            textFmt = new StringFormat();
            textFmt.Alignment = StringAlignment.Center; textFmt.LineAlignment = StringAlignment.Near;
            textFmt.Trimming = StringTrimming.EllipsisCharacter; textFmt.FormatFlags = StringFormatFlags.NoWrap;
            wrapFmt = new StringFormat();
            wrapFmt.Alignment = StringAlignment.Center; wrapFmt.LineAlignment = StringAlignment.Near;
            wrapFmt.Trimming = StringTrimming.EllipsisCharacter; wrapFmt.FormatFlags = StringFormatFlags.LineLimit;
            lock (Renderer.IconGate)
            {
                foreach (Item it in cfg.Items)
                {
                    Prescale(it, false);
                    foreach (Item o in it.Outer) Prescale(o, true);
                }
            }
            glass = BuildGlass(backdrop, s, cfg);
            tex = new TextureBrush(glass);
            BuildBase();
        }

        public void Dispose()
        {
            if (tex != null) tex.Dispose();
            if (glass != null) glass.Dispose();
            if (baseLayer != null) baseLayer.Dispose();
            foreach (Bitmap b in iconsBig.Values) b.Dispose();
            foreach (Bitmap b in iconsSmall.Values) b.Dispose();
            iconsBig.Clear(); iconsSmall.Clear();
            bigText.Dispose();
            label.Dispose(); glyphBig.Dispose(); glyphSmall.Dispose(); symBig.Dispose(); symSmall.Dispose();
            centerFmt.Dispose(); textFmt.Dispose(); wrapFmt.Dispose();
            tex = null; glass = null; baseLayer = null;
        }

        // The glass itself: the screen behind, softly blurred, bent outward near every edge like a thick lens,
        // then toned so white text stays readable over anything.
        static unsafe Bitmap BuildGlass(Bitmap backdrop, float s, Config cfg)
        {
            int n = backdrop.Width;
            const int F = 4;
            int lw = (n + F - 1) / F;
            float[] R = new float[lw * lw], G = new float[lw * lw], B = new float[lw * lw];
            int[] cnt = new int[lw * lw];
            BitmapData bd = backdrop.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (int y = 0; y < n; y++)
                {
                    byte* row = (byte*)bd.Scan0 + y * bd.Stride;
                    int ly = (y / F) * lw;
                    for (int x = 0; x < n; x++)
                    {
                        int i = ly + x / F;
                        B[i] += row[x * 4]; G[i] += row[x * 4 + 1]; R[i] += row[x * 4 + 2]; cnt[i]++;
                    }
                }
            }
            finally { backdrop.UnlockBits(bd); }
            for (int i = 0; i < cnt.Length; i++) if (cnt[i] > 0) { float k = 1f / cnt[i]; R[i] *= k; G[i] *= k; B[i] *= k; }
            float blur2 = (float)(cfg.Blur * 2), bend2 = (float)(cfg.Bend * 2), tint2 = (float)(cfg.Tint * 2), light2 = (float)(cfg.Light * 2);
            int rad = blur2 < 0.04f ? 0 : Math.Max(1, (int)Math.Round(1.7f * s * blur2));
            if (rad > 0) for (int pass = 0; pass < 3; pass++) { Renderer.BoxBlur(R, lw, lw, rad); Renderer.BoxBlur(G, lw, lw, rad); Renderer.BoxBlur(B, lw, lw, rad); }

            Bitmap result = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            BitmapData od = result.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                float c = n / 2f;
                float rc = (Renderer.R0 - 5) * s, i0 = Renderer.RI0 * s, i1 = Renderer.RI1 * s, o0 = Renderer.RO0 * s, o1 = Renderer.RO1 * s;
                float split1 = (rc + i0) / 2, split2 = (i1 + o0) / 2, maxR = o1 + 3 + 6 * s;
                float lim = lw - 1.001f;
                for (int y = 0; y < n; y++)
                {
                    uint* px = (uint*)((byte*)od.Scan0 + y * od.Stride);
                    float dy = y + 0.5f - c;
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x + 0.5f - c;
                        float r = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (r > maxR) { px[x] = 0; continue; }
                        float a, b;
                        if (r < split1) { a = -rc; b = rc; } else if (r < split2) { a = i0; b = i1; } else { a = o0; b = o1; }
                        float d = Math.Min(r - a, b - r); if (d < 0) d = 0;
                        float ew = Math.Min(20f * s, (b - a) / 2);
                        float k = 0, r2 = r;
                        if (d < ew) { k = 1 - d / ew; k *= k; r2 = r + (r > (a + b) / 2 ? 1 : -1) * k * ew * 0.9f * bend2; }
                        float inv = r > 0.001f ? r2 / r : 0;
                        float u = (c + dx * inv) / F - 0.5f, v = (c + dy * inv) / F - 0.5f;
                        if (u < 0) u = 0; else if (u > lim) u = lim;
                        if (v < 0) v = 0; else if (v > lim) v = lim;
                        int x0 = (int)u, y0 = (int)v; float fx = u - x0, fy = v - y0;
                        int p00 = y0 * lw + x0, p01 = p00 + 1, p10 = p00 + lw, p11 = p10 + 1;
                        float w00 = (1 - fx) * (1 - fy), w01 = fx * (1 - fy), w10 = (1 - fx) * fy, w11 = fx * fy;
                        float rr = R[p00] * w00 + R[p01] * w01 + R[p10] * w10 + R[p11] * w11;
                        float gg = G[p00] * w00 + G[p01] * w01 + G[p10] * w10 + G[p11] * w11;
                        float bb = B[p00] * w00 + B[p01] * w01 + B[p10] * w10 + B[p11] * w11;
                        float lum = 0.299f * rr + 0.587f * gg + 0.114f * bb;
                        float f = 1f - (0.20f + 0.44f * (lum / 255f)) * tint2;   // bright backgrounds are pulled down so labels stay readable
                        if (f < 0.06f) f = 0.06f;
                        float lift = 14 * Math.Min(1f, tint2) + k * k * 30 * light2;   // a little light everywhere, more at the rim
                        rr = (lum + (rr - lum) * 1.4f) * f + lift;
                        gg = (lum + (gg - lum) * 1.4f) * f + lift;
                        bb = (lum + (bb - lum) * 1.4f) * f + lift;
                        uint ri = rr < 0 ? 0u : rr > 255 ? 255u : (uint)rr, gi = gg < 0 ? 0u : gg > 255 ? 255u : (uint)gg, bi = bb < 0 ? 0u : bb > 255 ? 255u : (uint)bb;
                        px[x] = 0xFF000000u | (ri << 16) | (gi << 8) | bi;
                    }
                }
            }
            finally { result.UnlockBits(od); }
            return result;
        }

        // Soft shadow under the ring, drawn small and blurred, then stretched.
        unsafe Bitmap MakeShadow()
        {
            int q = n / 4;
            Bitmap small = new Bitmap(q, q, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(small))
            using (GraphicsPath ring = Renderer.Annulus(q / 2f, Renderer.RI0 * s / 4, Renderer.RI1 * s / 4))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(Brushes.Black, ring);
                float rc = (Renderer.R0 - 5) * s / 4;
                g.FillEllipse(Brushes.Black, q / 2f - rc, q / 2f - rc, 2 * rc, 2 * rc);
            }
            float[] a = new float[q * q];
            BitmapData d = small.LockBits(new Rectangle(0, 0, q, q), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                for (int y = 0; y < q; y++) { byte* row = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < q; x++) a[y * q + x] = row[x * 4 + 3]; }
                int rad = Math.Max(1, (int)Math.Round(2.2f * s));
                Renderer.BoxBlur(a, q, q, rad); Renderer.BoxBlur(a, q, q, rad);
                for (int y = 0; y < q; y++)
                {
                    uint* row = (uint*)((byte*)d.Scan0 + y * d.Stride);
                    for (int x = 0; x < q; x++) row[x] = (uint)(a[y * q + x] * 0.34f) << 24;
                }
            }
            finally { small.UnlockBits(d); }
            return small;
        }

        // The light catching the edge of the glass: bright where it faces the light, faint elsewhere.
        Pen RimPen(RectangleF bounds, float width, float strength, bool inside)
        {
            bounds.Inflate(2, 2);
            LinearGradientBrush b = new LinearGradientBrush(bounds, Color.White, Color.White, 55f);
            ColorBlend cb = new ColorBlend();
            cb.Positions = new float[] { 0f, 0.32f, 0.68f, 1f };
            strength *= rimMul;
            int hi = Math.Min(255, (int)(225 * strength)), lo = Math.Min(255, (int)(52 * strength)), mid = Math.Min(255, (int)(140 * strength));
            cb.Colors = inside
                ? new Color[] { Color.FromArgb(mid, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), Color.FromArgb(hi, 255, 255, 255) }
                : new Color[] { Color.FromArgb(hi, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), Color.FromArgb(mid, 255, 255, 255) };
            b.InterpolationColors = cb;
            Pen p = new Pen(b, width);
            b.Dispose();
            return p;
        }

        void BuildBase()
        {
            baseLayer = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            float i0 = Renderer.RI0 * s, i1 = Renderer.RI1 * s;
            using (Graphics g = Graphics.FromImage(baseLayer))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                using (Bitmap sh = MakeShadow()) g.DrawImage(sh, new RectangleF(0, 8 * s, n, n));

                RectangleF outer = new RectangleF(c - i1, c - i1, 2 * i1, 2 * i1), inner = new RectangleF(c - i0, c - i0, 2 * i0, 2 * i0);
                using (GraphicsPath ring = Renderer.Annulus(c, i0, i1))
                using (LinearGradientBrush sheen = new LinearGradientBrush(new RectangleF(0, c - i1 - 2, n, 2 * i1 + 4), Color.FromArgb(34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                {
                    g.FillPath(tex, ring);
                    g.FillPath(sheen, ring);
                }
                using (Pen dark = new Pen(Color.FromArgb(46, 0, 0, 0), Math.Max(1f, s)))
                {
                    g.DrawEllipse(dark, outer.X - 0.6f * s, outer.Y - 0.6f * s, outer.Width + 1.2f * s, outer.Height + 1.2f * s);
                }
                using (Pen rim = RimPen(outer, 1.5f * s, 1f, false)) g.DrawEllipse(rim, outer.X + 0.8f * s, outer.Y + 0.8f * s, outer.Width - 1.6f * s, outer.Height - 1.6f * s);
                using (Pen rim = RimPen(inner, 1.3f * s, 0.8f, true)) g.DrawEllipse(rim, inner.X - 0.7f * s, inner.Y - 0.7f * s, inner.Width + 1.4f * s, inner.Height + 1.4f * s);

                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                InnerItems(g, null, 2);
            }
        }

        // The items on the main ring. parts: 1 = pictures only, 2 = names only.
        void InnerItems(Graphics g, Anim a, int parts)
        {
            int count = cfg.Items.Count;
            if (count == 0) return;
            float step = 360f / count;
            float rm = (Renderer.RI0 + Renderer.RI1) * s / 2 + 3 * s;
            // A label may be as wide as the gap to the next label on the same line (two items along for up to 8 items).
            float innerMax = Math.Min(120 * s, (float)(2 * rm * Math.Sin(Math.Min(90f, count <= 8 ? step : step / 2) * Math.PI / 180)) - 6 * s);
            for (int i = 0; i < count; i++)
            {
                double rad = (-90 + i * step) * Math.PI / 180;
                Item it = cfg.Items[i];
                int show = parts;
                if (it.IsNowPlaying)
                {
                    // Its symbol and name say what a press will do right now, so both are drawn live rather than once.
                    if (a == null) continue;
                    int st = Media.Status;
                    live.Label = st == 1 ? "Pause" : st == 2 ? "Play" : it.Label;
                    live.Glyph = st == 1 ? glyphPause : glyphPlay;
                    live.Icon = null;
                    it = live; show = 3;
                }
                else if (it.IsMute)
                {
                    if (a == null) continue;
                    it = MuteLook(); show = 3;
                }
                else if (it.ShowsOutput)
                {
                    // Named after the sound output in use, so it is clear what a press will move away from.
                    if (a == null) continue;
                    live.Label = AudioSwitch.NameFor(it) ?? it.Label;
                    live.Glyph = it.Glyph; live.Icon = it.Icon; live.Plate = it.Plate;
                    it = live; show = 3;
                }
                Content(g, it, c + (float)Math.Cos(rad) * rm, c + (float)Math.Sin(rad) * rm, 32 * s, a == null ? 1f : 1f + 0.15f * a.Item[i].X, innerMax, false, 1f, show);
            }
        }

        void Text(Graphics g, string text, Font f, float x, float top, float maxW, float alpha)
        {
            RectangleF r = new RectangleF(x - maxW / 2, top, maxW, f.GetHeight(g) + 2);
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(A(130 * alpha), 0, 0, 0)))
            using (SolidBrush white = new SolidBrush(Color.FromArgb(A(255 * alpha), 255, 255, 255)))
            {
                RectangleF r1 = r; r1.Offset(0, 1.1f * s);
                g.DrawString(text, f, shade, r1, textFmt);
                g.DrawString(text, f, white, r, textFmt);
            }
        }

        // A volume slider: the level as a number, and a bar that runs along the option's curve.
        void VolumeTile(Graphics g, float b0, float b1, float shift, float alpha, float level)
        {
            if (alpha <= 0.01f) return;
            float mid = (Renderer.RO0 + Renderer.RO1) * s / 2 - shift;
            double rad = (b0 + b1) / 2 * Math.PI / 180;
            float rt = mid - 9 * s, rb = mid + 24 * s;
            string text = level < 0 ? "Volume" : AudioSwitch.Muted == 1 ? "Muted" : (int)Math.Round(level * 100) + "%";
            float th = bigText.GetHeight(g);
            Text(g, text, bigText, c + (float)Math.Cos(rad) * rt, c + (float)Math.Sin(rad) * rt - th / 2, 120 * s, alpha);
            float start = b0 + 8, span = (b1 - b0) - 16;
            if (span < 2) return;
            using (Pen under = new Pen(Color.FromArgb(A(60 * alpha), 0, 0, 0), 7f * s))
            using (Pen track = new Pen(Color.FromArgb(A(70 * alpha), 255, 255, 255), 5f * s))
            using (Pen fill = new Pen(Color.FromArgb(A(245 * alpha), 255, 255, 255), 5f * s))
            {
                under.StartCap = under.EndCap = track.StartCap = track.EndCap = fill.StartCap = fill.EndCap = LineCap.Round;
                g.DrawArc(under, c - rb, c - rb, 2 * rb, 2 * rb, start, span);
                g.DrawArc(track, c - rb, c - rb, 2 * rb, 2 * rb, start, span);
                if (level > 0.012f)
                {
                    float lv = Math.Min(1f, level);
                    if (Renderer.LouderSign(b0, b1) > 0) g.DrawArc(fill, c - rb, c - rb, 2 * rb, 2 * rb, start, span * lv);
                    else g.DrawArc(fill, c - rb, c - rb, 2 * rb, 2 * rb, start + span, -span * lv);
                }
            }
        }

        // An outer option that shows what is playing: its picture, the title (on two lines if it is long), and who it is by.
        void NowTile(Graphics g, Item it, float x, float y, float iconScale, float maxW, float alpha)
        {
            if (alpha <= 0.01f) return;
            string title = Media.Title, artist = Media.Artist;
            bool any = !string.IsNullOrEmpty(title);
            string text = any ? title : "Nothing playing";
            bool second = any && !string.IsNullOrEmpty(artist);
            float th = label.GetHeight(g), icon = 23 * s;
            int lines = g.MeasureString(text, label).Width > maxW ? 2 : 1;
            float total = icon + 4 * s + th * lines + (second ? th : 0);
            float top = y - total / 2;
            live.Label = ""; live.Icon = it.Icon; live.Glyph = it.Glyph; live.Plate = it.Plate;
            Content(g, live, x, top + icon / 2, icon, iconScale, maxW, true, alpha, 1);
            RectangleF r = new RectangleF(x - maxW / 2, top + icon + 4 * s, maxW, th * lines + 2);
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(A(130 * alpha), 0, 0, 0)))
            using (SolidBrush white = new SolidBrush(Color.FromArgb(A(255 * alpha), 255, 255, 255)))
            {
                RectangleF r1 = r; r1.Offset(0, 1.1f * s);
                g.DrawString(text, label, shade, r1, wrapFmt);
                g.DrawString(text, label, white, r, wrapFmt);
            }
            if (second) Text(g, artist, label, x, r.Y + th * lines, maxW, alpha * 0.7f);
        }

        static int A(float v) { return v <= 0 ? 0 : v >= 255 ? 255 : (int)v; }

        // The brighter piece of glass that marks what you are pointing at.
        void Lens(Graphics g, GraphicsPath p, float alpha)
        {
            if (alpha <= 0.01f) return;
            RectangleF b = p.GetBounds();
            if (b.Width < 1 || b.Height < 1) return;
            b.Inflate(2, 2);
            Color tint = cfg.Accent.IsEmpty ? Color.White : Color.FromArgb((cfg.Accent.R + 255) / 2, (cfg.Accent.G + 255) / 2, (cfg.Accent.B + 255) / 2);
            float boost = cfg.Accent.IsEmpty ? 1f : 1.5f;
            using (LinearGradientBrush fill = new LinearGradientBrush(b, Color.FromArgb(A(84 * alpha * boost), tint), Color.FromArgb(A(34 * alpha * boost), tint), 90f))
                g.FillPath(fill, p);
            using (Pen rim = RimPen(b, 1.4f * s, Math.Min(1f, alpha), false)) g.DrawPath(rim, p);
        }

        // A soft pool of light centred on a point, fading to nothing at its edge.
        static PathGradientBrush Glow(float x, float y, float radius, int alpha)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(x - radius, y - radius, 2 * radius, 2 * radius);
                PathGradientBrush b = new PathGradientBrush(p);
                b.CenterPoint = new PointF(x, y);
                b.CenterColor = Color.FromArgb(alpha, 255, 255, 255);
                b.SurroundColors = new Color[] { Color.FromArgb(0, 255, 255, 255) };
                b.SetSigmaBellShape(1f, 1f);
                return b;
            }
        }

        public void Draw(Graphics g, Anim a, int hover, int sub)
        {
            int count = cfg.Items.Count;
            g.ResetTransform();
            if (count == 0) { g.Clear(Color.Transparent); return; }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.CompositingMode = CompositingMode.SourceCopy;     // the ring picture replaces the whole frame: no clearing, no blending
            g.DrawImageUnscaled(baseLayer, 0, 0);
            g.CompositingMode = CompositingMode.SourceOver;

            float step = 360f / count;
            float i0 = Renderer.RI0 * s, i1 = Renderer.RI1 * s, o0 = Renderer.RO0 * s, o1 = Renderer.RO1 * s;
            float lx = c + a.PointerDX, ly = c + a.PointerDY;

            using (PathGradientBrush light = Glow(lx, ly, 96 * s, A(38 * lightMul)))        // light that follows the pointer over the glass
            using (PathGradientBrush edgeGlow = Glow(lx, ly, 80 * s, A(175 * lightMul)))    // and catches the edges near it
            using (Pen edgeLight = new Pen(edgeGlow, 1.7f * s))
            using (GraphicsPath ring = Renderer.Annulus(c, i0, i1))
            {
                g.FillPath(light, ring);
                g.DrawEllipse(edgeLight, c - i1 + 0.8f * s, c - i1 + 0.8f * s, 2 * i1 - 1.6f * s, 2 * i1 - 1.6f * s);
                g.DrawEllipse(edgeLight, c - i0 - 0.7f * s, c - i0 - 0.7f * s, 2 * i0 + 1.4f * s, 2 * i0 + 1.4f * s);

                // Outer options grow out of the ring for the item you are on (and shrink back for the one you left).
                for (int i = 0; i < count; i++)
                {
                    Item it = cfg.Items[i];
                    int m = it.Outer.Count;
                    if (m == 0) continue;
                    float grow = Math.Max(0f, Math.Min(1.05f, a.Fan[i].X));
                    float mid = -90 + i * step;
                    if (grow < 0.04f)
                    {
                        // A small grabber on the rim says "there is more further out".
                        using (Pen under = new Pen(Color.FromArgb(70, 0, 0, 0), 5f * s))
                        using (Pen over = new Pen(Color.FromArgb(215, 255, 255, 255), 3f * s))
                        {
                            under.StartCap = under.EndCap = over.StartCap = over.EndCap = LineCap.Round;
                            float rr = i1 + 6.5f * s;
                            g.DrawArc(under, c - rr, c - rr, 2 * rr, 2 * rr, mid - 6, 12);
                            g.DrawArc(over, c - rr, c - rr, 2 * rr, 2 * rr, mid - 6, 12);
                        }
                        continue;
                    }
                    float fan = Renderer.Fan(cfg, i);
                    float top = o0 + (o1 - o0) * grow;
                    float shift = (o1 - o0) * (1 - grow) * 0.5f;
                    float contentAlpha = Math.Max(0f, Math.Min(1f, (grow - 0.45f) / 0.5f));
                    int selJ = i == hover && sub >= 0 && sub < m ? sub : -1;
                    // The option you are on is drawn last, so its liquid edge sits on top of its neighbours.
                    for (int q = 0; q < m + (selJ >= 0 ? 1 : 0); q++)
                    {
                        int j = q < m ? q : selJ;
                        if (q < m && j == selJ) continue;
                        Item oi = it.Outer[j];
                        float b0, b1;
                        Renderer.Span(cfg, i, j, out b0, out b1);
                        float each = b1 - b0;
                        double rad = (b0 + each / 2) * Math.PI / 180;
                        float ro = (o0 + o1) / 2 - shift;
                        float tx = c + (float)Math.Cos(rad) * ro, ty = c + (float)Math.Sin(rad) * ro;
                        GraphicsPath tile = Renderer.RoundedSector(c, o0, top, b0, b1, fan >= 359.9f && m == 1 ? 0 : 2.5f * s, 14 * s);
                        // An option off to one side is tilted, so its picture and its name are each centred on the option
                        // at their own height rather than on its middle point.
                        float lblX = tx, icoX = tx, lblW = float.MaxValue;
                        if (!oi.IsVolume && !oi.IsNowPlaying && fan < 359.9f)
                        {
                            float th0 = label.GetHeight(g), tot0 = 27 * s + th0, sx0, sx1;
                            if (SpanAt(tile, ty - tot0 / 2 + 27 * s + th0 / 2, out sx0, out sx1)) { lblX = (sx0 + sx1) / 2; lblW = sx1 - sx0 - 5 * s; }
                            if (SpanAt(tile, ty - tot0 / 2 + 11.5f * s, out sx0, out sx1)) icoX = (sx0 + sx1) / 2;
                        }
                        bool inUse = oi.OutputId != null && oi.OutputId == AudioSwitch.DefaultId;
                        if (j == selJ && fan < 359.9f) tile = Renderer.Liquify(tile, tx, ty, a.SubX.X, a.SubY.X);
                        using (GraphicsPath p = tile)
                        {
                            using (Pen dark = new Pen(Color.FromArgb(A(46 * grow), 0, 0, 0), 2.4f * s)) g.DrawPath(dark, p);
                            g.FillPath(tex, p);
                            RectangleF pb = p.GetBounds(); pb.Inflate(2, 2);
                            using (LinearGradientBrush sheen = new LinearGradientBrush(pb, Color.FromArgb(30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) g.FillPath(sheen, p);
                            using (Pen rim = RimPen(pb, 1.4f * s, 0.95f, false)) g.DrawPath(rim, p);
                            g.FillPath(light, p);
                            if (inUse) using (SolidBrush on = new SolidBrush(Color.FromArgb(A(40 * grow), 255, 255, 255))) g.FillPath(on, p);
                            g.DrawPath(edgeLight, p);
                            Lens(g, p, a.Sub[i][j].X);
                        }
                        // Text runs across the screen, so the room for it is the option's width at the top and bottom of the ring, and its depth at the sides.
                        float chord = (float)(2 * ro * Math.Sin(Math.Min(90, each / 2) * Math.PI / 180));
                        float maxW = Math.Min(130 * s, chord * (float)Math.Abs(Math.Sin(rad)) + (o1 - o0) * (float)Math.Abs(Math.Cos(rad)) - 14 * s);
                        if (oi.IsVolume) VolumeTile(g, b0, b1, shift, contentAlpha, a.Vol);
                        else if (oi.IsNowPlaying) NowTile(g, oi, tx, ty, 1f + 0.10f * a.Sub[i][j].X, maxW, contentAlpha);
                        else
                        {
                            skewIcon = (icoX - tx) * 0.85f; skewLabel = (lblX - tx) * 0.85f;
                            Content(g, oi.IsMute ? MuteLook() : OutputLook(oi), tx, ty, 23 * s, 1f + 0.10f * a.Sub[i][j].X, Math.Min(maxW, lblW), true, contentAlpha, 3);
                            skewIcon = 0; skewLabel = 0;
                        }
                    }
                }

                // The selection lens slides around the ring, and re-inflates with a small wobble on each new item.
                if (a.LensAlpha.X > 0.01f)
                {
                    float pop = Math.Max(0.4f, Math.Min(1.2f, a.LensPop.X));
                    float inset = (5f + (1f - pop) * 7f) * s;
                    GraphicsPath lens = Renderer.RoundedSector(c, i0 + inset, i1 - inset, a.LensAngle.X - step / 2, a.LensAngle.X + step / 2, count > 1 ? (2.5f * s + (inset - 5f * s) * 0.6f) : 0, 20 * s);
                    if (count > 1)
                    {
                        double la = a.LensAngle.X * Math.PI / 180;
                        float lr = (i0 + i1) / 2;
                        lens = Renderer.Liquify(lens, c + (float)Math.Cos(la) * lr, c + (float)Math.Sin(la) * lr, a.SelX.X, a.SelY.X);
                    }
                    using (GraphicsPath p = lens) Lens(g, p, a.LensAlpha.X);
                }

                InnerItems(g, a, 1);

                // The middle bubble: a drop of glass that stays put. The pointer pushes its edge out on that side
                // (it wobbles as it settles), and it swells and brightens a little while the pointer is inside.
                float hot = Math.Max(0f, Math.Min(1.3f, a.CenterHot.X));
                float pushX = a.PushX.X, pushY = a.PushY.X;
                float push = (float)Math.Sqrt(pushX * pushX + pushY * pushY);
                double pushDir = Math.Atan2(pushY, pushX);
                float rc = (Renderer.R0 - 5) * s * (1f + 0.07f * hot);
                PointF[] edge = new PointF[40];
                for (int i = 0; i < edge.Length; i++)
                {
                    double th = i * 2 * Math.PI / edge.Length;
                    float lobe = 0.5f + 0.5f * (float)Math.Cos(th - pushDir);
                    float r = rc * (1f + push * (lobe * lobe - 0.22f));
                    edge[i] = new PointF(c + (float)Math.Cos(th) * r, c + (float)Math.Sin(th) * r);
                }
                float mx = c + pushX * rc * 0.35f, my = c + pushY * rc * 0.35f;   // what is inside drifts a touch the same way
                using (GraphicsPath blob = new GraphicsPath())
                {
                    blob.AddClosedCurve(edge, 0.5f);
                    RectangleF bb = blob.GetBounds();
                    g.FillPath(tex, blob);
                    if (hot > 0.01f) using (SolidBrush glow = new SolidBrush(Color.FromArgb(A(34 * hot), 255, 255, 255))) g.FillPath(glow, blob);
                    g.FillPath(light, blob);
                    using (Pen rim = RimPen(bb, 1.3f * s, 0.9f, false)) g.DrawPath(rim, blob);
                    g.DrawPath(edgeLight, blob);
                }
                if (hover < 0)
                {
                    using (Pen x = new Pen(Color.FromArgb(A(205 + 50 * hot), 255, 255, 255), (1.7f + 0.3f * hot) * s))
                    {
                        float d = (5f + 0.8f * hot) * s;
                        x.StartCap = LineCap.Round; x.EndCap = LineCap.Round;
                        g.DrawLine(x, mx - d, my - d, mx + d, my + d);
                        g.DrawLine(x, mx - d, my + d, mx + d, my - d);
                    }
                }
                else if (a.HasPointer)
                {
                    double rad = a.PointerAngle * Math.PI / 180;
                    float px = c + (float)Math.Cos(rad) * (rc - 8 * s), py = c + (float)Math.Sin(rad) * (rc - 8 * s), d = 3.6f * s;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(240, 255, 255, 255))) g.FillEllipse(b, px - d, py - d, 2 * d, 2 * d);
                }
            }
        }

        void Content(Graphics g, Item it, float x, float y, float icon, float iconScale, float maxW, bool small, float alpha, int parts)
        {
            if (alpha <= 0.01f) return;
            bool hasVisual = it.Icon != null || !string.IsNullOrEmpty(it.Glyph);
            bool hasLabel = !string.IsNullOrEmpty(it.Label);
            float textH = label.GetHeight(g);
            float total = (hasVisual ? icon : 0) + (hasVisual && hasLabel ? 4 * s : 0) + (hasLabel ? textH : 0);
            float top = y - total / 2;
            if (hasVisual && (parts & 1) == 0) top += icon + 4 * s;
            else if (hasVisual)
            {
                float sz = icon * iconScale, cy = top + icon / 2;
                RectangleF box = new RectangleF(x + skewIcon - sz / 2, cy - sz / 2, sz, sz);
                if (it.Icon != null)
                {
                    Bitmap img;
                    if (!(small ? iconsSmall : iconsBig).TryGetValue(it.Icon, out img)) img = it.Icon;
                    if (it.Plate)
                    {
                        float r = sz * 0.24f;
                        using (GraphicsPath tile = new GraphicsPath())
                        using (SolidBrush light = new SolidBrush(Color.FromArgb(A(255 * alpha), 246, 246, 248)))
                        {
                            tile.AddArc(box.X, box.Y, 2 * r, 2 * r, 180, 90);
                            tile.AddArc(box.Right - 2 * r, box.Y, 2 * r, 2 * r, 270, 90);
                            tile.AddArc(box.Right - 2 * r, box.Bottom - 2 * r, 2 * r, 2 * r, 0, 90);
                            tile.AddArc(box.X, box.Bottom - 2 * r, 2 * r, 2 * r, 90, 90);
                            tile.CloseFigure();
                            g.FillPath(light, tile);
                        }
                        box.Inflate(-sz * 0.12f, -sz * 0.12f);
                    }
                    if (alpha >= 0.995f) g.DrawImage(img, box);
                    else
                    {
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ColorMatrix cm = new ColorMatrix(); cm.Matrix33 = alpha;
                            ia.SetColorMatrix(cm);
                            PointF[] dest = new PointF[] { new PointF(box.X, box.Y), new PointF(box.Right, box.Y), new PointF(box.X, box.Bottom) };
                            g.DrawImage(img, dest, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, ia);
                        }
                    }
                }
                else
                {
                    Font f = Glyphs.IsIconFont(it.Glyph) ? (small ? glyphSmall : glyphBig) : (small ? symSmall : symBig);
                    GraphicsState st = g.Save();
                    g.TranslateTransform(x + skewIcon, cy); g.ScaleTransform(iconScale, iconScale);
                    RectangleF r0 = new RectangleF(-icon * 1.5f, -icon / 2, icon * 3, icon);
                    using (SolidBrush shade = new SolidBrush(Color.FromArgb(A(95 * alpha), 0, 0, 0)))
                    using (SolidBrush white = new SolidBrush(Color.FromArgb(A(255 * alpha), 255, 255, 255)))
                    {
                        RectangleF r1 = r0; r1.Offset(0, 1.2f * s);
                        g.DrawString(it.Glyph, f, shade, r1, centerFmt);
                        g.DrawString(it.Glyph, f, white, r0, centerFmt);
                    }
                    g.Restore(st);
                }
                top += icon + 4 * s;
            }
            if (hasLabel && (parts & 2) != 0)
            {
                RectangleF r = new RectangleF(x + skewLabel - maxW / 2, top, maxW, textH + 2);
                using (SolidBrush shade = new SolidBrush(Color.FromArgb(A(130 * alpha), 0, 0, 0)))
                using (SolidBrush white = new SolidBrush(Color.FromArgb(A(255 * alpha), 255, 255, 255)))
                {
                    RectangleF r1 = r; r1.Offset(0, 1.1f * s);
                    g.DrawString(it.Label, label, shade, r1, textFmt);
                    g.DrawString(it.Label, label, white, r, textFmt);
                }
            }
        }
    }

    // A drawing surface that the layered window can show directly, with no copy per frame.
    sealed class Surface : IDisposable
    {
        public readonly int Size;
        public readonly Bitmap Bmp;
        public readonly Graphics G;
        IntPtr memDc, hbm, old, bits;
        public IntPtr Bits { get { return bits; } }

        public Surface(int size)
        {
            Size = size;
            Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER();
            bi.biSize = 40; bi.biWidth = size; bi.biHeight = -size; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            memDc = Native.CreateCompatibleDC(screen);
            hbm = Native.CreateDIBSection(screen, ref bi, 0, out bits, IntPtr.Zero, 0);
            Native.ReleaseDC(IntPtr.Zero, screen);
            if (hbm == IntPtr.Zero) throw new Exception("could not create the drawing surface");
            old = Native.SelectObject(memDc, hbm);
            Bmp = new Bitmap(size, size, size * 4, PixelFormat.Format32bppPArgb, bits);
            G = Graphics.FromImage(Bmp);
        }

        public bool Present(IntPtr hwnd, int left, int top, byte alpha)
        {
            G.Flush();
            Native.SIZE sz = new Native.SIZE(Size, Size);
            Native.POINT src = new Native.POINT(0, 0), dst = new Native.POINT(left, top);
            Native.BLENDFUNCTION bf = new Native.BLENDFUNCTION();
            bf.SourceConstantAlpha = alpha; bf.AlphaFormat = 1;
            return Native.UpdateLayeredWindow(hwnd, IntPtr.Zero, ref dst, ref sz, memDc, ref src, 0, ref bf, 2);
        }

        public void Dispose()
        {
            G.Dispose(); Bmp.Dispose();
            Native.SelectObject(memDc, old);
            Native.DeleteObject(hbm);
            Native.DeleteDC(memDc);
        }
    }

    // ------------------------------------------------------------------ sounds
    // Short glassy sounds made from scratch at startup, so there are no sound files to ship.
    static class Sound
    {
        static readonly Dictionary<string, IntPtr> clips = new Dictionary<string, IntPtr>();
        static readonly System.Collections.Concurrent.BlockingCollection<string> queue = new System.Collections.Concurrent.BlockingCollection<string>();
        static volatile bool enabled;
        static Thread thread;
        static long lastTick;
        static readonly Stopwatch clock = Stopwatch.StartNew();

        public static void Configure(bool on, double volume)
        {
            Dictionary<string, IntPtr> fresh = new Dictionary<string, IntPtr>();
            double v = Math.Max(0, Math.Min(1, volume));
            fresh["open"] = Wav(Glide(0.11, 430, 780, 0.030, 0.25), 0.34 * v);
            fresh["tick"] = Wav(Bell(0.050, 1850, 0.011), 0.20 * v);
            fresh["tick2"] = Wav(Bell(0.050, 2350, 0.010), 0.18 * v);
            fresh["select"] = Wav(Mix(Bell(0.26, 880, 0.060), Delay(Bell(0.21, 1318.5, 0.055), 0.045)), 0.36 * v);
            fresh["cancel"] = Wav(Glide(0.12, 520, 330, 0.035, 0.10), 0.22 * v);
            fresh["on"] = Wav(Mix(Bell(0.12, 1175, 0.030), Delay(Bell(0.14, 1568, 0.035), 0.070)), 0.28 * v);
            fresh["silence"] = Wav(new double[441], 0);
            lock (clips) { clips.Clear(); foreach (KeyValuePair<string, IntPtr> kv in fresh) clips[kv.Key] = kv.Value; }
            enabled = on && v > 0;
            if (thread == null)
            {
                thread = new Thread(Pump); thread.IsBackground = true; thread.Start();
                queue.Add("silence");   // wakes the audio system now so the first real sound is not late
            }
        }

        public static void Play(string name)
        {
            if (!enabled) return;
            if (name == "tick" || name == "tick2")
            {
                long now = clock.ElapsedMilliseconds;
                if (now - lastTick < 28) return;   // sweeping fast across items should purr, not rattle
                lastTick = now;
            }
            queue.Add(name);
        }

        static void Pump()
        {
            foreach (string name in queue.GetConsumingEnumerable())
            {
                IntPtr p;
                lock (clips) { if (!clips.TryGetValue(name, out p)) continue; }
                try { Native.PlaySound(p, IntPtr.Zero, 0x4 | 0x1 | 0x2); } catch { }
            }
        }

        const int Rate = 44100;

        // A struck-glass tone: the note, a quiet octave and a bell-like overtone, dying away quickly.
        static double[] Bell(double seconds, double freq, double decay)
        {
            double[] d = new double[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                double t = i / (double)Rate, attack = Math.Min(1, t / 0.002);
                d[i] = attack * (Math.Sin(2 * Math.PI * freq * t) * Math.Exp(-t / decay)
                    + 0.30 * Math.Sin(2 * Math.PI * freq * 2.0 * t) * Math.Exp(-t / (decay * 0.6))
                    + 0.16 * Math.Sin(2 * Math.PI * freq * 2.76 * t) * Math.Exp(-t / (decay * 0.4)));
            }
            return d;
        }

        // A soft tone that slides between two pitches: rising for opening, falling for cancelling.
        static double[] Glide(double seconds, double f0, double f1, double decay, double overtone)
        {
            double[] d = new double[(int)(seconds * Rate)];
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                double t = i / (double)Rate, u = t / seconds;
                double f = f0 + (f1 - f0) * (1 - Math.Pow(1 - u, 2.2));
                phase += 2 * Math.PI * f / Rate;
                double env = Math.Min(1, t / 0.006) * Math.Exp(-t / decay);
                d[i] = env * (Math.Sin(phase) + overtone * Math.Sin(phase * 2));
            }
            return d;
        }

        static double[] Delay(double[] a, double seconds)
        {
            int pad = (int)(seconds * Rate);
            double[] d = new double[a.Length + pad];
            Array.Copy(a, 0, d, pad, a.Length);
            return d;
        }

        static double[] Mix(double[] a, double[] b)
        {
            double[] d = new double[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < d.Length; i++) d[i] = (i < a.Length ? a[i] : 0) + (i < b.Length ? b[i] : 0);
            return d;
        }

        static IntPtr Wav(double[] samples, double gain)
        {
            int fade = Math.Max(1, Math.Min(samples.Length, Rate / 200));
            double peak = 0.0001;
            foreach (double v in samples) peak = Math.Max(peak, Math.Abs(v));
            byte[] wav = new byte[44 + samples.Length * 2];
            using (MemoryStream ms = new MemoryStream(wav))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + samples.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(samples.Length * 2);
                for (int i = 0; i < samples.Length; i++)
                {
                    double v = samples[i] / peak * gain;
                    if (i >= samples.Length - fade) v *= (samples.Length - 1 - i) / (double)fade;   // no click at the end
                    w.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
                }
            }
            IntPtr mem = Marshal.AllocHGlobal(wav.Length);   // kept for the life of the app: the sound plays from this memory
            Marshal.Copy(wav, 0, mem, wav.Length);
            return mem;
        }
    }

    // ------------------------------------------------------------------ what is playing
    // Asks Windows what the current player (Spotify, a browser tab, ...) is playing. The answer arrives a moment later.
    static class Media
    {
        public static volatile string Title = "", Artist = "";
        public static volatile int Status;    // 0 nothing, 1 playing, 2 paused
        public static volatile int Version;   // goes up whenever any of the above changes
        static int busy;

        public static void Refresh()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Read(); }
                catch (Exception ex) { Logger.Log("now playing: " + ex.Message); }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
        }

        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            for (int i = 0; i < 300 && op.Status == Windows.Foundation.AsyncStatus.Started; i++) Thread.Sleep(5);
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw new Exception("Windows did not answer (" + op.Status + ")");
            return op.GetResults();
        }

        static void Read()
        {
            string title = "", artist = "";
            int status = 0;
            var manager = Wait(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var session = manager.GetCurrentSession();
            if (session != null)
            {
                var props = Wait(session.TryGetMediaPropertiesAsync());
                title = props.Title ?? ""; artist = props.Artist ?? "";
                status = session.GetPlaybackInfo().PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 1 : 2;
            }
            if (title != Title || artist != Artist || status != Status) { Title = title; Artist = artist; Status = status; Version++; }
        }
    }

    // ------------------------------------------------------------------ screenshots
    // RadialBar's own screenshots. The picture is read straight from the screen as it is shown, with no colour
    // processing afterwards, then copied to the clipboard and saved as a PNG in Pictures\Screenshots.
    static class Shot
    {
        public static IntPtr MenuHwnd;

        public static void Run(string mode)
        {
            mode = (mode ?? "").Trim().ToLowerInvariant();
            // Wait until the menu has left the screen, so it is not in the picture.
            for (int i = 0; i < 80 && MenuHwnd != IntPtr.Zero && Native.IsWindowVisible(MenuHwnd); i++) Thread.Sleep(10);
            Thread.Sleep(70);
            Native.POINT p;
            Native.GetCursorPos(out p);
            IntPtr mon = Native.MonitorFromPoint(p, 2);
            Native.MONITORINFO mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            if (!Native.GetMonitorInfo(mon, ref mi)) throw new Exception("Could not find the screen under the pointer.");
            Rectangle r = Rectangle.FromLTRB(mi.rcMonitor.L, mi.rcMonitor.T, mi.rcMonitor.R, mi.rcMonitor.B);
            Bitmap shot = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size);

            // The clipboard, and the selection window, both need a thread of their own kind.
            Thread t = new Thread(delegate()
            {
                try
                {
                    if (mode == "area" || mode == "rectangle" || mode == "circle" || mode == "draw") Application.Run(new ShotForm(shot, r, mode == "rectangle" ? "area" : mode));
                    else { Deliver(shot, false); shot.Dispose(); }
                }
                catch (Exception ex) { Logger.Log("screenshot failed: " + ex.Message); App.Notify("Screenshot failed: " + ex.Message); }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        // Saves the picture and puts it on the clipboard. Must run on an STA thread.
        public static void Deliver(Bitmap bmp, bool hasClearParts)
        {
            string saved = null;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
                Directory.CreateDirectory(dir);
                saved = Path.Combine(dir, "RadialBar " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture) + ".png");
                bmp.Save(saved, ImageFormat.Png);
            }
            catch (Exception ex) { Logger.Log("screenshot not saved: " + ex.Message); saved = null; }

            bool copied = false;
            try
            {
                DataObject data = new DataObject();
                MemoryStream png = new MemoryStream();
                bmp.Save(png, ImageFormat.Png);
                data.SetData("PNG", false, png);          // apps that understand it get the clear corners of a circle or drawing
                Bitmap flat = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(flat)) { g.Clear(Color.White); g.DrawImageUnscaled(bmp, 0, 0); }
                data.SetData(DataFormats.Bitmap, true, flat);   // everything else gets it on white
                Clipboard.SetDataObject(data, true, 5, 100);
                copied = true;
            }
            catch (Exception ex) { Logger.Log("screenshot not copied: " + ex.Message); }

            Logger.Log("screenshot " + bmp.Width + "x" + bmp.Height + (saved != null ? " saved to " + saved : " not saved") + (copied ? ", copied" : ", not copied"));
            if (copied && saved != null) App.Toast("Screenshot copied and saved");
            else if (copied) App.Toast("Screenshot copied (could not save it)");
            else if (saved != null) App.Toast("Screenshot saved (could not copy it)");
            else App.Notify("The screenshot could not be copied or saved.");
            if (copied || saved != null) Sound.Play("on");
        }
    }

    // The selection screen: the frozen picture, dimmed, where you drag out the part to keep.
    sealed class ShotForm : Form
    {
        readonly Bitmap shot, dim;
        readonly Rectangle screen;
        readonly Font hintFont;
        string mode;
        bool dragging, square;
        Point start, cur;
        readonly List<Point> pts = new List<Point>();
        Rectangle lastDirty;

        public ShotForm(Bitmap shot, Rectangle screen, string mode)
        {
            this.shot = shot; this.screen = screen; this.mode = mode;
            dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(dim))
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            {
                g.DrawImageUnscaled(shot, 0, 0);
                g.FillRectangle(shade, 0, 0, dim.Width, dim.Height);
            }
            float scale = Math.Max(1f, screen.Height / 1080f);
            hintFont = Renderer.MakeFont("Segoe UI Semibold", 13f * scale, "Segoe UI");
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = screen;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetWindowPos(Handle, new IntPtr(-1), screen.X, screen.Y, screen.Width, screen.Height, 0x40);
            Actions.ClaimForeground();
            Activate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            shot.Dispose(); dim.Dispose(); hintFont.Dispose();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        Rectangle DragRect()
        {
            int w = cur.X - start.X, h = cur.Y - start.Y;
            if (square)
            {
                int d = Math.Max(Math.Abs(w), Math.Abs(h));
                w = w < 0 ? -d : d; h = h < 0 ? -d : d;
            }
            Rectangle r = new Rectangle(Math.Min(start.X, start.X + w), Math.Min(start.Y, start.Y + h), Math.Abs(w), Math.Abs(h));
            r.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
            return r;
        }

        // The outline of what will be kept, or null before there is one.
        GraphicsPath Selection()
        {
            GraphicsPath p = new GraphicsPath();
            if (mode == "draw")
            {
                if (pts.Count < 3) { p.Dispose(); return null; }
                p.AddPolygon(pts.ToArray());
            }
            else
            {
                Rectangle r = DragRect();
                if (r.Width < 2 || r.Height < 2) { p.Dispose(); return null; }
                if (mode == "circle") p.AddEllipse(r); else p.AddRectangle(r);
            }
            return p;
        }

        string Hint()
        {
            string name = mode == "circle" ? "Circle" : mode == "draw" ? "Draw" : "Rectangle";
            return name + "   \u00B7   drag to select   \u00B7   1 rectangle   2 circle   3 draw   \u00B7   Shift keeps it even   \u00B7   Esc cancels";
        }

        Rectangle HintRect(Graphics g)
        {
            SizeF sz = g.MeasureString(Hint(), hintFont);
            int w = (int)sz.Width + 40, h = (int)sz.Height + 18;
            return new Rectangle((ClientSize.Width - w) / 2, (int)(ClientSize.Height * 0.045f), w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(dim, clip, clip, GraphicsUnit.Pixel);     // only the part that changed is redrawn
            g.CompositingMode = CompositingMode.SourceOver;
            using (GraphicsPath sel = dragging ? Selection() : null)
            {
                if (sel != null)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(sel, CombineMode.Intersect);
                    g.DrawImage(shot, clip, clip, GraphicsUnit.Pixel);   // the chosen part shows at full brightness
                    g.Restore(st);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Pen dark = new Pen(Color.FromArgb(150, 0, 0, 0), 3f))
                    using (Pen white = new Pen(Color.White, 1.5f))
                    {
                        g.DrawPath(dark, sel);
                        g.DrawPath(white, sel);
                    }
                }
            }
            Rectangle hr = HintRect(g);
            if (hr.IntersectsWith(clip))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                using (GraphicsPath pill = new GraphicsPath())
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(225, 28, 28, 32)))
                using (Pen border = new Pen(Color.FromArgb(70, 255, 255, 255)))
                using (StringFormat fmt = new StringFormat())
                {
                    int d = hr.Height;
                    pill.AddArc(hr.X, hr.Y, d, d, 90, 180);
                    pill.AddArc(hr.Right - d, hr.Y, d, d, 270, 180);
                    pill.CloseFigure();
                    g.FillPath(bg, pill);
                    g.DrawPath(border, pill);
                    fmt.Alignment = StringAlignment.Center; fmt.LineAlignment = StringAlignment.Center;
                    g.DrawString(Hint(), hintFont, Brushes.White, hr, fmt);
                }
            }
        }

        void Refresh2()
        {
            Rectangle now = Rectangle.Empty;
            using (GraphicsPath sel = dragging ? Selection() : null)
                if (sel != null) now = Rectangle.Ceiling(sel.GetBounds());
            now.Inflate(6, 6);
            Rectangle dirty = lastDirty.IsEmpty ? now : Rectangle.Union(lastDirty, now);
            lastDirty = now;
            if (!dirty.IsEmpty) Invalidate(dirty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (e.Button != MouseButtons.Left) return;
            dragging = true; start = cur = e.Location;
            pts.Clear(); pts.Add(e.Location);
            Refresh2();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!dragging) return;
            cur = e.Location;
            square = (ModifierKeys & Keys.Shift) != 0;
            if (pts.Count == 0 || Math.Abs(pts[pts.Count - 1].X - cur.X) + Math.Abs(pts[pts.Count - 1].Y - cur.Y) >= 2) pts.Add(cur);
            Refresh2();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !dragging) return;
            cur = e.Location;
            Bitmap result = null;
            bool clear = false;
            using (GraphicsPath sel = Selection())
            {
                if (sel != null)
                {
                    Rectangle b = Rectangle.Ceiling(sel.GetBounds());
                    b.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
                    if (b.Width >= 4 && b.Height >= 4)
                    {
                        if (mode == "area") result = shot.Clone(b, PixelFormat.Format32bppRgb);
                        else
                        {
                            // A circle or a drawn shape keeps only what is inside it; the rest of the picture is clear.
                            clear = true;
                            result = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
                            using (Graphics g = Graphics.FromImage(result))
                            using (TextureBrush tb = new TextureBrush(shot))
                            using (Matrix m = new Matrix())
                            {
                                g.SmoothingMode = SmoothingMode.AntiAlias;
                                g.PixelOffsetMode = PixelOffsetMode.Half;
                                g.TranslateTransform(-b.X, -b.Y);
                                g.FillPath(tb, sel);
                            }
                        }
                    }
                }
            }
            dragging = false;
            if (result == null) { pts.Clear(); lastDirty = Rectangle.Empty; Invalidate(); return; }   // too small: try again
            Hide();
            try { Shot.Deliver(result, clear); } finally { result.Dispose(); }
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            string m = e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1 || e.KeyCode == Keys.R ? "area"
                     : e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2 || e.KeyCode == Keys.C ? "circle"
                     : e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3 || e.KeyCode == Keys.D ? "draw" : null;
            if (m != null && m != mode) { mode = m; Invalidate(); }
            if (e.KeyCode == Keys.ShiftKey && dragging) { square = true; Refresh2(); }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.ShiftKey && dragging) { square = false; Refresh2(); }
        }
    }

    // ------------------------------------------------------------------ switching the sound output
    static class AudioSwitch
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int Item(uint index, out IMMDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        }
        // Windows has no public call for choosing the default device; this is the one its own sound settings use.
        // Only SetDefaultEndpoint is called. The entries before it just keep it in the right slot.
        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat();
            [PreserveSig] int GetDeviceFormat();
            [PreserveSig] int ResetDeviceFormat();
            [PreserveSig] int SetDeviceFormat();
            [PreserveSig] int GetProcessingPeriod();
            [PreserveSig] int SetProcessingPeriod();
            [PreserveSig] int GetShareMode();
            [PreserveSig] int SetShareMode();
            [PreserveSig] int GetPropertyValue();
            [PreserveSig] int SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
        }
        [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
        [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p; public IntPtr p2; }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

        public class Device { public string Id, Name; }

        static string NameOf(IMMDevice dev)
        {
            IPropertyStore store;
            if (dev.OpenPropertyStore(0, out store) != 0 || store == null) return "";
            PROPERTYKEY key = new PROPERTYKEY(); key.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); key.pid = 14;   // friendly name
            PROPVARIANT pv;
            string name = "";
            if (store.GetValue(ref key, out pv) == 0)
            {
                if (pv.vt == 31 && pv.p != IntPtr.Zero) name = Marshal.PtrToStringUni(pv.p);
                PropVariantClear(ref pv);
            }
            Marshal.ReleaseComObject(store);
            return name ?? "";
        }

        public static volatile string DefaultId, DefaultName, DefaultFull;   // the output in use, as last read

        // What a menu item that switches outputs calls the one in use: its own short name for it where it has one.
        public static string NameFor(Item it)
        {
            string full = DefaultFull;
            if (full != null && it.Steps.Count > 0)
                foreach (string part in (it.Steps[0].Value ?? "").Split('|'))
                {
                    string f = part.Trim();
                    if (f.Length > 0 && !f.StartsWith("id:", StringComparison.Ordinal) && full.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0) return f;
                }
            return DefaultName;
        }
        public static volatile bool Watching;                    // the menu lists the outputs, so a change in them matters
        static string signature = "";

        // Windows names an output "Speakers (Focusrite USB Audio)": the part that tells outputs apart is the useful one.
        public static string Short(string name)
        {
            name = (name ?? "").Trim();
            int open = name.IndexOf(" (", StringComparison.Ordinal);
            if (open <= 0 || !name.EndsWith(")", StringComparison.Ordinal)) return name;
            string outside = name.Substring(0, open).Trim(), inside = name.Substring(open + 2, name.Length - open - 3).Trim();
            string o = outside.ToLowerInvariant();
            foreach (string dull in new string[] { "speakers", "speaker", "headphones", "headphone", "headset", "headset earphone", "digital audio", "digital output", "line out", "output", "realtek digital output", "hdmi" })
                if (o == dull) return Trim(inside.Length > 0 ? inside : outside);
            return Trim(outside);
        }

        // "Focusrite Usb Audio" says no more than "Focusrite".
        static string Trim(string name)
        {
            bool cut = true;
            while (cut)
            {
                cut = false;
                foreach (string tail in new string[] { " Audio", " USB", " Usb", " Device", " Audio Device" })
                    if (name.Length > tail.Length + 2 && name.EndsWith(tail, StringComparison.Ordinal)) { name = name.Substring(0, name.Length - tail.Length).TrimEnd(); cut = true; }
            }
            return name;
        }

        static string Symbol(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            foreach (string w in new string[] { "headphone", "headset", "earphone", "earbud", "buds", "airpods" }) if (n.IndexOf(w, StringComparison.Ordinal) >= 0) return "headphones";
            foreach (string w in new string[] { "hdmi", "nvidia", "display", "monitor", " tv", "amd high definition" }) if (n.IndexOf(w, StringComparison.Ordinal) >= 0) return "monitor";
            return "speaker";
        }

        static string Sign(List<Device> list)
        {
            StringBuilder b = new StringBuilder();
            foreach (Device d in list) b.Append(d.Id).Append('|');
            return b.ToString();
        }

        // One option for each output the item switches between: the ones it names, or every connected one (six at most).
        public static void AddOutputs(List<Item> into, Item parent)
        {
            try
            {
                string def;
                List<Device> list = List(out def);
                signature = Sign(list);
                Watching = true;
                foreach (Device d in list) if (d.Id == def && DefaultId == null) { DefaultId = def; DefaultName = Short(d.Name); DefaultFull = d.Name; }
                List<KeyValuePair<Device, string>> show = new List<KeyValuePair<Device, string>>();
                string[] named = parent.Steps.Count > 0 && parent.Steps[0].Kind == "audio" ? (parent.Steps[0].Value ?? "").Split('|') : new string[0];
                bool all = named.Length == 0 || (named.Length == 1 && (named[0].Trim().Length == 0 || string.Equals(named[0].Trim(), "next", StringComparison.OrdinalIgnoreCase)));
                if (all) foreach (Device d in list) show.Add(new KeyValuePair<Device, string>(d, Short(d.Name)));
                else
                    foreach (string part in named)
                    {
                        string f = part.Trim();
                        if (f.Length == 0) continue;
                        foreach (Device d in list) if (d.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0) { show.Add(new KeyValuePair<Device, string>(d, f)); break; }
                    }
                // With more than six, the one in use takes the last place so it is always among them.
                for (int i = 6; i < show.Count; i++) if (show[i].Key.Id == def) { show[5] = show[i]; break; }
                for (int i = 0; i < show.Count && i < 6; i++)
                {
                    Item it = new Item();
                    it.Label = show[i].Value; it.OutputId = show[i].Key.Id; it.GlyphSpec = Symbol(show[i].Key.Name);
                    it.Steps.Add(new Step { Kind = "audio", Value = "id:" + show[i].Key.Id });
                    into.Add(it);
                }
            }
            catch (Exception ex) { Logger.Log("sound outputs could not be listed: " + ex.Message); }
        }

        // The sound outputs that are plugged in and switched on, and which one is the default now.
        public static List<Device> List(out string defaultId)
        {
            List<Device> list = new List<Device>();
            defaultId = null;
            IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice def;
            if (en.GetDefaultAudioEndpoint(0, 0, out def) == 0 && def != null) { def.GetId(out defaultId); Marshal.ReleaseComObject(def); }
            IMMDeviceCollection col;
            if (en.EnumAudioEndpoints(0, 1, out col) != 0 || col == null) throw new Exception("Windows would not list the sound outputs.");
            uint n; col.GetCount(out n);
            for (uint i = 0; i < n; i++)
            {
                IMMDevice d;
                if (col.Item(i, out d) != 0 || d == null) continue;
                Device dev = new Device();
                d.GetId(out dev.Id);
                dev.Name = NameOf(d);
                Marshal.ReleaseComObject(d);
                list.Add(dev);
            }
            Marshal.ReleaseComObject(col);
            Marshal.ReleaseComObject(en);
            return list;
        }

        public static void SetDefault(string id)
        {
            IPolicyConfig pc = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                for (int role = 0; role < 3; role++)
                {
                    int hr = pc.SetDefaultEndpoint(id, role);
                    if (hr < 0) throw new Exception("Windows refused the switch (0x" + hr.ToString("X8") + ").");
                }
            }
            finally { Marshal.ReleaseComObject(pc); }
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float db, ref Guid context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute(int mute, ref Guid context);
            [PreserveSig] int GetMute(out int mute);
        }

        // The volume of whatever output is in use, 0 to 1 (-1 until it has been read).
        // A worker of its own talks to Windows, so the mouse and the drawing never wait for it.
        public static volatile float Level = -1f;
        public static volatile int Muted = -1;   // 1 while the sound is muted, 0 while it is not, -1 until it has been read
        static float wanted = -1f;
        static bool reread;
        static readonly object gate = new object();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static Thread worker;

        public static void RefreshVolume() { lock (gate) reread = true; Kick(); }
        public static void SetVolume(float v)
        {
            v = Math.Max(0f, Math.Min(1f, v));
            Level = v;
            lock (gate) wanted = v;
            Kick();
        }
        static void Kick()
        {
            lock (gate)
            {
                if (worker == null) { worker = new Thread(VolumeLoop); worker.IsBackground = true; worker.Start(); }
            }
            wake.Set();
        }
        static void VolumeLoop()
        {
            IAudioEndpointVolume ep = null;
            while (true)
            {
                wake.WaitOne();
                bool r; float w;
                lock (gate) { r = reread; reread = false; w = wanted; wanted = -1f; }
                try
                {
                    if (r || ep == null)
                    {
                        if (ep != null) { Marshal.ReleaseComObject(ep); ep = null; }
                        IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                        IMMDevice dev;
                        if (en.GetDefaultAudioEndpoint(0, 1, out dev) == 0 && dev != null)
                        {
                            try { string id; dev.GetId(out id); string full = NameOf(dev); DefaultId = id; DefaultFull = full; DefaultName = Short(full); } catch { }
                            Guid iid = typeof(IAudioEndpointVolume).GUID;
                            object o;
                            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0) ep = (IAudioEndpointVolume)o;
                            Marshal.ReleaseComObject(dev);
                        }
                        Marshal.ReleaseComObject(en);
                        if (Watching)
                        {
                            // An output was plugged in or removed: the menu is read again so its list matches.
                            try { string d0; string now = Sign(List(out d0)); if (now != signature) { signature = now; App.MenuChanged(); } } catch { }
                        }
                        float cur;
                        if (ep != null && w < 0 && ep.GetMasterVolumeLevelScalar(out cur) == 0) Level = cur;
                        int mute;
                        if (ep != null && ep.GetMute(out mute) == 0) Muted = mute != 0 ? 1 : 0;
                    }
                    if (ep != null && w >= 0) { Guid ctx = Guid.Empty; ep.SetMasterVolumeLevelScalar(w, ref ctx); }
                }
                catch (Exception ex) { Logger.Log("volume: " + ex.Message); ep = null; }
            }
        }

        // One name: switch to it. Several: switch to the one after whichever is in use now. Returns the new output's name.
        public static string Switch(string[] wanted)
        {
            string defId;
            List<Device> devices = List(out defId);
            if (wanted.Length == 1 && string.Equals((wanted[0] ?? "").Trim(), "next", StringComparison.OrdinalIgnoreCase))
            {
                // "next" goes through every output that is connected.
                wanted = new string[devices.Count];
                for (int i = 0; i < devices.Count; i++) wanted[i] = "id:" + devices[i].Id;
            }
            List<Device> match = new List<Device>();
            foreach (string w in wanted)
            {
                string frag = (w ?? "").Trim();
                Device found = null;
                if (frag.Length > 0)
                    foreach (Device d in devices) if (frag.StartsWith("id:", StringComparison.Ordinal) ? d.Id == frag.Substring(3) : d.Name.IndexOf(frag, StringComparison.OrdinalIgnoreCase) >= 0) { found = d; break; }
                match.Add(found);
            }
            Device target = null;
            string targetLabel = null;
            int cur = -1;
            for (int i = 0; i < match.Count; i++) if (match[i] != null && match[i].Id == defId) { cur = i; break; }
            for (int step = 1; step <= match.Count && target == null; step++)
            {
                int k = (cur + step + match.Count) % match.Count;
                Device cand = match[k];
                if (cand != null && (cand.Id != defId || match.Count == 1)) { target = cand; targetLabel = wanted[k].Trim().StartsWith("id:", StringComparison.Ordinal) ? Short(cand.Name) : wanted[k].Trim(); }
            }
            if (target == null)
            {
                bool any = false;
                foreach (Device d in match) if (d != null) any = true;
                if (any) return null;   // the only one that is connected is already in use
                throw new Exception("No connected sound output matches \"" + string.Join("\" or \"", wanted) + "\".");
            }
            if (target.Id != defId) SetDefault(target.Id);
            Logger.Log("sound output set to " + target.Name);
            DefaultId = target.Id; DefaultFull = target.Name; DefaultName = Short(target.Name);
            return targetLabel;   // the short name from the menu reads better than Windows' full device name
        }
    }

    // ------------------------------------------------------------------ the overlay window
    class MenuWindow : Form
    {
        public MenuWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style = unchecked((int)0x80000000);                       // popup
                cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x08000000;      // layered, click-through, no taskbar, topmost, never takes focus
                return cp;
            }
        }
        public bool Present(Bitmap bmp, int left, int top, byte alpha)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(screen);
            IntPtr hbm = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Native.SelectObject(mem, hbm);
            Native.SIZE sz = new Native.SIZE(bmp.Width, bmp.Height);
            Native.POINT src = new Native.POINT(0, 0), dst = new Native.POINT(left, top);
            Native.BLENDFUNCTION bf = new Native.BLENDFUNCTION();
            bf.SourceConstantAlpha = alpha; bf.AlphaFormat = 1;
            bool ok = Native.UpdateLayeredWindow(Handle, screen, ref dst, ref sz, mem, ref src, 0, ref bf, 2);
            Native.SelectObject(mem, old);
            Native.DeleteObject(hbm);
            Native.DeleteDC(mem);
            Native.ReleaseDC(IntPtr.Zero, screen);
            return ok;
        }
        public void ShowNoActivate() { Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40); }
        public void HideNow() { Native.ShowWindow(Handle, 0); }
    }

    // ------------------------------------------------------------------ actions
    static class Actions
    {
        public static readonly IntPtr MAGIC = new IntPtr(0x52444D31);   // marks input we send, so our own hook ignores it

        static readonly Dictionary<string, ushort> VK = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase) {
            {"ctrl",0x11},{"control",0x11},{"shift",0x10},{"alt",0x12},{"win",0x5B},
            {"enter",0x0D},{"return",0x0D},{"tab",0x09},{"esc",0x1B},{"escape",0x1B},{"space",0x20},{"backspace",0x08},
            {"delete",0x2E},{"del",0x2E},{"insert",0x2D},{"home",0x24},{"end",0x23},{"pgup",0x21},{"pgdn",0x22},
            {"up",0x26},{"down",0x28},{"left",0x25},{"right",0x27},{"printscreen",0x2C},
            {"play_pause",0xB3},{"next_track",0xB0},{"prev_track",0xB1},{"mute",0xAD},{"volume_up",0xAF},{"volume_down",0xAE},
            {"plus",0xBB},{"minus",0xBD},{"comma",0xBC},{"period",0xBE}
        };

        static bool TryVk(string k, out ushort vk)
        {
            if (VK.TryGetValue(k, out vk)) return true;
            int f;
            if (k.Length >= 2 && (k[0] == 'f' || k[0] == 'F') && int.TryParse(k.Substring(1), out f) && f >= 1 && f <= 24) { vk = (ushort)(0x70 + f - 1); return true; }
            if (k.Length == 1)
            {
                char ch = char.ToUpperInvariant(k[0]);
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) { vk = ch; return true; }
                short r = Native.VkKeyScan(k[0]);
                if (r != -1) { vk = (ushort)(r & 0xFF); return true; }
            }
            vk = 0; return false;
        }

        static Native.INPUT Key(ushort vk, bool up)
        {
            Native.INPUT i = new Native.INPUT(); i.type = 1;
            i.U.ki.wVk = vk;
            bool ext = (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C;
            i.U.ki.dwFlags = (up ? 2u : 0u) | (ext ? 1u : 0u);
            i.U.ki.dwExtraInfo = MAGIC;
            return i;
        }

        public static void SendKeys(string spec)
        {
            foreach (string chord in (spec ?? "").Split(new char[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                List<ushort> vks = new List<ushort>();
                foreach (string raw in chord.Split('+'))
                {
                    string k = raw.Trim(); if (k.Length == 0) continue;
                    ushort vk;
                    if (!TryVk(k, out vk)) { Logger.Log("unknown key: " + k); vks.Clear(); break; }
                    vks.Add(vk);
                }
                if (vks.Count == 0) continue;
                Native.INPUT[] ins = new Native.INPUT[vks.Count * 2];
                for (int i = 0; i < vks.Count; i++) ins[i] = Key(vks[i], false);
                for (int i = 0; i < vks.Count; i++) ins[vks.Count + i] = Key(vks[vks.Count - 1 - i], true);
                Native.SendInput((uint)ins.Length, ins, Marshal.SizeOf(typeof(Native.INPUT)));
                Thread.Sleep(35);
            }
        }

        public static void TypeText(string text)
        {
            foreach (char ch in text ?? "")
            {
                Native.INPUT[] ins = new Native.INPUT[2];
                for (int i = 0; i < 2; i++)
                {
                    ins[i].type = 1; ins[i].U.ki.wScan = ch;
                    ins[i].U.ki.dwFlags = 4u | (i == 1 ? 2u : 0u);   // unicode
                    ins[i].U.ki.dwExtraInfo = MAGIC;
                }
                Native.SendInput(2, ins, Marshal.SizeOf(typeof(Native.INPUT)));
                Thread.Sleep(4);
            }
        }

        // Presses and/or releases a mouse button for real: 1 middle, 2 back, 3 forward.
        public static void Button(int btn, bool down, bool up)
        {
            uint fd = btn == 1 ? 0x20u : 0x80u, fu = btn == 1 ? 0x40u : 0x100u, data = btn == 3 ? 2u : btn == 2 ? 1u : 0u;
            List<Native.INPUT> l = new List<Native.INPUT>();
            if (down) { Native.INPUT i = new Native.INPUT(); i.U.mi.dwFlags = fd; i.U.mi.mouseData = data; i.U.mi.dwExtraInfo = MAGIC; l.Add(i); }
            if (up) { Native.INPUT i = new Native.INPUT(); i.U.mi.dwFlags = fu; i.U.mi.mouseData = data; i.U.mi.dwExtraInfo = MAGIC; l.Add(i); }
            Native.SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf(typeof(Native.INPUT)));
        }
        public static void MiddleButton(bool down, bool up) { Button(1, down, up); }

        static readonly Dictionary<uint, string> procNames = new Dictionary<uint, string>();
        public static string ProcessName(uint pid)
        {
            string name;
            lock (procNames)
            {
                if (procNames.TryGetValue(pid, out name)) return name;
            }
            name = "";
            IntPtr h = Native.OpenProcess(0x1000, false, pid);
            if (h != IntPtr.Zero)
            {
                StringBuilder sb = new StringBuilder(1024); int len = sb.Capacity;
                if (Native.QueryFullProcessImageName(h, 0, sb, ref len)) { try { name = Path.GetFileName(sb.ToString()); } catch { } }
                Native.CloseHandle(h);
            }
            lock (procNames)
            {
                if (procNames.Count > 300) procNames.Clear();
                procNames[pid] = name;
            }
            return name;
        }

        // Windows stops background programs from pushing windows to the front. A program that has just sent input
        // counts as the one the user is working with, so send an empty mouse event and then pass that right on
        // to whatever we are about to open.
        public static void ClaimForeground()
        {
            Native.INPUT[] ins = new Native.INPUT[1];
            ins[0].type = 0; ins[0].U.mi.dwExtraInfo = MAGIC;
            Native.SendInput(1, ins, Marshal.SizeOf(typeof(Native.INPUT)));
            Native.AllowSetForegroundWindow(-1);
        }

        // If the app already has a window, switch to it instead of starting a second copy.
        static bool FocusExisting(string exeName)
        {
            IntPtr found = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h)) return true;
                if (Native.GetWindow(h, 4) != IntPtr.Zero) return true;            // owned (a dialog)
                if ((Native.GetWindowLong(h, -20) & 0x80) != 0) return true;       // tool window
                if (Native.GetWindowTextLength(h) == 0) return true;
                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                if (!string.Equals(ProcessName(pid), exeName, StringComparison.OrdinalIgnoreCase)) return true;
                found = h; return false;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            if (Native.IsIconic(found)) Native.ShowWindow(found, 9);
            ClaimForeground();
            if (Native.SetForegroundWindow(found) && Native.GetForegroundWindow() == found) return true;
            uint dummy;
            uint fg = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out dummy), me = Native.GetCurrentThreadId();
            Native.AttachThreadInput(me, fg, true);
            Native.BringWindowToTop(found);
            Native.SetForegroundWindow(found);
            Native.AttachThreadInput(me, fg, false);
            if (Native.GetForegroundWindow() != found) Native.SwitchToThisWindow(found, true);
            return true;
        }

        public static string LastRun = "";
        public static void Run(Item it)
        {
            if (it.Steps.Count == 0) return;
            LastRun = it.Label;
            Logger.Log("RUN " + it.Label);
            List<Step> steps = it.Steps;
            Thread t = new Thread(delegate()
            {
                foreach (Step st in steps)
                {
                    try { RunStep(st); }
                    catch (Exception ex) { Logger.Log("step failed (" + st.Kind + " " + (st.Target ?? st.Value) + "): " + ex.Message); App.Notify("Couldn't run \"" + it.Label + "\": " + ex.Message); break; }
                    Thread.Sleep(30);
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        static void RunStep(Step st)
        {
            if (st.Kind == "wait") { Thread.Sleep(Math.Max(0, Math.Min(30000, st.Ms))); return; }
            if (st.Kind == "keys") { SendKeys(st.Value); return; }
            if (st.Kind == "text") { TypeText(st.Value); return; }
            if (st.Kind == "screenshot") { Shot.Run(st.Value); return; }
            if (st.Kind == "download") { App.OpenDownloader(); return; }
            if (st.Kind == "audio")
            {
                string name = AudioSwitch.Switch((st.Value ?? "").Split('|'));
                if (name == null) { App.Toast("Only one of those outputs is connected"); return; }
                Thread.Sleep(150);          // let Windows finish moving to the new output,
                Sound.Play("on");           // so this chime comes out of it
                App.Toast("Sound: " + name);
                AudioSwitch.RefreshVolume();   // the volume slider and the "in use" mark follow the new output
                return;
            }
            if (st.Kind != "open") return;
            string target = Icons.ResolvePath(st.Target);
            string args = Environment.ExpandEnvironmentVariables(st.Args ?? "");
            if (target.Length == 0) return;
            bool exe = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            if (exe && args.Length == 0 && !st.ForceNew)
            {
                string name = null;
                try { name = Path.GetFileName(target); } catch { }
                if (name != null && FocusExisting(name)) { Logger.Log("focused " + name); return; }
            }
            ClaimForeground();
            ProcessStartInfo psi = new ProcessStartInfo(target);
            psi.UseShellExecute = true;
            if (args.Length > 0) psi.Arguments = args;
            try { if (exe && Path.IsPathRooted(target) && File.Exists(target)) psi.WorkingDirectory = Path.GetDirectoryName(target); } catch { }
            Process.Start(psi);
            Logger.Log("opened " + target + (args.Length > 0 ? " " + args : ""));
        }
    }

    // ------------------------------------------------------------------ the app
    // One press of the middle button. The mouse thread writes it, the drawing thread reads it.
    class Session
    {
        public Config Cfg;
        public int CX, CY, Size;
        public float Scale;
        public bool Shifted;
        public volatile int CurX, CurY;
        public volatile int Hover = -1, Sub = -1;
        public volatile int Phase;   // 0 getting ready, 1 open, 2 closing after a pick, 3 closing after a cancel, 4 never shown
    }

    // Three threads keep everything smooth:
    //   main     tray icon, settings file, the small notice pill
    //   mouse    the mouse hook and the hold / tap / drag decisions (must answer Windows instantly)
    //   drawing  the glass and its animation, paced to the screen's refresh
    class App : ApplicationContext
    {
        enum St { Idle, Pending, Open, PassThrough, Cancelled }
        const int WM_MOUSEMOVE = 0x200, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_MBUTTONDOWN = 0x207, WM_MBUTTONUP = 0x208, WM_XBUTTONDOWN = 0x20B, WM_XBUTTONUP = 0x20C;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static App instance;
        readonly string configPath;
        readonly bool selfTest;
        volatile Config cfg = new Config();

        // main thread
        readonly MenuWindow win = new MenuWindow();
        readonly MenuWindow toastWin = new MenuWindow();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer toastTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer reloadTimer = new System.Windows.Forms.Timer();
        FileSystemWatcher watcher;
        MenuItem pauseItem;
        SettingsForm settings;
        readonly System.Windows.Forms.Timer trimTimer = new System.Windows.Forms.Timer();
        IntPtr menuHwnd;

        // mouse thread
        Control hookCtl;
        System.Windows.Forms.Timer holdTimer, safetyTimer, rehookTimer, openSoundTimer;
        const int TapMs = 250;        // a press shorter than this that never leaves the middle is an ordinary middle click
        const int OpenSoundMs = 110;  // the opening sound waits this long after a still press, so plain clicks stay silent
        long downAt;
        int replays;
        bool manualOff, downExcluded;
        int downBtn = 1;   // the button that started the press now in progress
        Native.HookProc hookProc;   // kept in a field so it is never garbage collected
        IntPtr hook = IntPtr.Zero;
        St state = St.Idle;
        volatile bool paused;
        bool swallowRightUp, forceExcluded;
        Native.POINT downPt;
        int moveTol = 10, excludedClicks;
        Session sess;
        readonly Stopwatch clock = Stopwatch.StartNew();
        long overrideUntil, lastExcludedClick;

        // drawing thread
        readonly AutoResetEvent renderWake = new AutoResetEvent(false);
        volatile Session current;
        volatile bool quit, presentOk;

        public App(string configFile, string selfTestOut)
        {
            instance = this;
            configPath = configFile;
            selfTest = selfTestOut != null;
            menuHwnd = win.Handle;            // create the windows now, on the main thread
            Shot.MenuHwnd = menuHwnd;
            IntPtr force = toastWin.Handle;
            toastTimer.Interval = 1700;
            toastTimer.Tick += delegate { toastTimer.Stop(); toastWin.HideNow(); };

            tray.Icon = MakeTrayIcon(Math.Max(16, SystemInformation.SmallIconSize.Width), TaskbarIsLight());
            tray.Text = "RadialBar";
            ContextMenu menu = new ContextMenu();
            MenuItem settingsItem = menu.MenuItems.Add("Settings...", delegate { ShowSettings(); });
            settingsItem.DefaultItem = true;
            menu.MenuItems.Add("Edit menu items...", delegate { EditMenu(); });
            pauseItem = menu.MenuItems.Add("Pause", delegate { paused = !paused; pauseItem.Checked = paused; });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("Exit", delegate { ExitThread(); });
            tray.ContextMenu = menu;
            tray.DoubleClick += delegate { ShowSettings(); };
            tray.Visible = true;
            trimTimer.Interval = 4000;
            trimTimer.Tick += delegate { trimTimer.Stop(); Program.TrimMemory(); };

            reloadTimer.Interval = 350;
            reloadTimer.Tick += delegate { reloadTimer.Stop(); Reload(false); };
            Reload(false);
            try
            {
                watcher = new FileSystemWatcher(Path.GetDirectoryName(configPath), "*.json");   // menu.json and settings.json
                watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName;
                FileSystemEventHandler h = delegate { try { win.BeginInvoke(new MethodInvoker(delegate { reloadTimer.Stop(); reloadTimer.Start(); })); } catch { } };
                watcher.Changed += h; watcher.Created += h;
                watcher.Renamed += delegate { try { win.BeginInvoke(new MethodInvoker(delegate { reloadTimer.Stop(); reloadTimer.Start(); })); } catch { } };
                watcher.EnableRaisingEvents = true;
            }
            catch { }

            hookProc = HookCallback;
            Thread render = new Thread(RenderMain);
            render.IsBackground = true; render.Name = "drawing";
            render.Start();
            ManualResetEvent ready = new ManualResetEvent(false);
            Thread mouse = new Thread(delegate() { HookMain(ready); });
            mouse.SetApartmentState(ApartmentState.STA);
            mouse.IsBackground = true; mouse.Name = "mouse";
            mouse.Start();
            ready.WaitOne(5000);
            Logger.Log("started, hook=" + (hook != IntPtr.Zero) + ", items=" + cfg.Items.Count);
            if (selfTest) StartSelfTest(selfTestOut);
        }

        protected override void ExitThreadCore()
        {
            quit = true;
            renderWake.Set();
            try
            {
                if (hookCtl != null) hookCtl.BeginInvoke(new MethodInvoker(delegate
                {
                    if (hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
                    Application.ExitThread();
                }));
            }
            catch { }
            tray.Visible = false;
            base.ExitThreadCore();
        }

        // Opens the video downloader window. Safe to call from any thread.
        public static void OpenDownloader()
        {
            App a = instance; if (a == null) return;
            try { a.win.BeginInvoke(new MethodInvoker(delegate { DownloadForm.Open(); })); } catch { }
        }

        public static void Notify(string msg)
        {
            App a = instance; if (a == null) return;
            try { a.win.BeginInvoke(new MethodInvoker(delegate { a.tray.ShowBalloonTip(5000, "RadialBar", msg, ToolTipIcon.Warning); })); } catch { }
        }

        // Shows the small pill next to the pointer. Safe to call from any thread.
        // The menu depends on something outside its file that has changed (the sound outputs), so it is read again.
        public static void MenuChanged()
        {
            App a = instance; if (a == null) return;
            try { a.win.BeginInvoke(new MethodInvoker(delegate { a.reloadTimer.Stop(); a.reloadTimer.Start(); })); } catch { }
        }

        public static void Toast(string text)
        {
            App a = instance; if (a == null) return;
            try { a.win.BeginInvoke(new MethodInvoker(delegate { a.ShowToast(text); })); } catch { }
        }

        static bool TaskbarIsLight()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("SystemUsesLightTheme");
                    return v is int && (int)v == 1;
                }
            }
            catch { return false; }
        }

        // The mark in the notification area: a ring with an opening, and the option being picked sitting in it.
        // One colour, so it sits with the other system icons: white on a dark taskbar, near-black on a light one.
        public static Bitmap DrawMark(int n, Color ink)
        {
            Bitmap b = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (Pen ring = new Pen(ink, n * 0.135f))
            using (SolidBrush dot = new SolidBrush(ink))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                float c = n / 2f, r = n * 0.355f, d = n * 0.105f;
                ring.StartCap = LineCap.Round; ring.EndCap = LineCap.Round;
                g.DrawArc(ring, c - r, c - r, 2 * r, 2 * r, -12, 274);
                double a = -51 * Math.PI / 180;
                g.FillEllipse(dot, c + (float)Math.Cos(a) * r - d, c + (float)Math.Sin(a) * r - d, 2 * d, 2 * d);
            }
            return b;
        }

        static Icon MakeTrayIcon(int n, bool lightBar)
        {
            using (Bitmap b = DrawMark(n, lightBar ? Color.FromArgb(28, 28, 30) : Color.White))
            {
                IntPtr h = b.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return icon;
            }
        }

        // ------------------------------------------------------------ what the settings window needs
        internal Config Current { get { return cfg; } }
        internal bool StartupOn { get { return StartupEnabled(); } }
        internal void FlipStartup() { ToggleStartup(); }
        internal void EditMenu() { try { Process.Start("notepad.exe", "\"" + configPath + "\""); } catch { } }

        // Takes a change from the settings window into use straight away (the window saves it to the file itself).
        internal void Apply(Config w)
        {
            Config old = cfg, c = old.Clone();
            c.CopyTunablesFrom(w);
            cfg = c;
            if (old.Sounds != c.Sounds || old.Volume != c.Volume) Sound.Configure(c.Sounds, c.Volume);
            tray.Text = "RadialBar: hold the " + Config.ButtonName(c.Trigger) + " mouse button";
        }

        void ShowSettings()
        {
            if (settings != null && !settings.IsDisposed) { settings.Activate(); return; }
            settings = new SettingsForm(this, configPath);
            settings.FormClosed += delegate { settings = null; trimTimer.Stop(); trimTimer.Start(); };
            settings.Show();
            settings.Activate();
        }

        bool StartupEnabled()
        {
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("RadialBar") != null; }
            catch { return false; }
        }
        void ToggleStartup()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k.GetValue("RadialBar") != null) k.DeleteValue("RadialBar", false);
                    else k.SetValue("RadialBar", "\"" + Application.ExecutablePath + "\"");
                }
            }
            catch (Exception ex) { tray.ShowBalloonTip(5000, "RadialBar", "Couldn't change the startup setting: " + ex.Message, ToolTipIcon.Warning); }
        }

        void Reload(bool announce)
        {
            try
            {
                Config c = Config.Load(configPath);
                cfg = c;
                Sound.Configure(c.Sounds, c.Volume);
                tray.Text = "RadialBar: hold the " + Config.ButtonName(c.Trigger) + " mouse button";
                Logger.Log("loaded " + c.Items.Count + " items");
                if (announce) tray.ShowBalloonTip(2500, "RadialBar", "Menu reloaded: " + c.Items.Count + " items.", ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                Logger.Log("config error: " + ex.Message);
                tray.ShowBalloonTip(8000, "RadialBar", "menu.json has a problem, so the last working menu is still in use.\n" + ex.Message, ToolTipIcon.Warning);
            }
        }

        void ShowToast(string text)
        {
            Native.POINT p;
            if (!Native.GetCursorPos(out p)) return;
            IntPtr mon = Native.MonitorFromPoint(p, 2);
            uint dpiX = 96, dpiY = 96;
            try { Native.GetDpiForMonitor(mon, 0, out dpiX, out dpiY); } catch { }
            float s = dpiX / 96f;
            using (Bitmap b = Renderer.Toast(cfg, s, text))
            {
                int x = p.X - b.Width / 2, y = p.Y + (int)(26 * s);
                Native.MONITORINFO mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
                if (Native.GetMonitorInfo(mon, ref mi))
                {
                    x = Math.Max(mi.rcMonitor.L + 4, Math.Min(mi.rcMonitor.R - b.Width - 4, x));
                    if (y + b.Height + 4 > mi.rcMonitor.B) y = p.Y - (int)(26 * s) - b.Height;
                }
                toastWin.Present(b, x, y, 255);
            }
            toastWin.ShowNoActivate();
            toastTimer.Stop(); toastTimer.Start();
        }

        // ------------------------------------------------------------ mouse thread
        void HookMain(ManualResetEvent ready)
        {
            hookCtl = new Control();
            IntPtr force = hookCtl.Handle;
            holdTimer = new System.Windows.Forms.Timer();
            holdTimer.Tick += delegate { holdTimer.Stop(); if (state == St.Pending) { state = St.Open; OpenNow(false); } };
            openSoundTimer = new System.Windows.Forms.Timer();
            openSoundTimer.Tick += delegate { openSoundTimer.Stop(); if (state == St.Open) Sound.Play("open"); };
            safetyTimer = new System.Windows.Forms.Timer();
            safetyTimer.Interval = 30000;   // safety net if a button release was missed
            safetyTimer.Tick += delegate { safetyTimer.Stop(); if (state == St.Open) { state = St.Idle; EndSession(3); } };
            rehookTimer = new System.Windows.Forms.Timer();
            rehookTimer.Interval = 120000;  // Windows can silently drop a mouse hook; refreshing it is cheap insurance
            rehookTimer.Tick += delegate { if (state == St.Idle && !selfTest) InstallHook(); };
            rehookTimer.Start();
            if (!selfTest) InstallHook();
            ready.Set();
            Application.Run();
        }

        void InstallHook()
        {
            IntPtr fresh = Native.SetWindowsHookEx(14, hookProc, Native.GetModuleHandle(null), 0);
            if (fresh == IntPtr.Zero) { Logger.Log("hook install failed: " + Marshal.GetLastWin32Error()); return; }
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = fresh;
        }

        IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                int btn = msg == WM_MBUTTONDOWN || msg == WM_MBUTTONUP ? 1 : (msg == WM_XBUTTONDOWN || msg == WM_XBUTTONUP ? -1 : 0);
                bool interesting = btn != 0
                    || (msg == WM_MOUSEMOVE && (state == St.Pending || state == St.Open))
                    || (msg == WM_RBUTTONDOWN && state == St.Open) || (msg == WM_RBUTTONUP && swallowRightUp);
                if (interesting)
                {
                    Native.MSLLHOOKSTRUCT h = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                    bool ours = (h.flags & 1) != 0 && h.dwExtraInfo == Actions.MAGIC;
                    if (!ours)
                    {
                        bool swallow = false;
                        try
                        {
                            if (btn == 0) swallow = OnMouse(msg, h.pt);
                            else
                            {
                                if (btn < 0) btn = (h.mouseData >> 16) == 2 ? 3 : 2;   // the two side buttons: back and forward
                                bool down = msg == WM_MBUTTONDOWN || msg == WM_XBUTTONDOWN;
                                Config c = cfg;
                                if (down ? btn == c.Trigger : (btn == downBtn && state != St.Idle) || btn == c.Trigger)
                                {
                                    if (down) downBtn = btn;
                                    swallow = OnMouse(down ? WM_MBUTTONDOWN : WM_MBUTTONUP, h.pt);
                                }
                                else if (down && btn == c.ToggleButton && !paused && QuickClicks(c.ToggleClicks))
                                    Toggle(c, Excluded(c, h.pt));   // a separate on/off button is only counted, never taken away from the app
                            }
                        }
                        catch (Exception ex) { Logger.Log("hook error: " + ex.Message); state = St.Idle; }
                        if (swallow) return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(hook, nCode, wParam, lParam);
        }

        void EndSession(int phase)
        {
            Session s = sess;
            if (s == null) return;
            s.Phase = phase;
            renderWake.Set();
        }

        // Runs inside the mouse hook, so it only ever does quick arithmetic and hands the rest to other threads.
        bool OnMouse(int msg, Native.POINT pt)
        {
            switch (msg)
            {
                case WM_MBUTTONDOWN:
                    openSoundTimer.Stop();
                    if (state != St.Idle)
                    {
                        holdTimer.Stop(); safetyTimer.Stop();
                        EndSession(state == St.Open ? 3 : 4);
                        state = St.Idle;
                    }
                    Config c = cfg;
                    if (paused || c.Items.Count == 0) return false;
                    downExcluded = Excluded(c, pt);
                    if (manualOff || (downExcluded && clock.ElapsedMilliseconds >= overrideUntil))
                    {
                        // RadialBar is off here, so the click is left alone. Three quick ones switch it back on:
                        // for good if you had switched it off yourself, and for a while inside an excluded app.
                        if (c.ToggleButton == 0 && QuickClicks(c.ToggleClicks)) Toggle(c, downExcluded);
                        return false;
                    }
                    state = St.Pending; downPt = pt; downAt = clock.ElapsedMilliseconds;
                    Prepare(c, pt);
                    holdTimer.Interval = Math.Max(1, c.HoldMs); holdTimer.Start();
                    return true;

                case WM_MOUSEMOVE:
                    if (state == St.Pending)
                    {
                        int dx = pt.X - downPt.X, dy = pt.Y - downPt.Y;
                        if (dx * dx + dy * dy > moveTol * moveTol)
                        {
                            holdTimer.Stop();
                            Session q = sess;
                            if (q != null && q.Cfg.Instant)
                            {
                                // Moving straight away means you already know where you are going: open now, no waiting.
                                state = St.Open;
                                OpenNow(true);
                                if (!q.Shifted) { q.CurX = pt.X; q.CurY = pt.Y; UpdateHover(q); }
                            }
                            else
                            {
                                // With "instant" off, moving straight away is a middle-button drag (panning): hand it back to the app.
                                state = St.PassThrough;
                                EndSession(4);
                                Actions.Button(downBtn, true, false);
                                Logger.Log("drag passthrough");
                            }
                        }
                    }
                    else if (state == St.Open)
                    {
                        Session s = sess;
                        s.CurX = pt.X; s.CurY = pt.Y;
                        if (UpdateHover(s) && s.Hover >= 0) Sound.Play(s.Sub >= 0 ? "tick2" : "tick");
                        SlideVolume(s);
                    }
                    return false;

                case WM_MBUTTONUP:
                    if (state == St.Pending)
                    {
                        holdTimer.Stop(); state = St.Idle;
                        EndSession(4);
                        ReplayClick();   // a quick tap stays a normal middle click
                        Logger.Log("tap passthrough");
                        ToggleAfterTap();
                        return true;
                    }
                    if (state == St.Open)
                    {
                        Session s = sess;
                        s.CurX = pt.X; s.CurY = pt.Y;
                        UpdateHover(s);
                        state = St.Idle; safetyTimer.Stop();
                        if (s.Hover < 0 && clock.ElapsedMilliseconds - downAt < TapMs)
                        {
                            // A short click that never left the middle is an ordinary middle click the menu had begun to answer.
                            openSoundTimer.Stop();
                            EndSession(3);
                            ReplayClick();
                            Logger.Log("tap passthrough (menu had started)");
                            ToggleAfterTap();
                            return true;
                        }
                        Finish(s);
                        return true;
                    }
                    if (state == St.Cancelled) { state = St.Idle; return true; }
                    if (state == St.PassThrough) state = St.Idle;
                    return false;

                case WM_RBUTTONDOWN:
                    if (state == St.Open)
                    {
                        state = St.Cancelled; swallowRightUp = true; safetyTimer.Stop();
                        EndSession(3);
                        Sound.Play("cancel");
                        Logger.Log("cancelled with right click");
                        return true;
                    }
                    return false;

                case WM_RBUTTONUP:
                    if (swallowRightUp) { swallowRightUp = false; return true; }
                    return false;
            }
            return false;
        }

        // Counts quick clicks; true on the last one of a double or triple click.
        bool QuickClicks(int need)
        {
            long now = clock.ElapsedMilliseconds;
            if (now - lastExcludedClick > 450) excludedClicks = 0;
            lastExcludedClick = now;
            if (++excludedClicks < need) return false;
            excludedClicks = 0;
            return true;
        }

        // Switches RadialBar off if it is on, and on if it is off. Inside an excluded app "on" lasts a while;
        // anywhere else "off" lasts until you switch it back.
        void Toggle(Config c, bool excluded)
        {
            long now = clock.ElapsedMilliseconds;
            bool off = manualOff || (excluded && now >= overrideUntil);
            if (off)
            {
                manualOff = false;
                if (excluded) { overrideUntil = now + c.ReactivateMs; Toast("RadialBar on for " + (c.ReactivateMs / 1000) + " s"); }
                else Toast("RadialBar on");
                Sound.Play("on");
            }
            else
            {
                if (excluded) overrideUntil = 0; else manualOff = true;
                Toast(excluded ? "RadialBar off" : "RadialBar off \u00B7 " + (c.ToggleClicks == 2 ? "double" : "triple") + "-click to turn on");
                Sound.Play("cancel");
            }
            Logger.Log("toggle: " + (off ? "on" : "off") + (excluded ? " in excluded app" : ""));
        }

        // A quick tap of the menu button went through as an ordinary click. If that button is also the on/off
        // button, enough of them in a row switch RadialBar off.
        void ToggleAfterTap()
        {
            Config c = cfg;
            if (c.ToggleButton == 0 && QuickClicks(c.ToggleClicks)) Toggle(c, downExcluded);
        }

        // While the pointer is on a volume slider, moving along it turns the volume up or down straight away.
        // It works from where you came in, so arriving on the slider never makes the volume jump.
        int volH = -1, volJ = -1;
        float volT0, volL0;
        void SlideVolume(Session s)
        {
            int h = s.Hover, j = s.Sub;
            if (h < 0 || j < 0 || h >= s.Cfg.Items.Count || j >= s.Cfg.Items[h].Outer.Count || !s.Cfg.Items[h].Outer[j].IsVolume) { volH = -1; return; }
            float level = AudioSwitch.Level;
            if (level < 0) return;
            float a0, a1;
            Renderer.Span(s.Cfg, h, j, out a0, out a1);
            float ang = (float)(Math.Atan2(s.CurY - s.CY, s.CurX - s.CX) * 180 / Math.PI);
            float t = Renderer.Norm(ang - (a0 + a1) / 2) / (a1 - a0) * Renderer.LouderSign(a0, a1);
            if (volH != h || volJ != j) { volH = h; volJ = j; volT0 = t; volL0 = level; return; }
            float v = volL0 + (t - volT0) * 1.15f;
            if (v < 0f) { v = 0f; volT0 = t; volL0 = 0f; }
            else if (v > 1f) { v = 1f; volT0 = t; volL0 = 1f; }
            v = (float)Math.Round(v * 100) / 100f;
            if (Math.Abs(v - level) < 0.005f) return;
            AudioSwitch.SetVolume(v);
            if ((int)(v * 50) != (int)(level * 50)) Sound.Play("tick");   // a soft click every 2%, at the new loudness
        }

        void ReplayClick()
        {
            if (selfTest) replays++;   // the self-test must never click for real in whatever you have open
            else Actions.Button(downBtn, true, true);
        }

        bool Excluded(Config c, Native.POINT pt)
        {
            // Off only while an excluded app is the one in use (the active window) and the pointer is over it.
            // Having it open in the background, or pointing at something else, leaves RadialBar on.
            if (forceExcluded) return true;
            if (c.Exclude.Count == 0) return false;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            uint pid; Native.GetWindowThreadProcessId(fg, out pid);
            if (!c.Exclude.Contains(Config.NormApp(Actions.ProcessName(pid)))) return false;
            IntPtr h = Native.WindowFromPoint(pt);
            if (h == IntPtr.Zero) return false;
            Native.GetWindowThreadProcessId(h, out pid);
            return c.Exclude.Contains(Config.NormApp(Actions.ProcessName(pid)));
        }

        // Called the instant the button goes down: works out where the menu would sit and lets the drawing
        // thread start making the glass, so it is ready by the time the hold is long enough.
        void Prepare(Config c, Native.POINT p)
        {
            IntPtr mon = Native.MonitorFromPoint(p, 2);
            uint dpiX = 96, dpiY = 96;
            try { Native.GetDpiForMonitor(mon, 0, out dpiX, out dpiY); } catch { }
            moveTol = (int)(c.MovePx * dpiX / 96.0);
            float scale = (float)(dpiX / 96.0 * c.Scale);
            int size = Renderer.SizeFor(scale), half = size / 2;
            int cx = p.X, cy = p.Y;
            Native.MONITORINFO mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            if (Native.GetMonitorInfo(mon, ref mi))
            {
                // Near a screen edge the whole menu is nudged inward and the pointer comes with it.
                if (mi.rcMonitor.R - mi.rcMonitor.L >= size) cx = Math.Max(mi.rcMonitor.L + half, Math.Min(mi.rcMonitor.R - half, cx));
                if (mi.rcMonitor.B - mi.rcMonitor.T >= size) cy = Math.Max(mi.rcMonitor.T + half, Math.Min(mi.rcMonitor.B - half, cy));
            }
            Session s = new Session();
            s.Cfg = c; s.Scale = scale; s.Size = size; s.CX = cx; s.CY = cy;
            s.Shifted = cx != p.X || cy != p.Y;
            s.CurX = cx; s.CurY = cy;
            volH = -1;
            if (c.UsesVolume) AudioSwitch.RefreshVolume();   // both answer a moment later, in time for the menu
            if (c.UsesMedia) Media.Refresh();
            sess = s;
            current = s;
            renderWake.Set();
        }

        void OpenNow(bool byMove)
        {
            Session s = sess;
            if (s == null) { state = St.Idle; return; }
            Native.POINT p;
            if (s.Shifted) { Native.SetCursorPos(s.CX, s.CY); p = new Native.POINT(s.CX, s.CY); }
            else if (selfTest || !Native.GetCursorPos(out p)) p = new Native.POINT(s.CX, s.CY);
            s.CurX = p.X; s.CurY = p.Y;
            UpdateHover(s);
            s.Phase = 1;
            renderWake.Set();
            safetyTimer.Stop(); safetyTimer.Start();
            long held = clock.ElapsedMilliseconds - downAt;
            if (byMove || held >= OpenSoundMs) Sound.Play("open");
            else { openSoundTimer.Interval = (int)Math.Max(1, OpenSoundMs - held); openSoundTimer.Start(); }
            Logger.Log("menu open at " + s.CX + "," + s.CY + " scale " + s.Scale.ToString("0.00", CultureInfo.InvariantCulture));
        }

        bool UpdateHover(Session s)
        {
            int h = s.Hover, s2 = s.Sub, h0 = h, s0 = s2;
            Renderer.Hit(s.Cfg, s.Scale, s.CurX - s.CX, s.CurY - s.CY, ref h, ref s2);
            s.Hover = h; s.Sub = s2;
            return h != h0 || s2 != s0;
        }

        void Finish(Session s)
        {
            int h = s.Hover, j = s.Sub;
            if (h < 0 || h >= s.Cfg.Items.Count)
            {
                EndSession(3);
                Sound.Play("cancel");
                Logger.Log("released in centre: nothing run");
                return;
            }
            Item it = s.Cfg.Items[h];
            if (j >= 0 && j < it.Outer.Count) it = it.Outer[j];
            EndSession(2);
            Sound.Play("select");
            Actions.Run(it);   // the action starts on its own thread straight away; the closing animation never delays it
        }

        // ------------------------------------------------------------ drawing thread
        void RenderMain()
        {
            Session s = null;
            GlassSession gs = null;
            Surface surf = null, snap = null;
            Anim anim = null;
            bool snapValid = false;
            bool shown = false, done = true, reduce = false, first = true, idleTrimmed = false;
            Stopwatch sw = Stopwatch.StartNew();
            long lastTicks = 0;
            int lastHover = -2, lastSub = -2, lastX = 0, lastY = 0, frames = 0, lastMedia = -1;
            float lastVol = -2f;
            long drawTicks = 0, worstTicks = 0;
            while (!quit)
            {
                try
                {
                    Session cur = current;
                    if (cur != s)
                    {
                        // A new press: clear away the last menu, take a picture of what is behind, make the glass.
                        if (shown) { Native.ShowWindow(menuHwnd, 0); shown = false; Native.DwmFlush(); }
                        if (gs != null) { gs.Dispose(); gs = null; }
                        s = cur; done = s == null; anim = null; first = true; snapValid = false; idleTrimmed = false;
                        if (s != null)
                        {
                            long t0 = sw.ElapsedMilliseconds;
                            if (surf == null || surf.Size != s.Size)
                            {
                                if (surf != null) { surf.Dispose(); snap.Dispose(); }
                                surf = new Surface(s.Size); snap = new Surface(s.Size);
                            }
                            using (Bitmap shot = Renderer.Capture(s.CX - s.Size / 2, s.CY - s.Size / 2, s.Size)) gs = new GlassSession(s.Cfg, s.Scale, shot);
                            anim = new Anim(s.Cfg);
                            reduce = Renderer.ReduceMotion();
                            // Draw the resting menu once now, unseen, so the first frame you see costs almost nothing.
                            gs.Draw(snap.G, anim, -1, -1); snap.G.Flush(); snapValid = true;
                            lastHover = -1; lastSub = -1;
                            Logger.Log("glass ready in " + (sw.ElapsedMilliseconds - t0) + " ms");
                        }
                        continue;
                    }
                    if (done)
                    {
                        // Nothing to draw. After a while of that, hand back the memory the last menu used.
                        if (!renderWake.WaitOne(idleTrimmed ? -1 : 15000))
                        {
                            if (surf != null) { surf.Dispose(); snap.Dispose(); surf = null; snap = null; }
                            idleTrimmed = true;
                            Program.TrimMemory();
                        }
                        continue;
                    }
                    int ph = s.Phase;
                    if (ph == 0) { renderWake.WaitOne(200); continue; }
                    if (ph == 4) { done = true; if (gs != null) { gs.Dispose(); gs = null; } continue; }

                    long now = sw.ElapsedTicks;
                    float dt = first ? 0f : (float)((now - lastTicks) / (double)Stopwatch.Frequency);
                    if (dt > 0.05f) dt = 0.05f;
                    lastTicks = now;
                    bool closing = ph >= 2;
                    int h = s.Hover, sb = s.Sub, mx = s.CurX, my = s.CurY;
                    anim.Closing = closing; anim.Selected = ph == 2;
                    anim.PointerDX = mx - s.CX; anim.PointerDY = my - s.CY; anim.S = s.Scale;
                    anim.Vol = AudioSwitch.Level;
                    int mediaNow = Media.Version * 4 + AudioSwitch.Muted + 1 + (AudioSwitch.DefaultId ?? "").GetHashCode() * 8;   // anything shown live that can change while the menu is open
                    bool settled = anim.Step(s.Cfg, h, sb, closing, dt, reduce);
                    if (closing && anim.Open.X < 0.03f)
                    {
                        Native.ShowWindow(menuHwnd, 0); shown = false; done = true;
                        gs.Dispose(); gs = null;
                        if (frames > 0) Logger.Log(frames + " frames drawn, average " + (drawTicks * 1000.0 / Stopwatch.Frequency / frames).ToString("0.0", CultureInfo.InvariantCulture) + " ms, slowest " + (worstTicks * 1000.0 / Stopwatch.Frequency).ToString("0.0", CultureInfo.InvariantCulture) + " ms");
                        frames = 0; drawTicks = 0; worstTicks = 0;
                        continue;
                    }
                    anim.HasPointer = h >= 0;
                    anim.PointerAngle = (float)(Math.Atan2(my - s.CY, mx - s.CX) * 180 / Math.PI);
                    bool moved = mx != lastX || my != lastY;
                    bool changed = moved || h != lastHover || sb != lastSub || anim.Vol != lastVol || mediaNow != lastMedia;
                    if (first || changed || !settled)
                    {
                        long d0 = sw.ElapsedTicks;
                        float k = reduce ? 1f : anim.Scale();
                        if (Math.Abs(k - 1f) <= 0.0015f) { gs.Draw(surf.G, anim, h, sb); snapValid = false; }
                        else
                        {
                            // While the menu zooms in or out, a finished frame is stretched rather than drawing
                            // everything again at the new size. It is only redrawn if something on it changed.
                            if (!snapValid || changed || !anim.RestSettled) { gs.Draw(snap.G, anim, h, sb); snap.G.Flush(); snapValid = true; }
                            surf.G.Flush();
                            Renderer.ScaleBlit(snap.Bits, surf.Bits, s.Size, k);
                        }
                        long d1 = sw.ElapsedTicks - d0;
                        frames++; drawTicks += d1; if (d1 > worstTicks) worstTicks = d1;
                        float o = Math.Max(0f, Math.Min(1f, closing ? anim.Open.X : anim.Open.X * 3f));
                        presentOk = surf.Present(menuHwnd, s.CX - s.Size / 2, s.CY - s.Size / 2, (byte)(o * 255 * s.Cfg.Opacity));
                        if (!shown) { Native.SetWindowPos(menuHwnd, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40); shown = true; }
                        lastHover = h; lastSub = sb; lastX = mx; lastY = my; lastVol = anim.Vol; lastMedia = mediaNow;
                    }
                    first = false;
                    long before = sw.ElapsedMilliseconds;
                    if (Native.DwmFlush() != 0 || sw.ElapsedMilliseconds - before < 2) Thread.Sleep(4);   // wait for the screen's next refresh
                }
                catch (Exception ex)
                {
                    Logger.Log("drawing error: " + ex);
                    try { Native.ShowWindow(menuHwnd, 0); } catch { }
                    shown = false; done = true;
                    if (gs != null) { try { gs.Dispose(); } catch { } gs = null; }
                    Thread.Sleep(50);
                }
            }
        }

        // ------------------------------------------------------------ self-test
        // Drives the menu with made-up mouse events (no real hook, the real pointer is never touched) and writes what happened.
        void StartSelfTest(string outPath)
        {
            Thread t = new Thread(delegate()
            {
                StringBuilder r = new StringBuilder();
                try
                {
                    Rectangle scr = Screen.PrimaryScreen.Bounds;
                    int cx = scr.X + scr.Width / 2, cy = scr.Y + scr.Height / 2;
                    Func<int, int, int, bool> ev = delegate(int msg, int x, int y) { return (bool)hookCtl.Invoke(new Func<bool>(delegate { return OnMouse(msg, new Native.POINT(x, y)); })); };
                    Func<string> st = delegate
                    {
                        Session q = sess;
                        return "state=" + state + " hover=" + (q == null ? -9 : q.Hover) + " sub=" + (q == null ? -9 : q.Sub) + " visible=" + Native.IsWindowVisible(menuHwnd) + " drawn=" + presentOk + " last=" + Actions.LastRun;
                    };
                    Thread.Sleep(500);
                    r.AppendLine("down swallowed=" + ev(WM_MBUTTONDOWN, cx, cy)); Thread.Sleep(500);
                    float scale = sess.Scale;
                    int inner = (int)(88 * scale), outer = (int)(190 * scale);
                    r.AppendLine("1 held            (want Open, -1/-1, visible, drawn)   " + st());
                    ev(WM_MOUSEMOVE, cx, cy - inner); Thread.Sleep(150);
                    r.AppendLine("2 up inner        (want hover 0 sub -1)                " + st());
                    ev(WM_MOUSEMOVE, cx, cy - outer); Thread.Sleep(350);
                    r.AppendLine("3 up outer        (want hover 0 sub 1)                 " + st());
                    ev(WM_MOUSEMOVE, cx + (int)(outer * 0.5), cy - (int)(outer * 0.866)); Thread.Sleep(150);
                    r.AppendLine("4 outer, 30 deg   (want hover 0 sub 2: fan keeps it)   " + st());
                    ev(WM_MOUSEMOVE, cx + inner, cy); Thread.Sleep(150);
                    r.AppendLine("5 right inner     (want hover 1 sub -1)                " + st());
                    ev(WM_MOUSEMOVE, cx, cy - outer); Thread.Sleep(150);
                    r.AppendLine("up swallowed=" + ev(WM_MBUTTONUP, cx, cy - outer)); Thread.Sleep(450);
                    r.AppendLine("6 released        (want Idle, hidden, last=A2)         " + st());

                    Actions.LastRun = "";
                    ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(450); ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(450);
                    r.AppendLine("7 centre release  (want Idle, hidden, last empty)      " + st());

                    ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(450); ev(WM_MOUSEMOVE, cx, cy + inner); Thread.Sleep(150);
                    r.AppendLine("8 down inner      (want hover 2)                       " + st());
                    bool rd = ev(WM_RBUTTONDOWN, cx, cy + inner), ru = ev(WM_RBUTTONUP, cx, cy + inner); Thread.Sleep(150);
                    bool mu = ev(WM_MBUTTONUP, cx, cy + inner); Thread.Sleep(450);
                    r.AppendLine("9 right-click     (want all True, Idle, hidden, empty) swallowed=" + rd + "/" + ru + "/" + mu + " " + st());

                    // Open and close again almost at once: the second opening must not be confused by the first closing.
                    ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(350); ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(40);
                    ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(450);
                    r.AppendLine("9b quick reopen   (want Open, visible)                 " + st());
                    ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(450);

                    ev(WM_MBUTTONDOWN, cx, cy); ev(WM_MOUSEMOVE, cx + inner, cy);
                    r.AppendLine("9c press and flick (want Open, hover 1, at once)       " + st());
                    ev(WM_RBUTTONDOWN, cx + inner, cy); ev(WM_RBUTTONUP, cx + inner, cy); ev(WM_MBUTTONUP, cx + inner, cy); Thread.Sleep(450);
                    ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(150);
                    string mid = state.ToString();
                    ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(450);
                    r.AppendLine("9d slowish click   (want Open, then Idle, 1 click passed on, hidden, last empty) was=" + mid + " passed=" + replays + " " + st());

                    for (int i = 0; i < 3; i++) { ev(WM_MBUTTONDOWN, cx, cy); ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(80); }
                    bool offDown = ev(WM_MBUTTONDOWN, cx, cy); ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(600);
                    for (int i = 0; i < 3; i++) { ev(WM_MBUTTONDOWN, cx, cy); ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(80); }
                    Thread.Sleep(600);
                    bool onDown = ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(300); ev(WM_MBUTTONUP, cx, cy); Thread.Sleep(450);
                    r.AppendLine("9e triple click off, then on (want False then True)   swallowed=" + offDown + "/" + onDown + " " + st());

                    ev(WM_MBUTTONDOWN, cx, cy); Thread.Sleep(450); ev(WM_MOUSEMOVE, cx + inner, cy); Thread.Sleep(150); ev(WM_MBUTTONUP, cx + inner, cy);
                    Thread.Sleep(2500);
                    uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
                    r.AppendLine("10 launch         (want last=B, front=charmap.exe)     front=" + Actions.ProcessName(pid) + " " + st());

                    {
                        Config c = cfg;
                        Native.RECT rc;
                        if (Actions.ProcessName(pid) == "charmap.exe" && Native.GetWindowRect(Native.GetForegroundWindow(), out rc))
                            r.AppendLine("10b real check    (want True: charmap is excluded)     excluded=" + Excluded(c, new Native.POINT((rc.L + rc.R) / 2, (rc.T + rc.B) / 2)));
                        r.AppendLine("10c real check    (want False: nothing excluded here)  excluded=" + Excluded(c, new Native.POINT(-30000, -30000)));
                        forceExcluded = true;
                        int px = cx, py = cy;
                        bool c1 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(700);
                        r.AppendLine("11 in excluded app (want False: left alone)        swallowed=" + c1);
                        bool t1 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(90);
                        bool t2 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(90);
                        bool t3 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(250);
                        r.AppendLine("12 triple click    (want False x3, toast visible)    swallowed=" + t1 + "/" + t2 + "/" + t3 + " toast=" + Native.IsWindowVisible(toastWin.Handle));
                        bool d4 = ev(WM_MBUTTONDOWN, px, py); Thread.Sleep(450);
                        r.AppendLine("13 hold after it   (want True, Open)                 swallowed=" + d4 + " " + st());
                        ev(WM_MBUTTONUP, px, py); Thread.Sleep(150);
                        for (int i = 0; i < 3; i++) { ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(80); }
                        bool d4b = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py);
                        r.AppendLine("13b triple click again (want False: off at once)     swallowed=" + d4b);
                        Thread.Sleep(700);
                        for (int i = 0; i < 3; i++) { ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(80); }
                        Thread.Sleep(c.ReactivateMs + 300);
                        bool d5 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py);
                        r.AppendLine("14 after timeout   (want False: off again)           swallowed=" + d5 + " " + st());
                        bool s1 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(700);
                        bool s2 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(700);
                        bool s3 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py); Thread.Sleep(100);
                        bool d6 = ev(WM_MBUTTONDOWN, px, py); ev(WM_MBUTTONUP, px, py);
                        r.AppendLine("15 three slow clicks (want all False: not a triple)  swallowed=" + s1 + "/" + s2 + "/" + s3 + "/" + d6);
                    }
                }
                catch (Exception ex) { r.AppendLine("SELFTEST ERROR: " + ex); }
                try { File.WriteAllText(outPath, r.ToString()); } catch { }
                try { win.Invoke(new MethodInvoker(ExitThread)); } catch { }
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    static class Program
    {
        // Stand-ins for "whatever is on screen", used only when drawing the menu to a picture for checking.
        // With --backdrop, pictures of the menu are drawn over that image instead of the stand-in backgrounds.
        public static string BackdropPicture;
        static Bitmap PictureBackdrop(string path, int size)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppRgb);
            using (Image src = Image.FromFile(path))
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, size, size);
            }
            return b;
        }

        static Bitmap FakeBackdrop(int kind, int size)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                if (kind == 0)
                {
                    using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, size, size), Color.Black, Color.Black, 35f))
                    {
                        ColorBlend cb = new ColorBlend();
                        cb.Positions = new float[] { 0f, 0.45f, 1f };
                        cb.Colors = new Color[] { Color.FromArgb(255, 176, 72), Color.FromArgb(232, 74, 138), Color.FromArgb(52, 96, 220) };
                        lg.InterpolationColors = cb;
                        g.FillRectangle(lg, 0, 0, size, size);
                    }
                    using (SolidBrush a = new SolidBrush(Color.FromArgb(255, 244, 214))) g.FillEllipse(a, size * 0.08f, size * 0.10f, size * 0.30f, size * 0.30f);
                    using (SolidBrush a = new SolidBrush(Color.FromArgb(24, 40, 92))) g.FillEllipse(a, size * 0.55f, size * 0.52f, size * 0.42f, size * 0.42f);
                    using (SolidBrush a = new SolidBrush(Color.FromArgb(40, 190, 170))) g.FillRectangle(a, size * 0.62f, size * 0.08f, size * 0.26f, size * 0.20f);
                }
                else if (kind == 1)
                {
                    g.Clear(Color.White);
                    using (Font f = new Font("Segoe UI", size / 46f, GraphicsUnit.Pixel))
                    using (Font hd = new Font("Segoe UI Semibold", size / 26f, GraphicsUnit.Pixel))
                    using (SolidBrush ink = new SolidBrush(Color.FromArgb(28, 28, 32)))
                    using (SolidBrush blue = new SolidBrush(Color.FromArgb(22, 98, 214)))
                    {
                        g.DrawString("Quarterly notes and other bright pages", hd, blue, size * 0.05f, size * 0.04f);
                        for (int i = 0; i < 26; i++)
                            g.DrawString("The quick brown fox jumps over the lazy dog while the menu floats above a plain white document. 0123456789", f, ink, size * 0.05f, size * 0.12f + i * size / 30f);
                    }
                }
                else
                {
                    g.Clear(Color.FromArgb(22, 24, 30));
                    Color[] cols = { Color.FromArgb(130, 170, 255), Color.FromArgb(195, 232, 141), Color.FromArgb(247, 140, 108), Color.FromArgb(200, 200, 210) };
                    using (Font f = new Font("Consolas", size / 44f, GraphicsUnit.Pixel))
                    {
                        for (int i = 0; i < 30; i++)
                            using (SolidBrush br = new SolidBrush(cols[i % cols.Length]))
                                g.DrawString(new string(' ', (i * 7) % 12) + "const frame = render(scene, camera); // dark editor line " + i, f, br, size * 0.04f, size * 0.03f + i * size / 32f);
                    }
                }
            }
            return b;
        }

        // Frees what is no longer needed and lets Windows take back memory that is not being touched.
        // RadialBar spends nearly all its time waiting, so between uses it should cost next to nothing.
        public static void TrimMemory()
        {
            try
            {
                System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static Bitmap Backdrop(int kind, int size) { return FakeBackdrop(kind, size); }

        [STAThread]
        static void Main(string[] args)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            Application.EnableVisualStyles();
            string config = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "menu.json");
            string editTest = null, render = null, selfTestOut = null, audioOut = null, settingsShot = null, markOut = null, finderShot = null, iconsShot = null, downloadShot = null, downloadTest = null, testUrl = null, scanOut = null, scanDir = null, typed = null; bool addTest = false; int page = 0; bool nudge = false; int hover = -1, sub = -1; float rs = 1f, open = 1f;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--config" && i + 1 < args.Length) config = Path.GetFullPath(args[++i]);
                else if (args[i] == "--log" && i + 1 < args.Length) Logger.PathName = Path.GetFullPath(args[++i]);
                else if (args[i] == "--render" && i + 1 < args.Length) render = Path.GetFullPath(args[++i]);
                else if (args[i] == "--backdrop" && i + 1 < args.Length) Program.BackdropPicture = Path.GetFullPath(args[++i]);
                else if (args[i] == "--selftest" && i + 1 < args.Length) selfTestOut = Path.GetFullPath(args[++i]);
                else if (args[i] == "--audio-list" && i + 1 < args.Length) audioOut = Path.GetFullPath(args[++i]);
                else if (args[i] == "--hover" && i + 1 < args.Length) hover = int.Parse(args[++i]);
                else if (args[i] == "--sub" && i + 1 < args.Length) sub = int.Parse(args[++i]);
                else if (args[i] == "--scale" && i + 1 < args.Length) rs = float.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--open" && i + 1 < args.Length) open = float.Parse(args[++i], CultureInfo.InvariantCulture);
                else if (args[i] == "--nudge") nudge = true;
                else if (args[i] == "--muted") AudioSwitch.Muted = 1;
                else if (args[i] == "--settings-shot" && i + 1 < args.Length) settingsShot = Path.GetFullPath(args[++i]);
                else if (args[i] == "--edit-test" && i + 1 < args.Length) editTest = Path.GetFullPath(args[++i]);
                else if (args[i] == "--page" && i + 1 < args.Length) page = int.Parse(args[++i]);
                else if (args[i] == "--mark" && i + 1 < args.Length) markOut = Path.GetFullPath(args[++i]);
                else if (args[i] == "--finder-shot" && i + 1 < args.Length) finderShot = Path.GetFullPath(args[++i]);
                else if (args[i] == "--icons-shot" && i + 1 < args.Length) iconsShot = Path.GetFullPath(args[++i]);
                else if (args[i] == "--download-shot" && i + 1 < args.Length) downloadShot = Path.GetFullPath(args[++i]);
                else if (args[i] == "--download-test" && i + 1 < args.Length) downloadTest = Path.GetFullPath(args[++i]);
                else if (args[i] == "--url" && i + 1 < args.Length) testUrl = args[++i];
                else if (args[i] == "--typed" && i + 1 < args.Length) typed = args[++i];
                else if (args[i] == "--scan-test" && i + 1 < args.Length) scanOut = Path.GetFullPath(args[++i]);
                else if (args[i] == "--scan-dir" && i + 1 < args.Length) scanDir = args[++i];
                else if (args[i] == "--add-test") addTest = true;
            }

            if (audioOut != null)
            {
                // Writes the connected sound outputs to a file, and checks that Windows accepts a "set default" call
                // by re-selecting the output that is already in use (so nothing actually changes).
                StringBuilder sb = new StringBuilder();
                try
                {
                    string def;
                    List<AudioSwitch.Device> list = AudioSwitch.List(out def);
                    foreach (AudioSwitch.Device d in list) sb.AppendLine((d.Id == def ? "* " : "  ") + d.Name);
                    if (def != null) { AudioSwitch.SetDefault(def); sb.AppendLine("set-default call accepted"); }
                }
                catch (Exception ex) { sb.AppendLine("ERROR: " + ex.Message); }
                File.WriteAllText(audioOut, sb.ToString());
                return;
            }

            if (markOut != null)
            {
                // Draws the notification-area mark at several sizes, on a dark and a light strip, to check it.
                int[] sizes = { 16, 20, 24, 32, 48, 128 };
                using (Bitmap canvas = new Bitmap(320, 300, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(canvas))
                    {
                        g.Clear(Color.FromArgb(32, 32, 34));
                        g.FillRectangle(Brushes.WhiteSmoke, 0, 150, 320, 150);
                        for (int row = 0; row < 2; row++)
                        {
                            int x = 10;
                            foreach (int n in sizes)
                            {
                                using (Bitmap m = App.DrawMark(n, row == 0 ? Color.White : Color.FromArgb(28, 28, 30))) g.DrawImageUnscaled(m, x, row * 150 + 10);
                                x += n + 12;
                            }
                        }
                    }
                    canvas.Save(markOut, ImageFormat.Png);
                }
                return;
            }

            if (downloadTest != null)
            {
                // Checks the downloader without a window and without downloading anything.
                File.WriteAllText(downloadTest, Downloader.SelfTest(testUrl));
                return;
            }

            if (downloadShot != null)
            {
                // Draws the download window to a picture, without ever showing it. --page picks what it is doing.
                if (rs != 1f) SettingsForm.ForceScale = rs;
                using (DownloadForm f = new DownloadForm(false))
                using (Bitmap shot = f.Snapshot(page))
                    shot.Save(downloadShot, ImageFormat.Png);
                return;
            }

            if (iconsShot != null)
            {
                // Draws the icon chooser to a picture, without ever showing it.
                using (Font small = Renderer.MakeFont("Segoe UI Variable Text", 9f * rs, "Segoe UI"))
                using (IconPicker f = new IconPicker(rs, small, new Point(200, 900)))
                using (Bitmap shot = f.Snapshot())
                    shot.Save(iconsShot, ImageFormat.Png);
                return;
            }

            if (finderShot != null)
            {
                // Draws the Find apps window to a picture, without ever showing it.
                using (FinderForm f = new FinderForm(config, rs))
                using (Bitmap shot = f.Snapshot(typed, 3))
                    shot.Save(finderShot, ImageFormat.Png);
                return;
            }

            if (scanOut != null)
            {
                // Lists what the app scan finds, to a file: how many, how long it took, and a few names of each kind.
                StringBuilder sb = new StringBuilder();
                try
                {
                    List<FoundApp> found = new List<FoundApp>();
                    HashSet<string> seen = new HashSet<string>();
                    Stopwatch sw = Stopwatch.StartNew();
                    AppScan.StartMenu(found, seen);
                    int a = found.Count; long ta = sw.ElapsedMilliseconds;
                    AppScan.Store(found, seen);
                    int b = found.Count - a; long tb = sw.ElapsedMilliseconds - ta;
                    sb.AppendLine("start menu: " + a + " in " + ta + " ms; store: " + b + " in " + tb + " ms");
                    int c0 = found.Count;
                    if (scanDir != null)
                    {
                        sw.Restart();
                        AppScan.Drive(scanDir, found, seen, null, null);
                        sb.AppendLine("folder scan: " + (found.Count - c0) + " in " + sw.ElapsedMilliseconds + " ms");
                    }
                    Action<int, int> few = delegate (int from, int to) { for (int i = from; i < to && i < from + 5; i++) sb.AppendLine("  " + found[i].Name + "  |  " + found[i].Open + (found[i].Args.Length > 0 ? "  |  args" : "")); };
                    few(0, a); few(a, a + b); few(c0, found.Count);
                    if (addTest)
                    {
                        List<FoundApp> pick = new List<FoundApp>();
                        if (a > 0) pick.Add(found[0]);
                        if (b > 0) pick.Add(found[a]);
                        sb.AppendLine("added to ring: " + MenuFile.Add(config, -1, pick));
                        pick.Clear();
                        for (int i = 1; i < a && pick.Count < 2; i++) pick.Add(found[i]);
                        sb.AppendLine("added under first item: " + MenuFile.Add(config, 0, pick));
                        sb.AppendLine("added to a new folder: " + MenuFile.Add(config, -2, found.GetRange(0, Math.Min(6, found.Count))));
                    }
                }
                catch (Exception ex) { sb.AppendLine("ERROR: " + ex); }
                File.WriteAllText(scanOut, sb.ToString());
                return;
            }

            if (editTest != null)
            {
                // Runs the menu editor over the menu given by --config, with no window shown, and writes what happened.
                using (SettingsForm f = new SettingsForm(null, config)) File.WriteAllText(editTest, f.EditTest());
                return;
            }

            if (settingsShot != null)
            {
                SettingsForm.ShotItem = hover; SettingsForm.ShotOption = sub;
                // Draws one page of the settings window to a picture, without ever showing the window.
                if (rs != 1f) SettingsForm.ForceScale = rs;
                using (SettingsForm f = new SettingsForm(null, config))
                using (Bitmap shot = f.Snapshot(page))
                    shot.Save(settingsShot, ImageFormat.Png);
                return;
            }

            if (render != null)
            {
                // Draws the menu to a picture instead of running, over three stand-in backgrounds, to check how it looks.
                Config c = Config.Load(config);
                int size = Renderer.SizeFor(rs);
                using (Bitmap canvas = new Bitmap(size * 3, size, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(canvas))
                    {
                        for (int p = 0; p < 3; p++)
                        {
                            using (Bitmap bg = BackdropPicture != null ? PictureBackdrop(BackdropPicture, size) : FakeBackdrop(p, size))
                            using (GlassSession gs = new GlassSession(c, rs, bg))
                            using (Bitmap frame = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
                            {
                                Anim a = new Anim(c);
                                a.S = rs; a.Vol = 0.45f;
                                Media.Title = "A fairly long song title here"; Media.Artist = "Some Artist"; Media.Status = 1;
                                if (nudge) { a.PointerDX = 18 * rs; a.PointerDY = -12 * rs; }
                                else if (hover >= 0) { double pa = (-90 + hover * 360.0 / c.Items.Count) * Math.PI / 180; a.PointerDX = (float)Math.Cos(pa) * 90 * rs; a.PointerDY = (float)Math.Sin(pa) * 90 * rs; }
                                a.Step(c, hover, sub, false, 0.016f, true);
                                a.Step(c, hover, sub, false, 0.016f, true);
                                a.Open.X = open;
                                a.HasPointer = hover >= 0;
                                a.PointerAngle = hover >= 0 ? -90 + hover * 360f / c.Items.Count : 0;
                                using (Graphics fg = Graphics.FromImage(frame)) gs.Draw(fg, a, hover, sub);
                                g.DrawImage(bg, p * size, 0, size, size);
                                g.DrawImage(frame, p * size, 0, size, size);
                            }
                        }
                    }
                    canvas.Save(render, ImageFormat.Png);
                }
                return;
            }

            if (!File.Exists(config))
            {
// First run: a small menu that shows what the pieces can do. It is yours to change.
                File.WriteAllText(config, @"{
  ""_help"": [
    ""Each item needs a label and one thing to do: open (a program, folder, file or web address), keys, text, audio, or screenshot."",
    ""Give an item an 'outer' list for more options further out in the same direction."",
    ""Looks, feel and buttons are set in the Settings window (right-click the RadialBar icon near the clock).""
  ],
  ""items"": [
    { ""label"": ""Notepad"", ""open"": ""notepad.exe"" },
    { ""label"": ""Browser"", ""open"": ""https://www.bing.com"", ""glyph"": ""globe"" },
    { ""label"": ""Sound"", ""audio"": ""next"", ""glyph"": ""volume"",
      ""outer"": [ { ""label"": ""Volume"", ""volume"": true }, { ""label"": ""Mute"", ""keys"": ""mute"", ""glyph"": ""mute"" }, { ""outputs"": true } ] },
    { ""label"": ""Downloads"", ""open"": ""%USERPROFILE%\\Downloads"",
      ""outer"": [ { ""label"": ""Desktop"", ""open"": ""%USERPROFILE%\\Desktop"" }, { ""label"": ""Documents"", ""open"": ""%USERPROFILE%\\Documents"" } ] },
    { ""label"": ""Screenshot"", ""screenshot"": ""full"", ""glyph"": ""camera"",
      ""outer"": [ { ""label"": ""Draw"", ""screenshot"": ""draw"", ""glyph"": ""pen"" }, { ""label"": ""Area"", ""screenshot"": ""area"", ""glyph"": ""crop"" }, { ""label"": ""Circle"", ""screenshot"": ""circle"", ""glyph"": ""circle"" } ] },
    { ""label"": ""Play / Pause"", ""keys"": ""play_pause"", ""glyph"": ""play"", ""nowPlaying"": true,
      ""outer"": [ { ""label"": ""Next"", ""keys"": ""next_track"", ""glyph"": ""next"" }, { ""label"": ""Previous"", ""keys"": ""prev_track"", ""glyph"": ""prev"" } ] }
  ]
}
".Replace("\n", "\r\n").Replace("\r\r", "\r"));
            }
            bool created;
            using (Mutex m = new Mutex(true, "RadialBar_SingleInstance_7f3a", out created))
            {
                if (!created) return;
                Application.Run(new App(config, selfTestOut));
            }
        }
    }
}
