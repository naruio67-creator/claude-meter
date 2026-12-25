// The progress of the person's own projects. Each project is a small text file in Documents\Claude Projects,
// so the person, Claude or any other program can keep it up to date.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ClaudeMeter
{
    class Project
    {
        public string Name = "", Path;
        public int Percent;
        public int Done, Total; // steps ticked off; Total 0 means the number was entered by hand

        public static readonly string Dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Claude Projects");

        static readonly Regex Step = new Regex(@"^[ \t]*(?:[-*+]|\d+[.)])[ \t]+\[([ xX])\][ \t]+\S", RegexOptions.Multiline);
        static readonly Regex Line = new Regex(@"^([ \t#>*_-]*progress[ \t*_]*:[ \t*_]*)(\d{1,3})([ \t]*%)", RegexOptions.Multiline | RegexOptions.IgnoreCase);

        // Null when the text says nothing about progress.
        public static Project Parse(string name, string text)
        {
            var p = new Project { Name = name };
            foreach (Match m in Step.Matches(text))
            {
                p.Total++;
                if (m.Groups[1].Value != " ") p.Done++;
            }
            if (p.Total > 0) { p.Percent = p.Done * 100 / p.Total; return p; } // rounded down: 100 means finished
            Match line = Line.Match(text);
            if (!line.Success) return null;
            p.Percent = Math.Min(100, int.Parse(line.Groups[2].Value));
            return p;
        }

        public static List<Project> Load(string dir)
        {
            var list = new List<Project>();
            if (!Directory.Exists(dir)) return list;
            string[] files = Directory.GetFiles(dir);
            Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
            foreach (string file in files)
            {
                string kind = System.IO.Path.GetExtension(file).ToLowerInvariant();
                if (kind != ".md" && kind != ".txt") continue;
                try
                {
                    if (new FileInfo(file).Length > 500000) continue;
                    Project p = Parse(System.IO.Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
                    if (p == null) continue;
                    p.Path = file;
                    list.Add(p);
                }
                catch (IOException) { } // being saved right now: it is read again soon
                catch (UnauthorizedAccessException) { }
                if (list.Count == 30) break;
            }
            return list;
        }

        // Returns what went wrong, or null.
        public static string Add(string dir, string name)
        {
            var clean = new StringBuilder();
            foreach (char c in name.Trim()) if (Array.IndexOf(System.IO.Path.GetInvalidFileNameChars(), c) < 0) clean.Append(c);
            name = clean.ToString().Trim(' ', '.');
            if (name.Length == 0) return "Type a name for the project first.";
            if (name.Length > 60) name = name.Substring(0, 60).Trim();
            try
            {
                Directory.CreateDirectory(dir);
                using (var s = new FileStream(System.IO.Path.Combine(dir, name + ".md"), FileMode.CreateNew))
                using (var w = new StreamWriter(s)) w.Write("# " + name + "\r\n\r\nProgress: 0%\r\n");
                return null;
            }
            catch (IOException) { return "There is already a project with that name, or its file can't be made."; }
            catch (Exception e) { return e.Message; }
        }

        // Changes only the number, and leaves the rest of the file as it is.
        public void SetPercent(int percent)
        {
            string text = File.ReadAllText(Path);
            File.WriteAllText(Path, Line.Replace(text, m => m.Groups[1].Value + percent + m.Groups[3].Value, 1));
        }
    }

    class ProjectForm : IronForm
    {
        const int Rows = 8;
        readonly Settings settings;
        readonly string dir;
        readonly List<Action> apply = new List<Action>();
        string note = "";

        public ProjectForm(Settings settings, string dir) : base("Projects", 520, 400)
        {
            this.settings = settings;
            this.dir = dir;
            Build();
            FormClosing += delegate { Apply(); };
        }

        void Apply()
        {
            foreach (Action a in apply)
                try { a(); }
                catch (Exception e) { note = e.Message; }
            apply.Clear();
        }

        void Build()
        {
            SuspendLayout();
            while (Controls.Count > 0) Controls[0].Dispose();
            List<Project> projects = Project.Load(dir);
            int rows = Math.Min(Rows, projects.Count);
            float y = 134 + Math.Max(1, rows) * 38;
            ClientSize = new Size(Iron.Px(520), Iron.Px(y + 184));
            Put(new IronLabel { Text = "Tick the projects to show. If a project's file holds a checklist, its progress counts itself." }, 34, 74, 452, 56);
            if (rows == 0) Put(new IronLabel { Text = "No projects yet. Type a name below and click Add.", Ink = Painter.Good }, 34, 138, 452, 26);
            for (int i = 0; i < rows; i++)
            {
                Project p = projects[i];
                bool shown = !settings.HiddenProjects.Contains(p.Name);
                var tick = Put(new IronCheck(Painter.Short(p.Name, 26), shown), 34, 134 + i * 38, 290, 32);
                IronNumber number = null;
                if (p.Total == 0) number = Put(new IronNumber(p.Percent) { Max = 100 }, 340, 134 + i * 38, 146, 32);
                else Put(new IronLabel { Text = p.Done + " of " + p.Total + " steps, " + p.Percent + "%", Ink = Painter.Good }, 340, 141 + i * 38, 146, 24);
                if (number != null) number.Value = p.Percent;
                apply.Add(delegate
                {
                    settings.HiddenProjects.Remove(p.Name);
                    if (!tick.Checked) settings.HiddenProjects.Add(p.Name);
                    if (number != null && number.Value != p.Percent) p.SetPercent(number.Value);
                });
            }
            var frame = Put(new IronField(), 34, y + 6, 336, 34);
            var add = Put(new IronButton("Add"), 382, y + 6, 104, 34);
            add.Click += delegate
            {
                note = "";
                Apply();
                note = Project.Add(dir, frame.Box.Text) ?? note;
                BeginInvoke((Action)Build); // the button itself is replaced
            };
            Put(new IronLabel { Text = "Seconds before the next project:" }, 34, y + 60, 300, 24);
            var seconds = Put(new IronNumber(settings.RotateSeconds) { Min = 3, Max = 60, Unit = "s" }, 340, y + 54, 146, 32);
            apply.Add(delegate { settings.RotateSeconds = seconds.Value; });
            string more = projects.Count > Rows ? (projects.Count - Rows) + " more in the folder." : "";
            Put(new IronLabel { Text = note.Length > 0 ? note : more, Ink = Painter.Good }, 34, y + 94, 452, 40);
            var open = Put(new IronButton("Open folder"), 34, y + 136, 140, 36);
            open.Click += delegate
            {
                try { Directory.CreateDirectory(dir); Process.Start(dir); }
                catch (Exception) { }
            };
            var done = Put(new IronButton("Done") { DialogResult = DialogResult.OK }, 382, y + 136, 104, 36);
            CancelButton = done;
            AcceptButton = add;
            ResumeLayout();
            Dress();
            ActiveControl = frame.Box;
        }
    }

    // A box to type in.
    class IronField : Panel
    {
        public readonly TextBox Box = new TextBox();

        public IronField()
        {
            Box.BorderStyle = BorderStyle.None;
            Box.MaxLength = 60;
            Box.BackColor = Iron.Glass;
            Box.ForeColor = Painter.Good;
            Box.Font = new Font("Segoe UI", 15 * Iron.Scale, FontStyle.Regular, GraphicsUnit.Pixel);
            Controls.Add(Box);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Box.SetBounds(Iron.Px(12), (Height - Box.PreferredHeight) / 2, Width - Iron.Px(24), Box.PreferredHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Iron.Metal);
            Painter.Smooth(e.Graphics);
            Iron.Frame(e.Graphics, new RectangleF(1, 1, Width - 3, Height - 3), Iron.Glass, Painter.Brass, 5 * Iron.Scale);
        }
    }
}
