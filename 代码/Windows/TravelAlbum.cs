using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class TravelJournal
{
    private readonly Timer motion = new Timer { Interval=15 };
    private readonly Stopwatch clock = new Stopwatch();
    private readonly Dictionary<int,Bitmap> cards = new Dictionary<int,Bitmap>();
    private PointF startAt;
    private RectangleF cardBounds;
    private bool dragging, opening;
    private float shift, from, progress;
    private int target;

    private void InitAnimation()
    {
        motion.Tick += delegate {
            float t = Math.Min(1,clock.ElapsedMilliseconds / (opening ? 455f : 325f));
            progress = 1 - (float)Math.Pow(1-t,3);
            if (!opening) shift = from + (target-from)*progress;
            if (t >= 1) FinishMotion();
            surface.Invalidate();
        };
        surface.MouseCaptureChanged += delegate {
            if (!surface.Capture && dragging) { dragging=false; Settle(0); }
        };
    }

    private void ReleaseCards()
    {
        motion.Stop(); dragging = opening = false;
        surface.Capture = false;
        foreach(var image in cards.Values) if(image != null) image.Dispose();
        cards.Clear();
    }

    private int Offset(int amount)
    {
        int n = current.Photos.Count;
        return ((index+amount)%n+n)%n;
    }

    private void PrepareCards()
    {
        int n = current.Photos.Count;
        strip.Controls[0].Enabled = strip.Controls[2].Enabled = n > 1;
        strip.Controls[3].Text = (n>1 ? "左右拖动翻页  ·  " : "")+"照片仅保存在本机";
        counter.Text = n==0 ? "暂无照片" : (index+1)+" / "+n;
        if (n==0) return;
        var wanted = new[]{ index, Offset(1), Offset(-1) };
        foreach(int key in cards.Keys.Except(wanted).ToArray())
        {
            if(cards[key]!=null) cards[key].Dispose();
            cards.Remove(key);
        }
        foreach (int key in wanted)
            if (!cards.ContainsKey(key)) cards[key] = ReadPhoto(current.Photos[key]);
    }

    private void OpenCards(int first, PointF origin)
    {
        ReleaseCards(); index=first; PrepareCards();
        startAt=surface.ClientRectangle.Contains(Point.Round(origin)) ? origin : new PointF(surface.Width/2f,surface.Height*.88f);
        shift=0; progress=0; opening=true; target=0;
        clock.Restart(); motion.Start(); surface.Invalidate();
    }

    private void FinishMotion()
    {
        motion.Stop();
        if (!opening && target!=0) { index=Offset(-target); PrepareCards(); }
        opening=false; progress=1; shift=0; target=0;
        surface.Invalidate();
    }

    private void Settle(int direction)
    {
        from=shift; target=direction; progress=0;
        clock.Restart(); motion.Start();
    }

    private void MovePhoto(int delta)
    {
        if (dragging || current.Photos.Count<2) return;
        if (motion.Enabled) FinishMotion();
        Settle(-delta);
    }

    private void StartSlide(Point at)
    {
        if (motion.Enabled) FinishMotion();
        down=at; dragging=true; surface.Capture=true;
    }

    private void DragSlide(Point at)
    {
        if (!dragging)
        {
            surface.Cursor = current.Photos.Count>1 ? Cursors.SizeWE :
                (current.Photos.Count==0 && cardBounds.Contains(at) ? Cursors.Hand : Cursors.Default);
            return;
        }
        if (current.Photos.Count<2) return;
        shift = Math.Max(-1,Math.Min(1,(at.X-down.X)/(.79f*surface.Width)));
        surface.Invalidate();
    }

    private void EndSlide(Point at)
    {
        if (!dragging) return;
        DragSlide(at); dragging=false; surface.Capture=false;
        if (current.Photos.Count==0 && cardBounds.Contains(at) && cardBounds.Contains(down)) ChoosePhotos();
        if (current.Photos.Count < 2) return;
        int dx=at.X-down.X;
        if (Math.Abs(dx)<5 && Math.Abs(at.Y-down.Y)<6 && !cardBounds.Contains(at))
            MovePhoto(at.X < surface.Width/2 ? -1 : 1);
        else Settle(Math.Abs(dx)>Math.Min(70,surface.Width*.12f) ? Math.Sign(dx) : 0);
    }

    private static void Round(Graphics g,Brush brush,float x,float y,float w,float h,float radius)
    {
        float d=radius*2;
        using(var path=new GraphicsPath())
        {
            path.AddArc(x,y,d,d,180,90); path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90); path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure(); g.FillPath(brush,path);
        }
    }

    private void PaintAlbum(Graphics g)
    {
        float w=surface.Width,h=surface.Height;
        using(var background=new LinearGradientBrush(surface.ClientRectangle,Color.FromArgb(68,105,105),Color.FromArgb(32,56,62),65f))
            g.FillRectangle(background,surface.ClientRectangle);
        using(var border=new Pen(Color.FromArgb(89,Paper)) { DashPattern=new[]{4f,5f} })
            g.DrawRectangle(border,12,12,w-24,h-24);
        var state=g.Save();
        float t=opening?progress:1;
        g.TranslateTransform(startAt.X*(1-t)+w*.5f*t,startAt.Y*(1-t)+h*.5f*t);
        g.ScaleTransform(.14f+.86f*t,.14f+.86f*t);
        g.RotateTransform((t-1)*10);
        if (current.Photos.Count==0) PaintPostcard(g,w,h);
        else
        {
            int range=current.Photos.Count>1 ? 1 : 0;
            for(int i=-range;i<=range;i++)
                if(Math.Abs(i+shift)>.5f) PaintCard(g,w,h,i);
            for(int i=-range;i<=range;i++)
                if(Math.Abs(i+shift)<=.5f) PaintCard(g,w,h,i);
        }
        g.Restore(state);
    }

    private void PaintCard(Graphics g,float w,float h,int slot)
    {
        int key=Offset(slot);
        var photo=cards[key];
        float x=slot+shift, depth=Math.Min(1,Math.Abs(x));
        float ratio=photo==null ? 1.4f : (float)photo.Width/photo.Height;
        float pw=Math.Min(.76f*w-24,(h-98)*ratio),ph=pw/ratio;
        float cw=pw+24,ch=ph+52;
        float k=1-depth*.15f;
        float dx=x*(w*.39f+cw*.425f);
        if (slot==0) cardBounds=new RectangleF((w-cw)/2,(h-ch)/2,cw,ch);
        var state=g.Save();
        g.TranslateTransform(dx,depth*16);
        g.ScaleTransform(k,k);g.RotateTransform(x*6);
        g.TranslateTransform(-cw/2,-ch/2);
        using(var shade=new SolidBrush(Color.FromArgb(61,10,18,19)))
        using(var paper=new SolidBrush(Color.FromArgb(255,248,227)))
        using(var ink=new SolidBrush(Ink))
        using(var format=new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center, FormatFlags=StringFormatFlags.NoWrap, Trimming=StringTrimming.EllipsisCharacter })
        {
            Round(g,shade,-2,6,cw+4,ch+3,6);Round(g,paper,0,0,cw,ch,4);
            if(photo!=null)g.DrawImage(photo,12,12,pw,ph);
            else g.DrawString("照片暂时无法打开",body,ink,new RectangleF(0,0,cw,ch),format);
            g.DrawString(current.Name+"    ·    "+(key+1).ToString("D2"),small,ink,new RectangleF(8,ph+13,cw-16,36),format);
            if(depth>0) using(var fog=new SolidBrush(Color.FromArgb((int)(120*depth),Ocean))) Round(g,fog,0,0,cw,ch,4);
        }
        g.Restore(state);
    }

    private void PaintPostcard(Graphics g,float w,float h)
    {
        float k=Math.Min(1.2f,Math.Min(w/530,(h-52)/270));
        cardBounds=new RectangleF(w/2-216*k,h/2-134*k,432*k,268*k);
        g.ScaleTransform(k,k);
        using(var shade=new SolidBrush(Color.FromArgb(60,Ink)))
        using(var paper=new SolidBrush(Color.FromArgb(255,249,230)))
        using(var line=new Pen(Color.FromArgb(202,169,123),1.1f))
        using(var ink=new SolidBrush(Ink))
        using(var clay=new SolidBrush(Wine))
        using(var hills=new SolidBrush(Ocean))
        using(var sun=new SolidBrush(Color.FromArgb(235,137,84)))
        using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
        using(var city=new Font("Microsoft YaHei UI",20,FontStyle.Bold))
        {
            var s=g.Save();g.RotateTransform(-5);
            Round(g,shade,-216,-128,432,268,5);Round(g,Brushes.Wheat,-216,-134,432,268,5);g.Restore(s);
            Round(g,shade,-216,-126,432,268,5);Round(g,paper,-216,-134,432,268,5);
            g.DrawRectangle(line,-205,-123,410,246);
            g.FillEllipse(sun,8,-94,31,31);
            g.FillPolygon(hills,new[]{new Point(-57,-46),new Point(-17,-86),new Point(9,-59),new Point(25,-74),new Point(58,-46)});
            g.DrawLine(line,-47,-40,47,-40);g.DrawLine(line,-25,-35,25,-35);
            g.DrawString(current.Name,city,ink,new RectangleF(-183,-26,366,44),format);
            g.DrawString("把这一站的回忆放进相册",body,ink,new RectangleF(-181,20,362,28),format);
            Round(g,clay,-75,61,150,39,19);
            g.DrawString("＋ 添加照片",small,paper,new RectangleF(-75,61,150,39),format);
        }
    }
}
