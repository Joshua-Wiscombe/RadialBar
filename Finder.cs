// RadialBar's "Find apps" window: looks through the Start menu, the Store apps and any drives you tick,
// lists the programs it finds, and adds the ones you pick to menu.json. Plain file and shortcut reading:
// nothing is looked at until Scan is pressed, and nothing leaves the PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RadialBar
{
    sealed class FoundApp
    {
        public string Name, Open, Args, Where;
        public bool Picked, IconTried;
        public Bitmap Icon;
    }

    // ------------------------------------------------------------------ finding programs
    static class AppScan
    {
        // Shortcuts that sit next to an app in the Start menu but are not the app.
        static readonly string[] DullNames = { "uninstall", "unins", "readme", "read me", "manual", "documentation", "license", "licence",
            "website", "release notes", "changelog", "user guide", "report a", "help" };
        // Program files that belong to an app but are not what you would start.
        static readonly string[] HelperNames = { "unins", "setup", "install", "update", "crash", "helper", "service", "redist", "dotnet",
            "elevat", "report", "broker", "daemon", "agent", "notif", "repair", "diagnos", "migrat", "register", "cleanup", "remove",
            "patch", "bootstrap", "webview", "subprocess", "worker", "host" };
        // Folders with nothing in them that anyone would put on a launcher.
        static readonly string[] SkipDirs = { "windows", "windows.old", "programdata", "appdata", "system volume information", "recovery",
            "perflogs", "msocache", "node_modules", "winsxs", "installer", "package cache", "temp", "tmp", "cache", "__pycache__",
            "site-packages", "drivers", "driverstore", "common files", "windowsapps", "microsoft.net", "dotnet", "windows kits",
            "reference assemblies" };

        static bool Has(string[] words, string name)
        {
            string n = name.ToLowerInvariant();
            foreach (string w in words) if (n.IndexOf(w, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static object Get(object o, string prop) { return o.GetType().InvokeMember(prop, BindingFlags.GetProperty, null, o, null); }
        static object Call(object o, string method, params object[] args) { return o.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, o, args); }
        static void Free(object o) { try { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } catch { } }

        // Every folder under root, down to maxDepth. With careful on, system, hidden and linked folders are left out.
        static IEnumerable<string> Dirs(string root, int maxDepth, bool careful, Func<bool> stop)
        {
            Stack<KeyValuePair<string, int>> todo = new Stack<KeyValuePair<string, int>>();
            todo.Push(new KeyValuePair<string, int>(root, 0));
            while (todo.Count > 0)
            {
                if (stop != null && stop()) yield break;
                KeyValuePair<string, int> cur = todo.Pop();
                yield return cur.Key;
                if (cur.Value >= maxDepth) continue;
                string[] subs = null;
                try { subs = Directory.GetDirectories(cur.Key); } catch { }
                if (subs == null) continue;
                foreach (string d in subs)
                {
                    if (careful && !Worth(d)) continue;
                    todo.Push(new KeyValuePair<string, int>(d, cur.Value + 1));
                }
            }
        }

        static bool Worth(string dir)
        {
            try
            {
                string n = Path.GetFileName(dir).ToLowerInvariant();
                if (n.Length == 0 || n[0] == '$' || n[0] == '.' || Array.IndexOf(SkipDirs, n) >= 0) return false;
                FileAttributes a = File.GetAttributes(dir);
                return (a & (FileAttributes.ReparsePoint | FileAttributes.Hidden)) == 0;
            }
            catch { return false; }
        }

        // The apps Windows lists in the Start menu, read from its shortcuts.
        public static void StartMenu(List<FoundApp> into, HashSet<string> seen)
        {
            object shell = null;
            try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); } catch { }
            if (shell == null) return;
            foreach (Environment.SpecialFolder sf in new Environment.SpecialFolder[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                string root = Environment.GetFolderPath(sf);
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                foreach (string dir in Dirs(root, 6, false, null))
                {
                    string[] links = null;
                    try { links = Directory.GetFiles(dir, "*.lnk"); } catch { }
                    if (links == null) continue;
                    foreach (string lnk in links)
                    {
                        object sc = null;
                        try
                        {
                            string name = Path.GetFileNameWithoutExtension(lnk);
                            if (Has(DullNames, name)) continue;
                            sc = Call(shell, "CreateShortcut", lnk);
                            string target = Convert.ToString(Get(sc, "TargetPath")), args = Convert.ToString(Get(sc, "Arguments")) ?? "";
                            if (string.IsNullOrEmpty(target) || !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(target)) continue;
                            if (!seen.Add((target + "|" + args).ToLowerInvariant())) continue;
                            seen.Add((target + "|").ToLowerInvariant());
                            into.Add(new FoundApp { Name = name, Open = target, Args = args.Trim(), Where = "Start menu" });
                        }
                        catch { }
                        finally { Free(sc); }
                    }
                }
            }
            Free(shell);
        }

        // Apps from the Microsoft Store have no program file to point at; Windows starts them by their app name.
        public static void Store(List<FoundApp> into, HashSet<string> seen)
        {
            object sh = null, folder = null, items = null;
            try
            {
                sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                folder = Call(sh, "NameSpace", "shell:AppsFolder");
                if (folder == null) return;
                items = Call(folder, "Items");
                int count = Convert.ToInt32(Get(items, "Count"));
                for (int i = 0; i < count; i++)
                {
                    object it = null;
                    try
                    {
                        it = Call(items, "Item", i);
                        string name = Convert.ToString(Get(it, "Name")), path = Convert.ToString(Get(it, "Path"));
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path) || path.IndexOf('!') < 0 || Has(DullNames, name)) continue;
                        string open = "shell:AppsFolder\\" + path;
                        if (!seen.Add(open.ToLowerInvariant() + "|")) continue;
                        into.Add(new FoundApp { Name = name, Open = open, Args = "", Where = "Store app" });
                    }
                    catch { }
                    finally { Free(it); }
                }
            }
            catch { }
            finally { Free(items); Free(folder); Free(sh); }
        }

        // Programs with a window of their own anywhere under root (a drive, or any folder).
        public static void Drive(string root, List<FoundApp> into, HashSet<string> seen, Func<bool> stop, Action<string> at)
        {
            int n = 0;
            foreach (string dir in Dirs(root, 7, true, stop))
            {
                if ((n++ & 31) == 0 && at != null) at(dir);
                string[] files = null;
                try { files = Directory.GetFiles(dir, "*.exe"); } catch { }
                if (files == null) continue;
                foreach (string f in files)
                {
                    if (into.Count >= 4000) return;
                    try
                    {
                        string file = Path.GetFileNameWithoutExtension(f);
                        if (Has(HelperNames, file)) continue;
                        string key = (f + "|").ToLowerInvariant();
                        if (seen.Contains(key)) continue;
                        if (new FileInfo(f).Length < 96 * 1024 || !IsWindowed(f)) continue;
                        string name = null;
                        try
                        {
                            FileVersionInfo v = FileVersionInfo.GetVersionInfo(f);
                            name = (v.FileDescription ?? "").Trim();
                            if (name.Length == 0) name = (v.ProductName ?? "").Trim();
                        }
                        catch { }
                        if (string.IsNullOrEmpty(name)) name = file;
                        if (Has(DullNames, name) || Has(HelperNames, name)) continue;
                        seen.Add(key);
                        into.Add(new FoundApp { Name = name, Open = f, Args = "", Where = dir });
                    }
                    catch { }
                }
            }
        }

        // True for a program that opens a window (as opposed to a command-line tool), read from the file's header.
        static bool IsWindowed(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1024))
                {
                    byte[] b = new byte[1024];
                    int n = fs.Read(b, 0, b.Length);
                    if (n < 0x40 || b[0] != (byte)'M' || b[1] != (byte)'Z') return false;
                    int pe = BitConverter.ToInt32(b, 0x3C);
                    if (pe < 0) return false;
                    if (pe + 0x5E > n)
                    {
                        fs.Position = pe;
                        n = fs.Read(b, 0, 0x60);
                        pe = 0;
                        if (n < 0x5E) return false;
                    }
                    if (b[pe] != (byte)'P' || b[pe + 1] != (byte)'E') return false;
                    return BitConverter.ToUInt16(b, pe + 0x5C) == 2;
                }
            }
            catch { return false; }
        }
    }

    // ------------------------------------------------------------------ writing the menu file
    static class MenuFile
    {
        public const int RingMax = 12, OuterMax = 6;

        static Dictionary<string, object> Read(string menuPath, out List<object> items)
        {
            Dictionary<string, object> root = Json.Parse(File.ReadAllText(menuPath)) as Dictionary<string, object>;
            if (root == null) throw new Exception("menu.json could not be read");
            items = root.ContainsKey("items") ? root["items"] as List<object> : null;
            if (items == null) { items = new List<object>(); root["items"] = items; }
            return root;
        }

        // The names of the items on the ring, in order.
        public static List<string> Labels(string menuPath)
        {
            List<string> names = new List<string>();
            try
            {
                List<object> items;
                Read(menuPath, out items);
                foreach (object o in items)
                {
                    Dictionary<string, object> d = o as Dictionary<string, object>;
                    names.Add(d != null && d.ContainsKey("label") ? Convert.ToString(d["label"]) : "");
                }
            }
            catch { }
            return names;
        }

        // Adds apps to the ring (under == -1), into a new folder on the ring (under == -2),
        // or as further options of the item at that position.
        // Returns how many went in; the rest did not fit. The file as it was is kept as menu.backup.json.
        public static int Add(string menuPath, int under, List<FoundApp> apps)
        {
            List<object> items;
            Dictionary<string, object> root = Read(menuPath, out items);
            List<object> target = items;
            int room = RingMax - items.Count;
            if (under == -2)
            {
                // A folder is an item with nothing of its own to do: its apps are its further options.
                if (room < 1) return 0;
                Dictionary<string, object> folder = new Dictionary<string, object>();
                folder["label"] = "Apps"; folder["glyph"] = "folder";
                target = new List<object>();
                folder["outer"] = target;
                items.Add(folder);
                room = OuterMax;
            }
            else if (under >= 0)
            {
                Dictionary<string, object> d = under < items.Count ? items[under] as Dictionary<string, object> : null;
                if (d == null) throw new Exception("that item is no longer in the menu");
                target = d.ContainsKey("outer") ? d["outer"] as List<object> : null;
                if (target == null) { target = new List<object>(); d["outer"] = target; }
                room = OuterMax - target.Count;
            }
            int added = 0;
            foreach (FoundApp a in apps)
            {
                if (added >= room) break;
                Dictionary<string, object> e = new Dictionary<string, object>();
                e["label"] = a.Name;
                e["open"] = a.Open;
                if (!string.IsNullOrEmpty(a.Args)) e["args"] = a.Args;
                target.Add(e);
                added++;
            }
            if (added > 0)
            {
                try { File.Copy(menuPath, Path.Combine(Path.GetDirectoryName(menuPath), "menu.backup.json"), true); } catch { }
                File.WriteAllText(menuPath, Write(root), new UTF8Encoding(false));
            }
            return added;
        }

        public static string Write(object root)
        {
            StringBuilder b = new StringBuilder();
            Val(b, root, 0);
            b.Append("\r\n");
            return b.ToString();
        }

        static bool Scalar(object v) { return !(v is List<object>) && !(v is Dictionary<string, object>); }

        static string One(object v)
        {
            if (v == null) return "null";
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is string) return Json.Quote((string)v);
            if (v is double)
            {
                double d = (double)v;
                if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
                return d.ToString("R", CultureInfo.InvariantCulture);
            }
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        // Short enough, and simple enough, to sit on one line.
        static bool Flat(object v, out int len)
        {
            len = 0;
            if (Scalar(v)) { len = One(v).Length; return true; }
            List<object> l = v as List<object>;
            if (l != null)
            {
                foreach (object o in l) { if (!Scalar(o)) return false; len += One(o).Length + 2; }
                return len <= 90;
            }
            Dictionary<string, object> d = (Dictionary<string, object>)v;
            foreach (KeyValuePair<string, object> kv in d)
            {
                int inner;
                if (kv.Value is Dictionary<string, object> || !Flat(kv.Value, out inner)) return false;
                len += kv.Key.Length + inner + 6;
            }
            return len <= 150;
        }

        static void Val(StringBuilder b, object v, int ind)
        {
            if (Scalar(v)) { b.Append(One(v)); return; }
            int len;
            bool flat = Flat(v, out len);
            string pad = new string(' ', (ind + 1) * 2), end = new string(' ', ind * 2);
            List<object> l = v as List<object>;
            if (l != null)
            {
                if (l.Count == 0) { b.Append("[]"); return; }
                b.Append(flat ? "[" : "[\r\n");
                for (int i = 0; i < l.Count; i++)
                {
                    if (!flat) b.Append(pad);
                    Val(b, l[i], ind + 1);
                    if (i < l.Count - 1) b.Append(flat ? ", " : ",");
                    if (!flat) b.Append("\r\n");
                }
                b.Append(flat ? "]" : end + "]");
                return;
            }
            Dictionary<string, object> d = (Dictionary<string, object>)v;
            if (d.Count == 0) { b.Append("{}"); return; }
            b.Append(flat ? "{ " : "{\r\n");
            int k = 0;
            foreach (KeyValuePair<string, object> kv in d)
            {
                if (!flat) b.Append(pad);
                b.Append(Json.Quote(kv.Key)).Append(": ");
                Val(b, kv.Value, ind + 1);
                if (++k < d.Count) b.Append(flat ? ", " : ",");
                if (!flat) b.Append("\r\n");
            }
            b.Append(flat ? " }" : end + "}");
        }
    }

    // ------------------------------------------------------------------ the window
    static class FinderNative
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string id);
    }

    // A tick box with its words beside it.
    sealed class Tick : Piece
    {
        public bool On;
        public event EventHandler Changed;
        readonly Font font;

        public Tick(float u, Font font, string text, bool on) : base(u)
        {
            this.font = font; Text = text; On = on; TabStop = true;
            Height = (int)(28 * u);
            Width = (int)(34 * u) + TextRenderer.MeasureText(text, font).Width;
        }

        void Flip() { On = !On; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); Flip(); } base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Flip(); base.OnKeyDown(e); }

        public static void Box(Graphics g, RectangleF r, float u, bool on, bool hot)
        {
            if (on)
            {
                Ui.Fill(g, r, 4 * u, Ui.Accent);
                using (Pen p = new Pen(Color.FromArgb(20, 20, 22), 1.9f * u))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] {
                        new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f),
                        new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.70f),
                        new PointF(r.X + r.Width * 0.77f, r.Y + r.Height * 0.32f) });
                }
            }
            else Ui.Outline(g, r, 4 * u, hot ? Ui.Dim : Ui.Track, 1.4f * u);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            float s = 18 * u;
            RectangleF r = new RectangleF(1 * u, (Height - s) / 2f, s, s);
            Box(g, r, u, On, hot);
            using (StringFormat fmt = new StringFormat())
            using (SolidBrush b = new SolidBrush(Ui.Text))
            {
                fmt.LineAlignment = StringAlignment.Center; fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(Text, font, b, new RectangleF(r.Right + 8 * u, 0, Width - r.Right - 8 * u, Height), fmt);
            }
            if (KeyFocus) Ui.Outline(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 5 * u, Ui.Text, 1.2f * u);
        }
    }

    // The list of programs found. Only the rows in view are drawn, and each icon is fetched the first time its row shows.
    sealed class AppList : Piece
    {
        public event EventHandler PickChanged;
        public string Empty = "";
        List<FoundApp> rows = new List<FoundApp>();
        readonly Font tFont, dFont;
        readonly VScrollBar bar = new VScrollBar();
        readonly int rowH, iconPx;
        int top, hotRow = -1;

        public AppList(float u, Font tFont, Font dFont) : base(u)
        {
            this.tFont = tFont; this.dFont = dFont;
            rowH = (int)(46 * u); iconPx = (int)(28 * u);
            TabStop = true;
            bar.Dock = DockStyle.Right;
            bar.Visible = false;
            bar.ValueChanged += delegate { if (top != bar.Value) { top = bar.Value; Invalidate(); } };
            bar.HandleCreated += delegate { try { FinderNative.SetWindowTheme(bar.Handle, "DarkMode_Explorer", null); } catch { } };
            Controls.Add(bar);
        }

        public void SetRows(List<FoundApp> list) { rows = list; top = 0; Fit(); Invalidate(); }

        int InView { get { return Math.Max(1, Height / rowH); } }

        void Fit()
        {
            int most = Math.Max(0, rows.Count - InView);
            if (top > most) top = most;
            bar.Visible = most > 0;
            if (most > 0)
            {
                bar.Minimum = 0;
                bar.Maximum = rows.Count - 1;
                bar.LargeChange = InView;
                bar.SmallChange = 1;
                bar.Value = top;
            }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Fit(); }

        public void Wheel(int delta)
        {
            int most = Math.Max(0, rows.Count - InView), t = Math.Max(0, Math.Min(most, top - Math.Sign(delta) * 3));
            if (t == top) return;
            top = t;
            if (bar.Visible) bar.Value = top;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Wheel(e.Delta);
            HandledMouseEventArgs h = e as HandledMouseEventArgs;
            if (h != null) h.Handled = true;
        }

        int RowAt(int y) { int i = top + y / rowH; return i >= 0 && i < rows.Count ? i : -1; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int r = RowAt(e.Y);
            if (r != hotRow) { hotRow = r; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hotRow = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                int r = RowAt(e.Y);
                if (r >= 0) { rows[r].Picked = !rows[r].Picked; Invalidate(); if (PickChanged != null) PickChanged(this, EventArgs.Empty); }
            }
            base.OnMouseDown(e);
        }

        Bitmap IconFor(FoundApp a)
        {
            a.IconTried = true;
            try
            {
                using (Bitmap raw = Icons.Load(a.Open))
                {
                    if (raw == null) return null;
                    Bitmap b = new Bitmap(iconPx, iconPx, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(raw, new Rectangle(0, 0, iconPx, iconPx));
                    }
                    return b;
                }
            }
            catch { return null; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            float right = Width - (bar.Visible ? bar.Width : 0) - 8 * u;
            if (rows.Count == 0)
            {
                using (StringFormat c = new StringFormat())
                using (SolidBrush dim = new SolidBrush(Ui.Dim))
                {
                    c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
                    g.DrawString(Empty, tFont, dim, new RectangleF(20 * u, 0, Width - 40 * u, Height), c);
                }
                return;
            }
            int fetched = 0;
            bool more = false;
            using (StringFormat fmt = new StringFormat())
            using (StringFormat pathFmt = new StringFormat())
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap; fmt.Trimming = StringTrimming.EllipsisCharacter; fmt.LineAlignment = StringAlignment.Center;
                pathFmt.FormatFlags = StringFormatFlags.NoWrap; pathFmt.Trimming = StringTrimming.EllipsisPath; pathFmt.LineAlignment = StringAlignment.Center;
                for (int i = top; i < rows.Count && (i - top) * rowH < Height; i++)
                {
                    FoundApp a = rows[i];
                    float y = (i - top) * rowH;
                    if (i == hotRow || a.Picked) Ui.Fill(g, new RectangleF(2 * u, y + 2 * u, right - 2 * u, rowH - 4 * u), 7 * u, i == hotRow ? Ui.RaisedHot : Ui.Raised);
                    float s = 18 * u;
                    Tick.Box(g, new RectangleF(14 * u, y + (rowH - s) / 2f, s, s), u, a.Picked, i == hotRow);
                    if (!a.IconTried)
                    {
                        if (fetched < 8) { a.Icon = IconFor(a); fetched++; } else more = true;
                    }
                    float ix = 46 * u;
                    if (a.Icon != null) g.DrawImage(a.Icon, ix, y + (rowH - iconPx) / 2f, iconPx, iconPx);
                    float tx = ix + iconPx + 14 * u;
                    g.DrawString(a.Name, tFont, text, new RectangleF(tx, y + 3 * u, right - tx, rowH * 0.5f), fmt);
                    g.DrawString(a.Where, dFont, dim, new RectangleF(tx, y + rowH * 0.5f - 1 * u, right - tx, rowH * 0.5f - 3 * u), pathFmt);
                }
            }
            // The remaining icons in view arrive on the next pass, so a long list never holds the window up.
            if (more && IsHandleCreated) try { BeginInvoke(new MethodInvoker(Invalidate)); } catch { }
        }
    }

    sealed class FinderForm : Form
    {
        readonly string menuPath;
        readonly float u;
        readonly Font hFont, tFont, dFont;
        readonly Tick startTick;
        readonly List<KeyValuePair<Tick, string>> driveTicks = new List<KeyValuePair<Tick, string>>();
        readonly Field search;
        readonly AppList list;
        readonly PushButton scan, add, dest;
        readonly List<string> destNames = new List<string>();
        int destAt;
        List<FoundApp> all = new List<FoundApp>();
        Thread worker;
        volatile bool stop;
        string status = "Nothing has been looked at yet.";
        int pad;

        const string Lead = "Tick where to look, then press Scan. It reads program names and icons only, and nothing leaves this PC.";

        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Back(e.Graphics, this); }

        public FinderForm(string menuPath, float u)
        {
            this.menuPath = menuPath; this.u = u;
            hFont = Renderer.MakeFont("Segoe UI Semibold", 22 * u, "Segoe UI");
            tFont = Renderer.MakeFont("Segoe UI", 14 * u, null);
            dFont = Renderer.MakeFont("Segoe UI", 12.5f * u, null);

            Text = "Find apps";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Ui.Bg;
            Glass.Dress(this, null);
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            int W = (int)(780 * u), H = (int)(640 * u);
            pad = (int)(28 * u);
            IntPtr made = Handle;
            ClientSize = new Size(W, H);
            W = ClientSize.Width; H = ClientSize.Height;

            // where to look
            int y = (int)(98 * u), x = pad;
            startTick = new Tick(u, tFont, "Start menu and Store apps", true);
            startTick.Location = new Point(x, y);
            Controls.Add(startTick);
            x += startTick.Width + (int)(22 * u);
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    Tick t = new Tick(u, tFont, d.Name.TrimEnd('\\') + " drive", false);
                    if (x + t.Width > W - pad - (int)(140 * u)) { t.Dispose(); break; }
                    t.Location = new Point(x, y);
                    Controls.Add(t);
                    driveTicks.Add(new KeyValuePair<Tick, string>(t, d.Name));
                    x += t.Width + (int)(22 * u);
                }
            }
            catch { }
            scan = new PushButton(u, tFont, "Scan");
            scan.SetBounds(W - pad - (int)(120 * u), y - (int)(4 * u), (int)(120 * u), (int)(36 * u));
            scan.Pressed += delegate { ScanPressed(); };
            Controls.Add(scan);

            search = new Field(u, tFont);
            search.SetBounds(pad, (int)(146 * u), W - 2 * pad, (int)(36 * u));
            search.Box.TextChanged += delegate { Filter(); };
            search.Box.HandleCreated += delegate { try { FinderNative.SendMessage(search.Box.Handle, 0x1501, (IntPtr)1, "Search what was found"); } catch { } };
            Controls.Add(search);

            list = new AppList(u, tFont, dFont);
            list.SetBounds(pad, (int)(194 * u), W - 2 * pad, H - (int)(194 * u) - (int)(78 * u));
            list.Empty = "Press Scan to list the apps on this PC.";
            list.PickChanged += delegate { ShowCount(); };
            Controls.Add(list);

            add = new PushButton(u, tFont, "Add");
            add.SetBounds(W - pad - (int)(150 * u), H - (int)(58 * u), (int)(150 * u), (int)(36 * u));
            add.Pressed += delegate { AddPressed(); };
            Controls.Add(add);

            dest = new PushButton(u, dFont, "");
            dest.SetBounds(add.Left - (int)(12 * u) - (int)(250 * u), add.Top, (int)(250 * u), add.Height);
            dest.Pressed += delegate { PickDest(); };
            Controls.Add(dest);
            FillDest(0);
        }

        // "On the ring", then one line per item that apps can be tucked under.
        void FillDest(int keep)
        {
            List<string> labels = MenuFile.Labels(menuPath);
            destNames.Clear();
            destNames.Add("Put on the ring (" + labels.Count + " of " + MenuFile.RingMax + " used)");
            destNames.Add("Put in a new folder of apps");
            foreach (string l in labels) destNames.Add("Put under " + (l.Length > 0 ? l : "an unnamed item"));
            destAt = Math.Max(0, Math.Min(destNames.Count - 1, keep));
            dest.Text = destNames[destAt] + "  \u25BE";
            dest.Invalidate();
        }

        // The choice of where the apps go, as an ordinary pop-up menu.
        void PickDest()
        {
            ContextMenu m = new ContextMenu();
            for (int i = 0; i < destNames.Count; i++)
            {
                int at = i;
                MenuItem it = m.MenuItems.Add(destNames[i], delegate { destAt = at; dest.Text = destNames[at] + "  \u25BE"; dest.Invalidate(); });
                it.RadioCheck = true; it.Checked = i == destAt;
                if (i == 1 && destNames.Count > 2) m.MenuItems.Add("-");
            }
            m.Show(dest, new Point(0, dest.Height));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            base.OnKeyDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e) { list.Wheel(e.Delta); base.OnMouseWheel(e); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            stop = true;
            Forget(all);
            base.OnFormClosed(e);
        }

        static void Forget(List<FoundApp> apps)
        {
            foreach (FoundApp a in apps) if (a.Icon != null) { a.Icon.Dispose(); a.Icon = null; }
        }

        void Chrome(Graphics g)
        {
            Ui.Smooth(g);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (StringFormat fmt = new StringFormat())
            {
                g.DrawString("Find apps", hFont, text, pad - 2 * u, 20 * u);
                g.DrawString(Lead, dFont, dim, new RectangleF(pad, 62 * u, ClientSize.Width - 2 * pad, 22 * u));
                fmt.LineAlignment = StringAlignment.Center; fmt.Trimming = StringTrimming.EllipsisPath; fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(status, dFont, dim, StatusBox(), fmt);
            }
        }

        RectangleF StatusBox() { return new RectangleF(pad, add.Top, dest.Left - pad - 14 * u, add.Height); }

        protected override void OnPaint(PaintEventArgs e) { Glass.Back(e.Graphics, this); Chrome(e.Graphics); }

        void Say(string s) { status = s; Invalidate(Rectangle.Ceiling(StatusBox())); }

        void Post(MethodInvoker m)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(m); } catch { }
        }

        void ScanPressed()
        {
            if (worker != null) { stop = true; Say("Stopping..."); return; }
            bool start = startTick.On;
            List<string> roots = new List<string>();
            foreach (KeyValuePair<Tick, string> kv in driveTicks) if (kv.Key.On) roots.Add(kv.Value);
            if (!start && roots.Count == 0) { Say("Tick at least one place to look."); return; }
            stop = false;
            scan.Text = "Stop"; scan.Invalidate();
            Say(roots.Count > 0 ? "Looking... a whole drive can take a minute or two." : "Looking...");
            worker = new Thread(delegate ()
            {
                List<FoundApp> found = Look(start, roots, delegate (string dir) { Post(delegate { if (worker != null && !stop) Say("Looking in " + dir); }); });
                Post(delegate { Done(found); });
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        List<FoundApp> Look(bool start, List<string> roots, Action<string> at)
        {
            List<FoundApp> found = new List<FoundApp>();
            HashSet<string> seen = new HashSet<string>();
            try
            {
                if (start) { AppScan.StartMenu(found, seen); AppScan.Store(found, seen); }
                foreach (string r in roots) { if (stop) break; AppScan.Drive(r, found, seen, delegate { return stop; }, at); }
            }
            catch (Exception ex) { Logger.Log("app scan failed: " + ex.Message); }
            found.Sort(delegate (FoundApp a, FoundApp b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return found;
        }

        void Done(List<FoundApp> found)
        {
            bool cut = stop;
            worker = null; stop = false;
            Forget(all);
            all = found;
            scan.Text = "Scan again"; scan.Invalidate();
            list.Empty = "Nothing was found there.";
            Filter();
            Say(found.Count + (found.Count == 1 ? " app found" : " apps found") + (cut ? " before you stopped it" : "") + ". Tick the ones you want.");
            ShowCount();
        }

        void Filter()
        {
            string q = search.Box.Text.Trim();
            List<FoundApp> rows = all;
            if (q.Length > 0)
            {
                rows = new List<FoundApp>();
                foreach (FoundApp a in all)
                    if (a.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || a.Open.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) rows.Add(a);
            }
            list.SetRows(rows);
        }

        List<FoundApp> Picked()
        {
            List<FoundApp> p = new List<FoundApp>();
            foreach (FoundApp a in all) if (a.Picked) p.Add(a);
            return p;
        }

        void ShowCount()
        {
            int n = Picked().Count;
            add.Text = n == 0 ? "Add" : "Add " + n + (n == 1 ? " app" : " apps");
            add.Invalidate();
        }

        void AddPressed()
        {
            List<FoundApp> picked = Picked();
            if (picked.Count == 0) { Say("Tick the apps you want first."); return; }
            try
            {
                int at = destAt, added = MenuFile.Add(menuPath, at == 0 ? -1 : at == 1 ? -2 : at - 2, picked);
                for (int i = 0; i < added; i++) picked[i].Picked = false;
                string where = at == 0 ? "the ring" : at == 1 ? "a new folder called Apps" : destNames[at].Substring("Put under ".Length);
                if (added == 0) Say(at <= 1 ? "The ring is full (" + MenuFile.RingMax + " items). Pick an item to put them under." : "That item is full (" + MenuFile.OuterMax + " options). Pick another place.");
                else Say(added + (added == 1 ? " app" : " apps") + " added to " + where + "." + (added < picked.Count ? " The other " + (picked.Count - added) + " did not fit there." : ""));
                FillDest(at == 1 ? 0 : at);
                ShowCount();
                list.Invalidate();
            }
            catch (Exception ex) { Say("Couldn't add them: " + ex.Message); }
        }

        // ---- off-screen checks only: the window drawn to a picture without ever being shown
        static void MakeHandles(Control c)
        {
            IntPtr h = c.Handle;
            foreach (Control k in c.Controls) MakeHandles(k);
        }

        public Bitmap Snapshot(string typed, int tick)
        {
            MakeHandles(this);
            Done(Look(true, new List<string>(), null));
            if (!string.IsNullOrEmpty(typed)) search.Box.Text = typed;
            for (int i = 0; i < tick && i * 2 + 1 < all.Count; i++) all[i * 2 + 1].Picked = true;
            ShowCount();
            Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) { Glass.Back(g, this); Chrome(g); }
            foreach (Control c in Controls) c.DrawToBitmap(b, c.Bounds);
            return b;
        }
    }
}
