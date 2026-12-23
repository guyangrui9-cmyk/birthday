using System;
using System.Drawing;
using System.IO;

// Run with the 行走 directory as the argument. Check the actual game atlases.
internal static class PersonalWardrobeReview
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    static void Main(string[] args)
    {
        string[] files=Directory.GetFiles(args[0],"*.png");
        Require(files.Length>=6, "Missing outfits");
        int total=0;
        foreach(string file in files)
        using(var sheet=new Bitmap(file))
        {
            Require(sheet.Width==112*33 && sheet.Height==200*3, file);
            for(int row=0;row<3;row++)
            for(int col=0;col<33;col++)
            {
                int left=col*112, top=row*200, bottom=0;
                int upperArm=0, calf=0;
                string id=Path.GetFileName(file)+" row="+row+" col="+col;
                for(int y=0;y<200;y++) for(int x=0;x<112;x++)
                {
                    Color c=sheet.GetPixel(left+x,top+y);
                    if(c.A>0)
                    {
                        if (x==0 || x==111 || y==0 || y==199) throw new InvalidDataException(id+" clipped");
                        bottom=y;
                    }
                    if(y>=85 && y<150 && x>=45 && x<63 && c.A<200)
                        throw new InvalidDataException(id+" torso hole at "+x+","+y);
                    if(col==0) continue;
                    Color rest=sheet.GetPixel(x,top+y);
                    if(c.ToArgb()==rest.ToArgb()) continue;
                    if (y<=78) throw new InvalidDataException(id+" face or head changed");
                    if(y>=93 && y<=112) upperArm++;
                    if(y>=163 && y<=178) calf++;
                }
                Require(bottom>=194, id+" both feet lifted");
                if(col==5 || col==13 || col==21 || col==29)
                {
                    Require(upperArm>12,id+" no upper-arm swing");
                    Require(calf>12,id+" no calf swing");
                }
                total++;
            }
        }
        Console.WriteLine("Passed "+total+" views and poses.");
    }
}
