// Extract XNA 3.1 TextureCube XNB4 faces as UNROTATED native face rasters.
// Compiled with XnbTextureDecode.cs: csc /platform:x86 /main:XnbCubeDecode ...
// The verified original XNA3 TextureCubeReader sequence:
// format:int32, size:int32, mipLevels:int32, for face PositiveX..NegativeZ:
//   for each mip: length:int32, bytes[length].
// Face names/order are taken from original CubeMapFace enum, not guessed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

internal static class XnbCubeDecode
{
    const int MaxPayload = 128 * 1024 * 1024;
    const int MaxSide = 4096;
    static readonly string[] Faces = {
        "PositiveX", "NegativeX", "PositiveY", "NegativeY", "PositiveZ", "NegativeZ"
    };
    sealed class Face
    {
        public string Name;
        public byte[] FirstMip;
        public string FirstMipSha;
        public string PngSha;
        public int PngBytes;
    }
    sealed class Cube
    {
        public string SourcePath, SourceSha, FormatName, PayloadSha;
        public int Format, Size, MipCount, TotalBytes;
        public bool Compressed;
        public Face[] FaceData = new Face[6];
    }
    static byte[] DecodeXnb(string path, out bool compressed, out string sourceSha)
    {
        byte[] bytes = File.ReadAllBytes(path);
        XnbTextureDecode.Require(bytes.Length >= 14, "Truncated XNB");
        sourceSha = XnbTextureDecode.Sha256(bytes);
        using (MemoryStream memory = new MemoryStream(bytes, false))
        using (BinaryReader h = new BinaryReader(memory, Encoding.UTF8))
        {
            XnbTextureDecode.Require(new string(h.ReadChars(3)) == "XNB", "Bad XNB magic");
            XnbTextureDecode.Require(h.ReadByte() == (byte)'w' && h.ReadByte() == 4,
                "Not Windows XNB4");
            byte flags = h.ReadByte();
            XnbTextureDecode.Require((flags & 0x7f) == 0, "Unsupported XNB flags");
            int physical = h.ReadInt32();
            XnbTextureDecode.Require(physical == bytes.Length, "XNB length mismatch");
            compressed = (flags & 0x80) != 0;
            int expanded = compressed ? h.ReadInt32() : physical - 10;
            XnbTextureDecode.Require(expanded > 0 && expanded < MaxPayload,
                "Expanded size exceeds cap");
            if (!compressed)
            {
                byte[] output = new byte[expanded];
                Buffer.BlockCopy(bytes, 10, output, 0, expanded);
                return output;
            }
            Assembly xna = Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
            Type decompressor = xna.GetType("Microsoft.Xna.Framework.Content.DecompressStream", true);
            using (Stream native = (Stream)Activator.CreateInstance(decompressor,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new object[] {memory, physical - 14, expanded}, null))
            using (MemoryStream decoded = new MemoryStream(expanded))
            {
                byte[] buffer = new byte[65536];
                int n;
                while ((n = native.Read(buffer, 0, buffer.Length)) != 0)
                {
                    XnbTextureDecode.Require(decoded.Length + n <= expanded, "Expanded length overflow");
                    decoded.Write(buffer, 0, n);
                }
                XnbTextureDecode.Require(decoded.Length == expanded, "Expanded length mismatch");
                return decoded.ToArray();
            }
        }
    }
    static Cube Parse(string source)
    {
        Cube cube = new Cube();
        cube.SourcePath = Path.GetFullPath(source);
        byte[] expanded = DecodeXnb(cube.SourcePath, out cube.Compressed, out cube.SourceSha);
        cube.PayloadSha = XnbTextureDecode.Sha256(expanded);
        cube.TotalBytes = expanded.Length;
        using(MemoryStream memory = new MemoryStream(expanded, false))
        using(BinaryReader reader = new BinaryReader(memory, Encoding.UTF8))
        {
            int readers = XnbTextureDecode.Read7Bit(reader);
            XnbTextureDecode.Require(readers == 1, "Expected one TextureCubeReader");
            string type = reader.ReadString();
            int schema = reader.ReadInt32();
            XnbTextureDecode.Require(type.Contains("Microsoft.Xna.Framework.Content.TextureCubeReader"),
                "Not a native TextureCubeReader: " + type);
            XnbTextureDecode.Require(schema == 0, "Unexpected cube schema version");
            int shared = XnbTextureDecode.Read7Bit(reader);
            int root = XnbTextureDecode.Read7Bit(reader);
            XnbTextureDecode.Require(shared == 0 && root == 1,
                "Unexpected cube shared/root reader IDs");
            cube.Format = reader.ReadInt32();
            cube.Size = reader.ReadInt32();
            cube.MipCount = reader.ReadInt32();
            cube.FormatName = XnbTextureDecode.SurfaceFormatName(cube.Format);
            XnbTextureDecode.Require(cube.FormatName == "Dxt1" ||
                cube.FormatName == "Dxt3" || cube.FormatName == "Dxt5" ||
                cube.FormatName == "Color", "Unsupported cube surface format " + cube.Format);
            XnbTextureDecode.Require(cube.Size > 0 && cube.Size <= MaxSide &&
                (long)cube.Size * cube.Size * 4 <= 64L * 1024 * 1024,
                "Invalid cube side size");
            XnbTextureDecode.Require(cube.MipCount > 0 && cube.MipCount < 20,
                "Invalid cube mip count");
            for(int face=0; face<6; ++face)
            {
                Face f = new Face();
                f.Name = Faces[face];
                for(int mip=0; mip<cube.MipCount; ++mip)
                {
                    int w=Math.Max(1,cube.Size>>mip);
                    int blocks=(w+3)/4;
                    int expected=cube.FormatName=="Color" ? checked(w*w*4) :
                        checked(blocks*blocks*(cube.FormatName=="Dxt1" ? 8 : 16));
                    int length=reader.ReadInt32();
                    XnbTextureDecode.Require(length==expected,
                        "Cube face="+f.Name+" mip="+mip+" length="+length+" expected="+expected);
                    XnbTextureDecode.Require(memory.Length-memory.Position >= length,
                        "Truncated cube face/mip");
                    byte[] b=reader.ReadBytes(length);
                    XnbTextureDecode.Require(b.Length==length, "Short cube read");
                    if(mip==0){f.FirstMip=b;f.FirstMipSha=XnbTextureDecode.Sha256(b);}
                }
                cube.FaceData[face]=f;
            }
            XnbTextureDecode.Require(memory.Position==memory.Length,
                "Unexpected cube trailing payload bytes");
        }
        return cube;
    }
    static string Q(string s)
    {
        return "\"" + s.Replace("\\","\\\\").Replace("\"","\\\"")
            .Replace("\r","\\r").Replace("\n","\\n") + "\"";
    }
    static void WriteMetadata(Cube cube, string dir)
    {
        StringBuilder json = new StringBuilder();
        json.AppendLine("{");
        json.AppendLine(" \"schema\":\"magicka-xna31-native-cubemap-faces-v1\",");
        json.AppendLine(" \"source_absolute\":"+Q(cube.SourcePath)+",");
        json.AppendLine(" \"source_sha256\":"+Q(cube.SourceSha)+",");
        json.AppendLine(" \"payload_sha256\":"+Q(cube.PayloadSha)+",");
        json.AppendLine(" \"compressed\":"+(cube.Compressed?"true":"false")+",");
        json.AppendLine(" \"reader\":\"Microsoft.Xna.Framework.Content.TextureCubeReader\",");
        json.AppendLine(" \"xna_surface_format_id\":"+cube.Format+",");
        json.AppendLine(" \"xna_surface_format_name\":"+Q(cube.FormatName)+",");
        json.AppendLine(" \"face_size\":"+cube.Size+", \"mip_levels\":"+cube.MipCount+",");
        json.AppendLine(" \"pixel_orientation\":\"Native XNA3 texture face raster, no row flips or rotations applied\",");
        json.AppendLine(" \"face_index_order_from_original_xna3\":\"CubeMapFace.PositiveX=0, NegativeX=1, PositiveY=2, NegativeY=3, PositiveZ=4, NegativeZ=5\",");
        json.AppendLine(" \"blender_note\":\"Use XNA/Direct3D cubemap direction conventions when assembling environment; raw faces are not yet a Blender equirectangular panorama\",");
        json.AppendLine(" \"faces\":[");
        for(int i=0;i<cube.FaceData.Length;++i)
        {
            Face f=cube.FaceData[i];
            json.Append("  {\"index\":"+i+",\"face\":"+Q(f.Name)+
                ",\"png\":"+Q(f.Name+".png")+
                ",\"mip0_sha256\":"+Q(f.FirstMipSha)+
                ",\"png_sha256\":"+Q(f.PngSha)+
                ",\"png_bytes\":"+f.PngBytes+"}");
            json.AppendLine(i==cube.FaceData.Length-1 ? "" : ",");
        }
        json.AppendLine(" ]");
        json.AppendLine("}");
        File.WriteAllText(Path.Combine(dir,"cube.json"),json.ToString(),Encoding.UTF8);
    }
    static int Main(string[] args)
    {
        try
        {
            if((args.Length!=2 || args[0]!="probe") &&
               (args.Length!=3 || args[0]!="decode"))
                throw new ArgumentException("Usage: XnbCubeDecode.exe probe <SkyCube.xnb> | decode <SkyCube.xnb> <new cube/NAME directory>");
            Cube cube=Parse(args[1]);
            Console.WriteLine("reader=Microsoft.Xna.Framework.Content.TextureCubeReader");
            Console.WriteLine("source_sha256="+cube.SourceSha+
                " payload_sha256="+cube.PayloadSha+" compressed="+cube.Compressed);
            Console.WriteLine("surface_format="+cube.Format+" ("+cube.FormatName+")"+
                " cube_face="+cube.Size+"x"+cube.Size+" mip_levels="+cube.MipCount);
            if(args[0]=="probe") return 0;
            string target=Path.GetFullPath(args[2]);
            string root=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
                .TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            string cubeRoot=Path.Combine(root,"cube")+Path.DirectorySeparatorChar;
            XnbTextureDecode.Require(target.StartsWith(cubeRoot,StringComparison.OrdinalIgnoreCase),
                "Output must be within isolated textures/cube");
            XnbTextureDecode.Require(!Directory.Exists(target) && !File.Exists(target),
                "Cube output already exists; refusing to overwrite");
            Directory.CreateDirectory(target);
            foreach(Face f in cube.FaceData)
            {
                XnbTextureDecode.Mip mip=new XnbTextureDecode.Mip {
                    Width=cube.Size,Height=cube.Size,Data=f.FirstMip
                };
                byte[] pixels=XnbTextureDecode.DecodeMip(mip,cube.FormatName);
                string path=Path.Combine(target,f.Name+".png");
                XnbTextureDecode.SavePng(pixels,cube.Size,cube.Size,path);
                byte[] png=File.ReadAllBytes(path);
                f.PngBytes=png.Length;
                f.PngSha=XnbTextureDecode.Sha256(png);
                Console.WriteLine(f.Name+" bytes="+png.Length+" sha256="+f.PngSha);
            }
            WriteMetadata(cube,target);
            Console.WriteLine("metadata="+Path.Combine(target,"cube.json"));
            return 0;
        }
        catch(Exception error) {
            Console.Error.WriteLine("ERROR: "+error);
            return 1;
        }
    }
}
