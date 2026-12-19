// RadialBar's menu editor: the Menu page of the settings window. It changes menu.json in place:
// rename, reorder, add and remove items, say what each one does, and set how wide each option
// further out is. Every change is saved at once and shows in the preview beside it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace RadialBar
{
    // A short list to pick one row from. Each row has a name and, at its right end, a small note.
    sealed class PickList : Piece
    {
        public readonly List<string> Rows = new List<string>(), Notes = new List<string>();
        public int Index = -1;
        public bool Active;          // true when the thing being edited is the row picked here
        public string Empty = "";
        public event EventHandler Changed;
        readonly Font font, small;
        int hotIndex = -1;

        public PickList(float u, Font font, Font small) : base(u) { this.font = font; this.small = small; TabStop = true; }

        public int RowH { get { return (int)(20 * u); } }
        public int Pad { get { return (int)(4 * u); } }
        int At(int y) { int i = (y - Pad) / RowH; return y >= Pad && i < Rows.Count ? i : -1; }

        public void Pick(int i)
        {
            if (i < 0 || i >= Rows.Count) return;
            Index = i; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Y); if (i != hotIndex) { hotIndex = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hotIndex = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); Pick(At(e.Y)); } base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { Keys c = k & Keys.KeyCode; return c == Keys.Up || c == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) Pick(Math.Max(0, Index - 1));
            else if (e.KeyCode == Keys.Down) Pick(Math.Min(Rows.Count - 1, Index + 1));
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            RectangleF all = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Ui.Fill(g, all, 12 * u, Ui.Sunk);
            Ui.Outline(g, all, 12 * u, KeyFocus ? Ui.Accent : Ui.Line, Math.Max(1f, 1.2f * u));
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (StringFormat near = new StringFormat())
            using (StringFormat far = new StringFormat())
            {
                near.LineAlignment = StringAlignment.Center; near.FormatFlags = StringFormatFlags.NoWrap; near.Trimming = StringTrimming.EllipsisCharacter;
                far.LineAlignment = StringAlignment.Center; far.Alignment = StringAlignment.Far; far.FormatFlags = StringFormatFlags.NoWrap;
                if (Rows.Count == 0)
                {
                    using (StringFormat wrap = new StringFormat())
                        g.DrawString(Empty, small, dim, new RectangleF(Pad + 8 * u, Pad + 6 * u, Width - 2 * Pad - 16 * u, Height - 2 * Pad), wrap);
                    return;
                }
                for (int i = 0; i < Rows.Count; i++)
                {
                    RectangleF r = new RectangleF(Pad, Pad + i * RowH, Width - 2 * Pad, RowH);
                    if (i == Index)
                    {
                        Ui.Fill(g, r, r.Height / 2, Active ? Ui.RaisedHot : Ui.Raised);
                        if (Active) Ui.Rim(g, r, r.Height / 2, Math.Max(1f, 1.1f * u));
                    }
                    else if (i == hotIndex) Ui.Fill(g, r, r.Height / 2, Ui.Hover);
                    string note = i < Notes.Count ? Notes[i] : "";
                    float noteW = note.Length == 0 ? 0 : g.MeasureString(note, small).Width + 4 * u;
                    g.DrawString(Rows[i], font, text, new RectangleF(r.X + 10 * u, r.Y, r.Width - 16 * u - noteW, r.Height), near);
                    if (note.Length > 0) g.DrawString(note, small, dim, new RectangleF(r.X, r.Y, r.Width - 8 * u, r.Height), far);
                }
            }
        }
    }

    // The page itself: a heading, a few captions, and the controls the editor puts on it.
    sealed class EditorPage : Piece
    {
        public sealed class Caption { public string Text = ""; public RectangleF Box; public bool Dim, Far, Show = true; public Font Font; }
        public readonly List<Caption> Captions = new List<Caption>();
        public readonly List<int> Rules = new List<int>();
        readonly string heading;
        readonly Font hFont;
        readonly int pad;

        public EditorPage(float u, string heading, Font hFont, int width, int height) : base(u)
        {
            SetStyle(ControlStyles.Selectable, false);
            this.heading = heading; this.hFont = hFont;
            Size = new Size(width, height);
            pad = (int)(32 * u);
        }

        public Caption Put(string text, float x, float y, float w, float h, Font f, bool dim)
        {
            Caption c = new Caption(); c.Text = text; c.Box = new RectangleF(x, y, w, h); c.Font = f; c.Dim = dim;
            Captions.Add(c);
            return c;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (Pen line = new Pen(Ui.Line, 1f))
            using (StringFormat near = new StringFormat())
            using (StringFormat far = new StringFormat())
            {
                near.Trimming = StringTrimming.EllipsisWord;
                far.Alignment = StringAlignment.Far; far.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(heading, hFont, text, pad - 2 * u, 24 * u);
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.None;
                foreach (int y in Rules) g.DrawLine(line, pad, y, Width - pad, y);
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                foreach (Caption c in Captions)
                    if (c.Show && c.Text.Length > 0) g.DrawString(c.Text, c.Font, c.Dim ? dim : text, c.Box, c.Far ? far : near);
            }
        }
    }

    // The built-in symbols, laid out to pick one from.
    sealed class GlyphGrid : Piece
    {
        public readonly List<string> Names = Glyphs.Names();
        public event Action<string> Picked;
        readonly Font font;
        readonly int cols;
        int hotIndex = -1;

        public GlyphGrid(float u, Font font, int cols) : base(u)
        {
            this.font = font; this.cols = cols;
            Size = new Size(cols * Tile, ((Names.Count + cols - 1) / cols) * Tile);
        }

        public int Tile { get { return (int)(38 * u); } }
        int At(Point p) { int c = p.X / Tile, i = (p.Y / Tile) * cols + c; return p.X >= 0 && p.Y >= 0 && c < cols && i < Names.Count ? i : -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Location); if (i != hotIndex) { hotIndex = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hotIndex = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = At(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0 && Picked != null) Picked(Names[i]);
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (StringFormat mid = new StringFormat())
            {
                mid.Alignment = StringAlignment.Center; mid.LineAlignment = StringAlignment.Center; mid.FormatFlags = StringFormatFlags.NoWrap;
                for (int i = 0; i < Names.Count; i++)
                {
                    RectangleF r = new RectangleF((i % cols) * Tile + 3 * u, (i / cols) * Tile + 3 * u, Tile - 6 * u, Tile - 6 * u);
                    if (i == hotIndex) { Ui.Fill(g, r, 10 * u, Ui.RaisedHot); Ui.Rim(g, r, 10 * u, Math.Max(1f, 1.1f * u)); }
                    g.DrawString(Glyphs.Resolve(Names[i]), font, text, new RectangleF(r.X, r.Y + 2 * u, r.Width, r.Height), mid);
                }
            }
        }
    }

    // A small window to choose an item's icon: a symbol, a picture file, or whatever the app finds by itself.
    sealed class IconPicker : Form
    {
        public int Result;       // 1 a symbol, 2 a picture file, 3 automatic; 0 nothing chosen
        public string Glyph;
        readonly Font glyphFont;
        readonly float u;

        public IconPicker(float u, Font small, Point above)
        {
            this.u = u;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; BackColor = Ui.Bg; KeyPreview = true;
            glyphFont = Renderer.MakeFont("Segoe Fluent Icons", 18 * u, "Segoe MDL2 Assets");
            int pad = (int)(12 * u), gap = (int)(8 * u), bh = (int)(32 * u);
            GlyphGrid grid = new GlyphGrid(u, glyphFont, 7);
            grid.Location = new Point(pad, pad);
            string[] names = { "Automatic", "Picture file", "Cancel" };
            int bw = (grid.Width - 2 * gap) / 3, by = grid.Bottom + gap;
            for (int i = 0; i < 3; i++)
            {
                int kind = i == 0 ? 3 : i == 1 ? 2 : 0;
                PushButton b = new PushButton(u, small, names[i]);
                b.SetBounds(pad + i * (bw + gap), by, bw, bh);
                b.Pressed += delegate { Result = kind; Close(); };
                Controls.Add(b);
            }
            Controls.Add(grid);
            ClientSize = new Size(grid.Width + 2 * pad, by + bh + pad);
            Rectangle area = Screen.FromPoint(above).WorkingArea;
            Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, above.X)), Math.Max(area.Top, above.Y - Height - (int)(6 * u)));
            grid.Picked += delegate(string n) { Glyph = n; Result = 1; Close(); };
            Glass.Dress(this, null);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Glass.Back(e.Graphics, this);
            Ui.Smooth(e.Graphics);
            using (Pen p = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, u))) e.Graphics.DrawRectangle(p, 0.5f, 0.5f, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }
        protected override void OnFormClosed(FormClosedEventArgs e) { glyphFont.Dispose(); base.OnFormClosed(e); }

        static void MakeHandles(Control c) { IntPtr h = c.Handle; foreach (Control k in c.Controls) MakeHandles(k); }

        // The window as a picture, without showing it.
        public Bitmap Snapshot()
        {
            MakeHandles(this);
            Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) Glass.Back(g, this);
            foreach (Control c in Controls) c.DrawToBitmap(b, c.Bounds);
            return b;
        }
    }

    sealed class MenuEditor
    {
        public readonly EditorPage Page;
        readonly string path;
        readonly float u;
        readonly Action saved;                          // the file was written: show it in the preview
        readonly Action<int, int, int, bool> point;     // which item the preview should rest on
        readonly Action<string> say;

        Dictionary<string, object> root;
        List<object> items = new List<object>();
        DateTime stamp;
        bool backedUp, filling, broken, armed;
        int sel, opt = -1, kind = 3;
        readonly string[] kept = new string[3];        // what was typed for Open, Keys and Type, so switching between them loses nothing

        readonly PickList ring, outer;
        readonly PushButton addItem, addOpt, remove, up, down;
        readonly Field name, value;
        readonly Choice does;
        readonly Slider size;
        readonly EditorPage.Caption outerCap, valueCap, hint, sizeVal, sizeNote, doesNote, nameCap, doesCap, sizeCap;
        readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer armTimer = new System.Windows.Forms.Timer();
        readonly float valueY, hintY;
        readonly PushButton icon;
        readonly EditorPage.Caption iconCap, iconNote;
        readonly Font small;

        public MenuEditor(string path, float u, Font hFont, Font tFont, Font dFont, int width, int height, Action saved, Action<int, int, int, bool> point, Action<string> say)
        {
            this.path = path; this.u = u; this.saved = saved; this.point = point; this.say = say; small = dFont;
            Page = new EditorPage(u, "Menu", hFont, width, height);

            int pad = (int)(32 * u), w = width - 2 * pad, gap = (int)(12 * u), colW = (w - gap) / 2;
            int y = (int)(66 * u);
            Page.Put("On the ring", pad, y, colW, 20 * u, dFont, true);
            outerCap = Page.Put("Further out", pad + colW + gap, y, colW, 20 * u, dFont, true);

            y = (int)(88 * u);
            ring = new PickList(u, tFont, dFont);
            outer = new PickList(u, tFont, dFont);
            int listH = MenuFile.RingMax * ring.RowH + 2 * ring.Pad;
            ring.SetBounds(pad, y, colW, listH);
            outer.SetBounds(pad + colW + gap, y, colW, listH);
            Page.Controls.Add(ring); Page.Controls.Add(outer);
            y += listH + (int)(8 * u);

            string[] names = { "Add item", "Add option", "Remove", "Up", "Down" };
            float[] share = { 84, 96, 74, 50, 60 };
            PushButton[] made = new PushButton[5];
            int g6 = (int)(6 * u), x = pad;
            for (int i = 0; i < 5; i++)
            {
                made[i] = new PushButton(u, dFont, names[i]);
                int bw = i == 4 ? pad + w - x : (int)(share[i] * u);
                made[i].SetBounds(x, y, bw, (int)(32 * u));
                x += bw + g6;
                Page.Controls.Add(made[i]);
            }
            addItem = made[0]; addOpt = made[1]; remove = made[2]; up = made[3]; down = made[4];
            y += (int)(32 * u) + (int)(12 * u);
            Page.Rules.Add(y - (int)(1 * u));
            y += (int)(12 * u);

            int labelW = (int)(64 * u), fx = pad + labelW, fw = w - labelW;
            nameCap = Page.Put("Name", pad, y + 8 * u, labelW, 22 * u, tFont, false);
            name = new Field(u, tFont);
            name.SetBounds(fx, y, fw, (int)(36 * u));
            Page.Controls.Add(name);
            y += (int)(44 * u);

            doesCap = Page.Put("Does", pad, y + 8 * u, labelW, 22 * u, tFont, false);
            does = new Choice(u, dFont);
            does.Options = new string[] { "Open", "Keys", "Type", "Folder" };
            does.SetBounds(fx, y, fw, (int)(36 * u));
            Page.Controls.Add(does);
            doesNote = Page.Put("", fx, y, fw, 40 * u, dFont, true);
            y += (int)(44 * u);

            valueY = y;
            valueCap = Page.Put("Opens", pad, y + 8 * u, labelW, 22 * u, tFont, false);
            value = new Field(u, tFont);
            value.SetBounds(fx, y, fw, (int)(36 * u));
            Page.Controls.Add(value);
            y += (int)(40 * u);
            hintY = y;
            hint = Page.Put("", fx, y, fw, 20 * u, dFont, true);
            y += (int)(24 * u);

            iconCap = Page.Put("Icon", pad, y + 6 * u, labelW, 22 * u, tFont, false);
            icon = new PushButton(u, dFont, "Choose");
            icon.SetBounds(fx, y, (int)(92 * u), (int)(32 * u));
            Page.Controls.Add(icon);
            iconNote = Page.Put("", fx + 104 * u, y + 7 * u, fw - 104 * u, 20 * u, dFont, true);
            y += (int)(40 * u);

            sizeCap = Page.Put("Size", pad, y + 6 * u, labelW, 22 * u, tFont, false);
            size = new Slider(u);
            size.Min = 0.6; size.Max = 3.0; size.Step = 0.05;
            size.SetBounds(fx - size.Bleed, y + (int)(2 * u), fw - (int)(52 * u) + 2 * size.Bleed, size.Height);
            Page.Controls.Add(size);
            sizeVal = Page.Put("", pad, y + 6 * u, w, 22 * u, tFont, true);
            sizeVal.Far = true;
            sizeNote = Page.Put("Items on the ring share the circle equally. Each option further out can have its own size.", fx, y, fw, 40 * u, dFont, true);

            ring.Changed += delegate { sel = ring.Index; opt = -1; Disarm(); Fill(); };
            outer.Changed += delegate { opt = outer.Index; Disarm(); ring.Active = false; outer.Active = true; ring.Invalidate(); outer.Invalidate(); ShowSelection(); Page.Invalidate(); };
            addItem.Pressed += delegate { AddItem(); name.Box.Focus(); name.Box.SelectAll(); };
            addOpt.Pressed += delegate { AddOption(); name.Box.Focus(); name.Box.SelectAll(); };
            remove.Pressed += delegate { RemovePressed(); };
            up.Pressed += delegate { Move(-1); };
            down.Pressed += delegate { Move(1); };
            name.Box.TextChanged += delegate { NameTyped(); };
            value.Box.TextChanged += delegate { ValueTyped(); };
            does.Changed += delegate { KindPicked(); };
            icon.Pressed += delegate { IconPressed(); };
            size.Changed += delegate { SizeMoved(); };
            saveTimer.Interval = 180; saveTimer.Tick += delegate { SaveNow(); };
            armTimer.Interval = 3000; armTimer.Tick += delegate { Disarm(); };

            Load();
        }

        // ------------------------------------------------------------ the file
        static Dictionary<string, object> D(object o) { return o as Dictionary<string, object>; }

        static string Str(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        }

        static bool Flag(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }

        // What a built-in item does, in a few words; null for an ordinary item that opens, presses, types or only holds options.
        static string Special(Dictionary<string, object> d)
        {
            if (Flag(d, "volume")) return "the volume slider";
            if (Flag(d, "outputs")) return "the list of sound outputs";
            if (Flag(d, "nowPlaying")) return "play and pause, with the song name";
            if (d.ContainsKey("audio")) return "switching the sound output";
            if (d.ContainsKey("screenshot")) return "a screenshot";
            if (d.ContainsKey("download")) return "the video downloader";
            int n = (d.ContainsKey("open") ? 1 : 0) + (d.ContainsKey("keys") ? 1 : 0) + (d.ContainsKey("text") ? 1 : 0);
            if (d.ContainsKey("steps") || d.ContainsKey("wait") || n > 1) return "several steps in a row";
            return null;
        }

        static double DefaultSize(Dictionary<string, object> d) { return Flag(d, "volume") ? 2.0 : Flag(d, "nowPlaying") ? 1.4 : 1.0; }

        static double SizeOf(Dictionary<string, object> d)
        {
            object v;
            if (d.TryGetValue("size", out v) && v is double && (double)v > 0) return Math.Max(0.6, Math.Min(4, (double)v));
            return DefaultSize(d);
        }

        static string NameOf(Dictionary<string, object> d)
        {
            string s = Str(d, "label").Trim();
            return s.Length > 0 ? s : Flag(d, "outputs") ? "Sound outputs" : "(no name)";
        }

        static string Pct(double v) { return ((int)Math.Round(v * 100)) + "%"; }

        List<object> Outer(int i, bool make)
        {
            Dictionary<string, object> d = i >= 0 && i < items.Count ? D(items[i]) : null;
            if (d == null) return null;
            object v;
            List<object> l = d.TryGetValue("outer", out v) ? v as List<object> : null;
            if (l == null && make) { l = new List<object>(); d["outer"] = l; }
            return l;
        }

        Dictionary<string, object> Cur()
        {
            if (sel < 0 || sel >= items.Count) return null;
            if (opt < 0) return D(items[sel]);
            List<object> o = Outer(sel, false);
            return o != null && opt < o.Count ? D(o[opt]) : null;
        }

        // Reads menu.json afresh. Anything in it that is not an item is dropped from the copy held here, as the app ignores it too.
        public void Load()
        {
            saveTimer.Stop();
            broken = false;
            try
            {
                root = Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
                if (root == null) throw new Exception("it is not a list of settings");
                stamp = File.GetLastWriteTimeUtc(path);
            }
            catch (Exception ex)
            {
                root = new Dictionary<string, object>();
                broken = true;
                say("menu.json has a problem, so it cannot be edited here yet: " + ex.Message);
            }
            object v;
            items = root.TryGetValue("items", out v) ? v as List<object> : null;
            if (items == null) { items = new List<object>(); root["items"] = items; }
            items.RemoveAll(delegate(object o) { return D(o) == null; });
            for (int i = 0; i < items.Count; i++)
            {
                List<object> o = Outer(i, false);
                if (o != null) o.RemoveAll(delegate(object e) { return D(e) == null; });
            }
            if (sel >= items.Count) { sel = Math.Max(0, items.Count - 1); opt = -1; }
            List<object> mine = Outer(sel, false);
            if (opt >= (mine == null ? 0 : mine.Count)) opt = -1;
            Fill();
        }

        void Touched() { if (!broken) { saveTimer.Stop(); saveTimer.Start(); } }

        void SaveNow()
        {
            saveTimer.Stop();
            if (broken) return;
            try
            {
                if (File.GetLastWriteTimeUtc(path) != stamp)
                {
                    // Someone else changed the file since it was read (Notepad, Find apps). Theirs wins; the last change here is dropped.
                    Load();
                    say("menu.json was changed somewhere else, so it was read again.");
                    saved();
                    return;
                }
                if (!backedUp)
                {
                    try { File.Copy(path, Path.Combine(Path.GetDirectoryName(path), "menu.backup.json"), true); } catch { }
                    backedUp = true;
                }
                File.WriteAllText(path, MenuFile.Write(root), new UTF8Encoding(false));
                stamp = File.GetLastWriteTimeUtc(path);
                saved();
            }
            catch (Exception ex) { say("The menu could not be saved: " + ex.Message); }
        }

        public void Flush() { if (saveTimer.Enabled) SaveNow(); }
        public void Close() { Flush(); saveTimer.Dispose(); armTimer.Dispose(); }

        // ------------------------------------------------------------ showing it
        void Fill()
        {
            filling = true;
            ring.Rows.Clear(); ring.Notes.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                List<object> o = Outer(i, false);
                ring.Rows.Add(NameOf(D(items[i])));
                ring.Notes.Add(o != null && o.Count > 0 ? "+" + o.Count : "");
            }
            ring.Index = items.Count > 0 ? sel : -1;
            ring.Active = opt < 0;
            ring.Empty = "Nothing on the ring yet. Add an item to start.";

            outer.Rows.Clear(); outer.Notes.Clear();
            List<object> mine = Outer(sel, false);
            if (mine != null)
                foreach (object e in mine) { outer.Rows.Add(NameOf(D(e))); outer.Notes.Add(Pct(SizeOf(D(e)))); }
            outer.Index = opt;
            outer.Active = opt >= 0;
            outer.Empty = items.Count == 0 ? "" : "Nothing further out. Add an option to give this item more to choose from.";
            outerCap.Text = items.Count == 0 ? "Further out" : "Further out from " + NameOf(D(items[sel]));
            filling = false;
            ShowSelection();
            ring.Invalidate(); outer.Invalidate(); Page.Invalidate();
        }

        void ShowSelection()
        {
            filling = true;
            Dictionary<string, object> d = Cur();
            bool has = d != null;
            string special = has ? Special(d) : null;
            kind = !has ? 3 : d.ContainsKey("open") ? 0 : d.ContainsKey("keys") ? 1 : d.ContainsKey("text") ? 2 : 3;
            kept[0] = has ? Str(d, "open") : ""; kept[1] = has ? Str(d, "keys") : ""; kept[2] = has ? Str(d, "text") : "";
            name.Box.Text = has ? Str(d, "label") : "";
            name.Visible = has; nameCap.Show = has;
            does.Put(kind);
            does.Visible = has && special == null; doesCap.Show = has;
            doesNote.Show = has && special != null;
            doesNote.Text = special == null ? "" : "Built in: " + special + ". You can rename, move and resize it here; what it does is set in menu.json.";
            value.Box.Text = kind < 3 ? kept[kind] : "";
            size.Visible = has && opt >= 0; sizeCap.Show = has;
            if (has && opt >= 0) size.Put(Math.Min(3.0, SizeOf(d)));
            sizeVal.Show = has && opt >= 0; sizeVal.Text = has ? Pct(SizeOf(d)) : "";
            sizeNote.Show = has && opt < 0;
            icon.Visible = has; iconCap.Show = has; iconNote.Show = has; iconNote.Text = has ? IconText(d) : "";
            filling = false;
            ShowKind(has && special == null);
            Tell();
        }

        void ShowKind(bool ordinary)
        {
            bool typed = ordinary && kind < 3;
            value.Visible = typed;
            valueCap.Show = typed;
            valueCap.Text = kind == 0 ? "Opens" : kind == 1 ? "Presses" : "Types";
            hint.Show = ordinary;
            hint.Box = new RectangleF(hint.Box.X, kind < 3 ? hintY : valueY + 8 * u, hint.Box.Width, kind < 3 ? 20 * u : 40 * u);
            hint.Text = kind == 0 ? "A program, file, folder or web address."
                : kind == 1 ? "A shortcut such as ctrl+shift+t, or one key such as mute."
                : kind == 2 ? "Text that is typed for you."
                : "Does nothing itself: its options further out do the work.";
            Page.Invalidate();
        }

        // Tells the preview which item to rest on: the ring item, or one of its options counted as the app counts them
        // (the list of sound outputs is one entry here but several in the menu).
        void Tell()
        {
            if (sel < 0 || sel >= items.Count) { point(-1, -1, 0, false); return; }
            if (opt < 0) { point(sel, -1, 0, false); return; }
            List<object> o = Outer(sel, false);
            int before = 0;
            for (int k = 0; k < opt; k++) if (Flag(D(o[k]), "outputs")) before++;
            point(sel, opt - before, before, Flag(D(o[opt]), "outputs"));
        }

        public void Shown() { Tell(); }

        public void Select(int i, int j)
        {
            if (i < 0 || i >= items.Count) return;
            sel = i;
            List<object> o = Outer(i, false);
            opt = o != null && j >= 0 && j < o.Count ? j : -1;
            Fill();
        }

        // ------------------------------------------------------------ changing it
        void NameTyped()
        {
            Dictionary<string, object> d = Cur();
            if (filling || d == null) return;
            d["label"] = name.Box.Text;
            if (opt < 0) { ring.Rows[sel] = NameOf(d); outerCap.Text = "Further out from " + NameOf(d); ring.Invalidate(); Page.Invalidate(); }
            else { outer.Rows[opt] = NameOf(d); outer.Invalidate(); }
            Touched();
        }

        void Put(Dictionary<string, object> d)
        {
            d.Remove("open"); d.Remove("keys"); d.Remove("text");
            if (kind != 0) { d.Remove("args"); d.Remove("new"); }
            if (kind > 2) return;
            string v = kept[kind] ?? "";
            if (kind == 0) { v = v.Trim(); if (v.Length > 1 && v[0] == '"' && v[v.Length - 1] == '"') v = v.Substring(1, v.Length - 2); }
            if (v.Trim().Length > 0) d[kind == 0 ? "open" : kind == 1 ? "keys" : "text"] = v;
        }

        void KindPicked()
        {
            Dictionary<string, object> d = Cur();
            if (filling || d == null) return;
            kind = does.Index;
            Put(d);
            filling = true;
            value.Box.Text = kind < 3 ? kept[kind] : "";
            filling = false;
            ShowKind(true);
            Touched();
        }

        void ValueTyped()
        {
            Dictionary<string, object> d = Cur();
            if (filling || d == null || kind > 2) return;
            kept[kind] = value.Box.Text;
            Put(d);
            Touched();
        }

        void SizeMoved()
        {
            Dictionary<string, object> d = Cur();
            if (filling || d == null || opt < 0) return;
            double v = Math.Round(size.Value, 2);
            if (Math.Abs(v - DefaultSize(d)) < 0.001) d.Remove("size"); else d["size"] = v;
            outer.Notes[opt] = Pct(v); outer.Invalidate();
            sizeVal.Text = Pct(v); Page.Invalidate();
            Touched();
        }

        public void AddItem()
        {
            if (broken) return;
            if (items.Count >= MenuFile.RingMax) { say("The ring is full: it holds " + MenuFile.RingMax + " items."); return; }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["label"] = "New item";
            items.Add(d);
            sel = items.Count - 1; opt = -1;
            Fill(); Touched();
        }

        public void AddOption()
        {
            if (broken || sel < 0 || sel >= items.Count) return;
            List<object> o = Outer(sel, true);
            if (o.Count >= MenuFile.OuterMax) { say("That item is full: it holds " + MenuFile.OuterMax + " options further out."); return; }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["label"] = "New option";
            o.Add(d);
            opt = o.Count - 1;
            Fill(); Touched();
        }

        void Disarm() { armTimer.Stop(); if (armed) { armed = false; remove.Text = "Remove"; remove.Invalidate(); } }

        // The first press asks; a second press within three seconds removes.
        void RemovePressed()
        {
            if (Cur() == null) return;
            if (!armed) { armed = true; remove.Text = "Sure?"; remove.Invalidate(); armTimer.Start(); return; }
            Disarm();
            RemoveNow();
        }

        public void RemoveNow()
        {
            if (broken || Cur() == null) return;
            if (opt >= 0)
            {
                List<object> o = Outer(sel, false);
                o.RemoveAt(opt);
                if (o.Count == 0) { D(items[sel]).Remove("outer"); opt = -1; }
                else if (opt >= o.Count) opt = o.Count - 1;
            }
            else
            {
                items.RemoveAt(sel);
                if (sel >= items.Count) sel = Math.Max(0, items.Count - 1);
            }
            Fill(); Touched();
        }

        public void Move(int by)
        {
            if (broken || Cur() == null) return;
            List<object> l = opt >= 0 ? Outer(sel, false) : items;
            int at = opt >= 0 ? opt : sel, to = at + by;
            if (to < 0 || to >= l.Count) return;
            object o = l[at]; l[at] = l[to]; l[to] = o;
            if (opt >= 0) opt = to; else sel = to;
            Disarm();
            Fill(); Touched();
        }

        // ------------------------------------------------------------ what the preview asks for
        public bool CanAddOption()
        {
            if (broken || sel < 0 || sel >= items.Count) return false;
            List<object> o = Outer(sel, false);
            return o == null || o.Count < MenuFile.OuterMax;
        }

        public void FocusName() { if (Cur() != null) { name.Box.Focus(); name.Box.SelectAll(); } }

        // Picks an option by its place in the menu as drawn, where the sound outputs take up several places.
        public void PickShown(int i, int shown, int outs)
        {
            List<object> o = Outer(i, false);
            if (o == null) return;
            int pos = 0;
            for (int k = 0; k < o.Count; k++)
            {
                int span = Flag(D(o[k]), "outputs") ? outs : 1;
                if (shown < pos + span) { Select(i, k); return; }
                pos += span;
            }
        }

        public void SetSize(double v) { if (opt >= 0 && Cur() != null) size.Set(Math.Min(3.0, v)); }

        // How far the item's group of options is turned round the ring, in degrees.
        public void SetShift(float deg)
        {
            Dictionary<string, object> d = sel >= 0 && sel < items.Count ? D(items[sel]) : null;
            if (broken || d == null) return;
            if (deg == 0) d.Remove("shift"); else d["shift"] = (double)deg;
            Touched();
        }

        public void MoveItemTo(int to)
        {
            if (broken || sel < 0 || sel >= items.Count || to < 0 || to >= items.Count || to == sel) return;
            object o = items[sel];
            items.RemoveAt(sel); items.Insert(to, o);
            sel = to; opt = -1;
            Fill(); Touched();
        }

        static string IconText(Dictionary<string, object> d)
        {
            string file = Str(d, "icon"), glyph = Str(d, "glyph");
            if (file.Length > 0) { try { return "Picture: " + Path.GetFileName(file); } catch { return "Picture"; } }
            return glyph.Length > 0 ? "Symbol: " + glyph : "Automatic";
        }

        public void SetIcon(string glyph, string file)
        {
            Dictionary<string, object> d = Cur();
            if (broken || d == null) return;
            d.Remove("icon"); d.Remove("glyph");
            if (glyph != null) d["glyph"] = glyph; else if (file != null) d["icon"] = file;
            iconNote.Text = IconText(d); Page.Invalidate();
            Touched();
        }

        void IconPressed()
        {
            if (broken || Cur() == null) return;
            int result; string glyph;
            using (IconPicker p = new IconPicker(u, small, icon.PointToScreen(Point.Empty)))
            {
                p.ShowDialog(Page.FindForm());
                result = p.Result; glyph = p.Glyph;
            }
            if (result == 1) SetIcon(glyph, null);
            else if (result == 3) SetIcon(null, null);
            else if (result == 2)
                using (OpenFileDialog f = new OpenFileDialog())
                {
                    f.Title = "Pick a picture, or a program to borrow the icon of";
                    f.Filter = "Pictures and programs|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.exe;*.lnk|All files|*.*";
                    if (f.ShowDialog(Page.FindForm()) == DialogResult.OK) SetIcon(null, f.FileName);
                }
        }

        // ------------------------------------------------------------ a run-through without a window on screen
        // Makes a handful of changes the way the controls make them, saves, and reports what the app then reads back.
        public string SelfTest()
        {
            StringBuilder b = new StringBuilder();
            int with = -1;
            for (int i = 0; i < items.Count && with < 0; i++) { List<object> o = Outer(i, false); if (o != null && o.Count >= 2) with = i; }
            if (with >= 0)
            {
                Select(with, 0); size.Set(0.7);
                b.AppendLine("resized option 0 of item " + with + " to " + sizeVal.Text);
                Select(with, 1); Move(-1);
                b.AppendLine("moved option 1 of item " + with + " up");
            }
            AddItem();
            name.Box.Text = "Calculator"; does.Pick(0); value.Box.Text = "\"calc.exe\"";
            b.AppendLine("added item Calculator at " + sel);
            AddOption();
            name.Box.Text = "Paste"; does.Pick(1); value.Box.Text = "ctrl+v"; size.Set(1.5);
            AddOption();
            name.Box.Text = "Gone"; RemoveNow();
            SetIcon("paste", null);
            b.AppendLine("added option Paste with the paste symbol, added and removed option Gone");
            Select(0, -1); Move(1);
            b.AppendLine("moved the first item down");
            Flush();
            Config c = Config.Load(path);
            foreach (Item it in c.Items)
            {
                b.Append(it.Label).Append(it.Steps.Count > 0 ? " <" + it.Steps[0].Kind + " " + (it.Steps[0].Target ?? it.Steps[0].Value) + ">" : "").Append(":");
                foreach (Item o in it.Outer) b.Append(" [").Append(o.Label).Append(" ").Append(o.Weight.ToString("0.##", CultureInfo.InvariantCulture)).Append("]");
                b.AppendLine();
            }
            return b.ToString();
        }
    }
}
