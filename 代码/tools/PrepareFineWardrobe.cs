using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Compile with System.Drawing. Pass the 人物 directory after preparing the side and back atlases.
internal static class PrepareFineWardrobe
{
    // Preserve the proportions and walk landmarks of the existing wardrobe.
    const int Height = 177;
    static readonly int[] FrontWidths = {
        84, 89, 91, 87, 115, 90, 94, 90, 88, 89, 89, 84, 86, 99, 85, 78, 86, 83, 85, 86, 85
    };

    static Rectangle Bounds(Bitmap source, Rectangle cell)
    {
        int left = cell.Right, top = cell.Bottom, right = cell.Left, bottom = cell.Top;
        for (int y = cell.Top; y < cell.Bottom; y++)
        for (int x = cell.Left; x < cell.Right; x++)
        {
            if (source.GetPixel(x, y).A < 145) continue;
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x + 1);
            bottom = Math.Max(bottom, y + 1);
        }
        if (left >= right || top >= bottom) throw new InvalidDataException("Empty sprite " + cell);
        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    static void Export(Bitmap source, Rectangle crop, int width, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (var sprite = new Bitmap(width, Height, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(sprite))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(source, new Rectangle(0, 0, width, Height), crop, GraphicsUnit.Pixel);
            sprite.Save(path, ImageFormat.Png);
        }
    }

    static void Main(string[] args)
    {
        string root = args[0];
        foreach (string file in Directory.GetFiles(Path.Combine(root, "ly"), "*.png"))
        {
            string name = Path.GetFileName(file);
            int number = int.Parse(name.Substring(0, 2));
            int width = FrontWidths[number - 1];
            if (number != 16)
            {
                using (var art = new Bitmap(file))
                    Export(art, Bounds(art, new Rectangle(Point.Empty, art.Size)), width,
                        Path.Combine(root, "游戏装扮", name));
                continue;
            }

            // The asymmetric hair and cap brim shift the silhouette. Center on the shoes.
            string[] views = { "游戏装扮", "侧面装扮", "背面装扮" };
            int[] anchors = { 314, 771, 1223 };
            using (var sheet = new Bitmap(Path.Combine(root, "米白T恤与牛仔裤-三视图.png")))
            for (int v = 0; v < views.Length; v++)
            {
                var bounds = Bounds(sheet, new Rectangle(v * 512, 0, 512, 1024));
                int half = Math.Max(anchors[v] - bounds.Left, bounds.Right - anchors[v]);
                var crop = new Rectangle(anchors[v] - half, bounds.Top, 2 * half, bounds.Height);
                Export(sheet, crop, v == 0 ? width : 76, Path.Combine(root, views[v], name));
            }
        }
    }
}
