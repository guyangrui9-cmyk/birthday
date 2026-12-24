using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

// Map coordinates are fractions of an equirectangular world, independent of zoom and window size.
internal sealed partial class TravelJournal : Form
{
    private static readonly Color Paper = Color.FromArgb(255, 241, 211);
    private static readonly Color Ink = Color.FromArgb(66, 40, 32);
    private static readonly Color Wine = Color.FromArgb(125, 47, 46);
    private static readonly Color Ocean = Color.FromArgb(53, 81, 85);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly Font body = new Font("Microsoft YaHei UI", 10);
    private readonly Font heading = new Font("Microsoft YaHei UI", 16, FontStyle.Bold);
    private readonly Font small = new Font("Microsoft YaHei UI", 9, FontStyle.Bold);
    private readonly Label title = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly FlowLayoutPanel tools = new FlowLayoutPanel { WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly FlowLayoutPanel strip = new FlowLayoutPanel { WrapContents = false, AutoScroll = true };
    private sealed class Surface : Panel
    {
        internal Surface() { DoubleBuffered = ResizeRedraw = true; }
    }
    private readonly Surface surface = new Surface();
    private readonly Bitmap world, east;
    private bool focused = true;
    private static readonly PointF TripCenter = new PointF(296.7f/360,58.45f/180);
    private readonly string root;
    private readonly List<Place> stops = new List<Place>();
    private readonly Dictionary<RectangleF,Place> tags = new Dictionary<RectangleF,Place>();
    private static readonly PointF Middle = new PointF(.5f,.5f);
    private PointF center = Middle, dragCenter;
    private Point down;
    private bool moved;
    private float scale = 1;
    private Place current;
    private int index;
    private readonly Label counter = new Label { TextAlign = ContentAlignment.MiddleCenter, Width = 106, Height = 36 };

    private sealed class Place
    {
        public string Name, Folder;
        public bool Featured;
        public PointF At;
        public List<string> Photos = new List<string>();
        public string Label { get { return Name + "  ·  " + Photos.Count + " 张"; } }
    }

    internal TravelJournal(Bitmap map) : this(map, Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BirthdayRoom", "Travel")) { }

    internal TravelJournal(Bitmap map, string library)
    {
        world = map;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("east.png"))
        using (var img = Image.FromStream(stream)) east = new Bitmap(img);
        root = library;
        Text = "世界旅行地图";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MinimizeBox = false;
        BackColor = Paper; ForeColor = Ink; Font = body;
        MinimumSize = new Size(660, 455);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(Math.Min(1060, area.Width - 48), Math.Min(664, area.Height - 68));
        title.Font = heading;
        surface.BackColor = Ocean;
        Controls.AddRange(new Control[] { title, tools, surface, strip });
        Resize += delegate { Arrange(); };
        surface.Paint += PaintSurface;
        surface.MouseDown += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left) return;
            if (current != null) { StartSlide(e.Location); return; }
            down = e.Location; moved = false; surface.Capture = true;
        };
        surface.MouseMove += delegate(object sender, MouseEventArgs e) {
            if (current != null) { DragSlide(e.Location); return; }
            if (surface.Capture && e.Button == MouseButtons.Left)
            {
                int dx = down.X - e.X, dy = down.Y - e.Y;
                if (!moved && Math.Abs(dx) + Math.Abs(dy) < 5) return;
                RectangleF r = MapRect();
                if (!moved) dragCenter = center;
                moved = true; focused = false;
                center = new PointF(dragCenter.X + dx / r.Width, dragCenter.Y + dy / r.Height);
                surface.Cursor = Cursors.SizeAll; surface.Invalidate();
            }
            else surface.Cursor = Hit(e.Location) == null ? Cursors.Cross : Cursors.Hand;
        };
        surface.MouseUp += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left) return;
            if (current != null) { EndSlide(e.Location); return; }
            surface.Capture = false;
            if (moved) return;
            var hit = Hit(e.Location);
            if (hit != null) { if (Grouped() && hit.Featured) FocusTrips(); else Album(hit); return; }
            RectangleF r = MapRect();
            if (r.Contains(e.Location)) Pick(new PointF((e.X - r.X) / r.Width, (e.Y - r.Y) / r.Height));
        };
        MouseWheel += delegate(object sender, MouseEventArgs e) {
            Point p = surface.PointToClient(PointToScreen(e.Location));
            if (current == null && surface.ClientRectangle.Contains(p)) Zoom(e.Delta > 0 ? 1.4f : 1/1.4f, p);
        };
        InitAnimation();
        LoadPlaces();
        Board();
    }

    private void Arrange()
    {
        int top = Math.Max(64, tools.PreferredSize.Height + 16);
        tools.Location = new Point(ClientSize.Width - tools.PreferredSize.Width - 14, (top-tools.PreferredSize.Height)/2);
        title.Bounds = new Rectangle(19, 0, Math.Max(1, tools.Left - 26), top);
        if (current == null) title.Text = title.Width<170 ? "旅行足迹" : "我们的旅行足迹";
        surface.Bounds = new Rectangle(16, top, ClientSize.Width - 32, ClientSize.Height - top - 72);
        strip.Bounds = new Rectangle(13, ClientSize.Height - 64, ClientSize.Width - 26, 61);
    }

    private static Button ActionButton(Control parent, string text, Action action, bool main = false)
    {
        var b = new Button { AutoSize = true, Height = 36, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Text = text, Padding = new Padding(9,5,9,5), FlatStyle = FlatStyle.Flat,
            BackColor = main ? Wine : Color.FromArgb(242,220,182), ForeColor = main ? Paper : Ink,
            UseMnemonic = false, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.Click += delegate { action(); };
        parent.Controls.Add(b);
        return b;
    }

    private void ResetLayout()
    {
        strip.Controls.Remove(counter);
        foreach (var bar in new[] { tools, strip })
            while (bar.Controls.Count != 0) bar.Controls[0].Dispose();
        ReleaseCards();
        surface.Invalidate();
    }

    private void Board()
    {
        current = null; ResetLayout();
        surface.BackColor = Ocean; surface.Cursor = Cursors.Cross;
        ActionButton(tools,"−",delegate { Zoom(.5f, Midpoint()); });
        ActionButton(tools,"＋",delegate { Zoom(2f, Midpoint()); });
        ActionButton(tools,"看全图",delegate { focused = false; center = Middle; scale = 1; surface.Invalidate(); });
        ActionButton(tools,"看足迹",FocusTrips,true);
        ActionButton(tools,"＋ 添加地点",delegate { Pick(null); });
        ActionButton(tools,"返回小屋",Close);
        foreach (Place p in stops)
        {
            var place = p;
            ActionButton(strip,p.Label,delegate { Album(place); }).Padding = new Padding(2,5,2,5);
        }
        Arrange();
    }

    private Point Midpoint() { return new Point(surface.Width/2, surface.Height/2); }
    private static float Clamp(float x, float half) { return Math.Max(half, Math.Min(1-half, x)); }
    private void FocusTrips() { focused = true; surface.Invalidate(); }
    private RectangleF MapRect()
    {
        if (focused)
        {
            center = TripCenter;
            float width = Math.Min(surface.Width / 14f, surface.Height / 8.25f) * 360;
            scale = Math.Min(32, width / Math.Max(1, Math.Min(surface.Width, surface.Height*2)));
        }
        float w = Math.Max(2, Math.Min(surface.Width, 2*surface.Height) * scale), h = w/2;
        center = new PointF(Clamp(center.X, Math.Min(.5f,surface.Width/(2*w))),
                            Clamp(center.Y, Math.Min(.5f,surface.Height/(2*h))));
        return new RectangleF(surface.Width/2f-center.X*w, surface.Height/2f-center.Y*h, w, h);
    }
    private void Zoom(float factor, Point focus)
    {
        var r = MapRect(); focused = false;
        float next = Math.Max(1,Math.Min(32,scale*factor));
        center.X += (focus.X - surface.Width/2f) * (1-scale/next) / r.Width;
        center.Y += (focus.Y - surface.Height/2f) * (1-scale/next) / r.Height;
        scale = next;
        surface.Invalidate();
    }
    private static PointF ScreenPoint(PointF at, RectangleF r)
    {
        return new PointF(r.Left + at.X*r.Width, r.Top + at.Y*r.Height);
    }

    private bool Grouped() { return !focused && scale < 7; }
    private PointF Pin(Place stop, RectangleF r)
    {
        return ScreenPoint(Grouped() && stop.Featured ? TripCenter : stop.At, r);
    }

    // Keep the tips at their true coordinates even when the two pin heads would touch.
    private float Lean(Place stop,RectangleF r)
    {
        if (!stop.Featured || Grouped()) return 0;
        int side = stop.Name=="泰州" ? 1 : stop.Name=="扬州" ? -1 : 0;
        return side * Math.Max(0, (29-r.Width*(.833056f-.831750f))/2);
    }

    private Place Hit(Point point)
    {
        RectangleF r = MapRect();
        var tag = tags.FirstOrDefault(t=>t.Key.Contains(point)).Value;
        if (tag != null) return tag;
        Place best = null;
        float nearest = 360;
        foreach (var stop in stops)
        {
            var pin = Pin(stop,r);
            float x = pin.X + Lean(stop,r) - point.X, y = pin.Y - point.Y - 13;
            if (x*x + y*y < nearest) { best = stop; nearest = x*x + y*y; }
        }
        return best;
    }

    private void PaintSurface(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (current != null) { PaintAlbum(g); return; }
        RectangleF r = MapRect();
        var visible = RectangleF.Intersect(r, surface.ClientRectangle);
        // Use a more detailed sheet only when it covers the entire viewport.
        var sheet = new RectangleF(r.X+r.Width*278/360,r.Y+r.Height*48/180,r.Width*38/360,r.Height*22/180);
        var image = world; var rect = r;
        if (sheet.Contains(visible)) { image = east; rect = sheet; }
        g.DrawImage(image,visible,new RectangleF((visible.X-rect.X)/rect.Width*image.Width,(visible.Y-rect.Y)/rect.Height*image.Height,
            visible.Width/rect.Width*image.Width,visible.Height/rect.Height*image.Height),GraphicsUnit.Pixel);
        using(var brush = new SolidBrush(Color.FromArgb(148, Ink)))
        using(var thread = new Pen(Color.FromArgb(160,Wine),1.6f) { DashStyle = DashStyle.Dash })
        {
            if (scale < 3)
                foreach(var label in new[] { "北 美 洲", "南 美 洲", "欧 洲", "非 洲", "亚 洲", "大 洋 洲", "南 极 洲" }
                    .Zip(new[] { new PointF(.211f,.226f),new PointF(.337f,.561f),new PointF(.538f,.213f),new PointF(.553f,.455f),
                        new PointF(.751f,.241f),new PointF(.872f,.647f),new PointF(.544f,.961f) },(name,pt)=>new { name, pt }))
                {
                    var pos = ScreenPoint(label.pt,r);
                    var size = g.MeasureString(label.name,small);
                    g.DrawString(label.name,small,brush,pos.X-size.Width/2,pos.Y-size.Height/2);
                }
            var route = stops.Where(p=>!p.Featured).Select(p=>ScreenPoint(p.At,r)).ToArray();
            for(int i=1;i<route.Length;i++)
            {
                var a = route[i-1]; var b = route[i];
                if (Math.Abs(a.X-b.X) <= r.Width/2) g.DrawLine(thread,a,b);
                else
                {
                    var west = a.X < b.X ? a : b;
                    var eastEnd = a.X < b.X ? b : a;
                    float span = (r.Right-eastEnd.X) + (west.X-r.Left);
                    float y = span > 0 ? eastEnd.Y + (west.Y-eastEnd.Y)*(r.Right-eastEnd.X)/span : eastEnd.Y;
                    g.DrawLine(thread,eastEnd,new PointF(r.Right,y));
                    g.DrawLine(thread,new PointF(r.Left,y),west);
                }
            }
        }
        DrawStops(g,r);
    }

    private void DrawStops(Graphics g,RectangleF r)
    {
        tags.Clear();
        bool cluster = Grouped();
        var list = stops.Where((p,i)=>!cluster || !p.Featured || i==0).ToArray();
        var pins = list.Select(s=>Pin(s,r)).ToArray();
        using(var red = new SolidBrush(Color.FromArgb(222,48,49)))
        using(var paper = new SolidBrush(Color.FromArgb(255,249,230)))
        using(var text = new SolidBrush(Wine))
        using(var shade = new SolidBrush(Color.FromArgb(55,Ink)))
        using(var rim = new Pen(Color.FromArgb(255,250,228),2.7f))
        {
            for(int i=0;i<pins.Length;i++)
            {
                float tip=pins[i].X,x=tip+Lean(list[i],r),y=pins[i].Y;
                if(x < -12 || y < 0 || x > surface.Width+12 || y > surface.Height+28) continue;
                string name = cluster && list[i].Featured ? stops.Count(s=>s.Featured)+" 站" : list[i].Name;
                var size = g.MeasureString(name,small);
                float w = size.Width + 19, h = size.Height + 7;
                var left = new RectangleF(x-w-16,y-16-h/2,w,h);
                var right = new RectangleF(x+16,y-16-h/2,w,h);
                var above = new RectangleF(x-w/2,y-h-33,w,h);
                var below = new RectangleF(x-w/2,y+5,w,h);
                bool west = name=="扬州" || name=="武汉";
                var options = west ? new[]{left,right,above,below} : new[]{right,left,above,below};
                foreach (var tag in options)
                {
                    if(!surface.ClientRectangle.Contains(Rectangle.Ceiling(tag)) || tags.Keys.Any(tag.IntersectsWith) ||
                       pins.Any(p=>tag.IntersectsWith(new RectangleF(p.X-12,p.Y-29,24,30)))) continue;
                    tags[tag] = list[i];
                    Round(g,shade,tag.X,tag.Y+2,w,h,6);
                    Round(g,paper,tag.X,tag.Y,w,h,6);
                    g.DrawString(name,small,text,tag.X+9,tag.Y+3);
                    break;
                }
                g.FillEllipse(shade,tip-8,y-3,16,6);
                using(var pin = new GraphicsPath())
                {
                    pin.AddArc(x-11,y-28,22,22,140,260);
                    pin.AddLine(pin.GetLastPoint(),new PointF(tip,y)); pin.CloseFigure();
                    g.DrawPath(rim,pin); g.FillPath(red,pin);
                }
                g.FillEllipse(paper,x-4.3f,y-21.3f,8.6f,8.6f);
            }
        }
    }

    private static bool Number(string s, out float v)
    {
        return float.TryParse(s,NumberStyles.Float,Inv,out v) && v >= 0 && v <= 1;
    }

    private void LoadPlaces()
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cities.tsv")))
        {
            var rows = reader.ReadToEnd().Trim().Split('\n').Select(row=>row.TrimEnd().Split('\t'));
            foreach(var c in rows.Where(row=>row.Length>5).OrderBy(row=>int.Parse(row[5],Inv)))
                stops.Add(new Place { Featured=true, Name=c[0], At=new PointF(float.Parse(c[3],Inv),float.Parse(c[4],Inv)),
                    Folder=Path.Combine(root,"stop-city-"+c[0]) });
        }
        if (!Directory.Exists(root)) return;
        try
        {
            foreach(string dir in Directory.GetDirectories(root,"stop-*").OrderBy(d=>d,StringComparer.Ordinal))
            {
                string file = Path.Combine(dir,"place.txt");
                if (!File.Exists(file)) continue;
                string[] lines = File.ReadAllLines(file);
                float x,y;
                if (lines.Length < 3 || !Number(lines[1],out x) || !Number(lines[2],out y)) continue;
                var existing = stops.Find(s=>s.Featured && s.Name==lines[0].TrimEnd('市') &&
                    (s.Folder==dir || (!Directory.Exists(s.Folder) && Math.Abs(s.At.X-x)<.0015 && Math.Abs(s.At.Y-y)<.003)));
                if (existing==null) { existing = new Place { Name=lines[0], At=new PointF(x,y) }; stops.Add(existing); }
                existing.Folder=dir;
                existing.Photos=Directory.GetFiles(dir,"photo-*").OrderBy(f=>f,StringComparer.Ordinal).ToList();
            }
        }
        catch (IOException) { StorageError(); }
        catch (UnauthorizedAccessException) { StorageError(); }
    }

    private void StorageError()
    {
        MessageBox.Show(this,"无法读写本地相册，请检查磁盘空间和文件夹权限。",Text);
    }

    private static string UniqueName()
    {
        return DateTime.UtcNow.Ticks.ToString("D19",Inv) + "-" + Guid.NewGuid().ToString("N");
    }

    private void AddPlace(string name, PointF point)
    {
        var place = stops.Find(p=>p.Name == name && Math.Abs(p.At.X-point.X)<.00001f && Math.Abs(p.At.Y-point.Y)<.00001f);
        if (place == null)
        {
            string dir = Path.Combine(root,"stop-"+UniqueName());
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir,"place.txt"),new[] { name, point.X.ToString("R",Inv), point.Y.ToString("R",Inv) });
            }
            catch (IOException) { StorageError(); return; }
            catch (UnauthorizedAccessException) { StorageError(); return; }
            place = new Place { Name = name, At = point, Folder = dir };
            stops.Add(place);
        }
        if (!place.Featured) { center = point; focused = false; }
        Album(place);
    }

    private void Pick(PointF? picked)
    {
        using (var box = new Form { Text = "添加地点", ClientSize = new Size(416,348), BackColor = Paper,
            Font = body, ForeColor = Ink, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false })
        {
            var text = new TextBox { Bounds = new Rectangle(20,54,376,32), MaxLength = 32 };
            var choices = new ListBox { Bounds = new Rectangle(20,93,376,186), IntegralHeight = false,
                BorderStyle = BorderStyle.None, BackColor = Color.FloralWhite, ForeColor = Ink };
            var message = new Label { Bounds = new Rectangle(17,17,385,30),
                Text = picked.HasValue ? "给选中的位置起个名字，或搜索其他城市" : "输入城市名或拼音，选择对应的地点" };
            box.Controls.AddRange(new Control[] { message,text,choices });
            var enter = ActionButton(box,"打开相册",delegate { box.DialogResult = DialogResult.OK; },true);
            enter.Location = new Point(294,292);
            var cancel = ActionButton(box,"取消",delegate { box.DialogResult = DialogResult.Cancel; });
            cancel.Location = new Point(202,292);
            box.AcceptButton = enter; box.CancelButton = cancel;
            var matches = new List<Place>();
            string[][] cities;
            using(var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cities.tsv")))
                cities = reader.ReadToEnd().Trim().Split('\n').Select(row=>row.TrimEnd().Split('\t')).ToArray();
            EventHandler update = delegate {
                string q = text.Text.Trim();
                choices.BeginUpdate(); choices.Items.Clear(); matches.Clear();
                if (picked.HasValue && q.Length > 0)
                {
                    choices.Items.Add("  " + q + "   ·   使用图钉位置");
                    matches.Add(new Place { Name = q, At = picked.Value });
                }
                if (q.Length > 0)
                {
                    string term = q.Length > 1 ? q.TrimEnd('市') : q;
                    var results = cities.Where(c=>c[0].Contains(term) || c[1].IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)
                        .OrderByDescending(c=>c[0] == term || String.Equals(c[1],term,StringComparison.OrdinalIgnoreCase)).Take(40);
                    foreach (string[] c in results)
                    {
                        choices.Items.Add("  " + c[0] + "    " + c[1] + "  ·  " + c[2]);
                        matches.Add(new Place { Name = c[0], At = new PointF(float.Parse(c[3],Inv),float.Parse(c[4],Inv)) });
                    }
                }
                enter.Enabled = matches.Count > 0;
                if (enter.Enabled) choices.SelectedIndex = 0;
                else if (q.Length != 0) choices.Items.Add("  没有找到城市，可返回地图直接点击位置。");
                choices.EndUpdate();
            };
            text.TextChanged += update; update(null,EventArgs.Empty);
            text.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Down && enter.Enabled) { choices.Focus(); e.SuppressKeyPress = true; }
            };
            choices.DoubleClick += delegate { if (enter.Enabled) enter.PerformClick(); };
            if (box.ShowDialog(this) == DialogResult.OK && choices.SelectedIndex >= 0)
            {
                Place selected = matches[choices.SelectedIndex];
                AddPlace(selected.Name,selected.At);
            }
        }
    }

    private void Album(Place p)
    {
        var origin = Pin(p,MapRect());
        ResetLayout(); current = p; title.Text = p.Name + "  ·  旅行相册";
        surface.BackColor = Ocean; surface.Cursor = Cursors.Default;
        ActionButton(tools,"＋ 添加照片",ChoosePhotos,true);
        ActionButton(tools,"返回地图",Board);
        ActionButton(strip,"‹ 上一张",delegate { MovePhoto(-1); });
        strip.Controls.Add(counter);
        ActionButton(strip,"下一张 ›",delegate { MovePhoto(1); });
        strip.Controls.Add(new Label { Text = "照片仅保存在本机", AutoSize = true, Padding = new Padding(12,11,0,0) });
        Arrange();
        OpenCards(0,origin);
    }

    private static Bitmap ReadPhoto(string path)
    {
        try
        {
            using (var stream = File.OpenRead(path))
            using (var img = Image.FromStream(stream,true,true))
            {
                if (img.PropertyIdList.Contains(0x112) && img.GetPropertyItem(0x112).Len > 0)
                {
                    int value = img.GetPropertyItem(0x112).Value[0];
                    var flip = new[] { 0,0,4,2,6,5,1,7,3 };
                    if (value > 1 && value < flip.Length) img.RotateFlip((RotateFlipType)flip[value]);
                }
                float k = Math.Min(1, Math.Min(1920f / img.Width, 1440f / img.Height));
                return new Bitmap(img,Math.Max(1,(int)(k*img.Width)),Math.Max(1,(int)(k*img.Height)));
            }
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
        catch (OutOfMemoryException) { return null; }
        catch (System.Runtime.InteropServices.ExternalException) { return null; }
    }

    private int Import(string[] files)
    {
        int before = current.Photos.Count;
        foreach(string source in files)
        {
            using (var img = ReadPhoto(source)) if (img == null) continue;
            string dest = Path.Combine(current.Folder, "photo-" + UniqueName() + Path.GetExtension(source));
            try
            {
                if (!Directory.Exists(current.Folder)) Directory.CreateDirectory(current.Folder);
                string meta = Path.Combine(current.Folder,"place.txt");
                if (!File.Exists(meta)) File.WriteAllLines(meta,new[]{current.Name,current.At.X.ToString("R",Inv),current.At.Y.ToString("R",Inv)});
                File.Copy(source,dest);
                current.Photos.Add(dest);
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
        }
        if (current.Photos.Count > before) OpenCards(before,new PointF(surface.Width/2f,surface.Height));
        return current.Photos.Count - before;
    }

    private void ChoosePhotos()
    {
        using(var picker = new OpenFileDialog { Multiselect = true, Title = "为「" + current.Name + "」添加照片",
            Filter = "照片|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.jfif" })
        {
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            int added;
            UseWaitCursor = true;
            try { added = Import(picker.FileNames); }
            finally { UseWaitCursor = false; }
            if (added < picker.FileNames.Length)
                MessageBox.Show(this,(picker.FileNames.Length-added) + " 张照片没有保存，请检查文件格式和磁盘空间。",Text);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (key == Keys.Escape) { if (current != null) Board(); else Close(); return true; }
        if (current != null && (key == Keys.Left || key == Keys.Right))
        { MovePhoto(key == Keys.Left ? -1 : 1); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            ReleaseCards(); motion.Dispose(); east.Dispose();
            base.Dispose(true);
            counter.Dispose(); body.Dispose(); heading.Dispose(); small.Dispose();
        }
        else base.Dispose(disposing);
    }
}
