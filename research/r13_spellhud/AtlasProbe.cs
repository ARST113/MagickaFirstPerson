// Read-only check. Only numeric cell statistics are printed.
// No texture, cropped image or intermediate asset is written.
using System;
using System.Collections.Generic;
using System.Reflection;
internal static class AtlasProbe
{
    static int Main(string[] args)
    {
        object image = typeof(XnbTextureDecode).GetMethod("ReadTexture", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { args[0] });
        int format = (int)image.GetType().GetField("Format").GetValue(image);
        XnbTextureDecode.Mip mip = ((List<XnbTextureDecode.Mip>)image.GetType().GetField("Mips").GetValue(image))[0];
        byte[] pixels = XnbTextureDecode.DecodeMip(mip, XnbTextureDecode.SurfaceFormatName(format));
        for (int tile=0;tile<12;tile++)
        {
            int x0=50*(tile%5), y0=156+49*(tile/5);
            int visible=0, edge=0, red=0,green=0,blue=0;
            if (x0+50>mip.Width || y0+49>mip.Height) return 2;
            for (int y=0;y<49;y++)
                for (int x=0;x<50;x++)
                {
                    int off=4*((y+y0)*mip.Width+x+x0);
                    if (pixels[off+3]<128) continue;
                    visible++;
                    if (x==0 || x==49 || y==0 || y==48) edge++;
                    red+=pixels[off+2]; green+=pixels[off+1]; blue+=pixels[off];
                }
            int n=Math.Max(visible,1);
            Console.WriteLine("tile {0} src=({1},{2},50,49) visible={3} edge={4} mean RGB=({5},{6},{7})",
                tile,x0,y0,visible,edge,red/n,green/n,blue/n);
            if (tile<10 && visible<500) return 3;
        }
        return 0;
    }
}
