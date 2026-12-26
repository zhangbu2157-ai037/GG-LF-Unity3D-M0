// Build-time vector artwork. The Windows launcher embeds the resulting cover and icon.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class Art
{
    static Graphics g;
    static readonly Random rng = new Random(43);
    static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xff000000) | rgb); }
    static void Face(int rgb, params float[] coords)
    {
        PointF[] pts = new PointF[coords.Length/2];
        for (int i=0; i<pts.Length; ++i) pts[i] = new PointF(coords[2*i],coords[2*i+1]);
        using (var b = new SolidBrush(C(rgb))) g.FillPolygon(b,pts);
    }
    static void Halo(int rgb,int alpha,float x,float y,float w,float h)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(x-w,y-h,2*w,2*h);
            using (var b = new PathGradientBrush(path))
            {
                b.CenterColor=Color.FromArgb(alpha,C(rgb));
                b.SurroundColors=new[]{Color.FromArgb(0,C(rgb))};
                g.FillPath(b,path);
            }
        }
    }
    static void Star(float x,float y,float r,int color)
    {
        Halo(color,95,x,y,r*3,r*3);
        Face(color,x,y-r*1.5f,x+.24f*r,y-.24f*r,x+r,y,x+.24f*r,y+.24f*r,
                   x,y+r*1.5f,x-.24f*r,y+.24f*r,x-r,y,x-.24f*r,y-.24f*r);
    }
    static void Leaf(float x,float y,float angle,float s)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(s,s);
        Face(0x5deb98,0,0,-28,-32,-26,-63,-14,-83,7,-108,28,-65,27,-34);
        Face(0xc2ff9e,-26,-63,-14,-83,7,-108,1,-69,-28,-32);
        Face(0x1eba83,0,0,2,-56,7,-108,28,-65,27,-34);
        Face(0x148675,0,0,2,-55,27,-34);
        Face(0x83ffad,-2,3,2,-63,5,-44,2,3);
        g.Restore(state);
    }
    static void Rock(float x,float y,float s)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(s,s);
        Face(0x0b2229,-31,-1,2,-16,30,0,21,28,-8,41,-22,24);
        Face(0x294a43,-31,-1,-7,9,-8,41,-22,24);
        Face(0x193839,30,0,-7,9,11,31,21,28);
        Face(0x489975,-31,-1,2,-16,30,0,-8,11);
        Face(0x67bf79,-31,-1,2,-16,13,-10,-8,11);
        g.Restore(state);
    }
    static void Cover()
    {
        g.Clear(C(0x07181d));
        Halo(0x11706b,155,559,158,410,362);
        Halo(0x44d695,100,525,176,198,185);
        using(var p=new Pen(Color.FromArgb(62,C(0xbafbbd)),.8f))
        {
            g.DrawEllipse(p,385,62,278,278);
            g.DrawArc(p,376,53,296,296,206,54);
            g.DrawArc(p,376,53,296,296,-58,98);
        }
        for (int i=0;i<115;i++)
        {
            int x=rng.Next(325,725),y=rng.Next(10,402),r=rng.Next(1,3);
            using(var b=new SolidBrush(Color.FromArgb(rng.Next(30,155),C(0xb4ffb7))))g.FillEllipse(b,x,y,r,r);
        }
        Rock(377,175,.42f);Rock(658,151,.29f);Rock(657,294,.55f);Rock(420,308,.36f);
        Rock(616,347,.18f);Rock(476,352,.16f);Rock(690,235,.17f);
        // Floating hexagonal turf, with fractured basalt below the moss.
        Face(0x112e30,399,225,523,181,646,226,634,268,595,294,576,330,536,334,517,365,479,341,461,314,426,292);
        Face(0x25534a,399,226,436,241,461,314,426,292);
        Face(0x173f3c,437,239,486,251,462,312);
        Face(0x386557,451,267,487,251,479,341,461,314);
        Face(0x19453e,487,250,517,267,517,365,479,341);
        Face(0x0c252c,517,267,566,242,536,334,517,365);
        Face(0x20514a,536,334,566,242,576,330);
        Face(0x143536,566,242,615,226,595,294,576,330);
        Face(0x28574d,615,226,646,226,634,268,595,294);
        Face(0x327453,396,213,522,175,649,215,642,243,517,282,401,242);
        Face(0x4d9c53,396,213,517,248,517,282,401,242);
        Face(0x79d95b,396,213,515,169,649,215,517,260);
        Face(0x56b851,396,213,517,210,517,260);
        Face(0xa2e964,396,213,515,169,517,210);
        Face(0x9fea6e,517,210,649,215,517,260);
        Face(0x8ed950,456,206,523,188,590,211,521,241);
        Halo(0xe0ff8b,219,523,214,80,24);
        for(int i=0;i<103;i++)
        {
            float x=rng.Next(403,643);
            float y=215+(124-Math.Abs(x-522))*.35f-rng.Next(3,24);
            float h=rng.Next(3,15);
            Face(i%2==0?0x449a56:0x69be4f,x-2,y,x+2,y,x+rng.Next(-6,8),y-h);
        }
        for(int i=0;i<24;i++)
        {
            int x=rng.Next(413,636);
            float y=238+(123-Math.Abs(x-522))*.33f;
            Face(i%3==0?0x6dcf69:0x468b57,x-3,y-8,x+3,y-7,x-1,y+rng.Next(2,21));
        }
        Leaf(439,216,-43,.26f);Leaf(439,216,17,.21f);
        Leaf(601,214,39,.29f);Leaf(601,214,-28,.18f);
        Leaf(567,240,31,.22f);Leaf(567,240,-34,.16f);
        Face(0x38684c,480,218,525,206,568,215,524,225);
        Face(0x8def76,516,216,517,158,525,146,529,216);
        Leaf(522,191,-60,.89f);
        Leaf(524,189,53,.84f);
        Leaf(521,169,5,1.02f);
        Star(444,93,4,0xfbffa1);Star(615,106,5,0xffeb8e);
        Star(397,289,4,0xc6ffb4);Star(580,180,3,0xffffb2);
        Star(629,199,3,0xffeba8);Star(526,44,3,0xe0ffbc);
        Star(498,231,3,0xffffad);Star(551,302,3,0x92ffcd);
    }
    static void Main()
    {
        using(var cover=new Bitmap(1440,820))
        using(g=Graphics.FromImage(cover))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(2,2);
            Cover();
            cover.Save("Cover.png",ImageFormat.Png);
        }
        using(var icon=new Bitmap(256,256))
        using(g=Graphics.FromImage(icon))
        using(var data=new MemoryStream())
        using(var file=new BinaryWriter(File.Create("Leaf.ico")))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var b=new SolidBrush(C(0x0b302c))) g.FillEllipse(b,1,1,254,254);
            Face(0xbaff90,35,170,126,142,222,170,125,211);
            Face(0x39b67a,35,170,125,211,222,170,125,231);
            Leaf(125,170,-52,.89f);Leaf(125,169,47,.92f);Leaf(125,123,0,.92f);
            icon.Save(data,ImageFormat.Png);
            file.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0});
            file.Write((int)data.Length);file.Write(22);file.Write(data.ToArray());
        }
    }
}
