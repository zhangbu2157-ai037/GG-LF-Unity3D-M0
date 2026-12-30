// Package the Blender contact sheet without starting Unity. This step only
// paints the shared card rim and downsamples each still-life independently.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

internal static class DeckAtlas
{
    const int S=CardInsignia.Tile, N=CardInsignia.Columns;
    static readonly Color[] Ink={
        Color.FromArgb(99,224,146), Color.FromArgb(103,190,255),
        Color.FromArgb(201,158,255), Color.FromArgb(255,195,81) };

    static Point[] Frame(int edge, int cut) {
        int r=S-edge;
        return new[] { new Point(edge+cut,edge), new Point(r-cut,edge),
            new Point(r,edge+cut), new Point(r,r-cut), new Point(r-cut,r),
            new Point(edge+cut,r), new Point(edge,r-cut), new Point(edge,edge+cut) };
    }

    static void Mount(Graphics g,int group) {
        Color rim=Ink[group];
        var frame=Frame(4,16);
        using(var fill=new LinearGradientBrush(new Point(22,2),new Point(89,122),
            Color.FromArgb(rim.R/4,rim.G/4,rim.B/4), Color.FromArgb(6,18,28)))
            g.FillPolygon(fill,frame);
        using(var brush=new LinearGradientBrush(new Point(0,0),new Point(39,121),
            rim,Color.FromArgb(82,rim)))
        using(var pen=new Pen(brush,4)) g.DrawPolygon(pen,frame);
        using(var pen=new Pen(Color.FromArgb(136,201,224,218),2))
            g.DrawPolygon(pen,Frame(10,14));
    }

    static void Main(string[] args) {
        var keys=CardInsignia.Keys;
        if(keys.Length!=N*CardInsignia.Rows || new HashSet<string>(keys).Count!=keys.Length ||
           !File.ReadAllLines(Path.ChangeExtension(args[0],".txt")).SequenceEqual(keys))
            throw new InvalidDataException("Regenerate the Blender portraits for this card manifest.");
        var hashes=new HashSet<string>();
        using(var source=new Bitmap(args[0]))
        using(var atlas=new Bitmap(S*N,S*CardInsignia.Rows,PixelFormat.Format32bppArgb))
        using(var target=Graphics.FromImage(atlas))
        using(var hash=System.Security.Cryptography.SHA256.Create()) {
            int width=source.Width/N;
            if(width*N!=source.Width || width*CardInsignia.Rows!=source.Height || width<S)
                throw new InvalidDataException("Invalid source sheet dimensions.");
            for(int i=0;i<keys.Length;i++)
            using(var tile=new Bitmap(S,S,PixelFormat.Format32bppArgb)) {
                var crop=new Rectangle(i%N*width,i/N*width,width,width);
                using(var still=source.Clone(crop,PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(tile)) {
                    int count=0;
                    for(int y=0;y<width;y+=4)
                    for(int x=0;x<width;x+=4) {
                        Color pixel=still.GetPixel(x,y);
                        if(pixel.A>100 && pixel.GetBrightness()>.12f) count++;
                    }
                    if(count<width*width/512) throw new InvalidDataException("Empty portrait "+keys[i]);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    if(i<43) Mount(g,i<13 ? 0 : i<26 ? 1 : i<38 ? 2 : 3);
                    g.DrawImage(still,new Rectangle(0,0,S,S),0,0,width,width,GraphicsUnit.Pixel);
                }
                target.DrawImageUnscaled(tile,i%N*S,i/N*S);
                var file=Path.Combine(Path.GetDirectoryName(args[1]),keys[i]+".png");
                tile.Save(file,ImageFormat.Png);
                if(!hashes.Add(Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(file)))))
                    throw new InvalidDataException("Duplicate "+keys[i]);
            }
            atlas.Save(args[1],ImageFormat.Png);
        }
    }
}
