using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

// Pass the built Windows executable as the only argument. No access to the user's library.
internal static class TravelReview
{
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object Get(object obj, string name)
    {
        return obj.GetType().GetField(name,Members).GetValue(obj);
    }
    static object Call(object obj, string name, params object[] args)
    {
        return obj.GetType().GetMethod(name,Members).Invoke(obj,args);
    }
    static void Check(bool ok,string test)
    {
        if(!ok) throw new InvalidDataException(test);
    }
    static void Paint(Form f)
    {
        using(var image=new Bitmap(f.Width,f.Height))
            f.DrawToBitmap(image,new Rectangle(Point.Empty,f.Size));
    }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        var game=Assembly.LoadFrom(args[0]);
        var path=Path.Combine(Path.GetTempPath(),"TravelReview-"+Guid.NewGuid().ToString("N"));
        var names=new[]{"泰州","徐州","千岛湖","武汉","长沙","扬州"};
        using(var stream=game.GetManifestResourceStream("map.png"))
        using(var world=new Bitmap(stream))
        try
        {
            for(int pass=0;pass<2;pass++)
            using(var journal=(Form)Activator.CreateInstance(game.GetType("TravelJournal"),
                Members,null,new object[]{world,path},null))
            {
                journal.ShowInTaskbar=false;
                journal.Opacity=0;
                Console.WriteLine("Review pass "+pass);
                journal.Show();
                if(pass==1) journal.Size=journal.MinimumSize;
                Application.DoEvents();
                var stops=(IList)Get(journal,"stops");
                Check(stops.Count==names.Length,"Duplicate or missing places");
                for(int i=0;i<names.Length;i++)
                {
                    Paint(journal);
                    Check(((Control)Get(journal,"tools")).Bottom<=((Control)Get(journal,"surface")).Top,"Toolbar covers map");
                    Check(((IDictionary)Get(journal,"tags")).Count==6,"Overlapping labels");
                    var pin=(PointF)Call(journal,"Pin",stops[i],Call(journal,"MapRect"));
                    var hit=Call(journal,"Hit",new Point((int)pin.X,(int)pin.Y-14));
                    Check(hit!=null && (string)Get(hit,"Name")==names[i],"Wrong pin for "+names[i]);
                    Call(journal,"Album",hit);
                    Call(journal,"FinishMotion");
                    var count=(Label)Get(journal,"counter");
                    Check(count.Text==(pass==1 && i==0 ? "1 / 2" : "暂无照片"),"Photos not isolated");
                    if(pass==0 && i==0)
                    {
                        var imgs=new[]{"图像素材/房间/room-atlas.png","代码/cities.tsv","图像素材/房间/gaming-room-game.png"};
                        Check((int)Call(journal,"Import",(object)imgs)==2,"Image filtering");
                        Call(journal,"StartSlide",new Point(460,150));
                        Call(journal,"EndSlide",new Point(240,150));
                        Call(journal,"FinishMotion");
                        Check(count.Text=="2 / 2","Swipe");
                        Call(journal,"StartSlide",new Point(460,150));
                        Call(journal,"EndSlide",new Point(470,150));
                        Call(journal,"FinishMotion");
                        Check(count.Text=="2 / 2","Short drag should snap back");
                        Call(journal,"MovePhoto",1);
                        Call(journal,"FinishMotion");
                        Check(count.Text=="1 / 2","Wrap around");
                    }
                    Call(journal,"Board");
                }
                journal.Close();
            }
        }
        catch (Exception ex)
        {
            Exception err=ex.GetBaseException();
            Console.WriteLine(err.GetType().Name+" "+err.Message);
            Environment.ExitCode=1;
            return;
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path,true); }
        Console.WriteLine("Passed travel pins, albums, drag, wrapping and persistence");
    }
}
