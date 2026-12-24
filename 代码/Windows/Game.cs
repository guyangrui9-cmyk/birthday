using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class Game : Form
{
    private const int GridWidth = 1440;
    private const int GridHeight = 810;
    private const float ResidentScale = 1.25f;
    private readonly Bitmap frame = new Bitmap(GridWidth, GridHeight);
    private readonly Bitmap room = Asset("room.png");
    private readonly Bitmap map = Asset("map.png");
    private readonly Bitmap dog = Asset("dog.png");
    private readonly Resident me = new Resident("我", true, new PointF(.53f, .735f));
    private readonly Resident yao = new Resident("刘瑶", false, new PointF(.43f, .735f));
    private Resident active;
    private Resident Other { get { return active == me ? yao : me; } }
    private readonly HashSet<Keys> keys = new HashSet<Keys>();
    private readonly Timer timer = new Timer { Interval = 16 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Font heading = new Font("Microsoft YaHei UI", 19, FontStyle.Bold);
    private readonly Font normal = new Font("Microsoft YaHei UI", 11);
    private static readonly Color Cream = Color.FromArgb(255, 237, 207);
    private static readonly RectangleF[] obstacles = {
        new RectangleF(.045f, .535f, .185f, .405f), new RectangleF(.70f, .68f, .21f, .23f),
        new RectangleF(.16f, .48f, .16f, .07f),
        new RectangleF(.81f, .54f, .135f, .155f), new RectangleF(.375f, .80f, .10f, .10f)
    };
    private static readonly PointF[] targets = { new PointF(.45f,.52f), new PointF(.675f,.74f), new PointF(.43f,.765f), new PointF(.79f,.52f) };
    private static readonly RectangleF[] hotspots = {
        new RectangleF(.343f,.15f,.217f,.20f), new RectangleF(.75f,.635f,.08f,.155f), new RectangleF(.375f,.79f,.10f,.12f), new RectangleF(.72f,.10f,.14f,.38f)
    };
    private static readonly string[] labels = { "世界旅行地图", "生日礼物", "摸摸小狗", "衣橱" };
    private float phase;
    private float stride;
    private double lastTick;

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (Game game = new Game())
        {
            if (Array.IndexOf(args, "--self-test") >= 0)
                return game.SelfTest() ? 0 : 1;
            Application.Run(game);
        }
        return 0;
    }

    private Game()
    {
        active = me;
        Text = "我们的小屋";
        ClientSize = new Size(1080, 690);
        MinimumSize = new Size(560, 400);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(36, 23, 21);
        DoubleBuffered = true;
        ResizeRedraw = true;
        KeyPreview = true;
        Deactivate += delegate { keys.Clear(); };
        timer.Tick += delegate {
            double now = clock.Elapsed.TotalSeconds;
            UpdatePosition((float)Math.Min(now - lastTick, .04));
            lastTick = now;
            Invalidate();
        };
        Shown += delegate { timer.Start(); };
    }

    private static Bitmap Asset(string name)
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var image = Image.FromStream(stream))
            return name == "room.png" ? new Bitmap(image, GridWidth, GridHeight) : new Bitmap(image);
    }

    private RectangleF Scene()
    {
        float width = Math.Min(ClientSize.Width - 40, (ClientSize.Height - 106) * GridWidth / (float)GridHeight);
        float height = width * GridHeight / (float)GridWidth;
        return new RectangleF((float)Math.Floor((ClientSize.Width - width) / 2), (float)Math.Floor((ClientSize.Height - height) / 2), width, height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        RectangleF scene = Scene();
        Graphics g = e.Graphics;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        using (Graphics pixels = Graphics.FromImage(frame))
        {
            pixels.InterpolationMode = InterpolationMode.NearestNeighbor;
            pixels.PixelOffsetMode = PixelOffsetMode.Half;
            pixels.DrawImageUnscaled(inGamingRoom ? gamingRoom : room, 0, 0);
            DrawFootShadow(pixels, me);
            DrawFootShadow(pixels, yao);
            if (inGamingRoom) DrawGamingBadges(pixels);
            else
            {
                var spot = hotspots[2];
                int center = (int)Math.Round((spot.X + spot.Width / 2) * GridWidth);
                int feet = (int)Math.Round(spot.Bottom * GridHeight) - 3;
                using (var shadow = new SolidBrush(Color.FromArgb(90, 83, 40, 26)))
                    pixels.FillEllipse(shadow, center - 64, feet - 18, 116, 23);
                pixels.DrawImageUnscaled(dog, center - dog.Width / 2, feet - dog.Height);
            }
            var first = active.Position.Y < Other.Position.Y ? active : Other;
            DrawResident(pixels, first);
            DrawResident(pixels, first == me ? yao : me);
        }
        if (scene.Width != GridWidth) g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(frame, scene);
        using (var border = new Pen(Color.FromArgb(188, 130, 85), 2))
        using (var brush = new SolidBrush(Cream))
        {
            g.DrawRectangle(border, scene.X, scene.Y, scene.Width, scene.Height);
            g.DrawString(Text, heading, brush, scene.X, scene.Y - 42);
            string status = "正在控制  " + active.Name;
            g.DrawString(status, normal, brush, scene.Right - g.MeasureString(status, normal).Width, scene.Y - 31);
            string controls = "WASD / 方向键移动    Tab 切换角色    C 衣橱    E 互动";
            SizeF size = g.MeasureString(controls, normal);
            g.DrawString(controls, normal, brush, (ClientSize.Width - size.Width) / 2, scene.Bottom + 15);
            int target = Nearest();
            if (target >= 0)
            {
                string hint = "E  ·  " + InteractionLabel(target);
                SizeF hintSize = g.MeasureString(hint, normal);
                float x = (ClientSize.Width - hintSize.Width) / 2;
                using (var background = new SolidBrush(BackColor))
                    g.FillRectangle(background, x - 8, scene.Bottom - 42, hintSize.Width + 16, 29);
                g.DrawString(hint, normal, brush, x, scene.Bottom - 39);
            }
        }
    }

    // Keep both shadows underneath the sprites and fixed to the floor through each step.
    private static void DrawFootShadow(Graphics g, Resident person)
    {
        float x = (float)Math.Round(GridWidth * person.Position.X);
        float y = (float)Math.Round(GridHeight * person.Position.Y);
        float radius = (person.View == 1 ? 29 : 32) * ResidentScale;
        using (var soft = new SolidBrush(Color.FromArgb(42, 83, 40, 26)))
        using (var contact = new SolidBrush(Color.FromArgb(51, 83, 40, 26)))
        {
            g.FillEllipse(soft, x - radius, y - 10, 2 * radius, 17);
            g.FillEllipse(contact, x - radius * .77f, y - 7, radius * 1.54f, 11);
        }
    }

    private void DrawResident(Graphics g, Resident person)
    {
        var state = g.Save();
        g.TranslateTransform((float)Math.Round(GridWidth * person.Position.X), (float)Math.Round(GridHeight * person.Position.Y));
        // Scale around the feet, including the mirrored walking poses.
        g.ScaleTransform(person.View == 1 && person.Left ? -ResidentScale : ResidentScale, ResidentScale);
        person.Worn.Draw(g, person.View, phase, person == active ? stride : 0f);
        g.Restore(state);
    }

    private void SwitchResident()
    {
        active = Other;
        phase = stride = 0;
        Invalidate();
    }

    private bool Walkable(float x, float y)
    {
        if (x < (inGamingRoom ? .10f : .075f) || x > (inGamingRoom ? .94f : .91f) || y < (inGamingRoom ? .63f : .515f) || y > .96f) return false;
        RectangleF feet = new RectangleF(x - .014f, y - .022f, .028f, .044f);
        foreach (RectangleF obstacle in inGamingRoom ? gamingObstacles : obstacles)
            if (feet.IntersectsWith(obstacle)) return false;
        return true;
    }

    private bool CanStep(float x, float y)
    {
        // Leave a little space at the feet while allowing the sprites to pass in depth.
        float dx = (x - Other.Position.X) * GridWidth / (80f * ResidentScale);
        float dy = (y - Other.Position.Y) * GridHeight / (25f * ResidentScale);
        return dx * dx + dy * dy >= 1 && Walkable(x, y);
    }

    private void UpdatePosition(float seconds)
    {
        int dx = Axis(Keys.Right, Keys.D) - Axis(Keys.Left, Keys.A);
        int dy = Axis(Keys.Down, Keys.S) - Axis(Keys.Up, Keys.W);
        if (dx != 0) { active.Left = dx < 0; active.View = 1; }
        else if (dy != 0) active.View = dy < 0 ? 2 : 0;
        float step = seconds * .19f / (float)Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        PointF before = active.Position;
        float x = active.Position.X + dx * step;
        float y = active.Position.Y + dy * step * GridWidth / (float)GridHeight;
        if (CanStep(x, active.Position.Y)) active.Position.X = x;
        if (CanStep(active.Position.X, y)) active.Position.Y = y;
        bool moving = before != active.Position;
        stride += ((moving ? 1f : 0f) - stride) * Math.Min(1f, seconds * 12f);
        if (stride < .001f) { stride = 0; phase = 0; }
        else phase += seconds * 8f;
    }

    private int Axis(Keys primary, Keys alternate)
    {
        return keys.Contains(primary) || keys.Contains(alternate) ? 1 : 0;
    }

    private int Nearest()
    {
        if(DoorNearby()==4) return 4;
        if(inGamingRoom) return -1;
        int index = -1;
        float best = .085f * .085f;
        for (int i = 0; i < targets.Length; i++)
        {
            float dx = targets[i].X - active.Position.X;
            if (i == 0) dx = Math.Max(0, Math.Abs(dx) - .047f);
            float dy = (targets[i].Y - active.Position.Y) * GridHeight / (float)GridWidth;
            float distance = dx * dx + dy * dy;
            if (distance < best) { best = distance; index = i; }
        }
        return index;
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return keyData == Keys.Tab || (keyData >= Keys.Left && keyData <= Keys.Down) || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        bool added = keys.Add(e.KeyCode);
        if (added && e.KeyData == Keys.Tab) { SwitchResident(); e.Handled = true; }
        if (added && e.KeyCode == Keys.C) Interact(3);
        if (added && e.KeyCode == Keys.E) Interact(Nearest());
        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        keys.Remove(e.KeyCode);
        base.OnKeyUp(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        RectangleF scene = Scene();
        var point = new PointF((e.X - scene.X) / scene.Width, (e.Y - scene.Y) / scene.Height);
        float otherX = Math.Abs(point.X - Other.Position.X) * GridWidth / ResidentScale;
        float otherY = (Other.Position.Y - point.Y) * GridHeight / ResidentScale;
        int height = Other.Worn.Frames != null ? FootLine : Other.Worn.Views[Other.View].Height;
        if (otherX < 39 && otherY >= 0 && otherY < height) { SwitchResident(); return; }
        if((inGamingRoom ? GamingDoor : LivingDoor).Contains(point)) { ChangeRoom(); return; }
        if(inGamingRoom) return;
        for (int i = 0; i < hotspots.Length; i++)
            if (hotspots[i].Contains(point)) { Interact(i); break; }
        base.OnMouseClick(e);
    }

    private void Interact(int id)
    {
        if (id < 0) return;
        if(id==4) { ChangeRoom(); return; }
        keys.Clear();
        if (id == 0)
        {
            timer.Stop();
            try { using (var journal = new TravelJournal(map)) journal.ShowDialog(this); }
            finally { timer.Start(); }
            return;
        }
        if (id == 3) { OpenWardrobe(); return; }
        using (var panel = new Form {
            Text = labels[id], ClientSize = new Size(440, 155),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            BackColor = Cream, ForeColor = BackColor, Font = normal
        })
        {
            var close = new Button { Text = "返回", Bounds = new Rectangle(340, panel.ClientSize.Height - 44, 80, 30), DialogResult = DialogResult.Cancel };
            panel.CancelButton = close;
            panel.Controls.Add(close);
            var message = new Label { Bounds = new Rectangle(20, 25, 400, 56) };
            panel.Controls.Add(message);
            if (id == 1)
            {
                message.Text = "桌上的礼物是给你的。";
                var unwrap = new Button { Text = "拆开礼物", Bounds = new Rectangle(20, 93, 110, 32) };
                unwrap.Click += delegate {
                    message.Text = "生日快乐！愿我们再一起去很多很多地方。";
                    unwrap.Enabled = false;
                };
                panel.Controls.Add(unwrap);
                panel.AcceptButton = unwrap;
            }
            else
            {
                panel.Controls.Add(new PictureBox {
                    Image = dog, SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(17, 23, 138, 93)
                });
                message.Bounds = new Rectangle(172, 34, 252, 62);
                message.TextAlign = ContentAlignment.MiddleLeft;
                message.Text = "它摇了摇尾巴，往你手心里蹭了蹭。";
            }
            panel.ShowDialog(this);
        }
    }

    private bool SelfTest()
    {
        if (room.Width != GridWidth || room.Height != GridHeight || map.Width < 100) return false;
        if (dog.Width > hotspots[2].Width * GridWidth || dog.Height > hotspots[2].Height * GridHeight) return false;
        if (me.Outfits.Count < 6 || yao.Outfits.Count < 21 || me.Worn == null || yao.Worn == null) return false;
        foreach (var outfit in yao.Outfits)
            foreach (var image in outfit.Views) if (image.Height != 177) return false;
        for (int i = 0; i < 2; i++)
        {
            PointF before = active.Position;
            PointF parked = Other.Position;
            if (!TestRoomTravel()) return false;
            keys.Add(Keys.Left); UpdatePosition(.04f); keys.Clear();
            if (active.Position.X >= before.X || Other.Position != parked || !active.Left || active.View != 1) return false;
            active.Position = before;
            SwitchResident();
            if (active.Position != parked || stride != 0) return false;
        }
        if (active != me) return false;
        keys.Add(Keys.Right);
        for (int i = 0; i < 120; i++) UpdatePosition(.016f);
        keys.Clear();
        bool movement = active.Position.X > .66f && active.Position.X <= .687f && Nearest() == 1;
        foreach (PointF target in targets) if (!Walkable(target.X, target.Y)) return false;
        foreach (RectangleF obstacle in inGamingRoom ? gamingObstacles : obstacles)
            if (Walkable(obstacle.X + obstacle.Width / 2, obstacle.Y + obstacle.Height / 2)) return false;
        if (active.View != 1 || active.Left) return false;
        keys.Add(Keys.Left); UpdatePosition(.016f); keys.Clear();
        if (active.View != 1 || !active.Left) return false;
        UpdatePosition(.016f);
        if (active.View != 1) return false; // Idle keeps the last horizontal view.
        keys.Add(Keys.Up); UpdatePosition(.016f); keys.Clear();
        if (active.View != 2) return false;
        keys.Add(Keys.Down); UpdatePosition(.016f); keys.Clear();
        return movement && active.View == 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            me.Dispose();
            yao.Dispose();
            frame.Dispose();
            room.Dispose();
            gamingRoom.Dispose();
            map.Dispose();
            dog.Dispose();
            heading.Dispose();
            normal.Dispose();
        }
        base.Dispose(disposing);
    }
}
