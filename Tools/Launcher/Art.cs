// The source PNGs are photographed in Tools/Art/Blender/keyart.py.
// Build a Windows icon from the original lossless render with no conversion.
using System;
using System.Drawing;
using System.IO;

static class Art
{
    static void Verify(string path,int width,int height)
    {
        using(var image=Image.FromFile(path))
            if (image.Width!=width || image.Height!=height)
                throw new InvalidDataException("Invalid Blender render: "+path);
    }

    static void Main()
    {
        Verify("Cover.png",1440,820);
        Verify("Leaf.png",256,256);
        byte[] image=File.ReadAllBytes("Leaf.png");
        using(var file=new BinaryWriter(File.Create("Leaf.ico")))
        {
            file.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0});
            file.Write(image.Length);
            file.Write(22);
            file.Write(image);
        }
    }
}
