using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

internal sealed partial class Game
{
    // The first column is the rest pose. Each row has two 16-frame cycles.
    private const int FrameWidth = 112, FrameHeight = 200, FootLine = 196;
    private sealed class Outfit : IDisposable
    {
        public string File;
        public string Name;
        public Bitmap Preview;
        public Bitmap Frames;
        public readonly Bitmap[] Views = new Bitmap[3];
        public readonly WalkMotion[] Motions = new WalkMotion[3];

        public Outfit(string file, bool atlas)
        {
            File = file;
            Name = Path.GetFileNameWithoutExtension(file).Substring(3);
            if (atlas)
            {
                Frames = Asset("mine/" + file);
                if (Frames.Width != 33 * FrameWidth || Frames.Height != 3 * FrameHeight)
                    throw new InvalidDataException(file);
                Preview = new Bitmap(68, 120);
                using (var g = Graphics.FromImage(Preview))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(Frames, new Rectangle(0, 0, 68, 120), 0, 0, FrameWidth, FrameHeight, GraphicsUnit.Pixel);
                }
            }
            else
            {
                string[] folders = { "outfit/", "outfit-side/", "outfit-back/" };
                for (int i = 0; i < folders.Length; i++)
                {
                    Views[i] = Asset(folders[i] + file);
                    Motions[i] = new WalkMotion(Views[i], file, i == 1);
                }
                Preview = new Bitmap(Views[0], Views[0].Width * 118 / Views[0].Height, 118);
            }
        }

        public void Draw(Graphics g, int view, float phase, float stride)
        {
            if (Frames != null)
            {
                // The hiking frames already have soft edges, like the cream cap sprites.
                if (!File.StartsWith("04-", StringComparison.Ordinal))
                    g.InterpolationMode = InterpolationMode.Bilinear;
                int step = (int)Math.Round(phase * 8 / Math.PI) % 16;
                int col = stride < .16f ? 0 : step + (stride < .72f ? 17 : 1);
                g.DrawImage(Frames, new Rectangle(-FrameWidth / 2, -FootLine, FrameWidth, FrameHeight),
                    col * FrameWidth, view * FrameHeight, FrameWidth, FrameHeight, GraphicsUnit.Pixel);
                return;
            }
            float bounce = view == 1 ? 0 : (float)(1 - Math.Cos(phase * 2)) * stride * .2f;
            g.TranslateTransform(-Views[view].Width / 2f + (view == 1 ? 0 : (float)Math.Sin(phase) * stride * .6f), -Views[view].Height - bounce);
            Motions[view].Draw(g, phase, stride);
        }

        public void Dispose()
        {
            Preview.Dispose();
            if (Frames != null) Frames.Dispose();
            foreach (var motion in Motions) if (motion != null) motion.Dispose();
            foreach (var image in Views) if (image != null) image.Dispose();
        }
    }

    private sealed class Resident : IDisposable
    {
        public readonly string Name;
        public readonly List<Outfit> Outfits = new List<Outfit>();
        public readonly HashSet<string> Hidden = new HashSet<string>(StringComparer.Ordinal);
        public Outfit Worn;
        public PointF Position;
        public int View; // front, right profile (mirrored for left), back
        public bool Left;
        private readonly string settings;

        public Resident(string name, bool mine, PointF start)
        {
            Name = name;
            Position = start;
            string prefix = mine ? "mine/" : "outfit/";
            foreach (string resource in Assembly.GetExecutingAssembly().GetManifestResourceNames()
                .Where(item => item.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(item => item, StringComparer.Ordinal))
                Outfits.Add(new Outfit(resource.Substring(prefix.Length), mine));
            Worn = mine ? Outfits.First() : Outfits.Find(item => item.File.StartsWith("05-")) ?? Outfits.First();
            settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BirthdayRoom", mine ? "my-wardrobe.txt" : "wardrobe.txt");
            try
            {
                if (!File.Exists(settings)) return;
                string[] saved = File.ReadAllLines(settings);
                if (saved.Length == 0) return;
                Worn = Outfits.Find(item => item.File == saved[0]) ?? Worn;
                Hidden.UnionWith(saved.Skip(1));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllLines(settings, new[] { Worn.File }.Concat(Hidden));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Dispose() { foreach (var outfit in Outfits) outfit.Dispose(); }
    }

    private void OpenWardrobe()
    {
        using (var panel = new Form {
            Text = "我们的衣橱", ClientSize = new Size(626, 445), MinimumSize = new Size(480, 340),
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            BackColor = Cream, ForeColor = BackColor, Font = normal
        })
        {
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
            var grid = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8) };
            panel.Controls.Add(grid);
            panel.Controls.Add(toolbar);
            RenderWardrobe(toolbar, grid, active, false);
            panel.ShowDialog(this);
        }
    }

    private void RenderWardrobe(FlowLayoutPanel toolbar, FlowLayoutPanel grid, Resident owner, bool managing)
    {
        ClearControls(toolbar);
        ClearControls(grid);
        var checks = new Dictionary<Outfit, CheckBox>();
        foreach (var person in new[] { me, yao })
        {
            var tab = AddWardrobeButton(toolbar, person.Name + "的衣橱", delegate { RenderWardrobe(toolbar, grid, person, false); });
            if (person == owner) { tab.BackColor = BackColor; tab.ForeColor = Cream; }
        }
        AddWardrobeButton(toolbar, managing ? "返回换装" : "批量管理", delegate { RenderWardrobe(toolbar, grid, owner, !managing); });
        if (managing)
        {
            AddWardrobeButton(toolbar, "全选", delegate {
                foreach (CheckBox check in checks.Values) check.Checked = true;
            });
            AddWardrobeButton(toolbar, "隐藏所选", delegate { ChangeVisibility(owner, checks, true, toolbar, grid); });
            AddWardrobeButton(toolbar, "恢复所选", delegate { ChangeVisibility(owner, checks, false, toolbar, grid); });
        }
        foreach (Outfit outfit in owner.Outfits)
        {
            bool hidden = owner.Hidden.Contains(outfit.File);
            if (!managing && hidden) continue;
            ButtonBase card = managing ? (ButtonBase)new CheckBox { Appearance = Appearance.Button } : new Button();
            card.Size = new Size(owner == me ? 196 : 139, 172);
            card.Text = outfit.Name + (hidden ? " · 已隐藏" : outfit == owner.Worn ? " · 穿着中" : "");
            card.Image = outfit.Preview;
            card.TextImageRelation = TextImageRelation.ImageAboveText;
            card.FlatStyle = FlatStyle.Flat;
            card.FlatAppearance.BorderColor = Color.FromArgb(177, 128, 87);
            card.FlatAppearance.BorderSize = outfit == owner.Worn ? 2 : 1;
            card.BackColor = outfit == owner.Worn ? Color.FromArgb(255, 218, 156) : Color.FromArgb(255, 246, 228);
            if (managing) checks.Add(outfit, (CheckBox)card);
            else card.Click += delegate {
                owner.Worn = outfit;
                owner.Save();
                Invalidate();
                RenderWardrobe(toolbar, grid, owner, false);
            };
            grid.Controls.Add(card);
        }
        if (grid.Controls.Count == 0)
            grid.Controls.Add(new Label { AutoSize = true, Text = "没有可选装扮，可在批量管理里恢复。" });
    }

    private void ChangeVisibility(Resident owner, Dictionary<Outfit, CheckBox> checks, bool hide, FlowLayoutPanel toolbar, FlowLayoutPanel grid)
    {
        foreach (var item in checks)
        {
            if (!item.Value.Checked) continue;
            if (hide) owner.Hidden.Add(item.Key.File);
            else owner.Hidden.Remove(item.Key.File);
        }
        owner.Save();
        RenderWardrobe(toolbar, grid, owner, true);
    }

    private static Button AddWardrobeButton(Control parent, string text, EventHandler action)
    {
        var button = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat };
        button.Click += action;
        parent.Controls.Add(button);
        return button;
    }

    private static void ClearControls(Control parent)
    {
        while (parent.Controls.Count > 0) parent.Controls[0].Dispose();
    }
}
