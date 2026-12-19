// RadialBar: the video downloader. A small glass window that takes a link, runs yt-dlp out of sight,
// and shows how far along it is. Nothing here opens a terminal.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace RadialBar
{
    // The parts with no window: finding the tools, building the command, reading what yt-dlp prints.
    static class Downloader
    {
        public static readonly string[] Qualities = { "Best", "1080p", "720p", "Sound only" };

        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "RadialBar"); } }

        public static bool LooksLikeLink(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length > 2000 || s.IndexOfAny(new char[] { ' ', '\t', '\r', '\n', '"' }) >= 0) return false;
            Uri uri;
            return Uri.TryCreate(s, UriKind.Absolute, out uri) && (uri.Scheme == "http" || uri.Scheme == "https") && uri.Host.IndexOf('.') > 0;
        }

        // Looks for a program beside RadialBar, on the PATH, and where winget puts things. A program that winget
        // installed a moment ago is not on this running app's PATH yet, so the PATH alone is not enough.
        public static string FindTool(string exe)
        {
            List<string> dirs = new List<string>();
            dirs.Add(AppDomain.CurrentDomain.BaseDirectory);
            foreach (string d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) if (d.Trim().Length > 0) dirs.Add(d.Trim().Trim('"'));
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            dirs.Add(Path.Combine(local, @"Microsoft\WinGet\Links"));
            foreach (string d in dirs)
            {
                try { string p = Path.Combine(d, exe); if (File.Exists(p)) return p; } catch { }
            }
            try
            {
                string want = Path.GetFileNameWithoutExtension(exe);
                foreach (string pack in Directory.GetDirectories(Path.Combine(local, @"Microsoft\WinGet\Packages")))
                {
                    if (Path.GetFileName(pack).IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string[] hits = Directory.GetFiles(pack, exe, SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch { }
            return null;
        }

        // Which streams to take. Without ffmpeg nothing can be joined or converted, so a single ready-made file is taken.
        public static string Format(int quality, bool ffmpeg)
        {
            if (quality == 3) return ffmpeg ? "-f \"ba/b\" -x --audio-format mp3 --audio-quality 0" : "-f \"ba[ext=m4a]/ba/b\"";
            if (quality == 1 || quality == 2)
            {
                string res = quality == 1 ? "1080" : "720";
                // h264 with AAC sound plays everywhere, video editors included.
                return ffmpeg ? "-f \"bv*+ba/b\" -S \"res:" + res + ",vcodec:h264,acodec:m4a\" --merge-output-format mp4"
                              : "-f \"b\" -S \"res:" + res + ",ext:mp4\"";
            }
            return ffmpeg ? "-f \"bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b\" --merge-output-format mp4" : "-f \"b[ext=mp4]/b\"";
        }

        // What every run has in common. yt-dlp is told to print one plain line per step, each starting with RB.
        public static string Common(string ffmpeg)
        {
            // YouTube needs a JavaScript runtime to hand out every quality. yt-dlp only looks for deno by itself,
            // so whichever of deno and Node is on this PC is pointed out to it.
            string js = "";
            string deno = FindTool("deno.exe"), node = deno == null ? FindTool("node.exe") : null;
            if (deno != null) js = " --js-runtimes \"deno:" + deno + "\"";
            else if (node != null) js = " --js-runtimes \"node:" + node + "\"";
            return "--ignore-config --no-playlist --encoding utf-8" + js + (ffmpeg != null ? " --ffmpeg-location \"" + Path.GetDirectoryName(ffmpeg) + "\"" : "");
        }

        public static string Args(string url, int quality, string folder, string ffmpeg)
        {
            return Common(ffmpeg) + " --newline --progress --no-simulate --no-mtime " + Format(quality, ffmpeg != null)
                + " --print \"before_dl:RBTITLE|%(title)s\" --print \"after_move:RBFILE|%(filepath)s\""
                + " --progress-template \"download:RB|%(progress.status)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s\""
                + " -o \"" + Path.Combine(folder, "%(title).80s [%(id)s].%(ext)s") + "\" -- \"" + url + "\"";
        }

        public struct Progress { public bool Finished; public double Done, Total, Speed, Eta; }   // -1 where yt-dlp does not know

        static double Num(string s)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : -1;
        }

        public static bool Parse(string line, out Progress p)
        {
            p = new Progress();
            if (line == null || !line.StartsWith("RB|")) return false;
            string[] f = line.Split('|');
            if (f.Length < 7) return false;
            p.Finished = f[1].Trim() == "finished";
            p.Done = Num(f[2]);
            p.Total = Num(f[3]); if (p.Total <= 0) p.Total = Num(f[4]);
            p.Speed = Num(f[5]); p.Eta = Num(f[6]);
            return true;
        }

        public static string Size(double bytes)
        {
            if (bytes < 0) return "";
            if (bytes >= 1073741824) return (bytes / 1073741824).ToString("0.00", CultureInfo.CurrentCulture) + " GB";
            if (bytes >= 1048576) return (bytes / 1048576).ToString(bytes >= 104857600 ? "0" : "0.0", CultureInfo.CurrentCulture) + " MB";
            return Math.Max(1, Math.Round(bytes / 1024)).ToString("0", CultureInfo.CurrentCulture) + " KB";
        }

        public static string Left(double seconds)
        {
            if (seconds < 0) return "";
            if (seconds < 5) return "a few seconds left";
            if (seconds < 90) return Math.Round(seconds).ToString("0") + " seconds left";
            if (seconds < 5400) return "about " + Math.Round(seconds / 60).ToString("0") + " minutes left";
            return "about " + (seconds / 3600).ToString("0.0", CultureInfo.CurrentCulture) + " hours left";
        }

        // yt-dlp's own error, in words that say what to do.
        public static string Friendly(string error)
        {
            string e = (error ?? "").Trim();
            string l = e.ToLowerInvariant();
            if (l.Length == 0) return "The download did not finish.";
            if (l.Contains("unsupported url")) return "This site isn't supported, or the link isn't to a video.";
            if (l.Contains("private") || l.Contains("sign in") || l.Contains("log in") || l.Contains("login") || l.Contains("cookies") || l.Contains("members-only"))
                return "This video is private or needs a sign-in, so it can't be downloaded.";
            if (l.Contains("429") || l.Contains("too many requests")) return "The site is refusing downloads for now. Try again in a while.";
            if (l.Contains("getaddrinfo") || l.Contains("timed out") || l.Contains("unable to download webpage") || l.Contains("connection"))
                return "Couldn't reach the site. Check your internet connection.";
            if (l.Contains("requested format is not available")) return "That quality isn't available for this video. Try Best.";
            if (l.Contains("unavailable") || l.Contains("not available") || l.Contains("removed") || l.Contains("does not exist") || l.Contains("404"))
                return "This video isn't available any more.";
            if (l.Contains("ffmpeg")) return "The video downloaded, but its parts could not be joined.";
            if (l.Contains("no space")) return "There is no room left on the disk.";
            int colon = e.IndexOf("] ");
            if (colon >= 0 && colon < 30) e = e.Substring(colon + 2);   // drops a leading "[site] id: "
            return e.Length > 150 ? e.Substring(0, 150) + "..." : e;
        }

        // The newest file in the folder made since a moment in time: a fallback for when yt-dlp does not name what it saved.
        public static string Newest(string folder, DateTime since)
        {
            try
            {
                string best = null; DateTime at = since.AddSeconds(-2);
                foreach (string f in Directory.GetFiles(folder))
                {
                    if (f.EndsWith(".part", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase)) continue;
                    DateTime t = File.GetLastWriteTime(f);
                    if (t > at) { at = t; best = f; }
                }
                return best;
            }
            catch { return null; }
        }

        // A dry run, for checking without a window: the tools found, the command for each quality, and, when a link
        // is given, what yt-dlp would fetch for it. Nothing is downloaded.
        public static string SelfTest(string url)
        {
            StringBuilder b = new StringBuilder();
            string tool = FindTool("yt-dlp.exe"), ffmpeg = FindTool("ffmpeg.exe");
            b.AppendLine("yt-dlp: " + (tool != null ? "found" : "NOT FOUND"));
            b.AppendLine("ffmpeg: " + (ffmpeg != null ? "found" : "NOT FOUND"));
            b.AppendLine("javascript runtime: " + (FindTool("deno.exe") != null ? "deno" : FindTool("node.exe") != null ? "node" : "none (YouTube may offer fewer qualities)"));
            b.AppendLine("link ok: " + LooksLikeLink("https://youtu.be/abc") + ", not a link: " + LooksLikeLink("hello there") + ", quote in link: " + LooksLikeLink("https://a.b/\" --exec x"));
            Progress p;
            bool ok = Parse("RB|downloading|1048576|4194304|NA|524288.0|6", out p);
            b.AppendLine("parse: " + ok + " " + Size(p.Done) + " of " + Size(p.Total) + ", " + Size(p.Speed) + " a second, " + Left(p.Eta) + ", finished " + p.Finished);
            ok = Parse("RB|finished|4194304|NA|4190000.5|NA|NA", out p);
            b.AppendLine("parse: " + ok + " " + Size(p.Done) + " of " + Size(p.Total) + ", finished " + p.Finished + ", speed known " + (p.Speed >= 0));
            b.AppendLine("parse of other text: " + Parse("[download] 100%", out p));
            b.AppendLine("error: " + Friendly("ERROR: [generic] Unsupported URL: https://example.com"));
            b.AppendLine("error: " + Friendly("ERROR: [youtube] abc: Private video. Sign in if you've been granted access"));
            b.AppendLine("error: " + Friendly("ERROR: [youtube] abc: Video unavailable"));
            b.AppendLine("command: " + Args("https://example.com/v", 0, @"C:\Videos\RadialBar", ffmpeg != null ? @"C:\tools\ffmpeg.exe" : null));
            if (tool == null || string.IsNullOrEmpty(url) || !LooksLikeLink(url)) return b.ToString();
            for (int q = 0; q < Qualities.Length; q++)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(tool, Common(ffmpeg) + " " + Format(q, ffmpeg != null) + " --simulate --print \"%(title).40s | %(resolution)s | %(vcodec)s + %(acodec)s | %(ext)s\" -- \"" + url + "\"");
                    psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
                    using (Process pr = Process.Start(psi))
                    {
                        string err = "";
                        pr.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null && (e.Data.StartsWith("ERROR") || e.Data.StartsWith("WARNING"))) err += e.Data + " "; };
                        pr.BeginErrorReadLine();
                        string outp = pr.StandardOutput.ReadToEnd().Trim();
                        pr.WaitForExit();
                        b.AppendLine(Qualities[q] + ": exit " + pr.ExitCode + ": " + outp + (err.Length > 0 ? " // " + (err.Length > 160 ? err.Substring(0, 160) : err) : ""));
                    }
                }
                catch (Exception ex) { b.AppendLine(Qualities[q] + ": " + ex.Message); }
            }
            return b.ToString();
        }
    }

    // The window.
    sealed class DownloadForm : Form
    {
        const int Idle = 0, Working = 1, Finished = 2, Failed = 3, NoTool = 4, Setup = 5;

        static DownloadForm shown;
        static int quality;        // the last choice, kept while RadialBar runs
        static string lastDone;    // the last link saved, so that opening the window again does not fetch it twice

        readonly float u;
        readonly Font hFont, tFont, dFont;
        readonly Field link;
        readonly PushButton paste, go, fix, folderBtn;
        readonly Choice pick;
        readonly Timer anim = new Timer();
        readonly int pad;

        int state;
        string head = "", detail = "", saved, lastError, running, title;
        double frac, drawn; bool unknown; float sweep;
        Process proc; int runId, part; bool twoParts, cancelled, thenStart, filling;
        double lastBytes; DateTime began;

        // Opens the window, or brings it forward. A link on the clipboard is taken and started straight away.
        public static void Open()
        {
            if (shown == null || shown.IsDisposed)
            {
                shown = new DownloadForm(true);
                shown.TopMost = true;
                shown.Show();
                shown.TopMost = false;
            }
            if (shown.WindowState == FormWindowState.Minimized) shown.WindowState = FormWindowState.Normal;
            shown.Activate();
            shown.TakeClipboard(true);
        }

        public DownloadForm(bool real)
        {
            Native.POINT cur; Native.GetCursorPos(out cur);
            uint dpiX = 96, dpiY = 96;
            try { Native.GetDpiForMonitor(Native.MonitorFromPoint(cur, 2), 0, out dpiX, out dpiY); } catch { }
            u = SettingsForm.ForceScale > 0 ? SettingsForm.ForceScale : Math.Max(1f, dpiX / 96f);
            pad = (int)(24 * u);

            hFont = Renderer.MakeFont("Segoe UI Semibold", 22 * u, "Segoe UI");
            tFont = Renderer.MakeFont("Segoe UI", 14 * u, null);
            dFont = Renderer.MakeFont("Segoe UI", 12.5f * u, null);

            Text = "Download a video";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false; KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Ui.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ClientSize = new Size((int)(500 * u), (int)(340 * u));
            Rectangle area = Screen.FromPoint(new Point(cur.X, cur.Y)).WorkingArea;
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);

            int w = ClientSize.Width - 2 * pad, gap = (int)(10 * u), pasteW = (int)(84 * u);
            link = new Field(u, tFont);
            link.SetBounds(pad, (int)(96 * u), w - pasteW - gap, (int)(38 * u));
            link.Box.HandleCreated += delegate { try { FinderNative.SendMessage(link.Box.Handle, 0x1501, (IntPtr)1, "Paste a video link"); } catch { } };
            link.Box.TextChanged += delegate { if (!filling && (state == Finished || state == Failed || state == Idle)) Rest(null); };
            link.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; GoPressed(); } };
            paste = new PushButton(u, dFont, "Paste");
            paste.SetBounds(pad + w - pasteW, (int)(96 * u), pasteW, (int)(38 * u));
            paste.Pressed += delegate { if (state != Working && state != Setup) TakeClipboard(false); };

            pick = new Choice(u, dFont);
            pick.Options = Downloader.Qualities; pick.Index = quality;
            pick.SetBounds(pad, (int)(146 * u), w, (int)(36 * u));
            pick.Changed += delegate { quality = pick.Index; };

            int by = ClientSize.Height - pad - (int)(36 * u), goW = (int)(140 * u), fixW = (int)(150 * u);
            folderBtn = new PushButton(u, dFont, "Open folder");
            folderBtn.SetBounds(pad, by, (int)(110 * u), (int)(36 * u));
            folderBtn.Pressed += delegate { OpenFolder(null); };
            go = new PushButton(u, dFont, "Download");
            go.Primary = true;
            go.SetBounds(pad + w - goW, by, goW, (int)(36 * u));
            go.Pressed += delegate { GoPressed(); };
            fix = new PushButton(u, dFont, "Update downloader");
            fix.SetBounds(pad + w - goW - gap - fixW, by, fixW, (int)(36 * u));
            fix.Visible = false;
            fix.Pressed += delegate { UpdateTool(); };

            Controls.Add(link); Controls.Add(paste); Controls.Add(pick); Controls.Add(folderBtn); Controls.Add(fix); Controls.Add(go);

            anim.Interval = 33;
            anim.Tick += delegate
            {
                drawn += (frac - drawn) * 0.25; sweep += 0.03f; if (sweep > 1) sweep -= 1;
                Invalidate(BarArea());
            };

            Glass.Capture(Screen.FromPoint(new Point(cur.X, cur.Y)).Bounds, real);
            Glass.Dress(this, null);
            Rest(null);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }   // a dark title bar, to match
        }

        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            runId++;
            Kill();
            anim.Stop(); anim.Dispose();
            hFont.Dispose(); tFont.Dispose(); dFont.Dispose();
            if (shown == this) shown = null;
            base.OnFormClosed(e);
        }

        // ------------------------------------------------------------ what is on show
        Rectangle BarArea() { return new Rectangle(pad, (int)(196 * u), ClientSize.Width - 2 * pad, (int)(70 * u)); }

        void Show(int s, string h, string d)
        {
            state = s; head = h ?? ""; detail = d ?? "";
            bool busy = s == Working || s == Setup;
            link.Box.ReadOnly = busy;
            go.Text = s == Working ? "Cancel" : s == Setup ? "Please wait" : s == Finished ? "Show in folder" : s == Failed ? "Try again" : s == NoTool ? "Install it" : "Download";
            go.Primary = s != Working && s != Setup;
            fix.Visible = s == Failed;
            if (busy) anim.Start(); else anim.Stop();
            go.Invalidate();
            Invalidate();
        }

        // Back to waiting for a link.
        void Rest(string note)
        {
            frac = 0; drawn = 0; unknown = false; saved = null; title = null;
            bool has = Downloader.LooksLikeLink(link.Box.Text);
            Show(Idle, note ?? (has ? "Ready when you are." : "Copy a video's link, then paste it here."), "Saves to Videos\\RadialBar");
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics); }

        void Draw(Graphics g)
        {
            Glass.Back(g, this);
            Ui.Smooth(g);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = ClientSize.Width - 2 * pad;
            using (SolidBrush text = new SolidBrush(Ui.Text))
            using (SolidBrush dim = new SolidBrush(Ui.Dim))
            using (StringFormat one = new StringFormat())
            {
                one.FormatFlags = StringFormatFlags.NoWrap; one.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString("Download a video", hFont, text, pad - 2 * u, 18 * u);
                g.DrawString("YouTube, TikTok, Instagram, X, Facebook, Reddit and many more.", dFont, dim, new RectangleF(pad, 60 * u, w, 22 * u), one);

                Rectangle a = BarArea();
                bool bar = state == Working || state == Setup || state == Finished;
                if (state == Failed || state == NoTool || !bar)
                {
                    // No bar: the message may take two lines.
                    using (StringFormat wrap = new StringFormat())
                    {
                        wrap.Trimming = StringTrimming.EllipsisWord;
                        g.DrawString(head, tFont, text, new RectangleF(a.X, a.Y, a.Width, 44 * u), wrap);
                    }
                    g.DrawString(detail, dFont, dim, new RectangleF(a.X, a.Y + 46 * u, a.Width, 22 * u), one);
                }
                else
                {
                    g.DrawString(head, tFont, text, new RectangleF(a.X, a.Y, a.Width, 24 * u), one);
                    RectangleF track = new RectangleF(a.X, a.Y + 30 * u, a.Width, 8 * u);
                    Ui.Fill(g, track, 4 * u, Ui.Track);
                    if (state == Finished) Ui.Fill(g, track, 4 * u, Ui.Accent);
                    else if (unknown || state == Setup)
                    {
                        // How long is not known: a short piece travels along the track.
                        float len = track.Width * 0.28f, x = track.X + (track.Width + len) * sweep - len;
                        float x0 = Math.Max(track.X, x), x1 = Math.Min(track.Right, x + len);
                        if (x1 - x0 > 8 * u) Ui.Fill(g, new RectangleF(x0, track.Y, x1 - x0, track.Height), 4 * u, Ui.Accent);
                    }
                    else
                    {
                        float fw = (float)(track.Width * Math.Max(0, Math.Min(1, drawn)));
                        if (fw > 8 * u) Ui.Fill(g, new RectangleF(track.X, track.Y, fw, track.Height), 4 * u, Ui.Accent);
                    }
                    g.DrawString(detail, dFont, dim, new RectangleF(a.X, a.Y + 46 * u, a.Width, 22 * u), one);
                }
            }
        }

        // ------------------------------------------------------------ what the buttons do
        void TakeClipboard(bool onOpen)
        {
            if (state == Working || state == Setup) return;
            string c = "";
            try { if (Clipboard.ContainsText()) c = (Clipboard.GetText() ?? "").Trim(); } catch { }
            if (!Downloader.LooksLikeLink(c))
            {
                if (!onOpen) Rest("There is no link on the clipboard. Copy the video's address first.");
                else if (link.Box.Text.Length == 0) link.Box.Focus();
                return;
            }
            if (onOpen && c == lastDone) return;                       // already saved: do not fetch it again by itself
            if (onOpen && c == link.Box.Text && state != Idle) return;  // the same link is already on show
            filling = true; link.Box.Text = c; link.Box.SelectionStart = c.Length; filling = false;
            Start();
        }

        void GoPressed()
        {
            if (state == Working) { Cancel(); return; }
            if (state == Setup) return;
            if (state == Finished) { OpenFolder(saved); return; }
            if (state == NoTool) { Install(); return; }
            Start();
        }

        void OpenFolder(string select)
        {
            try
            {
                Directory.CreateDirectory(Downloader.Folder);
                if (select != null && File.Exists(select)) Process.Start("explorer.exe", "/select,\"" + select + "\"");
                else Process.Start("explorer.exe", "\"" + Downloader.Folder + "\"");
            }
            catch { }
        }

        void Start()
        {
            string url = link.Box.Text.Trim();
            if (!Downloader.LooksLikeLink(url)) { Show(Failed, "That doesn't look like a link. Copy the video's address and paste it here.", ""); fix.Visible = false; return; }
            string tool = Downloader.FindTool("yt-dlp.exe");
            if (tool == null) { thenStart = true; Show(NoTool, "This needs yt-dlp, a free downloader that isn't on this PC yet.", "It installs with winget, which comes with Windows."); return; }
            string ffmpeg = Downloader.FindTool("ffmpeg.exe");
            try { Directory.CreateDirectory(Downloader.Folder); }
            catch (Exception ex) { Show(Failed, "Couldn't make the folder to save into: " + ex.Message, ""); return; }

            running = url; saved = null; lastError = null; title = null; cancelled = false;
            part = 0; lastBytes = 0; frac = 0; drawn = 0; unknown = true; began = DateTime.Now;
            twoParts = ffmpeg != null && quality != 3;
            Show(Working, "Looking up the video...", ffmpeg == null ? "ffmpeg isn't installed, so the quality may be lower." : "");
            if (!Run(tool, Downloader.Args(url, quality, Downloader.Folder, ffmpeg), Line, Done)) Show(Failed, "Couldn't start the downloader.", "");
        }

        void Cancel()
        {
            cancelled = true; runId++;
            Kill();
            Rest("Stopped. What was downloaded so far is kept, and it carries on from there next time.");
        }

        // Starts a program out of sight. Its lines and its ending come back on the window's own thread.
        bool Run(string file, string args, Action<string, bool> line, Action<int> done)
        {
            int run = ++runId;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(file, args);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
                Process p = new Process();
                p.StartInfo = psi; p.EnableRaisingEvents = true;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Post(run, delegate { line(e.Data, false); }); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Post(run, delegate { line(e.Data, true); }); };
                p.Exited += delegate
                {
                    int code = -1;
                    try { p.WaitForExit(); code = p.ExitCode; } catch { }   // waits for the last lines to be handed over
                    Post(run, delegate { if (proc == p) proc = null; try { p.Dispose(); } catch { } done(code); });
                };
                p.Start();
                proc = p;
                p.BeginOutputReadLine(); p.BeginErrorReadLine();
                return true;
            }
            catch (Exception ex) { Logger.Log("download: could not start " + Path.GetFileName(file) + ": " + ex.Message); return false; }
        }

        void Post(int run, MethodInvoker what)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new MethodInvoker(delegate { if (run == runId) what(); })); } catch { }
        }

        // Stops the program and anything it started (yt-dlp runs ffmpeg).
        void Kill()
        {
            Process p = proc; proc = null;
            if (p == null) return;
            try
            {
                if (!p.HasExited)
                {
                    ProcessStartInfo k = new ProcessStartInfo("taskkill.exe", "/pid " + p.Id + " /t /f");
                    k.UseShellExecute = false; k.CreateNoWindow = true;
                    using (Process t = Process.Start(k)) { }
                }
            }
            catch { try { p.Kill(); } catch { } }
        }

        // ------------------------------------------------------------ a download as it goes
        void Line(string s, bool err)
        {
            if (err)
            {
                if (s.StartsWith("ERROR")) { lastError = s.Substring(s.IndexOf(':') + 1).Trim(); Logger.Log("download: " + s); }
                return;
            }
            if (s.StartsWith("RBTITLE|")) { title = s.Substring(8).Trim(); head = title; Invalidate(BarArea()); return; }
            if (s.StartsWith("RBFILE|")) { saved = s.Substring(7).Trim(); return; }
            Downloader.Progress p;
            if (!Downloader.Parse(s, out p)) return;
            if (p.Done >= 0 && p.Done < lastBytes * 0.5 && part == 0) part = 1;   // the count starts again: the second part
            if (p.Done >= 0) lastBytes = p.Done;
            if (title == null) head = "Downloading...";
            if (p.Total > 0 && p.Done >= 0)
            {
                double f = Math.Max(0, Math.Min(1, p.Done / p.Total));
                // Picture first, then sound, then joining them: the picture is nearly all of the work.
                frac = !twoParts ? f * 0.97 : part == 0 ? f * 0.86 : 0.86 + f * 0.11;
                unknown = false;
            }
            else unknown = true;
            if (p.Finished) detail = twoParts && part == 0 ? "Getting the sound..." : "Finishing...";
            else
            {
                string d = p.Total > 0 ? Downloader.Size(p.Done) + " of " + Downloader.Size(p.Total) : p.Done >= 0 ? Downloader.Size(p.Done) + " so far" : "";
                if (p.Speed > 0) d += (d.Length > 0 ? "   " : "") + Downloader.Size(p.Speed) + " a second";
                string left = Downloader.Left(p.Eta);
                if (left.Length > 0) d += (d.Length > 0 ? "   " : "") + left;
                if (twoParts && part == 1) d = "Sound: " + d;
                detail = d;
            }
        }

        void Done(int code)
        {
            if (cancelled) return;
            if (code == 0)
            {
                if (saved == null || !File.Exists(saved)) saved = Downloader.Newest(Downloader.Folder, began);
                lastDone = running; frac = 1; drawn = 1;
                Show(Finished, saved != null ? Path.GetFileName(saved) : (title ?? "Saved"), saved != null ? "Saved to Videos\\RadialBar" : "It was already in Videos\\RadialBar");
                try { Sound.Play("on"); } catch { }
                return;
            }
            Show(Failed, Downloader.Friendly(lastError), "If it keeps failing, the downloader may be out of date.");
        }

        // ------------------------------------------------------------ getting and updating yt-dlp
        void Install()
        {
            Show(Setup, "Installing the downloader...", "This takes a minute or so.");
            bool ok = Run("winget.exe", "install --id yt-dlp.yt-dlp -e --accept-source-agreements --accept-package-agreements --disable-interactivity",
                delegate(string s, bool e) { },
                delegate(int code)
                {
                    if (Downloader.FindTool("yt-dlp.exe") == null)
                    {
                        Show(NoTool, "It couldn't be installed by itself.", "Get yt-dlp.exe from github.com/yt-dlp/yt-dlp and put it beside RadialBar.exe.");
                        return;
                    }
                    if (thenStart && Downloader.LooksLikeLink(link.Box.Text)) Start(); else Rest("The downloader is installed.");
                });
            if (!ok) Show(NoTool, "It couldn't be installed by itself.", "Get yt-dlp.exe from github.com/yt-dlp/yt-dlp and put it beside RadialBar.exe.");
        }

        void UpdateTool()
        {
            string tool = Downloader.FindTool("yt-dlp.exe");
            if (tool == null) { Install(); return; }
            Show(Setup, "Updating the downloader...", "Sites change often, and a newer yt-dlp usually fixes it.");
            string said = "";
            bool ok = Run(tool, "--ignore-config -U",
                delegate(string s, bool e) { if (s.Trim().Length > 0) said = s.Trim(); },
                delegate(int code)
                {
                    if (code == 0 && Downloader.LooksLikeLink(link.Box.Text)) { Start(); return; }
                    Show(Failed, code == 0 ? "The downloader is up to date." : "The downloader couldn't update itself.", said.Length > 110 ? said.Substring(0, 110) + "..." : said);
                });
            if (!ok) Show(Failed, "The downloader couldn't update itself.", "");
        }

        // ------------------------------------------------------------ a picture of the window, without showing it
        static void MakeHandles(Control c) { IntPtr h = c.Handle; foreach (Control k in c.Controls) MakeHandles(k); }

        public Bitmap Snapshot(int which)
        {
            MakeHandles(this);
            filling = true; link.Box.Text = which == 4 ? "" : "https://www.youtube.com/watch?v=dQw4w9WgXcQ"; filling = false;
            if (which == 0) Rest(null);
            else if (which == 1)
            {
                twoParts = true; unknown = false; frac = 0.62; drawn = 0.62; title = "How liquid glass is drawn";
                Show(Working, title, "148 MB of 240 MB   6.2 MB a second   15 seconds left");
                anim.Stop();
            }
            else if (which == 2) { saved = null; Show(Finished, "How liquid glass is drawn [dQw4w9WgXcQ].mp4", "Saved to Videos\\RadialBar"); }
            else if (which == 3) Show(Failed, Downloader.Friendly("ERROR: [youtube] abc: Private video. Sign in if you've been granted access"), "If it keeps failing, the downloader may be out of date.");
            else if (which == 4) Rest(null);
            else Show(NoTool, "This needs yt-dlp, a free downloader that isn't on this PC yet.", "It installs with winget, which comes with Windows.");
            Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) Draw(g);
            foreach (Control c in Controls) if (c != fix || state == Failed) c.DrawToBitmap(b, c.Bounds);
            return b;
        }
    }
}
