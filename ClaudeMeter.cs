// Claude Meter: a small floating bar that shows how much of your Claude plan is left.
//
// The numbers come from Claude Code's own "/usage" report, which Claude Code produces with the
// sign-in it already holds. This program never sees, stores or asks for a password or token.
// Format: https://code.claude.com/docs/en/agent-sdk/typescript (SDKUsageReport)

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
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Claude Meter")]
[assembly: AssemblyProduct("Claude Meter")]
[assembly: AssemblyVersion("0.0.3.0")]

namespace ClaudeMeter
{
    enum State { Loading, Ready, NotInstalled, SignedOut, NoPlanData, Failed }

    class Limit
    {
        public string Kind = "";
        public string Name = "";
        public double Used;
        public DateTime? ResetsAt; // UTC
        public string Severity = "";

        public bool Expired(DateTime now) { return ResetsAt.HasValue && ResetsAt.Value <= now; }
    }

    class Report
    {
        public List<Limit> Limits = new List<Limit>();
        public bool HasExtra;
        public double ExtraUsed;       // in whole currency units
        public double? ExtraLimit;
        public string Currency = "USD";
    }

    static class UsageReader
    {
        const string UsageArgs =
            "-p /usage --output-format stream-json --verbose --no-session-persistence --safe-mode";

        public static string FindClaude()
        {
            var places = new List<string>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            places.Add(Path.Combine(home, ".local\\bin\\claude.exe"));
            places.Add(Path.Combine(local, "Microsoft\\WinGet\\Links\\claude.exe"));
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string d = dir.Trim().Trim('"');
                if (d.Length == 0 || d.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                // The Claude desktop app's own claude.exe is a different program.
                if (d.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                places.Add(Path.Combine(d, "claude.exe"));
                places.Add(Path.Combine(d, "claude.cmd"));
            }
            places.Add(Path.Combine(roaming, "npm\\claude.cmd"));
            foreach (string p in places) if (File.Exists(p)) return p;
            return null;
        }

        public static State Read(string workDir, out Report report, out string detail)
        {
            report = null;
            detail = "";
            string claude = FindClaude();
            if (claude == null) return State.NotInstalled;

            string output, error;
            if (!Run(claude, UsageArgs, workDir, 60000, out output, out error))
            {
                detail = error;
                return State.Failed;
            }
            report = Parse(output);
            if (report != null) return State.Ready;

            string status;
            if (Run(claude, "auth status --json", workDir, 30000, out status, out error))
            {
                var d = ParseObject(status);
                if (d != null && d.ContainsKey("loggedIn") && !Convert.ToBoolean(d["loggedIn"]))
                    return State.SignedOut;
            }
            if (output.IndexOf("\"type\":\"result\"", StringComparison.Ordinal) >= 0) return State.NoPlanData;
            detail = "Claude Code gave no usage report.";
            return State.Failed;
        }

        static bool Run(string exe, string args, string workDir, int timeoutMs, out string output, out string error)
        {
            output = "";
            error = "";
            var info = new ProcessStartInfo();
            if (exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
            {
                info.FileName = "cmd.exe";
                info.Arguments = "/d /s /c \"\"" + exe + "\" " + args + "\"";
            }
            else
            {
                info.FileName = exe;
                info.Arguments = args;
            }
            info.WorkingDirectory = workDir;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardInput = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            // Make Claude Code use the person's plan sign-in, not an API key set for other tools.
            foreach (string name in new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDE_CODE_OAUTH_TOKEN" })
                info.EnvironmentVariables.Remove(name);
            try
            {
                using (var p = new Process())
                {
                    var text = new StringBuilder();
                    p.StartInfo = info;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) lock (text) text.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate { };
                    p.Start();
                    p.StandardInput.Close();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch (Exception) { }
                        error = "Claude Code took too long to answer.";
                        return false;
                    }
                    p.WaitForExit(); // lets the last lines arrive
                    lock (text) output = text.ToString();
                    return true;
                }
            }
            catch (Exception e)
            {
                error = "Could not start Claude Code: " + e.Message;
                return false;
            }
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as Dictionary<string, object>; }
            catch (Exception) { return null; }
        }

        public static object Get(object o, string key)
        {
            var d = o as Dictionary<string, object>;
            object v;
            return d != null && d.TryGetValue(key, out v) ? v : null;
        }

        static double? Number(object o)
        {
            if (o == null || o is string || o is bool) return null;
            try { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
            catch (Exception) { return null; }
        }

        // Returns null when the output has no plan limits in it.
        public static Report Parse(string output)
        {
            foreach (string line in output.Split('\n'))
            {
                if (line.IndexOf("usage_report", StringComparison.Ordinal) < 0) continue;
                object limits = Get(Get(ParseObject(line), "usage_report"), "rate_limits");
                var rows = Get(limits, "limits") as IEnumerable;
                if (rows == null) continue;

                var r = new Report();
                foreach (object row in rows)
                {
                    double? used = Number(Get(row, "percent"));
                    if (used == null) continue;
                    var l = new Limit();
                    l.Used = Math.Max(0, Math.Min(100, used.Value));
                    l.Kind = Get(row, "kind") as string ?? "";
                    l.Severity = Get(row, "severity") as string ?? "";
                    l.Name = NameOf(l.Kind, Get(row, "scope"));
                    DateTime when;
                    if (DateTime.TryParse(Get(row, "resets_at") as string, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out when))
                        l.ResetsAt = when;
                    r.Limits.Add(l);
                }
                object extra = Get(limits, "extra_usage");
                object enabled = Get(extra, "is_enabled");
                double? spent = Number(Get(extra, "used_credits"));
                if (enabled is bool && (bool)enabled && spent != null)
                {
                    r.HasExtra = true;
                    r.ExtraUsed = spent.Value / 100;
                    double? cap = Number(Get(extra, "monthly_limit"));
                    if (cap != null) r.ExtraLimit = cap.Value / 100;
                    r.Currency = Get(extra, "currency") as string ?? "USD";
                }
                if (r.Limits.Count > 0) return r;
            }
            return null;
        }

        static string NameOf(string kind, object scope)
        {
            if (kind == "session") return "Session";
            if (kind == "weekly_all") return "Weekly";
            string label = Get(Get(scope, "model"), "display_name") as string
                ?? Get(Get(scope, "surface"), "display_name") as string;
            if (!string.IsNullOrEmpty(label)) return label;
            string words = kind.Replace('_', ' ').Trim();
            return words.Length == 0 ? "Limit" : char.ToUpperInvariant(words[0]) + words.Substring(1);
        }
    }

    // One warning the person set: "tell me when this limit has N percent left".
    class Alert
    {
        public string Kind = "";
        public bool On = true;
        public int Left;
        public bool Fired;
        public long FiredWindow; // reset time of the window it fired in, in ticks

        // True once per window, when the limit first reaches the chosen point.
        public bool Check(Limit l, DateTime now)
        {
            if (l.Kind != Kind || l.Expired(now)) return false;
            // The reported reset time can shift slightly between reads, so only a big jump is a new window.
            long window = l.ResetsAt.HasValue ? l.ResetsAt.Value.Ticks : 0;
            if (Fired && window == 0) window = FiredWindow; // the time can be missing for a moment
            if (Fired && FiredWindow == 0) FiredWindow = window;
            if (Fired && Math.Abs(window - FiredWindow) > TimeSpan.FromMinutes(30).Ticks) Fired = false;
            if (100 - l.Used > Left) { Fired = false; return false; }
            if (Fired || !On) return false;
            Fired = true;
            FiredWindow = window;
            return true;
        }
    }

    class Settings
    {
        public List<Alert> Alerts = new List<Alert>();
        public bool AlertSound = true;
        public bool CheckUpdates = true;
        public bool ShowUsed;
        public bool Compact;
        public bool OnTop = true;
        public bool InTray;
        public bool TrayHintShown;
        public int X = int.MinValue, Y = int.MinValue; // bottom-right corner of the bar

        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeMeter");
        static readonly string FileName = Path.Combine(Dir, "settings.json");

        public static Settings Load()
        {
            Settings s = null;
            try { s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FileName)); }
            catch (Exception) { }
            s = s ?? new Settings();
            if (s.Alerts == null || s.Alerts.Count != 4) s.Alerts = DefaultAlerts();
            return s;
        }

        public static List<Alert> DefaultAlerts()
        {
            return new List<Alert>
            {
                new Alert { Kind = "weekly_all", Left = 25 }, new Alert { Kind = "weekly_all", Left = 10 },
                new Alert { Kind = "session", Left = 20 }, new Alert { Kind = "session", Left = 5 }
            };
        }

        public void Save()
        {
            try { File.WriteAllText(FileName, new JavaScriptSerializer().Serialize(this)); }
            catch (Exception) { }
        }
    }

    // Looks for a newer version on the project's GitHub page and installs it when the person asks.
    static class Updater
    {
        public const string Repo = "naruio67-creator/claude-meter";
        public const string Page = "https://github.com/" + Repo + "/releases/latest";
        const string Asset = "ClaudeMeter.exe";

        public class Release { public Version Version; public string Url, Sha256; }

        public static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new WebClient();
            c.Headers[HttpRequestHeader.UserAgent] = "ClaudeMeter";
            return c;
        }

        public static Release Latest()
        {
            using (var c = Client()) return Parse(c.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest"));
        }

        // Url is null while GitHub is still building the download. Null when the reply is no release at all.
        public static Release Parse(string json)
        {
            var d = UsageReader.ParseObject(json);
            Version v;
            if (!Version.TryParse((UsageReader.Get(d, "tag_name") as string ?? "").TrimStart('v'), out v)) return null;
            var assets = UsageReader.Get(d, "assets") as IEnumerable;
            if (assets == null) return new Release { Version = v };
            foreach (object a in assets)
            {
                string url = UsageReader.Get(a, "browser_download_url") as string ?? "";
                string digest = UsageReader.Get(a, "digest") as string ?? "";
                if (UsageReader.Get(a, "name") as string != Asset || !digest.StartsWith("sha256:")) continue;
                if (!url.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) continue;
                return new Release { Version = v, Url = url, Sha256 = digest.Substring(7) };
            }
            return new Release { Version = v };
        }

        public static bool IsNewer(Version a, Version b)
        {
            Func<Version, Version> full = v => new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
            return full(a) > full(b);
        }

        // Swaps in the new program. Windows lets a running program be renamed but not overwritten.
        public static void Install(Release r)
        {
            string exe = Application.ExecutablePath, fresh = exe + ".new", old = exe + ".old";
            using (var c = Client()) c.DownloadFile(r.Url, fresh);
            string hash;
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(fresh)) hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
            if (!hash.Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(fresh);
                throw new IOException("The download was damaged. Nothing was changed.");
            }
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch (Exception) { File.Move(old, exe); throw; }
        }

        public static void CleanUp()
        {
            try { File.Delete(Application.ExecutablePath + ".old"); } catch (Exception) { }
        }
    }

    class View
    {
        public State State = State.Loading;
        public Report Report;
        public bool Stale;
        public DateTime Now = DateTime.UtcNow;
        public bool ShowUsed, Compact;
    }

    // The fonts are built into the program, so the bar looks the same on every PC.
    static class Fonts
    {
        static readonly PrivateFontCollection loaded = new PrivateFontCollection();
        public static readonly FontFamily Gothic = Load("MeterCinzel.ttf", "Palatino Linotype");
        public static readonly FontFamily Machine = Load("ShareTechMono-Regular.ttf", "Consolas");

        static FontFamily Load(string resource, string fallback)
        {
            try
            {
                int before = loaded.Families.Length;
                var known = new List<string>();
                foreach (FontFamily f in loaded.Families) known.Add(f.Name);
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                {
                    var data = new byte[s.Length];
                    int n = 0;
                    while (n < data.Length) n += s.Read(data, n, data.Length - n);
                    IntPtr memory = Marshal.AllocCoTaskMem(data.Length); // must live as long as the font
                    Marshal.Copy(data, 0, memory, data.Length);
                    loaded.AddMemoryFont(memory, data.Length);
                }
                if (loaded.Families.Length > before)
                    foreach (FontFamily f in loaded.Families) if (!known.Contains(f.Name)) return f;
            }
            catch (Exception) { }
            try { return new FontFamily(fallback); }
            catch (ArgumentException) { return FontFamily.GenericSerif; }
        }

        public static Font Make(FontFamily family, float pixels)
        {
            FontStyle style = family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
            return new Font(family, pixels, style, GraphicsUnit.Pixel);
        }
    }

    static class Painter
    {
        static readonly Color Parchment = Color.FromArgb(255, 236, 221, 184);
        static readonly Color Faded = Color.FromArgb(255, 181, 164, 128);
        static readonly Color BrassLight = Color.FromArgb(255, 240, 207, 122);
        static readonly Color Brass = Color.FromArgb(255, 184, 138, 58);
        static readonly Color BrassDark = Color.FromArgb(255, 92, 62, 22);
        static readonly Color Good = Color.FromArgb(255, 92, 240, 122);
        static readonly Color Warn = Color.FromArgb(255, 255, 184, 48);
        static readonly Color Bad = Color.FromArgb(255, 255, 88, 66);
        static readonly Color Asleep = Color.FromArgb(255, 128, 138, 122);

        public static Color ColorFor(Limit l)
        {
            if (l.Severity == "critical" || l.Used >= 85) return Bad;
            if (l.Severity == "warning" || l.Used >= 60) return Warn;
            return Good;
        }

        public static string Percent(Limit l, bool used)
        {
            // Round towards the worse number, so the bar never promises more than there is.
            double u = Math.Ceiling(l.Used - 1e-9);
            return (used ? u : 100 - u).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        public static string Countdown(DateTime resets, DateTime now)
        {
            var t = resets - now;
            if (t.TotalMinutes < 1) return "1m";
            if (t.TotalDays >= 1) return t.Days + "d " + t.Hours + "h";
            if (t.TotalHours >= 1) return (int)t.TotalHours + "h " + t.Minutes + "m";
            return t.Minutes + "m";
        }

        public static string Money(double amount, string currency)
        {
            string n = amount.ToString(amount == Math.Floor(amount) ? "#,0" : "#,0.00", CultureInfo.InvariantCulture);
            return currency == "USD" ? "$" + n : n + " " + currency;
        }

        enum Look { Label, Quiet, Screen, Rivet }

        class Piece
        {
            public string Text = "";
            public Look Look;
            public Color Color;
            public float Gap; // space after it
            public float X, W;
        }

        static List<Piece> Pieces(View v)
        {
            var list = new List<Piece>();
            Action<Look, string, Color, float> add = delegate(Look k, string t, Color c, float gap)
            {
                list.Add(new Piece { Look = k, Text = t, Color = c, Gap = gap });
            };

            if (v.Report == null)
            {
                string t = "Waking the cogitator...";
                if (v.State == State.NotInstalled || v.State == State.SignedOut) t = "Click to set up";
                else if (v.State == State.NoPlanData) t = "No usage data. Click to retry";
                else if (v.State == State.Failed) t = "Can't read usage. Click to retry";
                add(Look.Label, t, Parchment, 10);
                return list;
            }

            foreach (Limit l in v.Report.Limits)
            {
                bool main = l.Kind == "session" || l.Kind == "weekly_all";
                if (v.Compact && !main) continue;
                bool known = !l.Expired(v.Now);
                if (list.Count > 0 && !v.Compact) add(Look.Rivet, "", Brass, 10);
                add(Look.Label, v.Compact ? l.Name.Substring(0, 1) : l.Name, Parchment, 6);
                add(Look.Screen, known ? Percent(l, v.ShowUsed) : "...", !known || v.Stale ? Asleep : ColorFor(l),
                    v.Compact || !main ? 10 : 6);
                if (v.Compact || !main) continue;
                bool reset = known && l.ResetsAt.HasValue;
                add(Look.Quiet, v.ShowUsed ? "used" : "left", Faded, 10);
                if (reset) add(Look.Quiet, "Resets in " + Countdown(l.ResetsAt.Value, v.Now), Parchment, 10);
            }
            if (!v.Compact && v.Report.HasExtra)
            {
                add(Look.Rivet, "", Brass, 10);
                add(Look.Label, "Extra", Parchment, 6);
                add(Look.Screen, Money(v.Report.ExtraUsed, v.Report.Currency), v.Stale ? Asleep : Good, 6);
                add(Look.Quiet, v.Report.ExtraLimit.HasValue
                    ? "of " + Money(v.Report.ExtraLimit.Value, v.Report.Currency) : "spent", Faded, 10);
            }
            if (v.Stale && !v.Compact) { add(Look.Rivet, "", Brass, 10); add(Look.Label, "Not updated", Warn, 10); }
            return list;
        }

        // Draws the bar and reports where its two buttons are. s is the display scale.
        public static Bitmap Draw(View v, float s, out Rectangle seal, out Rectangle close)
        {
            const float Height = 62, Top = 10, Plate = 40, Start = 66;
            var fmt = StringFormat.GenericTypographic;
            var pieces = Pieces(v);
            using (var label = Fonts.Make(Fonts.Gothic, 13.5f))
            using (var quiet = Fonts.Make(Fonts.Gothic, 12))
            using (var screen = Fonts.Make(Fonts.Machine, 18))
            {
                Func<Piece, Font> fontOf = p => p.Look == Look.Screen ? screen : p.Look == Look.Label ? label : quiet;
                float x = Start;
                using (var probe = new Bitmap(1, 1))
                using (var g = Graphics.FromImage(probe))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    foreach (Piece p in pieces)
                    {
                        p.X = x;
                        p.W = p.Look == Look.Rivet ? 5 : g.MeasureString(p.Text, fontOf(p), 4000, fmt).Width;
                        if (p.Look == Look.Screen) p.W += 14;
                        x += p.W + p.Gap;
                    }
                }
                float width = x + 64, mid = Top + Plate / 2;
                seal = Rectangle.Round(new RectangleF((x - 2) * s, 6 * s, 32 * s, (Height - 6) * s));
                close = Rectangle.Round(new RectangleF((x + 30) * s, Top * s, 30 * s, Plate * s));

                var bmp = new Bitmap((int)Math.Ceiling(width * s), (int)Math.Ceiling(Height * s), PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.ScaleTransform(s, s);
                    IronPlate(g, new RectangleF(26, Top, width - 28, Plate));

                    foreach (Piece p in pieces)
                    {
                        if (p.Look == Look.Rivet) { Rivet(g, p.X + 2.5f, mid, 2.8f); continue; }
                        Font f = fontOf(p);
                        float th = g.MeasureString("H", f, 4000, fmt).Height;
                        if (p.Look == Look.Screen)
                        {
                            Screen(g, new RectangleF(p.X, mid - 13, p.W, 26), p.Color);
                            using (var glow = new SolidBrush(Color.FromArgb(45, p.Color)))
                                foreach (var o in new[] { new PointF(-1, 0), new PointF(1, 0), new PointF(0, -1), new PointF(0, 1) })
                                    g.DrawString(p.Text, f, glow, p.X + 7 + o.X, mid - th / 2 + o.Y, fmt);
                            using (var b = new SolidBrush(p.Color)) g.DrawString(p.Text, f, b, p.X + 7, mid - th / 2, fmt);
                            continue;
                        }
                        using (var shade = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                            g.DrawString(p.Text, f, shade, p.X, mid - th / 2 + 1, fmt);
                        using (var b = new SolidBrush(p.Color)) g.DrawString(p.Text, f, b, p.X, mid - th / 2, fmt);
                    }

                    double left = -1;
                    if (v.Report != null)
                        foreach (Limit l in v.Report.Limits)
                            if (l.Kind == "weekly_all" && !l.Expired(v.Now)) left = 1 - l.Used / 100;
                    SkullDial(g, 31, 31, 29, left);
                    PuritySeal(g, x + 14, mid - 4);
                    using (var pen = new Pen(BrassLight, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        float cx = x + 45, r = 4;
                        g.DrawLine(pen, cx - r, mid - r, cx + r, mid + r);
                        g.DrawLine(pen, cx - r, mid + r, cx + r, mid - r);
                    }
                }
                return bmp;
            }
        }

        static GraphicsPath Chamfer(RectangleF r, float c)
        {
            var p = new GraphicsPath();
            p.AddPolygon(new[]
            {
                new PointF(r.X + c, r.Y), new PointF(r.Right - c, r.Y), new PointF(r.Right, r.Y + c), new PointF(r.Right, r.Bottom - c),
                new PointF(r.Right - c, r.Bottom), new PointF(r.X + c, r.Bottom), new PointF(r.X, r.Bottom - c), new PointF(r.X, r.Y + c)
            });
            return p;
        }

        static void IronPlate(Graphics g, RectangleF r)
        {
            using (var trim = Chamfer(r, 8))
            using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), BrassLight, BrassDark, 90f)) g.FillPath(b, trim);
            var inner = RectangleF.Inflate(r, -2.5f, -2.5f);
            using (var iron = Chamfer(inner, 7))
            using (var b = new LinearGradientBrush(RectangleF.Inflate(inner, 1, 1), Color.FromArgb(255, 58, 55, 54), Color.FromArgb(255, 20, 18, 19), 90f))
            using (var line = new Pen(Color.FromArgb(255, 10, 8, 8), 1))
            {
                g.FillPath(b, iron);
                g.DrawPath(line, iron);
            }
            using (var groove = Chamfer(RectangleF.Inflate(inner, -2.5f, -2.5f), 5.5f))
            using (var pen = new Pen(Color.FromArgb(70, BrassLight), 0.8f)) g.DrawPath(pen, groove);
        }

        static void Rivet(Graphics g, float x, float y, float r)
        {
            using (var b = new SolidBrush(Color.FromArgb(255, 8, 6, 6))) g.FillEllipse(b, x - r - 1, y - r - 0.5f, 2 * r + 2, 2 * r + 2);
            using (var b = new LinearGradientBrush(new RectangleF(x - r - 1, y - r - 1, 2 * r + 2, 2 * r + 2), BrassLight, BrassDark, 60f))
                g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        }

        static void Screen(Graphics g, RectangleF r, Color c)
        {
            using (var frame = Chamfer(r, 3.5f))
            using (var glass = new SolidBrush(Color.FromArgb(255, c.R / 16, c.G / 14, c.B / 16)))
            using (var pen = new Pen(Brass, 1.2f))
            {
                g.FillPath(glass, frame);
                using (var scan = new Pen(Color.FromArgb(20, c), 1))
                    for (float y = r.Y + 3; y < r.Bottom - 2; y += 3) g.DrawLine(scan, r.X + 2, y, r.Right - 2, y);
                g.DrawPath(pen, frame);
            }
        }

        // A toothed brass dial around a skull. The red arc is the share of the week that is left; -1 means unknown.
        public static void SkullDial(Graphics g, float cx, float cy, float r, double left)
        {
            using (var teeth = new GraphicsPath())
            {
                const int n = 16;
                var pts = new List<PointF>();
                for (int i = 0; i < n; i++)
                    foreach (var k in new[] { new PointF(-0.30f, 0.90f), new PointF(-0.22f, 1f), new PointF(0.22f, 1f), new PointF(0.30f, 0.90f) })
                    {
                        double a = (i + k.X) * 2 * Math.PI / n;
                        pts.Add(new PointF(cx + (float)Math.Cos(a) * r * k.Y, cy + (float)Math.Sin(a) * r * k.Y));
                    }
                teeth.AddPolygon(pts.ToArray());
                using (var b = new LinearGradientBrush(new RectangleF(cx - r - 1, cy - r - 1, 2 * r + 2, 2 * r + 2), BrassLight, BrassDark, 65f)) g.FillPath(b, teeth);
                using (var pen = new Pen(Color.FromArgb(255, 30, 18, 6), r * 0.03f)) g.DrawPath(pen, teeth);
            }
            float well = r * 0.82f, track = r * 0.13f, mid = r * 0.73f;
            using (var b = new SolidBrush(Color.FromArgb(255, 14, 11, 12))) g.FillEllipse(b, cx - well, cy - well, 2 * well, 2 * well);
            var arc = new RectangleF(cx - mid, cy - mid, 2 * mid, 2 * mid);
            using (var pen = new Pen(Color.FromArgb(255, 66, 52, 48), track)) g.DrawEllipse(pen, arc);
            float f = (float)Math.Max(0, Math.Min(1, left));
            if (f > 0) using (var pen = new Pen(Color.FromArgb(255, 226, 40, 32), track)) g.DrawArc(pen, arc, -90, 359.9f * f);
            Skull(g, cx, cy + r * 0.02f, r * 0.56f);
        }

        static void Skull(Graphics g, float cx, float cy, float u)
        {
            Func<float, float, PointF> at = (x, y) => new PointF(cx + x * u, cy + y * u);
            using (var bone = new GraphicsPath())
            {
                bone.AddClosedCurve(new[]
                {
                    at(0, -0.95f), at(0.55f, -0.80f), at(0.82f, -0.30f), at(0.74f, 0.18f), at(0.46f, 0.42f), at(0.42f, 0.86f),
                    at(0, 0.95f), at(-0.42f, 0.86f), at(-0.46f, 0.42f), at(-0.74f, 0.18f), at(-0.82f, -0.30f), at(-0.55f, -0.80f)
                }, 0.35f);
                using (var b = new LinearGradientBrush(new RectangleF(cx - u, cy - u * 1.1f, 2 * u, 2.2f * u),
                    Color.FromArgb(255, 250, 238, 208), Color.FromArgb(255, 158, 132, 92), 90f)) g.FillPath(b, bone);
            }
            using (var dark = new SolidBrush(Color.FromArgb(255, 24, 14, 12)))
            {
                g.FillPolygon(dark, new[] { at(-0.64f, -0.20f), at(-0.16f, -0.06f), at(-0.20f, 0.20f), at(-0.46f, 0.28f), at(-0.62f, 0.10f) });
                g.FillPolygon(dark, new[] { at(0.64f, -0.20f), at(0.16f, -0.06f), at(0.20f, 0.20f), at(0.46f, 0.28f), at(0.62f, 0.10f) });
                g.FillPolygon(dark, new[] { at(0, 0.20f), at(0.12f, 0.46f), at(-0.12f, 0.46f) });
            }
            using (var pen = new Pen(Color.FromArgb(255, 40, 24, 18), u * 0.07f))
                foreach (float x in new[] { -0.24f, -0.08f, 0.08f, 0.24f }) g.DrawLine(pen, at(x, 0.62f), at(x, 0.90f));
            using (var glow = new SolidBrush(Color.FromArgb(90, 255, 40, 30))) g.FillEllipse(glow, cx + 0.18f * u, cy - 0.13f * u, 0.44f * u, 0.44f * u);
            using (var eye = new SolidBrush(Color.FromArgb(255, 255, 70, 50))) g.FillEllipse(eye, cx + 0.29f * u, cy - 0.02f * u, 0.22f * u, 0.22f * u);
        }

        // Red wax with parchment strips. It is the settings button.
        static void PuritySeal(Graphics g, float cx, float cy)
        {
            var strips = new[]
            {
                new[] { new PointF(cx - 7, cy + 4), new PointF(cx + 1, cy + 4), new PointF(cx - 1, cy + 33), new PointF(cx - 5, cy + 30), new PointF(cx - 10, cy + 32) },
                new[] { new PointF(cx - 1, cy + 4), new PointF(cx + 7, cy + 4), new PointF(cx + 11, cy + 27), new PointF(cx + 6, cy + 26), new PointF(cx + 3, cy + 30) }
            };
            using (var paper = new LinearGradientBrush(new RectangleF(cx - 12, cy, 26, 36), Parchment, Color.FromArgb(255, 176, 146, 92), 90f))
            using (var edge = new Pen(Color.FromArgb(255, 74, 50, 24), 0.8f))
                foreach (var strip in strips) { g.FillPolygon(paper, strip); g.DrawPolygon(edge, strip); }
            using (var ink = new Pen(Color.FromArgb(190, 70, 40, 24), 0.8f))
                for (int i = 0; i < 4; i++)
                {
                    float y = cy + 14 + i * 3.6f;
                    g.DrawLine(ink, cx - 6.5f, y, cx - 1.5f, y);
                    if (i < 3) g.DrawLine(ink, cx + 3, y, cx + 7, y - 0.6f);
                }
            var blob = new PointF[14];
            for (int i = 0; i < blob.Length; i++)
            {
                double a = i * 2 * Math.PI / blob.Length;
                float k = i % 2 == 0 ? 11.2f : 9.8f;
                blob[i] = new PointF(cx + (float)Math.Cos(a) * k, cy + (float)Math.Sin(a) * k);
            }
            using (var wax = new LinearGradientBrush(new RectangleF(cx - 13, cy - 13, 26, 26), Color.FromArgb(255, 226, 48, 40), Color.FromArgb(255, 104, 8, 14), 60f))
                g.FillClosedCurve(wax, blob);
            using (var ring = new Pen(Color.FromArgb(255, 92, 6, 12), 1.2f)) g.DrawEllipse(ring, cx - 7, cy - 7, 14, 14);
            Gear(g, cx, cy, 4.6f);
        }

        static void Gear(Graphics g, float cx, float cy, float r)
        {
            using (var pen = new Pen(Color.FromArgb(255, 255, 206, 178), r * 0.34f))
            {
                float inner = r * 0.62f;
                g.DrawEllipse(pen, cx - inner, cy - inner, inner * 2, inner * 2);
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    float c = (float)Math.Cos(a), n = (float)Math.Sin(a);
                    g.DrawLine(pen, cx + c * inner, cy + n * inner, cx + c * r * 1.15f, cy + n * r * 1.15f);
                }
            }
        }

        // The week's number, as large as a tray icon allows.
        public static Bitmap NumberImage(int size, Limit week, bool used, bool stale)
        {
            Color c = stale ? Asleep : ColorFor(week);
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            using (var plate = Chamfer(new RectangleF(0, 0, size, size), size * 0.16f))
            using (var back = new SolidBrush(Color.FromArgb(255, 16, 14, 15)))
            using (var digits = new GraphicsPath())
            using (var ink = new SolidBrush(c))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.FillPath(back, plate);
                FontStyle style = Fonts.Machine.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
                digits.AddString(Percent(week, used).TrimEnd('%'), Fonts.Machine, (int)style, 100, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF from = digits.GetBounds();
                float width = size * 0.86f, height = size * 0.68f;
                float sx = width / from.Width, sy = height / from.Height;
                sx = Math.Min(sx, sy * 1.15f); // keeps one digit from becoming a block
                using (var m = new Matrix())
                {
                    m.Translate(size / 2f, size * 0.45f);
                    m.Scale(sx, sy);
                    m.Translate(-(from.X + from.Width / 2), -(from.Y + from.Height / 2));
                    digits.Transform(m);
                }
                g.FillPath(ink, digits);
                if (size >= 24) using (var thick = new Pen(c, size * 0.035f)) g.DrawPath(thick, digits);
                // A bar along the bottom, as long as what the number says.
                float share = (float)(used ? week.Used : 100 - week.Used) / 100, y = size * 0.87f;
                using (var track = new SolidBrush(BrassDark)) g.FillRectangle(track, size * 0.1f, y, size * 0.8f, size * 0.09f);
                g.FillRectangle(ink, size * 0.1f, y, size * 0.8f * share, size * 0.09f);
            }
            return bmp;
        }

        public static Bitmap IconImage(int size, double left)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                SkullDial(g, size / 2f, size / 2f, size / 2f - 0.5f, left);
            }
            return bmp;
        }
    }

    class SetupForm : Form
    {
        readonly Button install = new Button(), signIn = new Button();
        readonly Label note = new Label();

        public SetupForm(State state)
        {
            Text = "Set up Claude Meter";
            Font = new Font("Segoe UI", 10);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(460, 300);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;

            var intro = new Label();
            intro.Text = "Claude Meter reads your usage through Claude Code, Anthropic's own program. " +
                "You sign in with Anthropic in your browser. Claude Meter never sees your password.";
            intro.SetBounds(20, 16, 420, 62);

            install.Text = "1.  Install Claude Code";
            install.SetBounds(20, 88, 420, 40);
            install.Enabled = state == State.NotInstalled;
            if (!install.Enabled) install.Text = "1.  Claude Code is installed";
            install.Click += delegate
            {
                // Anthropic's documented Windows installer: https://code.claude.com/docs/en/setup
                Launch("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"irm https://claude.ai/install.ps1 | iex; Read-Host 'Finished. Press Enter to close this window'\"");
                note.Text = "When the black window says it has finished, close it and click step 2.";
            };

            signIn.Text = "2.  Sign in to Claude";
            signIn.SetBounds(20, 138, 420, 40);
            signIn.Click += delegate
            {
                string claude = UsageReader.FindClaude();
                if (claude == null) { note.Text = "Claude Code is not installed yet. Do step 1 first."; return; }
                Launch("cmd.exe", "/d /s /c \"\"" + claude + "\" auth login & pause\"");
                note.Text = "Sign in in your browser with the account that has your Claude plan. Then click Done.";
            };

            note.SetBounds(20, 190, 420, 50);
            var done = new Button();
            done.Text = "Done";
            done.SetBounds(340, 250, 100, 34);
            done.DialogResult = DialogResult.OK;
            Controls.AddRange(new Control[] { intro, install, signIn, note, done });
            AcceptButton = done;
        }

        void Launch(string file, string args)
        {
            try
            {
                Process.Start(new ProcessStartInfo(file, args)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                });
            }
            catch (Exception e) { note.Text = "Could not start it: " + e.Message; }
        }
    }

    class AlertForm : Form
    {
        public AlertForm(Settings settings, Action test)
        {
            Text = "Claude Meter alerts";
            Font = new Font("Segoe UI", 10);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(440, 318);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;

            var intro = new Label { Text = "Warn me when I have this much left:" };
            intro.SetBounds(20, 16, 400, 26);
            Controls.Add(intro);
            var ticks = new List<CheckBox>();
            var amounts = new List<NumericUpDown>();
            for (int i = 0; i < settings.Alerts.Count; i++)
            {
                Alert a = settings.Alerts[i];
                int y = 50 + i * 38;
                var tick = new CheckBox { Text = a.Kind == "session" ? "Session (5 hours)" : "Weekly", Checked = a.On };
                tick.SetBounds(24, y, 200, 28);
                var amount = new NumericUpDown { Minimum = 0, Maximum = 99, Value = Math.Max(0, Math.Min(99, a.Left)) };
                amount.SetBounds(236, y, 70, 28);
                var unit = new Label { Text = "% left" };
                unit.SetBounds(312, y + 3, 90, 26);
                ticks.Add(tick);
                amounts.Add(amount);
                Controls.AddRange(new Control[] { tick, amount, unit });
            }
            var sound = new CheckBox { Text = "Play a sound", Checked = settings.AlertSound };
            sound.SetBounds(24, 208, 300, 28);
            var tryIt = new Button { Text = "Test alert" };
            tryIt.SetBounds(20, 264, 120, 34);
            tryIt.Click += delegate { bool was = settings.AlertSound; settings.AlertSound = sound.Checked; test(); settings.AlertSound = was; };
            var save = new Button { Text = "Save", DialogResult = DialogResult.OK };
            save.SetBounds(210, 264, 100, 34);
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
            cancel.SetBounds(320, 264, 100, 34);
            save.Click += delegate
            {
                for (int i = 0; i < settings.Alerts.Count; i++)
                {
                    Alert a = settings.Alerts[i];
                    if (a.Left != (int)amounts[i].Value) a.Fired = false;
                    a.On = ticks[i].Checked;
                    a.Left = (int)amounts[i].Value;
                }
                settings.AlertSound = sound.Checked;
            };
            Controls.AddRange(new Control[] { sound, tryIt, save, cancel });
            AcceptButton = save;
            CancelButton = cancel;
        }
    }

    class MeterForm : Form
    {
        const int RefreshMinutes = 5;
        const int StaleMinutes = 15;
        const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

        readonly Settings settings = Settings.Load();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        State state = State.Loading;
        Report report;
        string detail = "";
        DateTime readAt = DateTime.MinValue, triedAt = DateTime.MinValue;
        bool busy, again, quitting, updating;
        Updater.Release update;
        DateTime updateCheckedAt = DateTime.MinValue;
        Rectangle seal, close;
        Point downAt, formAt;
        bool down, dragged;
        float scale = 1;

        public MeterForm()
        {
            Text = "Claude Meter";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = settings.OnTop;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = Math.Max(1, g.DpiX / 96f);

            menu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { FillMenu(); e.Cancel = false; };
            menu.Items.Add("...");
            tray.ContextMenuStrip = menu;
            tray.Text = "Claude Meter";
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { if (Visible) HideBar(); else ShowBar(); }
            };
            timer.Interval = 20000;
            timer.Tick += delegate { Tick(); };
            tray.BalloonTipClicked += delegate { ShowBar(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x80000 /* layered */ | 0x80 /* tool window */;
                return p;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (settings.InTray) Hide(); // nothing has been painted yet, so the bar doesn't flash
            Redraw();
            tray.Visible = true;
            timer.Start();
            BeginRead();
            if (settings.CheckUpdates) CheckForUpdate(false);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; HideBar(); return; }
            tray.Visible = false;
            settings.Save();
            base.OnFormClosing(e);
        }

        void ShowBar()
        {
            settings.InTray = false;
            settings.Save();
            Show();
            Redraw();
        }

        void HideBar()
        {
            settings.InTray = true;
            Hide();
            UpdateTray();
            if (!settings.TrayHintShown)
                tray.ShowBalloonTip(10000, "Claude Meter is in the tray",
                    "The number is your week. If you can't see it, click the ^ near the clock and drag it out onto the taskbar.", ToolTipIcon.None);
            settings.TrayHintShown = true;
            settings.Save();
        }

        void Tick()
        {
            var now = DateTime.UtcNow;
            bool due = now - triedAt >= TimeSpan.FromMinutes(RefreshMinutes);
            if (report != null && now - triedAt >= TimeSpan.FromMinutes(1))
                foreach (Limit l in report.Limits)
                    if (l.Expired(now) && l.ResetsAt.Value > triedAt) due = true;
            if (due) BeginRead();
            if (settings.CheckUpdates && now - updateCheckedAt > TimeSpan.FromHours(12)) CheckForUpdate(false);
            Redraw();
        }

        void BeginRead()
        {
            if (busy) { again = true; return; }
            busy = true;
            again = false;
            triedAt = DateTime.UtcNow;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Report r = null;
                string d = "";
                State s;
                try { s = UsageReader.Read(Settings.Dir, out r, out d); }
                catch (Exception e) { s = State.Failed; d = e.Message; }
                try { BeginInvoke((Action)delegate { EndRead(s, r, d); }); }
                catch (InvalidOperationException) { } // closed meanwhile
            });
        }

        void EndRead(State s, Report r, string d)
        {
            busy = false;
            if (again) BeginRead();
            state = s;
            detail = d;
            if (s == State.Ready) { report = r; readAt = DateTime.UtcNow; CheckAlerts(); }
            // Old numbers may belong to an account that is no longer signed in.
            else if (s == State.SignedOut || s == State.NotInstalled) report = null;
            Redraw();
        }

        void CheckAlerts()
        {
            var now = DateTime.UtcNow;
            bool changed = false;
            foreach (Limit l in report.Limits)
            {
                bool fire = false;
                foreach (Alert a in settings.Alerts)
                {
                    bool was = a.Fired;
                    if (a.Check(l, now)) fire = changed = true; // several points passed at once make one alert
                    if (a.Fired != was) changed = true;
                }
                if (fire) ShowAlert(l, now);
            }
            if (changed) settings.Save();
        }

        void ShowAlert(Limit l, DateTime now)
        {
            string text = Painter.Percent(l, false) + " left.";
            if (l.ResetsAt.HasValue) text += " Resets in " + Painter.Countdown(l.ResetsAt.Value, now) + ".";
            Notify(l.Name + " Claude usage is running low", text);
            if (settings.AlertSound) System.Media.SystemSounds.Exclamation.Play();
        }

        void Notify(string title, string text) { tray.ShowBalloonTip(10000, title, text, ToolTipIcon.None); }

        void CheckForUpdate(bool asked)
        {
            updateCheckedAt = DateTime.UtcNow;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Updater.Release r = null;
                bool failed = false;
                try { r = Updater.Latest(); } catch (Exception) { failed = true; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        bool known = update != null;
                        bool newer = r != null && Updater.IsNewer(r.Version, Updater.Current);
                        if (r != null) update = newer && r.Url != null ? r : null;
                        if (update != null && (asked || !known))
                            Notify("Claude Meter " + update.Version + " is ready", "Click the purity seal, then Update.");
                        else if (asked && newer) Notify("Claude Meter " + r.Version + " is almost ready", "GitHub is still preparing the download. Try again in a minute.");
                        else if (asked && failed) Notify("Couldn't check for updates", "No public release was reachable on GitHub.");
                        else if (asked) Notify("Claude Meter is up to date", "You have version " + Updater.Current.ToString(3) + ".");
                    });
                }
                catch (InvalidOperationException) { } // closed meanwhile
            });
        }

        void InstallUpdate()
        {
            if (updating) return;
            updating = true;
            Updater.Release r = update;
            Notify("Updating Claude Meter", "It will restart by itself.");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                try { Updater.Install(r); } catch (Exception e) { problem = e.Message; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        updating = false;
                        if (problem != null) { Notify("The update did not install", problem); return; }
                        settings.Save();
                        Process.Start(Application.ExecutablePath, "--updated");
                        quitting = true;
                        Close();
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        void Redraw()
        {
            if (!IsHandleCreated) return;
            var v = new View
            {
                State = state,
                Report = report,
                Stale = IsStale(),
                ShowUsed = settings.ShowUsed,
                Compact = settings.Compact
            };
            using (var bmp = Painter.Draw(v, scale, out seal, out close))
            {
                if (!down) Location = Place(bmp.Size);
                Native.Paint(Handle, bmp, Location);
            }
            UpdateTray();
        }

        // Keeps the bar's bottom-right corner where it was put, and the bar on a screen.
        Point Place(Size size)
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int right = area.Right - 12, bottom = area.Bottom - 12;
            if (settings.X != int.MinValue)
            {
                right = settings.X;
                bottom = settings.Y;
                area = Screen.FromPoint(new Point(right - size.Width / 2, bottom - size.Height / 2)).Bounds;
            }
            int x = Math.Max(area.Left, Math.Min(right - size.Width, area.Right - size.Width));
            int y = Math.Max(area.Top, Math.Min(bottom - size.Height, area.Bottom - size.Height));
            return new Point(x, y);
        }

        bool IsStale() { return DateTime.UtcNow - readAt > TimeSpan.FromMinutes(StaleMinutes); }

        void UpdateTray()
        {
            Limit week = Weekly();
            double left = week == null ? -1 : 1 - week.Used / 100;
            var lines = new List<string>();
            if (report != null)
                foreach (Limit l in report.Limits)
                    if ((l.Kind == "session" || l.Kind == "weekly_all") && !l.Expired(DateTime.UtcNow))
                        lines.Add(l.Name + " " + Painter.Percent(l, settings.ShowUsed) + (settings.ShowUsed ? " used" : " left")
                            + (l.ResetsAt.HasValue ? ", " + Painter.Countdown(l.ResetsAt.Value, DateTime.UtcNow) : ""));
            string text = lines.Count == 0 ? "Claude Meter" : string.Join("\n", lines.ToArray());
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text; // Windows allows no more
            int size = SystemInformation.SmallIconSize.Width;
            using (var bmp = settings.InTray && week != null
                ? Painter.NumberImage(size, week, settings.ShowUsed, IsStale()) : Painter.IconImage(size, left))
            {
                IntPtr handle = bmp.GetHicon();
                Icon old = tray.Icon;
                using (var temp = Icon.FromHandle(handle)) tray.Icon = (Icon)temp.Clone();
                Native.DestroyIcon(handle);
                if (old != null) old.Dispose();
            }
        }

        Limit Weekly()
        {
            if (report != null)
                foreach (Limit l in report.Limits)
                    if (l.Kind == "weekly_all" && !l.Expired(DateTime.UtcNow)) return l;
            return null;
        }

        void FillMenu()
        {
            menu.Items.Clear();
            if (report != null)
            {
                foreach (Limit l in report.Limits)
                {
                    string t = l.Name + ": " + Painter.Percent(l, settings.ShowUsed) + (settings.ShowUsed ? " used" : " left");
                    if (l.ResetsAt.HasValue) t += ", resets " + l.ResetsAt.Value.ToLocalTime().ToString("ddd d MMM, h:mm tt");
                    menu.Items.Add(t).Enabled = false;
                }
                menu.Items.Add("Updated " + readAt.ToLocalTime().ToString("h:mm tt")).Enabled = false;
            }
            if (state == State.Failed && detail.Length > 0) menu.Items.Add(detail).Enabled = false;
            if (state == State.NoPlanData)
                menu.Items.Add("Claude sent no plan limits. Check your internet, and that this account has a paid plan.").Enabled = false;
            if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());

            if (update != null) Add("Update to " + update.Version, false, delegate { InstallUpdate(); });
            Add(Visible ? "Shrink to tray" : "Show the bar", false, delegate { if (Visible) HideBar(); else ShowBar(); });
            Add("Refresh now", false, delegate { BeginRead(); });
            Add("Open Claude usage page", false, delegate { Process.Start("https://claude.ai/settings/usage"); });
            menu.Items.Add(new ToolStripSeparator());
            Add("Show percent used instead of left", settings.ShowUsed, delegate { settings.ShowUsed = !settings.ShowUsed; });
            Add("Small size", settings.Compact, delegate { settings.Compact = !settings.Compact; });
            Add("Keep on top of other windows", settings.OnTop, delegate { settings.OnTop = !settings.OnTop; TopMost = settings.OnTop; });
            Add("Start with Windows", StartsWithWindows(), delegate { SetStartWithWindows(!StartsWithWindows()); });
            menu.Items.Add(new ToolStripSeparator());
            Add("Alerts...", false, delegate { using (var f = new AlertForm(settings, TestAlert)) f.ShowDialog(); if (report != null) CheckAlerts(); });
            Add("Set up or change account...", false, delegate { OpenSetup(); });
            menu.Items.Add(new ToolStripSeparator());
            Add("Check for updates (" + Updater.Current.ToString(3) + ")", false, delegate { CheckForUpdate(true); });
            Add("Look for updates by itself", settings.CheckUpdates, delegate { settings.CheckUpdates = !settings.CheckUpdates; });
            menu.Items.Add(new ToolStripSeparator());
            Add("Quit", false, delegate { quitting = true; Close(); });
        }

        void Add(string text, bool ticked, Action action)
        {
            var item = new ToolStripMenuItem(text) { Checked = ticked };
            item.Click += delegate
            {
                action();
                if (quitting) return;
                settings.Save();
                Redraw();
            };
            menu.Items.Add(item);
        }

        void TestAlert()
        {
            Notify("Test alert", "This is how a Claude usage warning will look.");
            if (settings.AlertSound) System.Media.SystemSounds.Exclamation.Play();
        }

        void OpenSetup()
        {
            State s = UsageReader.FindClaude() == null ? State.NotInstalled : State.SignedOut;
            using (var f = new SetupForm(s)) f.ShowDialog();
            state = State.Loading;
            BeginRead();
        }

        static bool StartsWithWindows()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && string.Equals(k.GetValue("ClaudeMeter") as string, "\"" + Application.ExecutablePath + "\"", StringComparison.OrdinalIgnoreCase);
        }

        static void SetStartWithWindows(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("ClaudeMeter", "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue("ClaudeMeter", false);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            down = true;
            dragged = false;
            downAt = Cursor.Position;
            formAt = Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = seal.Contains(e.Location) || close.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
            if (!down) return;
            Point c = Cursor.Position;
            if (!dragged && Math.Abs(c.X - downAt.X) + Math.Abs(c.Y - downAt.Y) < 5) return;
            dragged = true;
            Location = new Point(formAt.X + c.X - downAt.X, formAt.Y + c.Y - downAt.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { OpenMenu(); return; }
            if (!down) return;
            down = false;
            if (dragged)
            {
                settings.X = Right;
                settings.Y = Bottom;
                settings.Save();
                Redraw();
            }
            else if (close.Contains(e.Location)) HideBar();
            else if (seal.Contains(e.Location)) OpenMenu();
            else if (report == null)
            {
                if (state == State.NotInstalled || state == State.SignedOut) OpenSetup();
                else { state = State.Loading; BeginRead(); Redraw(); }
            }
            else
            {
                settings.Compact = !settings.Compact;
                settings.Save();
                Redraw();
            }
        }

        void OpenMenu()
        {
            Native.SetForegroundWindow(Handle); // so that a click elsewhere closes the menu
            menu.Show(Cursor.Position);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tray.Dispose(); timer.Dispose(); menu.Dispose(); }
            base.Dispose(disposing);
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref P pos, ref P size, IntPtr src, ref P from, int key, ref Blend b, int flags);

        // Shows a picture with soft edges as the whole window.
        public static void Paint(IntPtr window, Bitmap bmp, Point at)
        {
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
            IntPtr image = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, image);
            try
            {
                var pos = new P { X = at.X, Y = at.Y };
                var size = new P { X = bmp.Width, Y = bmp.Height };
                var from = new P();
                var blend = new Blend { Alpha = 255, Format = 1 };
                UpdateLayeredWindow(window, screen, ref pos, ref size, mem, ref from, 0, ref blend, 2);
            }
            finally
            {
                SelectObject(mem, old);
                DeleteObject(image);
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            using (var single = new Mutex(false, "ClaudeMeter.SingleInstance"))
            {
                bool updated = args.Length > 0 && args[0] == "--updated"; // the old version is still closing
                try { if (!single.WaitOne(updated ? 15000 : 0)) return; }
                catch (AbandonedMutexException) { }
                Updater.CleanUp();
                Native.SetProcessDPIAware();
                Directory.CreateDirectory(Settings.Dir);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MeterForm());
            }
        }
    }
}
