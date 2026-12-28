using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class XnbProbe
{
private static void Main(string[] args){
foreach(string name in new string[]{"sword_blunt","sword_sharp","excalibur","sword_cold","sword_flaming","warhammer","gungnr"}) Decode(new string[]{Path.Combine(args[0],name+"_0.xnb")});
Decode(new string[]{args[1]});
}
    private static void Decode(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Usage: XnbProbe <read-only xnb path>");
        using (FileStream file = File.OpenRead(args[0]))
        using (BinaryReader header = new BinaryReader(file, Encoding.UTF8))
        {
            string magic = new string(header.ReadChars(3));
            char platform = (char)header.ReadByte();
            byte version = header.ReadByte();
            byte flags = header.ReadByte();
            int stored = header.ReadInt32();
            if (magic != "XNB" || platform != 'w') throw new InvalidDataException("Not Windows XNB");
            if (stored != file.Length) throw new InvalidDataException("Declared size != physical size");
            bool compressed = (flags & 0x80) != 0;
            int expanded = compressed ? header.ReadInt32() : stored - 10;
            if (expanded < 0 || expanded > 100 * 1024 * 1024) throw new InvalidDataException("Unsafe expanded length");
            Console.WriteLine("file=" + Path.GetFileName(args[0]) + " version=" + version + " platform=" + platform + " flags=0x" + flags.ToString("X2") + " length=" + stored + " payload=" + expanded);
            Stream decoded = file;
            if (compressed)
            {
                Assembly asm = Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type type = asm.GetType("Microsoft.Xna.Framework.Content.DecompressStream", true);
                decoded = (Stream)Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
                    new object[] { file, stored - 14, expanded }, null);
            }
            using (decoded)
            using (MemoryStream memory = new MemoryStream(expanded))
            {
                decoded.CopyTo(memory);
                if (memory.Length != expanded) throw new InvalidDataException("Expanded size mismatch: " + memory.Length + " != " + expanded);
                byte[] data = memory.ToArray();
File.WriteAllBytes(Path.GetFileNameWithoutExtension(args[0])+".bin", memory.ToArray());
}}}}
