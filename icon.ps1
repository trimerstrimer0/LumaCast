
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
public static class CastIcon {
    public static void ConvertToIco(string dir) {
        int[] sizes = {16,20,24,32,40,48,64,96,128,256};
        var images = new List<byte[]>();
        using(var src = new Bitmap(Path.Combine(dir,"LumaCast-icon.png"))) {
            foreach(int n in sizes) {
                using(var bitmap = new Bitmap(n,n,PixelFormat.Format32bppArgb))
                using(var buf = new MemoryStream())
                using(var bw = new BinaryWriter(buf)) {
                    using(var g=Graphics.FromImage(bitmap)) {
                        g.CompositingMode=CompositingMode.SourceCopy;
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        g.DrawImage(src,new Rectangle(0,0,n,n),0,0,src.Width,src.Height,GraphicsUnit.Pixel);
                    }
                    if(n==256)bitmap.Save(buf,ImageFormat.Png);
                    else {
                        int maskStride=4*((n+31)/32);
                        bw.Write(40);bw.Write(n);bw.Write(n*2);
                        bw.Write((ushort)1);bw.Write((ushort)32);
                        bw.Write(0);bw.Write(n*n*4);bw.Write(new byte[16]);
                        byte[] mask=new byte[n*maskStride];
                        for(int i=0;i<n;i++)for(int x=0;x<n;x++){
                            Color c=bitmap.GetPixel(x,n-1-i);
                            bw.Write(c.ToArgb());
                            if(c.A==0)mask[i*maskStride+x/8]|=(byte)(128>>(x%8));
                        }
                        bw.Write(mask);
                    }
                    images.Add(buf.ToArray());
                }
            }
        }
        using(var bw=new BinaryWriter(File.Create(Path.Combine(dir,"LumaCast.ico")))) {
            bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)sizes.Length);
            int offset=6+sizes.Length*16;
            for(int i=0;i<sizes.Length;i++){
                bw.Write((byte)sizes[i]);bw.Write((byte)sizes[i]);bw.Write((ushort)0);
                bw.Write((ushort)1);bw.Write((ushort)32);
                bw.Write(images[i].Length);bw.Write(offset);
                offset+=images[i].Length;
            }
            foreach(var bytes in images)bw.Write(bytes);
        }
    }
}
"@
[CastIcon]::ConvertToIco($PSScriptRoot)
