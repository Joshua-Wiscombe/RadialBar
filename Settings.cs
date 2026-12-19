// RadialBar's settings window: the look and feel of the glass, which mouse buttons do what, and a live
// preview you can try with the pointer. Every change is used at once and saved to settings.json.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RadialBar
{
    // Colours and shapes shared by everything in the window. Dark, quiet, and tinted only by the
    // accent colour chosen in Windows.
    static class Ui
    {
        public static readonly Color Bg = Color.FromArgb(30, 30, 32);
        public static readonly Color Side = Color.FromArgb(23, 23, 25);
        public static readonly Color Well = Color.FromArgb(27, 28, 33);                 // solid: text boxes sit on it
        public static readonly Color Sunk = Color.FromArgb(92, 0, 0, 0);                // a see-through hollow in the glass
        public static readonly Color Raised = Color.FromArgb(38, 255, 255, 255);        // a see-through pill on the glass
        public static readonly Color RaisedHot = Color.FromArgb(62, 255, 255, 255);
        public static readonly Color Hover = Color.FromArgb(20, 255, 255, 255);
        public static readonly Color Line = Color.FromArgb(30, 255, 255, 255);
        public static readonly Color Text = Color.FromArgb(244, 244, 247);
        public static readonly Color Dim = Color.FromArgb(182, 184, 194);
        public static readonly Color Track = Color.FromArgb(64, 255, 255, 255);
        public static readonly Color Accent = ReadAccent();

        static Color ReadAccent()
        {
            Color c = Color.FromArgb(96, 205, 255);
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    object v = k == null ? null : k.GetValue("AccentColor");
                    if (v is int) { int n = (int)v; c = Color.FromArgb(n & 0xFF, (n >> 8) & 0xFF, (n >> 16) & 0xFF); }
                }
            }
            catch { }
            // A dark accent would vanish on this background, so it is lifted until it reads.
            for (int i = 0; i < 6 && 0.299 * c.R + 0.587 * c.G + 0.114 * c.B < 140; i++)
                c = Color.FromArgb(c.R + (255 - c.R) / 4, c.G + (255 - c.G) / 4, c.B + (255 - c.B) / 4);
            return c;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Max(0.1f, Math.Min(Math.Min(r.Width, r.Height), rad * 2));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Outline(Graphics g, RectangleF r, float rad, Color c, float width)
        {
            using (GraphicsPath p = Round(r, rad))
            using (Pen pen = new Pen(c, width)) g.DrawPath(pen, p);
        }

        // The bright upper edge and faint lower edge that make a shape read as a piece of glass.
        public static void Rim(Graphics g, RectangleF r, float rad, float width)
        {
            if (r.Width < 2 || r.Height < 2) return;
            using (GraphicsPath p = Round(r, rad))
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(86, 255, 255, 255), Color.FromArgb(12, 255, 255, 255), 90f))
            using (Pen pen = new Pen(b, width)) g.DrawPath(pen, p);
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }
    }

    // What the windows are made of: a small, blurred copy of the desktop, tinted dark, that every piece of a
    // window paints as its background. It moves with the window, so the window reads as frosted glass.
    static class Glass
    {
        static Bitmap desk;            // tiny on purpose: stretched back up, it is the blur
        static Rectangle deskArea;     // the part of the screen it shows
        static readonly Dictionary<Form, Bitmap> skins = new Dictionary<Form, Bitmap>();
        static readonly Dictionary<Form, Action<Graphics, Size>> extras = new Dictionary<Form, Action<Graphics, Size>>();

        // Takes the copy. With real false nothing is read from the screen and a made-up wallpaper stands in.
        public static void Capture(Rectangle area, bool real)
        {
            if (desk != null) { desk.Dispose(); desk = null; }
            if (area.Width < 8 || area.Height < 8) area = new Rectangle(0, 0, 1920, 1080);
            deskArea = area;
            int w = Math.Max(8, area.Width / 40), h = Math.Max(8, area.Height / 40);
            desk = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            Bitmap src = null;
            try
            {
                if (real)
                {
                    src = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(src)) g.CopyFromScreen(area.X, area.Y, 0, 0, area.Size);
                }
                else src = Program.Backdrop(0, 320);
                // Down in two steps, each one an average, so no single bright pixel survives.
                using (Bitmap mid = new Bitmap(w * 5, h * 5, PixelFormat.Format32bppPArgb))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    using (Graphics g = Graphics.FromImage(mid))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(src, new Rectangle(0, 0, mid.Width, mid.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    }
                    using (Graphics g = Graphics.FromImage(desk))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(mid, new Rectangle(0, 0, w, h), 0, 0, mid.Width, mid.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            catch { using (Graphics g = Graphics.FromImage(desk)) g.Clear(Color.FromArgb(44, 48, 66)); }
            finally { if (src != null) src.Dispose(); }
        }

        // Gives a window its glass, and keeps it right as the window moves. extra may shade parts of it.
        public static void Dress(Form f, Action<Graphics, Size> extra)
        {
            if (desk == null) Capture(Screen.FromPoint(Cursor.Position).Bounds, false);
            extras[f] = extra;
            Build(f);
            f.Move += delegate { Build(f); f.Invalidate(true); };
            f.ClientSizeChanged += delegate { Build(f); f.Invalidate(true); };
            f.FormClosed += delegate
            {
                Bitmap b;
                if (skins.TryGetValue(f, out b)) { b.Dispose(); skins.Remove(f); }
                extras.Remove(f);
            };
        }

        static void Build(Form f)
        {
            Size cs = f.ClientSize;
            if (cs.Width < 1 || cs.Height < 1 || desk == null) return;
            Bitmap old;
            skins.TryGetValue(f, out old);
            Bitmap b = old != null && old.Size == cs ? old : new Bitmap(cs.Width, cs.Height, PixelFormat.Format32bppPArgb);
            Point at = f.IsHandleCreated && f.Visible ? f.PointToScreen(Point.Empty) : f.Location;
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
                float kx = desk.Width / (float)deskArea.Width, ky = desk.Height / (float)deskArea.Height;
                g.DrawImage(desk, new Rectangle(0, 0, cs.Width, cs.Height), (at.X - deskArea.X) * kx, (at.Y - deskArea.Y) * ky, cs.Width * kx, cs.Height * ky, GraphicsUnit.Pixel, ia);
                using (SolidBrush tint = new SolidBrush(Color.FromArgb(176, 14, 15, 20))) g.FillRectangle(tint, 0, 0, cs.Width, cs.Height);
                // A soft sheen from the top, as on the menu's own glass.
                using (LinearGradientBrush sheen = new LinearGradientBrush(new Rectangle(0, -1, cs.Width, cs.Height / 2 + 2), Color.FromArgb(30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(sheen, 0, 0, cs.Width, cs.Height / 2);
                Action<Graphics, Size> extra;
                if (extras.TryGetValue(f, out extra) && extra != null) extra(g, cs);
            }
            if (b != old) { if (old != null) old.Dispose(); skins[f] = b; }
        }

        // Paints the part of the window's glass that lies behind a piece of it.
        public static void Back(Graphics g, Control c)
        {
            int x = 0, y = 0;
            Control k = c;
            while (k != null && !(k is Form)) { x += k.Left; y += k.Top; k = k.Parent; }
            Bitmap b;
            if (k == null || !skins.TryGetValue((Form)k, out b)) { g.Clear(c.BackColor); return; }
            CompositingMode was = g.CompositingMode;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(b, new Rectangle(-x, -y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
            g.CompositingMode = was;
        }
    }

    // What every piece of the window has in common: it paints itself, and knows when the pointer is on it.
    class Piece : Control
    {
        protected readonly float u;   // one unit: a pixel at 100% scaling
        protected bool hot;

        public Piece(float u)
        {
            this.u = u;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Ui.Bg;
        }

        protected bool KeyFocus { get { return Focused && ShowFocusCues; } }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    sealed class Slider : Piece
    {
        public double Min, Max = 1, Step = 0.01, Value;
        public event EventHandler Changed;
        bool drag;

        public Slider(float u) : base(u) { TabStop = true; Height = (int)(30 * u); }

        // The track stops short of the control's edges so the knob and its focus ring have room.
        public int Bleed { get { return (int)(13 * u); } }

        double Clamp(double v) { return Math.Max(Min, Math.Min(Max, v)); }
        public void Put(double v) { Value = Clamp(v); Invalidate(); }
        public void Set(double v)
        {
            v = Clamp(Math.Round(v / Step) * Step);
            if (Math.Abs(v - Value) < 1e-9) return;
            Value = v; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }
        void FromX(int x) { Set(Min + Math.Max(0.0, Math.Min(1.0, (x - Bleed) / (double)Math.Max(1, Width - 2 * Bleed))) * (Max - Min)); }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); drag = true; FromX(e.X); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) FromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; Invalidate(); base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys k) { Keys c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || c == Keys.Home || c == Keys.End || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            double d = Math.Max(Step, (Max - Min) / 40);
            if (e.KeyCode == Keys.Left) Set(Value - d);
            else if (e.KeyCode == Keys.Right) Set(Value + d);
            else if (e.KeyCode == Keys.Home) Set(Min);
            else if (e.KeyCode == Keys.End) Set(Max);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            float y = Height / 2f, x0 = Bleed, x1 = Width - Bleed, th = 4 * u;
            float xt = x0 + (x1 - x0) * (float)((Value - Min) / Math.Max(1e-9, Max - Min));
            Ui.Fill(g, new RectangleF(x0, y - th / 2, x1 - x0, th), th / 2, Ui.Track);
            if (xt - x0 > 1) Ui.Fill(g, new RectangleF(x0, y - th / 2, xt - x0, th), th / 2, Ui.Accent);
            float r = 10 * u, dot = (drag ? 4.6f : hot ? 6.4f : 5.2f) * u;
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
            using (LinearGradientBrush knob = new LinearGradientBrush(new RectangleF(xt - r, y - r - 1, 2 * r, 2 * r + 2), Color.FromArgb(235, 255, 255, 255), Color.FromArgb(150, 225, 230, 240), 90f))
            using (SolidBrush centre = new SolidBrush(Ui.Accent))
            {
                g.FillEllipse(shade, xt - r, y - r + 1.5f * u, 2 * r, 2 * r);
                g.FillEllipse(knob, xt - r, y - r, 2 * r, 2 * r);
                Ui.Rim(g, new RectangleF(xt - r, y - r, 2 * r, 2 * r), r, Math.Max(1f, 1.2f * u));
                g.FillEllipse(centre, xt - dot, y - dot, 2 * dot, 2 * dot);
            }
            if (KeyFocus) using (Pen ring = new Pen(Ui.Text, 1.6f * u)) g.DrawEllipse(ring, xt - r - 2.4f * u, y - r - 2.4f * u, 2 * r + 4.8f * u, 2 * r + 4.8f * u);
        }
    }

    sealed class Switch : Piece
    {
        public bool On;
        public event EventHandler Changed;

        public Switch(float u) : base(u) { TabStop = true; Size = new Size((int)(48 * u), (int)(28 * u)); }

        public void Put(bool on) { On = on; Invalidate(); }
        void Flip() { On = !On; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); Flip(); } base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Flip(); base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            RectangleF pill = new RectangleF(4 * u, 4 * u, 40 * u, 20 * u);
            float r = (hot ? 7f : 6f) * u, cy = pill.Y + pill.Height / 2;
            if (On)
            {
                Ui.Fill(g, pill, 10 * u, Ui.Accent);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(20, 20, 22))) g.FillEllipse(b, pill.Right - 10 * u - r, cy - r, 2 * r, 2 * r);
            }
            else
            {
                Ui.Fill(g, pill, 10 * u, hot ? Ui.Raised : Ui.Sunk);
                Ui.Rim(g, pill, 10 * u, Math.Max(1f, 1.1f * u));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(206, 206, 212))) g.FillEllipse(b, pill.X + 10 * u - r, cy - r, 2 * r, 2 * r);
            }
            if (KeyFocus) { pill.Inflate(2.6f * u, 2.6f * u); Ui.Outline(g, pill, 12.6f * u, Ui.Text, 1.6f * u); }
        }
    }

    // A row of choices where exactly one is picked.
    sealed class Choice : Piece
    {
        public string[] Options = new string[0];
        public int Index;
        public event EventHandler Changed;
        readonly Font font;
        int hotIndex = -1;

        public Choice(float u, Font font) : base(u) { this.font = font; TabStop = true; Height = (int)(36 * u); }

        int At(int x) { return Options.Length == 0 ? -1 : Math.Max(0, Math.Min(Options.Length - 1, x * Options.Length / Math.Max(1, Width))); }
        public void Put(int i) { Index = i; Invalidate(); }
        public void Pick(int i)
        {
            if (i < 0 || i >= Options.Length || i == Index) return;
            Index = i; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }
        protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.X); if (i != hotIndex) { hotIndex = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hotIndex = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); Pick(At(e.X)); } base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { Keys c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Pick(Index - 1);
            else if (e.KeyCode == Keys.Right) Pick(Index + 1);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            RectangleF all = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float cap = all.Height / 2;
            Ui.Fill(g, all, cap, Ui.Sunk);
            Ui.Outline(g, all, cap, Ui.Line, Math.Max(1f, u));
            int n = Options.Length;
            if (n > 0)
            {
                float w = all.Width / n, inset = 3 * u;
                using (StringFormat fmt = new StringFormat())
                using (SolidBrush on = new SolidBrush(Ui.Text))
                using (SolidBrush off = new SolidBrush(Ui.Dim))
                {
                    fmt.Alignment = StringAlignment.Center; fmt.LineAlignment = StringAlignment.Center;
                    fmt.FormatFlags = StringFormatFlags.NoWrap; fmt.Trimming = StringTrimming.EllipsisCharacter;
                    for (int i = 0; i < n; i++)
                    {
                        RectangleF seg = new RectangleF(all.X + i * w + inset, all.Y + inset, w - 2 * inset, all.Height - 2 * inset);
                        if (i == Index) { Ui.Fill(g, seg, seg.Height / 2, Ui.RaisedHot); Ui.Rim(g, seg, seg.Height / 2, Math.Max(1f, 1.1f * u)); }
                        else if (i == hotIndex) Ui.Fill(g, seg, seg.Height / 2, Ui.Hover);
                        g.DrawString(Options[i], font, i == Index || i == hotIndex ? on : off, seg, fmt);
                    }
                }
            }
            if (KeyFocus) Ui.Outline(g, all, all.Height / 2, Ui.Text, 1.6f * u);
        }
    }

    // The column on the left: the name at the top, then the pages.
    sealed class Nav : Piece
    {
        public string[] Items = new string[0];
        public int Index;
        public event EventHandler Changed;
        readonly Font font, nameFont;
        int hotIndex = -1;

        public Nav(float u, Font font, Font nameFont) : base(u) { this.font = font; this.nameFont = nameFont; TabStop = true; BackColor = Ui.Side; }

        float First { get { return 78 * u; } }
        float RowH { get { return 40 * u; } }
        int At(int y) { int i = (int)Math.Floor((y - First) / RowH); return i >= 0 && i < Items.Length ? i : -1; }
        public void Pick(int i)
        {
            if (i < 0 || i >= Items.Length || i == Index) return;
            Index = i; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }
        protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Y); if (i != hotIndex) { hotIndex = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hotIndex = -1; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); Pick(At(e.Y)); } base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { Keys c = k & Keys.KeyCode; return c == Keys.Up || c == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) Pick(Index - 1);
            else if (e.KeyCode == Keys.Down) Pick(Index + 1);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            int mark = (int)(24 * u);
            using (Bitmap m = App.DrawMark(mark, Ui.Text)) g.DrawImageUnscaled(m, (int)(20 * u), (int)(26 * u));
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (StringFormat fmt = new StringFormat())
            {
                fmt.LineAlignment = StringAlignment.Center; fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString("RadialBar", nameFont, text, new RectangleF(52 * u, 26 * u, Width - 60 * u, mark), fmt);
                for (int i = 0; i < Items.Length; i++)
                {
                    RectangleF row = new RectangleF(10 * u, First + i * RowH + 2 * u, Width - 20 * u, RowH - 4 * u);
                    if (i == Index)
                    {
                        Ui.Fill(g, row, row.Height / 2, Ui.Raised);
                        Ui.Rim(g, row, row.Height / 2, Math.Max(1f, 1.1f * u));
                        Ui.Fill(g, new RectangleF(row.X + 7 * u, row.Y + row.Height / 2 - 3 * u, 6 * u, 6 * u), 3 * u, Ui.Accent);
                    }
                    else if (i == hotIndex) Ui.Fill(g, row, row.Height / 2, Ui.Hover);
                    g.DrawString(Items[i], font, i == Index || i == hotIndex ? text : dim, new RectangleF(row.X + 20 * u, row.Y, row.Width - 24 * u, row.Height), fmt);
                }
            }
            if (KeyFocus && Index >= 0 && Index < Items.Length)
                Ui.Outline(g, new RectangleF(10 * u, First + Index * RowH + 2 * u, Width - 20 * u, RowH - 4 * u), (RowH - 4 * u) / 2, Ui.Text, 1.6f * u);
        }
    }

    sealed class PushButton : Piece
    {
        public event EventHandler Pressed;
        public bool Primary;   // the one button that does the main thing: filled with the accent colour
        readonly Font font;
        bool down;

        public PushButton(float u, Font font, string text) : base(u) { this.font = font; Text = text; TabStop = true; Height = (int)(34 * u); }

        void Fire() { if (Pressed != null) Pressed(this, EventArgs.Empty); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool fire = down && ClientRectangle.Contains(e.Location);
            down = false; Invalidate();
            if (fire) Fire();
            base.OnMouseUp(e);
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Fire(); base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float cap = r.Height / 2;
            if (Primary)
            {
                Color a = Ui.Accent;
                Ui.Fill(g, r, cap, down ? Color.FromArgb(a.R * 3 / 4, a.G * 3 / 4, a.B * 3 / 4) : a);
                if (hot && !down) Ui.Fill(g, r, cap, Color.FromArgb(34, 255, 255, 255));
            }
            else Ui.Fill(g, r, cap, down ? Ui.Sunk : hot ? Ui.RaisedHot : Ui.Raised);
            Ui.Rim(g, r, cap, Math.Max(1f, 1.1f * u));
            using (StringFormat fmt = new StringFormat())
            using (SolidBrush b = new SolidBrush(Primary ? Color.FromArgb(12, 14, 20) : Ui.Text))
            {
                fmt.Alignment = StringAlignment.Center; fmt.LineAlignment = StringAlignment.Center; fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(Text, font, b, r, fmt);
            }
            if (KeyFocus) Ui.Outline(g, r, cap, Ui.Text, 1.6f * u);
        }
    }

    // A box to type in.
    sealed class Field : Piece
    {
        public readonly TextBox Box = new TextBox();

        public Field(float u, Font font) : base(u)
        {
            SetStyle(ControlStyles.Selectable, false);
            Height = (int)(36 * u);
            Box.BorderStyle = BorderStyle.None; Box.BackColor = Ui.Well; Box.ForeColor = Ui.Text; Box.Font = font;
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Controls.Add(Box);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int h = Box.PreferredHeight;
            Box.SetBounds((int)(12 * u), (Height - h) / 2, Math.Max(10, Width - (int)(24 * u)), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Ui.Fill(g, r, 10 * u, Ui.Well);
            if (Box.Focused) Ui.Outline(g, r, 10 * u, Ui.Accent, Math.Max(1f, 1.2f * u));
            else Ui.Rim(g, r, 10 * u, Math.Max(1f, 1.1f * u));
        }
    }

    // One page of settings: a heading, then rows. Each row is a name, an optional line of explanation,
    // and its control, either underneath (sliders, choices) or at the right end (switches, buttons).
    sealed class Page : Piece
    {
        sealed class Row { public string Title, Desc; public Control C; public Func<string> Value; public int Y; public bool Side; }

        readonly List<Row> rows = new List<Row>();
        readonly string heading, lead;
        readonly Font hFont, tFont, dFont;
        readonly int pad;
        int y;

        public Page(float u, string heading, string lead, Font hFont, Font tFont, Font dFont, int width, int height) : base(u)
        {
            SetStyle(ControlStyles.Selectable, false);
            this.heading = heading; this.lead = lead; this.hFont = hFont; this.tFont = tFont; this.dFont = dFont;
            Size = new Size(width, height);
            pad = (int)(32 * u);
            y = (int)((lead == null ? 76 : 100) * u);
        }

        public void Add(string title, string desc, Control c, Func<string> value, int bleed)
        {
            Row r = new Row(); r.Title = title; r.Desc = desc; r.C = c; r.Value = value; r.Y = y;
            int top = y + (int)((desc == null ? 36 : 56) * u);
            c.SetBounds(pad - bleed, top, Width - 2 * pad + 2 * bleed, c.Height);
            y = top + c.Height + (int)((bleed > 0 ? 6 : 14) * u);
            rows.Add(r); Controls.Add(c);
        }

        public void AddSide(string title, string desc, Control c)
        {
            Row r = new Row(); r.Title = title; r.Desc = desc; r.C = c; r.Y = y; r.Side = true;
            int h = (int)((desc == null ? 52 : 68) * u);
            c.Location = new Point(Width - pad - c.Width, y + (h - c.Height) / 2);
            y += h;
            rows.Add(r); Controls.Add(c);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (Pen line = new Pen(Ui.Line, 1f))
            using (StringFormat far = new StringFormat())
            using (StringFormat wrap = new StringFormat())
            {
                far.Alignment = StringAlignment.Far; far.FormatFlags = StringFormatFlags.NoWrap;
                wrap.Trimming = StringTrimming.EllipsisWord;
                g.DrawString(heading, hFont, text, pad - 2 * u, 24 * u);
                if (lead != null) g.DrawString(lead, dFont, dim, new RectangleF(pad, 62 * u, Width - 2 * pad, 34 * u), wrap);
                for (int i = 0; i < rows.Count; i++)
                {
                    Row r = rows[i];
                    if (i > 0) { g.PixelOffsetMode = PixelOffsetMode.None; g.DrawLine(line, pad, r.Y, Width - pad, r.Y); g.PixelOffsetMode = PixelOffsetMode.Half; }
                    float room = r.Side ? Width - 2 * pad - r.C.Width - 20 * u : Width - 2 * pad;
                    g.DrawString(r.Title, tFont, text, new RectangleF(pad, r.Y + 12 * u, room, 22 * u), wrap);
                    if (r.Value != null) g.DrawString(r.Value(), tFont, dim, new RectangleF(pad, r.Y + 12 * u, Width - 2 * pad, 22 * u), far);
                    if (r.Desc != null) g.DrawString(r.Desc, dFont, dim, new RectangleF(pad, r.Y + 34 * u, room, (r.Side ? 34 : 18) * u), wrap);
                }
            }
        }
    }

    // The right-hand column: the live preview and the line under it.
    sealed class Stage : Piece
    {
        public Bitmap Back, Frame;
        public Rectangle Box;
        public float Alpha = 1f, Zoom = 1f;
        public string Caption = "";
        public Font HeadFont, CapFont;
        public bool Dragging;        // while true the pointer is followed even outside the preview
        public event Action<float, float, bool> Pointer;   // how far the pointer is from the middle of the preview, and whether it is on it
        public event Action<float, float> Press, Twice;    // a press and a double press, measured the same way
        public event Action Release;
        public Action<Graphics, float, float, float> Over; // draws on top of the menu: the middle of the preview, and its zoom

        public Stage(float u) : base(u) { SetStyle(ControlStyles.Selectable, false); BackColor = Ui.Side; }

        void Tell(Point p)
        {
            if (Pointer == null) return;
            bool inside = Dragging || Box.Contains(p);
            Pointer(inside ? p.X - (Box.X + Box.Width / 2f) : 0, inside ? p.Y - (Box.Y + Box.Height / 2f) : 0, inside);
        }
        protected override void OnMouseMove(MouseEventArgs e) { Tell(e.Location); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { if (Pointer != null && !Dragging) Pointer(0, 0, false); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Box.Contains(e.Location))
            {
                float dx = e.X - (Box.X + Box.Width / 2f), dy = e.Y - (Box.Y + Box.Height / 2f);
                if (e.Clicks >= 2) { if (Twice != null) Twice(dx, dy); }
                else if (Press != null) Press(dx, dy);
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { if (Release != null) Release(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Glass.Back(g, this);
            Ui.Smooth(g);
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (StringFormat centre = new StringFormat())
            {
                centre.Alignment = StringAlignment.Center;
                g.DrawString("Preview", HeadFont, dim, Box.X - 2 * u, Box.Y - 30 * u);
                g.DrawString(Caption, CapFont, dim, new RectangleF(Box.X - 8 * u, Box.Bottom + 14 * u, Box.Width + 16 * u, 76 * u), centre);
            }
            RectangleF box = Box;
            using (GraphicsPath clip = Ui.Round(box, 22 * u))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip, CombineMode.Intersect);
                if (Back != null) g.DrawImageUnscaled(Back, Box.X, Box.Y);
                if (Frame != null)
                {
                    float w = Box.Width * Zoom, x = Box.X + (Box.Width - w) / 2, y = Box.Y + (Box.Height - w) / 2;
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ColorMatrix cm = new ColorMatrix(); cm.Matrix33 = Alpha;
                        ia.SetColorMatrix(cm);
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        PointF[] dest = new PointF[] { new PointF(x, y), new PointF(x + w, y), new PointF(x, y + w) };
                        g.DrawImage(Frame, dest, new RectangleF(0, 0, Frame.Width, Frame.Height), GraphicsUnit.Pixel, ia);
                    }
                }
                if (Over != null) Over(g, Box.X + Box.Width / 2f, Box.Y + Box.Height / 2f, Zoom);
                g.Restore(st);
            }
            Ui.Rim(g, box, 22 * u, Math.Max(1f, 1.3f * u));
        }
    }

    sealed class SettingsForm : Form
    {
        readonly App app;
        readonly string menuPath;
        readonly Config w;          // the settings as shown in this window
        readonly float u;
        readonly Font hFont, tFont, dFont, nFont, nameFont;
        readonly Nav nav;
        readonly Stage stage;
        readonly PushButton reset;
        readonly List<Control> pages = new List<Control>();
        readonly MenuEditor editor;
        List<Item> seenAppItems;    // the app's own list of items when it was last looked at
        int wantI = -1, wantJ = -1, wantOutsBefore; bool wantOutputs;   // where the Menu page wants the preview to rest
        int dragKind, dragFirst, dragCount; float dragAngle, dragStart;   // a drag on the preview: 1 and 2 the dots, 3 the group, 4 an item on the ring
        readonly List<Action> refreshers = new List<Action>();   // each puts one control back in line with w
        readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer glassTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        const string Hint = "Move the pointer over it to try it.\nClick it for a different background.";
        const string EditHint = "Click a pill to edit it.\nDrag its dots to resize it. Drag the pill to turn its group.\nPress + to add one. Drag ring items to reorder them.";
        const int MenuPage = 3;
        public static float ForceScale;   // only for drawing the window to a picture at a chosen scale
        public static int ShotItem = -1, ShotOption = -1;   // and which item the Menu page has picked in that picture


        // the preview
        GlassSession gs;
        Anim anim;
        Bitmap back, frame;
        Graphics frameG;
        float ps;                   // the scale the preview is drawn at
        int pn, backKind, hover = -1, sub = -1, restHover = -1, restSub = -1, quiet;
        float pointerX, pointerY, restX, restY;
        bool pointerIn, loading;
        long lastTick;

        public SettingsForm(App app, string menuPath)
        {
            this.app = app; this.menuPath = menuPath;
            w = (app != null ? app.Current : Config.Load(menuPath)).Clone();

            Native.POINT cur; Native.GetCursorPos(out cur);
            IntPtr mon = Native.MonitorFromPoint(cur, 2);
            uint dpiX = 96, dpiY = 96;
            try { Native.GetDpiForMonitor(mon, 0, out dpiX, out dpiY); } catch { }
            u = ForceScale > 0 ? ForceScale : Math.Max(1f, dpiX / 96f);

            hFont = Renderer.MakeFont("Segoe UI Semibold", 22 * u, "Segoe UI");
            tFont = Renderer.MakeFont("Segoe UI", 14 * u, null);
            dFont = Renderer.MakeFont("Segoe UI", 12.5f * u, null);
            nFont = Renderer.MakeFont("Segoe UI", 14 * u, null);
            nameFont = Renderer.MakeFont("Segoe UI Semibold", 16 * u, "Segoe UI");

            Text = "RadialBar Settings";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Ui.Bg;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            int navW = (int)(188 * u), pageW = (int)(452 * u), stageW = (int)(400 * u), height = (int)(650 * u);
            IntPtr made = Handle;   // the window exists from here on, so the size asked for next is the size it really gets
            ClientSize = new Size(navW + pageW + stageW, height);
            height = ClientSize.Height;
            StartPosition = FormStartPosition.Manual;
            Native.MONITORINFO mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            if (Native.GetMonitorInfo(mon, ref mi))
                Location = new Point(mi.rcWork.L + Math.Max(0, (mi.rcWork.R - mi.rcWork.L - Width) / 2), mi.rcWork.T + Math.Max(0, (mi.rcWork.B - mi.rcWork.T - Height) / 2));

            Glass.Capture(Screen.FromPoint(Cursor.Position).Bounds, app != null);
            nav = new Nav(u, nFont, nameFont);
            nav.Items = new string[] { "Look", "Feel", "Buttons", "Menu", "Apps" };
            nav.SetBounds(0, 0, navW, height);
            nav.Changed += delegate { ShowPage(); };
            Controls.Add(nav);

            loading = true;
            pages.Add(LookPage(pageW, height));
            pages.Add(FeelPage(pageW, height));
            pages.Add(ButtonsPage(pageW, height));
            editor = new MenuEditor(menuPath, u, hFont, tFont, dFont, pageW, height, MenuSaved, PreviewAt, Say);
            pages.Add(editor.Page);
            pages.Add(AppsPage(pageW, height));
            foreach (Control p in pages) { p.Location = new Point(navW, 0); Controls.Add(p); }
            seenAppItems = app != null ? app.Current.Items : null;
            loading = false;

            reset = new PushButton(u, dFont, "Reset to defaults");
            reset.BackColor = Ui.Side;
            reset.SetBounds((int)(14 * u), height - (int)(52 * u), navW - (int)(28 * u), (int)(34 * u));
            reset.Pressed += delegate { Reset(); };
            nav.Controls.Add(reset);

            stage = new Stage(u);
            stage.HeadFont = dFont; stage.CapFont = dFont; stage.Caption = Hint;
            stage.SetBounds(navW + pageW, 0, stageW, height);
            ps = (stageW - 32 * u) / (2 * (Renderer.RO1 + Renderer.PAD));
            pn = Renderer.SizeFor(ps);
            stage.Box = new Rectangle((stageW - pn) / 2, (int)(64 * u), pn, pn);
            stage.Pointer += delegate(float dx, float dy, bool inside)
            {
                pointerX = dx / Math.Max(0.1f, stage.Zoom); pointerY = dy / Math.Max(0.1f, stage.Zoom); pointerIn = inside;
                if (nav.Index == MenuPage && inside) PreviewDrag(pointerX, pointerY);
                quiet = 0; animTimer.Start();
            };
            stage.Press += delegate(float dx, float dy)
            {
                if (nav.Index == MenuPage) PreviewPress(dx / Math.Max(0.1f, stage.Zoom), dy / Math.Max(0.1f, stage.Zoom));
                else { backKind = (backKind + 1) % 3; MakeBackdrop(); RebuildGlass(); }
            };
            stage.Twice += delegate { if (nav.Index == MenuPage) editor.FocusName(); };
            stage.Release += delegate { PreviewRelease(); };
            stage.Over = DrawMarks;
            Controls.Add(stage);

            saveTimer.Interval = 400; saveTimer.Tick += delegate { Save(); };
            glassTimer.Interval = 30; glassTimer.Tick += delegate { RebuildGlass(); };
            animTimer.Interval = 15; animTimer.Tick += delegate { Advance(-1f); };

            Glass.Dress(this, Shade);
            ShowPage();
            if (w.UsesVolume) AudioSwitch.RefreshVolume();
            if (w.UsesMedia) Media.Refresh();
            frame = new Bitmap(pn, pn, PixelFormat.Format32bppPArgb);
            frameG = Graphics.FromImage(frame);
            MakeBackdrop();
            RebuildGlass();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { Glass.Back(e.Graphics, this); }

        // The two side columns sit a little deeper in the glass than the page between them.
        void Shade(Graphics g, Size cs)
        {
            if (stage == null) return;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(64, 0, 0, 0)))
            {
                g.FillRectangle(b, 0, 0, nav.Width, cs.Height);
                g.FillRectangle(b, stage.Left, 0, cs.Width - stage.Left, cs.Height);
            }
            using (Pen p = new Pen(Color.FromArgb(24, 255, 255, 255), 1f))
            {
                g.DrawLine(p, nav.Width - 1, 0, nav.Width - 1, cs.Height);
                g.DrawLine(p, stage.Left, 0, stage.Left, cs.Height);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }   // a dark title bar, to match
        }

        // Windows can hand the window a slightly different height than was asked for; everything follows it.
        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            if (stage == null) return;
            int h = ClientSize.Height;
            nav.Height = h; stage.Height = h;
            foreach (Control p in pages) p.Height = h;
            reset.Top = h - (int)(52 * u);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (saveTimer.Enabled) Save();
            editor.Close();
            saveTimer.Dispose(); glassTimer.Dispose(); animTimer.Dispose();
            if (gs != null) { gs.Dispose(); gs = null; }
            if (frameG != null) frameG.Dispose();
            if (frame != null) frame.Dispose();
            if (back != null) back.Dispose();
            hFont.Dispose(); tFont.Dispose(); dFont.Dispose(); nFont.Dispose(); nameFont.Dispose();
            base.OnFormClosed(e);
        }

        void ShowPage()
        {
            for (int i = 0; i < pages.Count; i++) pages[i].Visible = i == nav.Index;
            if (stage == null) return;
            // On the Menu page the preview rests on the item being edited; elsewhere it picks its own.
            if (nav.Index == MenuPage) editor.Shown(); else PreviewAt(-1, -1, 0, false);
            stage.Caption = NowHint(); stage.Invalidate();
        }

        string NowHint() { return nav.Index == MenuPage ? EditHint : Hint; }

        // ------------------------------------------------------------ the Menu page's side of the preview
        void Say(string text) { if (stage != null) { stage.Caption = text; stage.Invalidate(); } }

        static bool SameShape(List<Item> a, List<Item> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i].Outer.Count != b[i].Outer.Count) return false;
            return true;
        }

        // menu.json was just written by the Menu page: read it the way the app does and show it.
        void MenuSaved()
        {
            try
            {
                Config fresh = Config.Load(menuPath);
                if (!SameShape(w.Items, fresh.Items)) anim = null;
                w.Items = fresh.Items; w.UsesVolume = fresh.UsesVolume; w.UsesMedia = fresh.UsesMedia;
            }
            catch (Exception ex) { Say("The menu could not be read back: " + ex.Message); return; }
            if (stage != null) { if (stage.Caption != NowHint()) { stage.Caption = NowHint(); stage.Invalidate(); } RebuildGlass(); }
        }

        void PreviewAt(int i, int j, int outsBefore, bool outputs)
        {
            wantI = i; wantJ = j; wantOutsBefore = outsBefore; wantOutputs = outputs;
            if (gs == null || anim == null) return;
            PlaceRest();
            quiet = 0; animTimer.Start();
        }

        // Where the pointer "is" while the real one is elsewhere: on the item the Menu page names, or else on the
        // first outer option there is, so the selection and the outer ring are both on show.
        void PlaceRest()
        {
            restHover = -1; restSub = -1; restX = 0; restY = 0;
            int n = w.Items.Count, i = wantI, j = -1;
            if (i >= 0 && i < n)
            {
                Item it = w.Items[i];
                if (wantJ >= 0 || wantOutputs)
                {
                    int outs = 0, first = -1;
                    for (int k = 0; k < it.Outer.Count; k++) if (it.Outer[k].OutputId != null) { if (first < 0) first = k; outs++; }
                    j = wantOutputs ? first : wantJ + wantOutsBefore * outs;
                    if (j >= it.Outer.Count) j = -1;
                }
            }
            else
            {
                i = -1;
                for (int k = 0; k < n && i < 0; k++) if (w.Items[k].Outer.Count > 0) { i = k; j = 0; }
                if (i < 0 && n > 0) i = 0;
            }
            if (i < 0) return;
            restHover = i; restSub = j;
            if (j >= 0)
            {
                float a0, a1;
                Renderer.Span(w, i, j, out a0, out a1);
                double a = (a0 + a1) / 2 * Math.PI / 180;
                float r = (Renderer.RO0 + Renderer.RO1) / 2 * ps;
                restX = (float)Math.Cos(a) * r; restY = (float)Math.Sin(a) * r;
            }
            else
            {
                double a = (-90 + i * 360.0 / n) * Math.PI / 180;
                float r = (Renderer.RI0 + Renderer.RI1) / 2 * ps;
                restX = (float)Math.Cos(a) * r; restY = (float)Math.Sin(a) * r;
            }
        }

        // ------------------------------------------------------------ the pages
        static string Pct(double v) { return ((int)Math.Round(v * 100)) + "%"; }

        void AddSlider(Page p, string title, string desc, double min, double max, double step, Func<double> get, Action<double> set, Func<double, string> show, bool glass)
        {
            Slider s = new Slider(u);
            s.Min = min; s.Max = max; s.Step = step; s.Put(get());
            p.Add(title, desc, s, delegate { return show(s.Value); }, s.Bleed);
            s.Changed += delegate { set(s.Value); p.Invalidate(); Touch(glass); };
            refreshers.Add(delegate { s.Put(get()); p.Invalidate(); });
        }

        void AddSwitch(Page p, string title, string desc, Func<bool> get, Action<bool> set)
        {
            Switch s = new Switch(u);
            s.Put(get());
            p.AddSide(title, desc, s);
            s.Changed += delegate { set(s.On); Touch(false); };
            refreshers.Add(delegate { s.Put(get()); });
        }

        Page LookPage(int width, int height)
        {
            Page p = new Page(u, "Look", null, hFont, tFont, dFont, width, height);
            AddSlider(p, "Size", null, 0.6, 2.0, 0.05, () => w.Scale, v => w.Scale = v, Pct, false);
            AddSlider(p, "Blur", "How soft the screen behind looks through the glass.", 0, 1, 0.02, () => w.Blur, v => w.Blur = v, Pct, true);
            AddSlider(p, "Tint", "How much the glass darkens what is behind it.", 0, 1, 0.02, () => w.Tint, v => w.Tint = v, Pct, true);
            AddSlider(p, "Edge bend", "How strongly the edges bend the picture, like thick glass.", 0, 1, 0.02, () => w.Bend, v => w.Bend = v, Pct, true);
            AddSlider(p, "Light", "Shine on the edges and the glow under the pointer.", 0, 1, 0.02, () => w.Light, v => w.Light = v, Pct, true);
            AddSlider(p, "Opacity", null, 0.3, 1, 0.02, () => w.Opacity, v => w.Opacity = v, Pct, false);
            return p;
        }

        Page FeelPage(int width, int height)
        {
            Page p = new Page(u, "Feel", null, hFont, tFont, dFont, width, height);
            AddSlider(p, "Liquid reaction", "How much the glass gives and wobbles under the pointer.", 0, 1, 0.02, () => w.Liquid, v => w.Liquid = v, Pct, false);
            AddSlider(p, "Animation speed", null, 0.5, 2.0, 0.05, () => w.Speed, v => w.Speed = v, Pct, false);
            AddSlider(p, "Hold before opening", "How long to hold the button still before the menu opens.", 0, 400, 10, () => w.HoldMs, v => w.HoldMs = (int)Math.Round(v), v => ((int)Math.Round(v)) + " ms", false);
            AddSwitch(p, "Open on move", "Moving right after you press opens the menu at once.", () => w.Instant, v => w.Instant = v);
            AddSwitch(p, "Sounds", null, () => w.Sounds, v => w.Sounds = v);
            AddSlider(p, "Sound volume", null, 0, 1, 0.02, () => w.Volume, v => w.Volume = v, Pct, false);
            return p;
        }

        Page ButtonsPage(int width, int height)
        {
            Page p = new Page(u, "Buttons", "A quick click of the menu button still works as an ordinary click.", hFont, tFont, dFont, width, height);
            Choice open = new Choice(u, dFont);
            open.Options = new string[] { "Middle", "Back", "Forward" };
            Choice toggle = new Choice(u, dFont);
            toggle.Options = new string[] { "Same", "Middle", "Back", "Forward", "Never" };
            Choice clicks = new Choice(u, dFont);
            clicks.Options = new string[] { "Double-click", "Triple-click" };
            Action show = delegate
            {
                open.Put(w.Trigger - 1);
                toggle.Put(w.ToggleButton < 0 ? 4 : w.ToggleButton);
                clicks.Put(w.ToggleClicks == 2 ? 0 : 1);
            };
            show();
            p.Add("Open the menu with", "Back and Forward are the side buttons.", open, null, 0);
            p.Add("Turn RadialBar on and off with", "Quick clicks switch it off, and back on again.", toggle, null, 0);
            p.Add("How many quick clicks", null, clicks, null, 0);
            open.Changed += delegate { w.Trigger = open.Index + 1; if (w.ToggleButton == w.Trigger) w.ToggleButton = 0; show(); Touch(false); };
            toggle.Changed += delegate { w.ToggleButton = toggle.Index == 4 ? -1 : toggle.Index; if (w.ToggleButton == w.Trigger) w.ToggleButton = 0; show(); Touch(false); };
            clicks.Changed += delegate { w.ToggleClicks = clicks.Index == 0 ? 2 : 3; Touch(false); };
            refreshers.Add(show);
            return p;
        }

        Page AppsPage(int width, int height)
        {
            Page p = new Page(u, "Apps", null, hFont, tFont, dFont, width, height);
            Field apps = new Field(u, tFont);
            Action show = delegate
            {
                List<string> names = new List<string>(w.Exclude);
                names.Sort(StringComparer.OrdinalIgnoreCase);
                apps.Box.Text = string.Join(", ", names.ToArray());
            };
            show();
            p.Add("Stay off inside these apps", "Program names, separated by commas. Off only while one is in use.", apps, null, 0);
            apps.Box.TextChanged += delegate
            {
                if (loading) return;
                w.Exclude.Clear();
                foreach (string part in apps.Box.Text.Split(',', ';')) { string n = Config.NormApp(part); if (n.Length > 0) w.Exclude.Add(n); }
                Touch(false);
            };
            AddSlider(p, "Switched on inside one, it stays on for", null, 5, 120, 5, () => w.ReactivateMs / 1000.0, v => w.ReactivateMs = (int)Math.Round(v) * 1000, v => ((int)Math.Round(v)) + " s", false);
            if (app != null)
            {
                Switch start = new Switch(u);
                start.Put(app.StartupOn);
                p.AddSide("Start with Windows", null, start);
                start.Changed += delegate { app.FlipStartup(); start.Put(app.StartupOn); };
            }
            PushButton find = new PushButton(u, dFont, "Find apps");
            find.Width = (int)(110 * u);
            p.AddSide("Add apps from this PC", "Looks through the Start menu and any drives you choose.", find);
            find.Pressed += delegate { editor.Flush(); using (FinderForm f = new FinderForm(menuPath, u)) f.ShowDialog(this); editor.Load(); MenuSaved(); };
            PushButton edit = new PushButton(u, dFont, "Open file");
            edit.Width = (int)(110 * u);
            p.AddSide("The menu as a file", "The Menu page edits menu.json. You can also open it yourself.", edit);
            edit.Pressed += delegate { editor.Flush(); if (app != null) app.EditMenu(); };
            return p;
        }

        // ------------------------------------------------------------ editing on the preview itself
        static int Outs(Item it) { int n = 0; foreach (Item o in it.Outer) if (o.OutputId != null) n++; return n; }
        static float Deg(float dx, float dy) { return (float)(Math.Atan2(dy, dx) * 180 / Math.PI); }
        float MidOuter { get { return (Renderer.RO0 + Renderer.RO1) / 2 * ps; } }

        // The outer option being edited, as the angles of its two sides. The sound outputs count as one.
        bool SelSpan(out float a0, out float a1, out int first, out int count)
        {
            a0 = 0; a1 = 0; first = -1; count = 0;
            int i = restHover, j = restSub;
            if (nav.Index != MenuPage || i < 0 || i >= w.Items.Count || j < 0 || j >= w.Items[i].Outer.Count) return false;
            List<Item> o = w.Items[i].Outer;
            first = j; count = 1;
            if (o[j].OutputId != null)
            {
                while (first > 0 && o[first - 1].OutputId != null) first--;
                count = 0;
                while (first + count < o.Count && o[first + count].OutputId != null) count++;
            }
            float skip;
            Renderer.Span(w, i, first, out a0, out skip);
            Renderer.Span(w, i, first + count - 1, out skip, out a1);
            return true;
        }

        // Where the + sits: just past the end of the open group, or where a first option would go.
        bool PlusSpot(out float ang)
        {
            ang = 0;
            int i = restHover, n = w.Items.Count;
            if (nav.Index != MenuPage || i < 0 || i >= n || !editor.CanAddOption()) return false;
            Item it = w.Items[i];
            if (it.Outer.Count == 0) { ang = -90 + i * 360f / n + it.Shift; return true; }
            float a0, a1;
            Renderer.Span(w, i, it.Outer.Count - 1, out a0, out a1);
            ang = a1 + 11f;
            return true;
        }

        bool Near(float dx, float dy, float ang, float tol)
        {
            double a = ang * Math.PI / 180;
            float x = (float)Math.Cos(a) * MidOuter - dx, y = (float)Math.Sin(a) * MidOuter - dy;
            return x * x + y * y <= tol * tol;
        }

        void DrawMarks(Graphics g, float cx, float cy, float z)
        {
            if (nav.Index != MenuPage || gs == null) return;
            float r = MidOuter * z, a0, a1, pa;
            int first, count;
            if (SelSpan(out a0, out a1, out first, out count))
                foreach (float a in new float[] { a0, a1 })
                {
                    float x = cx + (float)Math.Cos(a * Math.PI / 180) * r, y = cy + (float)Math.Sin(a * Math.PI / 180) * r, k = 6.5f * u;
                    using (SolidBrush shade = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillEllipse(shade, x - k - u, y - k, 2 * k + 2 * u, 2 * k + 2.5f * u);
                    using (SolidBrush dot = new SolidBrush(Color.White)) g.FillEllipse(dot, x - k, y - k, 2 * k, 2 * k);
                    using (SolidBrush mid = new SolidBrush(Ui.Accent)) g.FillEllipse(mid, x - 2.6f * u, y - 2.6f * u, 5.2f * u, 5.2f * u);
                }
            if (PlusSpot(out pa))
            {
                float x = cx + (float)Math.Cos(pa * Math.PI / 180) * r, y = cy + (float)Math.Sin(pa * Math.PI / 180) * r, k = 11 * u, arm = 4.6f * u;
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(120, 20, 22, 28))) g.FillEllipse(fill, x - k, y - k, 2 * k, 2 * k);
                using (Pen ring = new Pen(Color.FromArgb(230, 255, 255, 255), 1.4f * u))
                {
                    g.DrawEllipse(ring, x - k, y - k, 2 * k, 2 * k);
                    ring.Width = 1.8f * u; ring.StartCap = LineCap.Round; ring.EndCap = LineCap.Round;
                    g.DrawLine(ring, x - arm, y, x + arm, y); g.DrawLine(ring, x, y - arm, x, y + arm);
                }
            }
        }

        // A press on the preview, measured from its middle in the preview's own pixels.
        internal void PreviewPress(float dx, float dy)
        {
            int n = w.Items.Count;
            float ang = Deg(dx, dy), dist = (float)Math.Sqrt(dx * dx + dy * dy), tol = 13 * u / Math.Max(0.1f, stage.Zoom);
            float pa, a0, a1;
            int first, count;
            if (PlusSpot(out pa) && Near(dx, dy, pa, tol)) { editor.AddOption(); editor.FocusName(); return; }
            if (SelSpan(out a0, out a1, out first, out count))
            {
                int side = Near(dx, dy, a1, tol) ? 2 : Near(dx, dy, a0, tol) ? 1 : 0;
                if (side != 0)
                {
                    dragKind = side; dragAngle = ang; dragStart = w.Items[restHover].Outer[first].Weight; dragFirst = first; dragCount = count;
                    stage.Dragging = true;
                    return;
                }
            }
            if (n == 0 || dist < Renderer.R0 * ps) return;
            if (dist > (Renderer.RI1 + 4) * ps)
            {
                // Out here only the group that is open can be picked: the others are not on show.
                int i = restHover;
                if (i < 0 || i >= n || w.Items[i].Outer.Count == 0) return;
                Item it = w.Items[i];
                if (Math.Abs(Renderer.Norm(ang - (-90 + i * 360f / n) - it.Shift)) > Renderer.Fan(w, i) / 2) return;
                int h = i, s = -1;
                Renderer.Hit(w, ps, dx, dy, ref h, ref s);
                if (h != i || s < 0) return;
                editor.PickShown(i, s, Outs(it));
                dragKind = 3; dragAngle = ang; dragStart = it.Shift;
            }
            else
            {
                int h = -1, s = -1;
                Renderer.Hit(w, ps, dx, dy, ref h, ref s);
                if (h < 0) return;
                editor.Select(h, -1);
                dragKind = 4;
            }
            stage.Dragging = true;
        }

        internal void PreviewDrag(float dx, float dy)
        {
            int i = restHover, n = w.Items.Count;
            float ang = Deg(dx, dy), dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dragKind == 0)
            {
                float tol = 13 * u / Math.Max(0.1f, stage.Zoom), pa, a0, a1;
                int first, count;
                bool dot = SelSpan(out a0, out a1, out first, out count) && (Near(dx, dy, a0, tol) || Near(dx, dy, a1, tol));
                Cursor want = dot ? Cursors.SizeAll : PlusSpot(out pa) && Near(dx, dy, pa, tol) ? Cursors.Hand : Cursors.Default;
                if (stage.Cursor != want) stage.Cursor = want;
                return;
            }
            if (i < 0 || i >= n) return;
            float turned = Renderer.Norm(ang - dragAngle);
            if (dragKind <= 2)
            {
                // The group stays centred on its item, so a side moves half as far as the option grows.
                List<Item> o = w.Items[i].Outer;
                if (dragFirst < 0 || dragFirst + dragCount > o.Count) return;
                double v = dragStart + (dragKind == 2 ? turned : -turned) / (Renderer.MINSUB / 2 * dragCount);
                v = Math.Round(Math.Max(0.6, Math.Min(3.0, v)) / 0.05) * 0.05;
                if (Math.Abs(v - o[dragFirst].Weight) < 0.001) return;
                for (int k = 0; k < dragCount; k++) o[dragFirst + k].Weight = (float)v;
                editor.SetSize(v);
                RebuildGlass();
            }
            else if (dragKind == 3)
            {
                float sh = (float)Math.Round(Math.Max(-90, Math.Min(90, dragStart + turned)));
                if (Math.Abs(sh) < 3) sh = 0;   // it settles back in the middle when it is nearly there
                if (sh == w.Items[i].Shift) return;
                w.Items[i].Shift = sh;
                editor.SetShift(sh);
                RebuildGlass();
            }
            else if (dist >= Renderer.R0 * ps && dist <= (Renderer.RI1 + 4) * ps)
            {
                int h = -1, s = -1;
                Renderer.Hit(w, ps, dx, dy, ref h, ref s);
                if (h >= 0 && h != i) { editor.MoveItemTo(h); editor.Flush(); }
            }
        }

        internal void PreviewRelease()
        {
            if (dragKind == 0) return;
            dragKind = 0; stage.Dragging = false;
            editor.Flush();
        }

        // A run-through of the editor and of editing on the preview, with no window on screen.
        internal string EditTest()
        {
            nav.Index = MenuPage; ShowPage();
            string log = editor.SelfTest();
            int i = -1;
            for (int k = 0; k < w.Items.Count && i < 0; k++) if (w.Items[k].Outer.Count >= 2) i = k;
            if (i >= 0)
            {
                float rr = MidOuter, a0, a1; int first, count;
                Func<float, float> cx = delegate(float a) { return (float)Math.Cos(a * Math.PI / 180) * rr; };
                Func<float, float> cy = delegate(float a) { return (float)Math.Sin(a * Math.PI / 180) * rr; };
                editor.Select(i, 0);
                if (SelSpan(out a0, out a1, out first, out count))
                {
                    float before = w.Items[i].Outer[first].Weight;
                    PreviewPress(cx(a1), cy(a1)); PreviewDrag(cx(a1 + 10), cy(a1 + 10)); PreviewRelease();
                    log += "preview: dragged the far dot of " + w.Items[i].Outer[first].Label + " 10 degrees: size " + before + " -> " + w.Items[i].Outer[first].Weight + "\r\n";
                    SelSpan(out a0, out a1, out first, out count);
                    float mid = (a0 + a1) / 2;
                    PreviewPress(cx(mid), cy(mid)); PreviewDrag(cx(mid + 20), cy(mid + 20)); PreviewRelease();
                    log += "preview: slid the group of " + w.Items[i].Label + " 20 degrees: shift " + w.Items[i].Shift + "\r\n";
                    Renderer.Span(w, i, 1, out a0, out a1);
                    PreviewPress(cx((a0 + a1) / 2), cy((a0 + a1) / 2)); PreviewRelease();
                    log += "preview: clicked the second option: now editing option " + restSub + " of item " + restHover + "\r\n";
                }
                float ri = (Renderer.RI0 + Renderer.RI1) / 2 * ps, step = 360f / w.Items.Count;
                string was = w.Items[0].Label;
                PreviewPress(0, -ri);
                PreviewDrag((float)Math.Cos((-90 + step) * Math.PI / 180) * ri, (float)Math.Sin((-90 + step) * Math.PI / 180) * ri);
                PreviewRelease();
                log += "preview: dragged " + was + " one place round the ring: order now " + w.Items[0].Label + ", " + w.Items[1].Label + "\r\n";
            }
            editor.Flush();
            Config c = Config.Load(menuPath);
            foreach (Item it in c.Items)
            {
                log += it.Label + (it.Shift != 0 ? " (turned " + it.Shift + ")" : "") + ":";
                foreach (Item o in it.Outer) log += " [" + o.Label + " " + o.Weight + "]";
                log += "\r\n";
            }
            return log;
        }

        // ------------------------------------------------------------ changes
        void Touch(bool glass)
        {
            if (loading) return;
            if (app != null) app.Apply(w);
            saveTimer.Stop(); saveTimer.Start();
            stage.Alpha = (float)w.Opacity; stage.Zoom = Zoom();
            if (glass) { glassTimer.Stop(); glassTimer.Start(); }
            quiet = 0; animTimer.Start();
            stage.Invalidate(stage.Box);
        }

        void Save()
        {
            saveTimer.Stop();
            try { Config.SaveSettings(menuPath, w); if (stage.Caption != NowHint()) { stage.Caption = NowHint(); stage.Invalidate(); } }
            catch (Exception ex) { stage.Caption = "These settings could not be saved: " + ex.Message; stage.Invalidate(); }
        }

        void Reset()
        {
            Config fresh = new Config();
            fresh.Exclude = new HashSet<string>(w.Exclude, StringComparer.OrdinalIgnoreCase);   // the list of apps is yours, not a default
            w.CopyTunablesFrom(fresh);
            loading = true;
            foreach (Action a in refreshers) a();
            loading = false;
            Touch(true);
        }

        // ------------------------------------------------------------ the preview
        // The menu in the preview grows and shrinks a little with Size, as a hint; it is not drawn to scale.
        float Zoom() { return 0.76f + 0.24f * (float)((Math.Max(0.6, Math.Min(2.0, w.Scale)) - 0.6) / 1.4); }

        void MakeBackdrop()
        {
            if (back != null) back.Dispose();
            back = Program.Backdrop(backKind, pn);
            stage.Back = back;
        }

        void RebuildGlass()
        {
            glassTimer.Stop();
            Config now = app != null ? app.Current : null;
            if (now != null && !ReferenceEquals(now.Items, seenAppItems))   // the app read menu.json again meanwhile
            {
                seenAppItems = now.Items;
                if (!SameShape(w.Items, now.Items)) anim = null;
                w.Items = now.Items;
            }
            if (gs != null) gs.Dispose();
            gs = new GlassSession(w, ps, back);
            if (anim == null)
            {
                anim = new Anim(w);
                hover = -1; sub = -1;
            }
            PlaceRest();
            stage.Frame = frame; stage.Alpha = (float)w.Opacity; stage.Zoom = Zoom();
            quiet = 0;
            Advance(0f);
            animTimer.Start();
        }

        // Moves the preview on by one frame. dt below zero means "however long it has been".
        void Advance(float dt)
        {
            if (gs == null || anim == null) return;
            long now = clock.ElapsedTicks;
            if (dt < 0) dt = Math.Min(0.05f, (float)((now - lastTick) / (double)Stopwatch.Frequency));
            lastTick = now;
            float dx = restX, dy = restY;
            if (pointerIn && nav.Index != MenuPage) { dx = pointerX; dy = pointerY; Renderer.Hit(w, ps, dx, dy, ref hover, ref sub); }   // on the Menu page it stays on what is being edited
            else { hover = restHover; sub = restSub; }
            anim.PointerDX = dx; anim.PointerDY = dy; anim.S = ps;
            anim.Vol = AudioSwitch.Level >= 0 ? AudioSwitch.Level : 0.45f;
            anim.HasPointer = hover >= 0;
            anim.PointerAngle = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
            bool settled = anim.Step(w, hover, sub, false, dt, false);
            gs.Draw(frameG, anim, hover, sub);
            frameG.Flush();
            stage.Invalidate(stage.Box);
            quiet = settled ? quiet + 1 : 0;
            if (quiet > 30) animTimer.Stop();   // nothing is moving: stop drawing until something changes
        }

        // ------------------------------------------------------------ a picture of the window, without showing it
        static void MakeHandles(Control c)
        {
            IntPtr h = c.Handle;
            foreach (Control k in c.Controls) MakeHandles(k);
        }

        public Bitmap Snapshot(int page)
        {
            MakeHandles(this);
            OnClientSizeChanged(EventArgs.Empty);
            nav.Index = Math.Max(0, Math.Min(pages.Count - 1, page));
            if (nav.Index == MenuPage && ShotItem >= 0) editor.Select(ShotItem, ShotOption);
            ShowPage();
            for (int i = 0; i < 90; i++) Advance(0.016f);
            Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) g.Clear(Ui.Bg);
            nav.DrawToBitmap(b, nav.Bounds);
            pages[nav.Index].DrawToBitmap(b, pages[nav.Index].Bounds);
            stage.DrawToBitmap(b, stage.Bounds);
            return b;
        }
    }
}
