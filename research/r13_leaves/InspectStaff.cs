// Read installed XNA Game Studio 3.1 XNB4 headers and numeric alpha statistics.
// No graphics device, game startup, image writes or extracted meshes.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal static class InspectStaff {
    static byte[] Payload(string file) {
        using(FileStream f = File.OpenRead(file))
        using(BinaryReader h = new BinaryReader(f,Encoding.UTF8))
        {
            if(new string(h.ReadChars(3))!="XNB" || h.ReadByte()!='w' || h.ReadByte()!=4) throw new InvalidDataException();
            byte flags = h.ReadByte();
            int declared = h.ReadInt32();
            if(declared!=f.Length) throw new InvalidDataException("file length");
            Stream s=f;
            if((flags&128)!=0)
            {
                int expandedLength = h.ReadInt32();
                Assembly assembly=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                    null,new object[]{f,declared-14,expandedLength},null);
            }
            using (MemoryStream output = new MemoryStream()) {
                s.CopyTo(output);
                return output.ToArray();
            }
        }
    }

    static bool Bit(BinaryReader r) {
        byte b=r.ReadByte();
        if (b>1) throw new InvalidDataException("bool");
        return b!=0;
    }
    static string Ref(BinaryReader r) {
        int n=XnbTextureDecode.Read7Bit(r);
        if(n<0 || n>160 || n>r.BaseStream.Length-r.BaseStream.Position) throw new InvalidDataException("path");
        string path=Encoding.UTF8.GetString(r.ReadBytes(n));
        if (Regex.IsMatch(path,@"[^\w \.\\\-\/]")) throw new InvalidDataException("path");
        return path;
    }
    static void Numbers(BinaryReader r,int count) {
        for(int i=0;i<count;i++) {
            float n=r.ReadSingle();
            if(float.IsNaN(n) || Math.Abs(n)>10000) throw new InvalidDataException("float");
        }
    }
    static string Layer(BinaryReader r,out string diffuse) {
        bool disabled=Bit(r), mask=Bit(r);
        Numbers(r,8); diffuse=Ref(r);
        string spg=Ref(r), normal=Ref(r);
        return "disabled="+disabled+" mask="+mask+" diffuse="+diffuse+" spg="+spg+" normal="+normal;
    }
    static int Material(string file, byte[] raw,BinaryReader r,List<string> types,int shared,bool scan) {
        int reader=1+types.FindIndex(t=>t.Contains("RenderDeferredEffectReader"));
        int first=(int)r.BaseStream.Position;
        if(reader==0 || shared<1 || shared>32) return 0;
        // XNB4 ModelReader arrays end with the shared effect list. Require the exact
        // declared count, field types, external reference lengths and payload end.
        for(int pos=Math.Max(first,raw.Length-shared*1250);pos<=raw.Length-shared*50;pos++) {
            if(raw[pos]!=reader) continue;
            List<string> layers=new List<string>();
            List<string> names=new List<string>();
            r.BaseStream.Position=pos;
            try {
                for(int i=0;i<shared;i++) {
                    if(XnbTextureDecode.Read7Bit(r)!=reader) throw new InvalidDataException("reader");
                    float alpha=r.ReadSingle();
                    if(!(alpha>=0f && alpha<=1f)) throw new InvalidDataException("alpha");
                    Numbers(r,1); Bit(r); Bit(r); Ref(r);
                    string name;
                    string layer=Layer(r,out name);
                    names.Add(name);
                    if (Bit(r)) {
                        layer+=" layer1 "+Layer(r,out name);
                    }
                    layers.Add("alpha="+alpha+" "+layer);
                }
                if (r.BaseStream.Position!=raw.Length) continue;
            } catch (IOException) {continue;} catch (InvalidDataException) {continue;}
            for(int i=0;i<shared;i++) {
                string text=Path.GetFileNameWithoutExtension(file)+" "+layers[i];
                if(scan && names[i].Length>0) {
                    string path=Path.Combine(Path.GetDirectoryName(file),names[i]+".xnb");
                    if(File.Exists(path)) text+=" "+Texture(path,true);
                }
                Console.WriteLine(text);
            }
            return shared;
        }
        throw new InvalidDataException("No matching effect data: "+file);
    }
    static string Texture(string file,bool summary) {
        TextWriter original=Console.Out;
        if(summary) Console.SetOut(TextWriter.Null);
        try {
        object image = typeof(XnbTextureDecode).GetMethod("ReadTexture", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { file });
        int format = (int)image.GetType().GetField("Format").GetValue(image);
        List<XnbTextureDecode.Mip> levels = (List<XnbTextureDecode.Mip>)image.GetType().GetField("Mips").GetValue(image);
        foreach (XnbTextureDecode.Mip mip in levels) {
            byte[] pixels = XnbTextureDecode.DecodeMip(mip, XnbTextureDecode.SurfaceFormatName(format));
            int[] hist=new int[256]; int transparent=0, opaque=0;
            int[] brightness=new int[2];
            int[] clearRgb=new int[3];
            for(int i=0;i<pixels.Length;i+=4) {
                int alpha=pixels[i+3];
                hist[alpha]++;
                if (alpha==0) for(int j=0;j<3;j++) clearRgb[j]+=pixels[i+2-j];
                if (alpha>=128) opaque++; else transparent++;
                brightness[alpha>=128?1:0]+=Math.Max(pixels[i],Math.Max(pixels[i+1],pixels[i+2]));
            }
            if(!summary && hist[0]!=0) Console.WriteLine("RGB mean at alpha=0 [{0},{1},{2}]",clearRgb[0]/hist[0],clearRgb[1]/hist[0],clearRgb[2]/hist[0]);
            if(summary) return String.Format("{0} {1}x{2} zero={3} full={4} partial={5}",
                XnbTextureDecode.SurfaceFormatName(format),mip.Width,mip.Height,hist[0],hist[255],
                transparent+opaque-hist[0]-hist[255]);
            Console.WriteLine("Alpha {0}x{1} zero={2},255={3},<128={4},>=128={5},mean brightness=[{6},{7}]",
                mip.Width,mip.Height,hist[0],hist[255],transparent,opaque,brightness[0]/Math.Max(1,transparent),brightness[1]/Math.Max(1,opaque));
        }
        return "";
        } finally {Console.SetOut(original);}
    }
    static int Main(string[] args)
    {
        bool scan=args.Length==2 && args[0]=="--scan";
        int models=0, effects=0, unsupported=0;
        foreach(string file in (scan?Directory.GetFiles(args[1],"*.xnb"):args)) {
            if(!scan) Console.WriteLine("=== "+Path.GetFileName(file));
            byte[] buffer=Payload(file);
            using (BinaryReader br=new BinaryReader(new MemoryStream(buffer))) {
                int readers=XnbTextureDecode.Read7Bit(br);
                List<string> types=new List<string>();
                for(int i=0;i<readers;i++) { types.Add(br.ReadString()); br.ReadInt32(); }
                int shared=XnbTextureDecode.Read7Bit(br);
                int type=XnbTextureDecode.Read7Bit(br)-1;
                if(!scan) Console.WriteLine("root={0}, shared={1}, offset={2}",types[type].Split(',')[0],shared,br.BaseStream.Position);
                if(types[type].Contains("ModelReader")) {
                    models++;
                    int count=Material(file,buffer,br,types,shared,scan);
                    if(count==0) unsupported++;
                    effects+=count;
                    continue;
                }
                if(scan) continue;
                if(types[type].Contains("Texture2DReader")) {Texture(file,false);continue;}
                string text=Encoding.ASCII.GetString(buffer);
                foreach(Match m in Regex.Matches(text,"[A-Za-z0-9_./\\\\-]{4,}")) {
                    if(m.Index<br.BaseStream.Position || m.Value.Length>180 || (!Regex.IsMatch(m.Value,@"(?i)staff|surt|leaf|life|branch|wood|wizard|leaves|item|weapon|model|blade|sword"))) continue;
                    Console.WriteLine("{0}: {1}",m.Index,m.Value);
                }
            }
        }
        if(scan) Console.WriteLine("TOTAL models={0} effects={1} unsupported={2}",models,effects,unsupported);
        return 0;
    }
}
