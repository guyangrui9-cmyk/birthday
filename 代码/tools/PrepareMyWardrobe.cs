using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Compile as a console program with System.Drawing. Pass the avatar library directory.
// Three views share a common foot anchor. The fourth direction mirrors the profile.
internal static class PrepareMyWardrobe
{
    const int W = 112, H = 200, Feet = 196;
    static readonly string[] Names = {
        "01-奶黄夹克", "02-反戴棒球帽", "03-白色风衣", "04-橘色远足", "05-湖边黑T", "06-星星主厨"
    };
    static readonly int[,] Centers = {{124,324,525,726,935,1134},{120,322,523,723,934,1136},{123,324,525,727,935,1135}};
    static readonly int[] Soles = {396,798,1208};
    const int Hiking = 3;

    // The new jacket sheet uses the same fine line work as the cream cap outfit.
    // Align to the center of the stance, independent of the hood and bag.
    static Bitmap ReadHikingView(Bitmap sheet, int view)
    {
        int center = new[] {310, 755, 1226}[view];
        var result = new Bitmap(W, H);
        using (var g = Graphics.FromImage(result))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            // Back the upper inseam so alternate leg lifts cannot expose the floor.
            if (view != 1)
            using (var seam = new SolidBrush(Ink)) g.FillRectangle(seam, 55, 122, 3, 36);
            g.DrawImage(sheet, new Rectangle(8, Feet - 186, 96, 186),
                new Rectangle(center - 192, 47, 384, 930), GraphicsUnit.Pixel);
        }
        return result;
    }

    static Bitmap ReadView(Bitmap sheet, int outfit, int view)
    {
        var result = new Bitmap(W,H);
        int cx = Centers[view,outfit], bottom = Soles[view];
        for (int y=0; y<Feet; y++) for (int x=10; x<W-10; x++)
        {
            int u=cx+2*(x-W/2), v=bottom+2*(y-Feet);
            if (v<0 || v<(view==1 ? 411 : view==2 ? 813 : 0)) continue;
            int r=0, g=0, b=0, a=0;
            for (int dy=0; dy<2; dy++) for (int dx=0; dx<2; dx++)
            {
                Color c=sheet.GetPixel(u+dx,v+dy);
                r+=c.R*c.A; g+=c.G*c.A; b+=c.B*c.A; a+=c.A;
            }
            if (a>600) result.SetPixel(x,y,Color.FromArgb(r/a,g/a,b/a));
        }
        return result;
    }

    // Each sleeve has its own contour. Keys are (row, inclusive left, inclusive right).
    // Keep the pocket, satchel, apron and hood on the torso as the arm moves.
    static readonly int[][] Sleeves = {
        new[] {85,49,54, 94,40,58, 109,39,58, 117,38,60, 126,38,58, 131,42,56, 134,42,57, 140,42,57, 145,46,54},
        new[] {85,49,55, 96,39,58, 101,33,58, 112,29,56, 119,29,59, 124,29,58, 128,38,56, 132,40,56, 140,41,56, 145,43,52},
        new[] {88,46,51, 99,39,58, 105,33,56, 116,28,55, 121,28,57, 126,28,55, 131,40,54, 135,39,55, 140,39,55, 145,43,52},
        new[] {79,43,61, 85,43,61, 98,43,61, 103,43,63, 108,46,61, 113,48,61, 116,48,62, 122,48,62, 125,50,61, 127,52,59},
        new[] {85,44,47, 94,31,54, 103,28,55, 115,28,55, 116,28,52, 129,33,50, 132,33,54, 139,33,54, 144,40,50},
        new[] {81,45,49, 93,32,56, 102,30,56, 114,30,54, 115,30,54, 116,34,50, 129,34,50, 132,33,52, 139,33,52, 144,39,48}
    };
    static readonly int[] SideHems={134,134,138,122,138,158};
    static readonly int[] BodyEdge={36,36,36,35,38,40};
    static readonly int[] HoodBottom={96,102,105,98,94,92};
    static readonly int[] ClothX={62,61,60,57,61,58};
    static readonly int[] HipX={43,42,42,42,42,41};
    static readonly int[] ArmTravel={15,16,15,11,17,14};
    static readonly int[] StepLength={15,16,15,15,16,13};
    static readonly Color Ink=Color.FromArgb(29,21,24);
    static int Round(double d) { return (int)Math.Round(d); }

    // Keep the coloured silhouette solid under the swinging sleeve, right down to the hip.
    static void SeparateSleeve(Bitmap body, Bitmap arm, int index)
    {
        var keys=Sleeves[index];
        int hem=SideHems[index];
        for(int y=keys[0], k=0; y<=keys[keys.Length-3]; y++)
        {
            while (y>keys[k+3]) k+=3;
            double t=(y-keys[k])/(double)(keys[k+3]-keys[k]);
            int l=keys[k+1]+Round((keys[k+4]-keys[k+1])*t);
            int r=keys[k+2]+Round((keys[k+5]-keys[k+2])*t);
            int edge=y<hem ? BodyEdge[index] : HipX[index];
            if(y<hem && y<HoodBottom[index]+4) edge++;
            if(y>=hem-3 && y<hem) edge++;
            int sample=ClothX[index];
            Color baseColor=y<hem ? body.GetPixel(sample,Math.Min(y,hem-5)) : body.GetPixel(55,149);
            if(index==Hiking)
            {
                // Preserve the bag at the back of the hip when the sleeve swings forward.
                Color jacket=body.GetPixel(66,Math.Max(y,105));
                Color trousers=body.GetPixel(53,139);
                Color leather=body.GetPixel(41,y);
                for (int x=l; x<=r; x++)
                {
                    arm.SetPixel(x,y,body.GetPixel(x,y));
                    Color under=y<118 ? jacket : trousers;
                    if (y>=103 && y<120 && x<=52) under=x==52 ? Ink : leather;
                    body.SetPixel(x,y,under);
                }
                continue;
            }
            if(index==0 && y<hem) baseColor=body.GetPixel(64,116);
            for(int x=20;x<=r;x++)
            {
                Color original=body.GetPixel(x,y);
                if(x>=l) arm.SetPixel(x,y,original);
                if(y<HoodBottom[index]) continue;
                if(x<edge) body.SetPixel(x,y,Color.Transparent);
                else if(x<edge+2 || (y>=hem-2 && y<hem)) body.SetPixel(x,y,Ink);
                else if(x<edge+5 || (y>=hem-5 && y<hem)) body.SetPixel(x,y,Shadow(baseColor));
                else body.SetPixel(x,y,baseColor);
            }
        }
    }

    // Move the shoulder, elbow and wrist as one chain. Overlay in depth order.
    static void DrawArm(Bitmap target, Bitmap arm, int outfit, double swing, bool far)
    {
        int start=Sleeves[outfit][0];
        int end=outfit==Hiking ? 127 : 145;
        for(int y=start;y<=end;y++)
        {
            double t=(y-start)/(double)(end-start);
            double reach=ArmTravel[outfit]*swing;
            int dx=Round(reach*t+Math.Abs(swing)*Math.Sin(Math.PI*t)*1.7);
            int dy=Round(-t*reach*reach/120);
            int offset=far ? (outfit==Hiking ? 6 : 16) : 0;
            for(int x=25;x<=63;x++)
            {
                Color c=arm.GetPixel(x,y);
                if(c.A==0) continue;
                target.SetPixel(x+dx+offset,y+dy,far ? Shadow(c) : c);
            }
        }
    }

    static Color Shadow(Color c) { return Color.FromArgb(c.A,c.R*73/100,c.G*73/100,c.B*73/100); }

    // Blend the antialiased edge of the near leg over the far leg.
    static Color Over(Color near, Color far)
    {
        if (far.A==0) return near;
        int a=near.A*255, b=far.A*(255-near.A);
        return Color.FromArgb((a+b+127)/255, (near.R*a+far.R*b)/(a+b),
            (near.G*a+far.G*b)/(a+b), (near.B*a+far.B*b)/(a+b));
    }

    static void SideFrame(Bitmap target, Bitmap torso, Bitmap arm, int outfit, double phase, double strength)
    {
        int root=SideHems[outfit];
        double swing=Math.Sin(phase)*strength;
        DrawArm(target,arm,outfit,swing,true);
        for(int leg=-1;leg<=1;leg+=2)
        {
            double step=leg*swing, passing=Math.Max(0,leg*Math.Cos(phase))*strength;
            for(int y=root;y<Feet;y++)
            {
                double t=Math.Min(1,(y-root)/(180.0-root));
                double knee=Math.Sin(Math.PI*t)*passing;
                int dx=Round(step*StepLength[outfit]*t+4*knee);
                int dy=Round(-t*3.5*passing);
                for(int x=28;x<82;x++)
                {
                    Color c=torso.GetPixel(x,y);
                    if(c.A==0) continue;
                    if (leg>0 && c.A<255) c=Over(c,target.GetPixel(x+dx,y+dy));
                    target.SetPixel(x+dx,y+dy,leg<0 ? Shadow(c) : c);
                }
            }
        }
        for(int y=0;y<root;y++) for(int x=0;x<W;x++)
        {
            Color c=torso.GetPixel(x,y);
            if(c.A>0) target.SetPixel(x,y,c);
        }
        DrawArm(target,arm,outfit,-swing,false);
    }

    static double Smooth(double t)
    {
        t=Math.Max(0,Math.Min(1,t));
        return t*t*(3-2*t);
    }

    // Front and back move in depth. Inverse sampling keeps the inseam, collar
    // and cross-body strap joined. Sleeves move opposite the corresponding foot.
    static void DepthFrame(Bitmap target, Bitmap pose, int outfit, int view, double phase, double strength)
    {
        int root=outfit==Hiking ? 128 : outfit==5 ? 158 : 145;
        for(int y=0;y<H;y++) for(int x=0;x<W;x++)
        {
            int sign=(x<W/2 ? -1 : 1)*(view==0 ? 1 : -1);
            double cycle=sign*Math.Sin(phase)*strength;
            double passing=Math.Max(0,sign*Math.Cos(phase))*strength;
            double leg=Smooth((y-root)/(180.0-root));
            double arm=outfit==Hiking
                ? Smooth((y-79)/35.0)*Smooth((133-y)/9.0)*Smooth((Math.Abs(x-55.5)-21)/6.0)
                : Smooth((y-87)/52.0)*Smooth((153-y)/11.0)*Smooth((Math.Abs(x-55.5)-17)/8.0);
            if (outfit==Hiking && (view==0 ? x<56 : x>=56)) arm*=.23;
            double sx=x-Math.Sign(x-55.5)*arm*cycle*1.6;
            double depth=cycle*2.5-passing*4.7;
            double opposite=-cycle*2.5-Math.Max(0,-sign*Math.Cos(phase))*strength*4.7;
            double ground=outfit==Hiking ? Math.Max(depth,opposite) : Math.Min(0,Math.Max(depth,opposite));
            double sy=y-leg*(depth-ground)+arm*cycle*3.6;
            if (sy>=0 && sy<H-.5 && sx>=0 && sx<W-.5) target.SetPixel(x,y,pose.GetPixel(Round(sx),Round(sy)));
        }
    }

    static void Main(string[] args)
    {
        string folder=Path.Combine(args[0],"行走");
        Directory.CreateDirectory(folder);
        using(var sheet=new Bitmap(Path.Combine(args[0],"三视图.png")))
        using(var hiking=new Bitmap(Path.Combine(args[0],"橘色远足-三视图.png")))
        for(int i=0;i<Names.Length;i++)
        using(var atlas=new Bitmap(33*W,3*H))
        using(var g=Graphics.FromImage(atlas))
        {
            for(int view=0;view<3;view++)
            using(var pose=i==Hiking ? ReadHikingView(hiking,view) : ReadView(sheet,i,view))
            using(var arm=new Bitmap(W,H))
            {
                g.DrawImageUnscaled(pose,0,view*H);
                if(view==1) SeparateSleeve(pose,arm,i);
                for(int col=1;col<=32;col++)
                using(var frame=new Bitmap(W,H))
                {
                    double phase=(col-1)%16*Math.PI/8;
                    double strength=col<=16 ? 1 : .5;
                    if(view==1) SideFrame(frame,pose,arm,i,phase,strength);
                    else DepthFrame(frame,pose,i,view,phase,strength);
                    g.DrawImageUnscaled(frame,col*W,view*H);
                }
            }
            atlas.Save(Path.Combine(folder,Names[i]+".png"),ImageFormat.Png);
            Console.WriteLine(Names[i]);
        }
    }
}
