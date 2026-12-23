using System;
using System.Drawing;
using System.Collections.Generic;

internal sealed partial class Game
{
    private readonly Bitmap gamingRoom = Asset("gaming-room.png");
    private bool inGamingRoom;
    private static readonly PointF LivingDoorApproach = new PointF(.875f,.515f);
    private static readonly PointF GamingDoorApproach = new PointF(.14f,.82f);
    private static readonly RectangleF LivingDoor = new RectangleF(.89f,.13f,.105f,.43f);
    private static readonly RectangleF GamingDoor = new RectangleF(.01f,.40f,.09f,.56f);
    private static readonly RectangleF[] gamingObstacles = {
        new RectangleF(.225f,.37f,.58f,.25f),
        new RectangleF(.315f,.46f,.10f,.26f), new RectangleF(.61f,.46f,.105f,.26f),
        new RectangleF(.06f,.36f,.17f,.40f), new RectangleF(.82f,.41f,.17f,.45f),
        new RectangleF(.425f,.685f,.18f,.245f)
    };

    private string InteractionLabel(int id)
    {
        return id == 4 ? (inGamingRoom ? "返回客厅" : "进入电竞房") : labels[id];
    }

    private void DrawGamingBadges(Graphics g)
    {
        using(var font=new Font("Arial",7,FontStyle.Bold,GraphicsUnit.Pixel))
        {
            // The white monitor is the matching 600Hz setup, in a white shell.
            g.DrawString("ZOWIE 600Hz",font,Brushes.DimGray,GridWidth*.332f,GridHeight*.417f);
        }
    }

    private int DoorNearby()
    {
        PointF target = inGamingRoom ? GamingDoorApproach : LivingDoorApproach;
        float dx=active.Position.X-target.X, dy=(active.Position.Y-target.Y)*GridHeight/(float)GridWidth;
        return dx*dx+dy*dy < .095f*.095f ? 4 : -1;
    }

    private void ChangeRoom()
    {
        inGamingRoom=!inGamingRoom;
        active.Position=inGamingRoom ? GamingDoorApproach : LivingDoorApproach;
        keys.Clear();phase=0;stride=0;
        Other.Position = inGamingRoom ? new PointF(.25f, .82f) : new PointF(.76f, .52f);
        me.View = yao.View = 0;
        Text=inGamingRoom ? "我们的电竞房" : "我们的小屋";
        Invalidate();
    }

    private bool TestRoomTravel()
    {
        if(gamingRoom.Width!=GridWidth || gamingRoom.Height!=GridHeight) return false;
        PointF saved=active.Position, parked=Other.Position;
        active.Position=LivingDoorApproach;
        if(!Walkable(active.Position.X,active.Position.Y) || !Walkable(Other.Position.X,Other.Position.Y) || DoorNearby()!=4) return false;
        ChangeRoom();
        if(!inGamingRoom || !Walkable(active.Position.X,active.Position.Y) || !Walkable(Other.Position.X,Other.Position.Y) || DoorNearby()!=4) return false;
        foreach(RectangleF obstacle in gamingObstacles)
            if(Walkable(obstacle.X+obstacle.Width/2,obstacle.Y+obstacle.Height/2)) return false;
        if(!TestGamingRoutes()) return false;
        ChangeRoom();
        if(inGamingRoom || !Walkable(active.Position.X,active.Position.Y)) return false;
        active.Position=saved; Other.Position=parked;
        return true;
    }

    private bool TestGamingRoutes()
    {
        var visited=new bool[85,34];
        var queue=new Queue<Point>(); queue.Enqueue(new Point(4,19)); visited[4,19]=true;
        int[] dx={1,-1,0,0},dy={0,0,1,-1};
        while(queue.Count>0)
        {
            Point p=queue.Dequeue();
            for(int direction=0;direction<4;direction++)
            {
                int x=p.X+dx[direction],y=p.Y+dy[direction];
                if(x<0 || x>=85 || y<0 || y>=34 || visited[x,y]) continue;
                if(!Walkable(.10f+x*.01f,.63f+y*.01f)) continue;
                visited[x,y]=true;queue.Enqueue(new Point(x,y));
            }
        }
        // Desk approaches, bead station, tatami and beanbag side must all connect.
        foreach(Point p in new[]{new Point(17,2),new Point(66,2),new Point(69,17),new Point(16,7),new Point(54,20)})
            if(!visited[p.X,p.Y]) return false;
        return true;
    }
}
