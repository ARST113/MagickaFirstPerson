// Read-only Magicka XNA 3.1 / XNB4 Texture2D -> PNG extractor.
// Compile as x86 .NET Framework 4; the installed XNA 3.1 DecompressStream
// uses its original native decompression runtime. No GraphicsDevice/game launch.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

internal static class XnbTextureDecode
{
    // A single x86 process may allocate several XNB/decoded copies. Hard caps
    // keep each sequential conversion bounded, even for malformed source files.
    const int MaxDecompressed = 128 * 1024 * 1024;
    const int MaxSide = 4096;

    internal static void Require(bool cond, string msg)
    {
        if (!cond) throw new InvalidDataException(msg);
    }

    internal static string Sha256(byte[] data)
    {
        using (SHA256 sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    internal static string SurfaceFormatName(int value)
    {
        string[] assemblies = {
            "Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d",
            "Microsoft.Xna.Framework.Graphics, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d"
        };
        foreach (string name in assemblies)
        {
            try
            {
                Assembly assembly = Assembly.Load(name);
                Type enumType = assembly.GetType("Microsoft.Xna.Framework.Graphics.SurfaceFormat");
                if (enumType != null && enumType.IsEnum)
                {
                    string enumName = Enum.GetName(enumType, value);
                    return enumName ?? "unrecognized_in_xna31";
                }
            }
            catch (Exception) { }
        }
        return "xna31_enum_unavailable";
    }

    internal static int Read7Bit(BinaryReader r)
    {
        int value = 0;
        for (int i = 0; i < 5; ++i)
        {
            byte b = r.ReadByte();
            Require(!(i == 4 && (b & 0xf0) != 0), "Invalid 7-bit size");
            value |= (b & 0x7f) << (7 * i);
            if ((b & 0x80) == 0) return value;
        }
        throw new InvalidDataException("Overlong 7-bit size");
    }

    internal sealed class Mip
    {
        public int Width, Height;
        public byte[] Data;
    }

    sealed class Texture
    {
        public int Format, Width, Height, SharedResources;
        public readonly List<Mip> Mips = new List<Mip>();
        public string Reader;
        public byte[] Payload;
    }

    static int Expand5(int x) { return (x * 255 + 15) / 31; }
    static int Expand6(int x) { return (x * 255 + 31) / 63; }

    static void Unpack565(ushort packed, byte[] bgr, int p)
    {
        bgr[p] = (byte)Expand5(packed & 31);
        bgr[p + 1] = (byte)Expand6((packed >> 5) & 63);
        bgr[p + 2] = (byte)Expand5((packed >> 11) & 31);
        bgr[p + 3] = 255;
    }

    static void UnpackBlock(byte[] source, int blockOffset, int blockBytes,
        string format, byte[] dest, int width, int height, int startX, int startY)
    {
        bool dxt1 = format == "Dxt1";
        bool dxt3 = format == "Dxt3";
        bool dxt5 = format == "Dxt5";
        int colorOffset = blockOffset + (dxt1 ? 0 : 8);
        ushort c0 = BitConverter.ToUInt16(source, colorOffset);
        ushort c1 = BitConverter.ToUInt16(source, colorOffset + 2);
        uint selectors = BitConverter.ToUInt32(source, colorOffset + 4);
        byte[] palette = new byte[16]; // four BGRA colors
        Unpack565(c0, palette, 0);
        Unpack565(c1, palette, 4);
        if (c0 > c1 || !dxt1)
        {
            for (int c = 0; c < 3; ++c)
            {
                palette[8 + c] = (byte)((2 * palette[c] + palette[4 + c]) / 3);
                palette[12 + c] = (byte)((palette[c] + 2 * palette[4 + c]) / 3);
            }
            palette[11] = palette[15] = 255;
        }
        else
        {
            for (int c = 0; c < 3; ++c)
                palette[8 + c] = (byte)((palette[c] + palette[4 + c]) / 2);
            palette[11] = 255;
            palette[12] = palette[13] = palette[14] = palette[15] = 0;
        }
        byte[] alpha = null;
        ulong alphaSelectors = 0;
        if (dxt5)
        {
            alpha = new byte[8];
            alpha[0] = source[blockOffset];
            alpha[1] = source[blockOffset + 1];
            if (alpha[0] > alpha[1])
            {
                for (int k = 2; k < 8; ++k)
                    alpha[k] = (byte)(((8 - k) * alpha[0] + (k - 1) * alpha[1]) / 7);
            }
            else
            {
                for (int k = 2; k < 6; ++k)
                    alpha[k] = (byte)(((6 - k) * alpha[0] + (k - 1) * alpha[1]) / 5);
                alpha[6] = 0;
                alpha[7] = 255;
            }
            for (int k = 0; k < 6; ++k)
                alphaSelectors |= (ulong)source[blockOffset + 2 + k] << (8 * k);
        }
        for (int y = 0; y < 4; ++y)
        {
            if (startY + y >= height) continue;
            for (int x = 0; x < 4; ++x)
            {
                if (startX + x >= width) continue;
                int n = y * 4 + x;
                int idx = (int)((selectors >> (n * 2)) & 3);
                int p = ((startY + y) * width + startX + x) * 4;
                Buffer.BlockCopy(palette, idx * 4, dest, p, 4);
                if (dxt3)
                {
                    int alphaByte = source[blockOffset + n / 2];
                    dest[p + 3] = (byte)((((n & 1) == 0 ? alphaByte & 15 : alphaByte >> 4) & 15) * 17);
                }
                else if (dxt5)
                    dest[p + 3] = alpha[(int)((alphaSelectors >> (n * 3)) & 7)];
            }
        }
    }

    internal static byte[] DecodeMip(Mip mip, string format)
    {
        int width = mip.Width, height = mip.Height;
        Require((long)width * height * 4 <= 256L * 1024 * 1024,
            "Decoded surface exceeds limit");
        byte[] dst = new byte[checked(width * height * 4)]; // BGRA8
        if (format == "Color")
        {
            Require(mip.Data.Length == dst.Length, "Invalid Color mip size");
            // XNA Color.PackedValue is AABBGGRR, serialized little-endian RGBA.
            for (int i = 0; i < dst.Length; i += 4)
            {
                dst[i] = mip.Data[i + 2];
                dst[i + 1] = mip.Data[i + 1];
                dst[i + 2] = mip.Data[i];
                dst[i + 3] = mip.Data[i + 3];
            }
            return dst;
        }
        Require(format == "Dxt1" || format == "Dxt3" || format == "Dxt5",
            "Unsupported/untested SurfaceFormat: " + format);
        int bytesPerBlock = format == "Dxt1" ? 8 : 16;
        int blocksW = (width + 3) / 4, blocksH = (height + 3) / 4;
        Require(mip.Data.Length == checked(blocksW * blocksH * bytesPerBlock),
            "Invalid " + format + " mip bytes, got " + mip.Data.Length);
        int offset = 0;
        for (int y = 0; y < blocksH; ++y)
        for (int x = 0; x < blocksW; ++x)
        {
            UnpackBlock(mip.Data, offset, bytesPerBlock, format,
                dst, width, height, x * 4, y * 4);
            offset += bytesPerBlock;
        }
        return dst;
    }

    static void ValidateMipLengths(Texture texture)
    {
        string format = SurfaceFormatName(texture.Format);
        // Unknown formats remain probeable, but are deliberately not decoded.
        if (format != "Dxt1" && format != "Dxt3" &&
            format != "Dxt5" && format != "Color")
            return;
        foreach (Mip m in texture.Mips)
        {
            long expected = format == "Color"
                ? (long)m.Width * m.Height * 4
                : (long)((m.Width + 3) / 4) * ((m.Height + 3) / 4) *
                    (format == "Dxt1" ? 8 : 16);
            Require(m.Data.Length == expected,
                "Incorrect " + format + " mip size for " + m.Width + "x" + m.Height +
                ": " + m.Data.Length + " != " + expected);
        }
    }

    internal static void SavePng(byte[] bgra, int width, int height, string output)
    {
        using (Bitmap image = new Bitmap(width, height, PixelFormat.Format32bppArgb))
        {
            System.Drawing.Rectangle rect = new System.Drawing.Rectangle(0, 0, width, height);
            BitmapData bits = image.LockBits(rect, ImageLockMode.WriteOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < height; ++y)
                    Marshal.Copy(bgra, y * width * 4,
                        IntPtr.Add(bits.Scan0, bits.Stride * y), width * 4);
            }
            finally { image.UnlockBits(bits); }
            image.Save(output, ImageFormat.Png);
        }
    }

    static void EnsureSafeOutputPath(string output)
    {
        string root = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Require(output.StartsWith(root, StringComparison.OrdinalIgnoreCase),
            "Output must be inside the isolated textures folder: " + root);
        Require(string.Equals(Path.GetExtension(output), ".png",
            StringComparison.OrdinalIgnoreCase), "PNG extension required");
        Require(!File.Exists(output), "Output already exists: " + output);
    }

    static Texture ReadTexture(string path)
    {
        Texture t = new Texture();
        byte[] input = File.ReadAllBytes(path);
        Require(input.Length >= 14, "XNB truncated");
        using (MemoryStream stream = new MemoryStream(input, false))
        using (BinaryReader h = new BinaryReader(stream, Encoding.UTF8))
        {
            Require(new string(h.ReadChars(3)) == "XNB", "Not XNB");
            Require(h.ReadByte() == (byte)'w', "Only Windows XNBw is supported");
            Require(h.ReadByte() == 4, "Only XNB version 4 is supported");
            byte flags = h.ReadByte();
            Require((flags & 0x7f) == 0, "Unsupported XNB flags");
            int declared = h.ReadInt32();
            Require(declared == input.Length, "Declared XNB length mismatch");
            bool compressed = (flags & 0x80) != 0;
            int expanded = compressed ? h.ReadInt32() : declared - 10;
            Require(expanded > 0 && expanded <= MaxDecompressed, "Invalid expanded length");
            Console.WriteLine("xnb_sha256=" + Sha256(input));
            Console.WriteLine("xnb_version=4 platform=w compressed=" + compressed +
                " bytes=" + declared + " expanded=" + expanded);
            byte[] decoded;
            if (compressed)
            {
                Assembly asm = Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type decompress = asm.GetType("Microsoft.Xna.Framework.Content.DecompressStream", true);
                using (Stream native = (Stream)Activator.CreateInstance(decompress,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                    null, new object[] { stream, declared - 14, expanded }, null))
                using (MemoryStream memory = new MemoryStream(expanded))
                {
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = native.Read(buf, 0, buf.Length)) > 0)
                    {
                        Require(memory.Length + n <= expanded, "Overexpanded XNB");
                        memory.Write(buf, 0, n);
                    }
                    Require(memory.Length == expanded, "Decompressed length mismatch");
                    decoded = memory.ToArray();
                }
            }
            else
            {
                decoded = new byte[expanded];
                Buffer.BlockCopy(input, 10, decoded, 0, expanded);
            }
            t.Payload = decoded;
            Console.WriteLine("payload_sha256=" + Sha256(decoded));
            using (MemoryStream memory = new MemoryStream(decoded, false))
            using (BinaryReader r = new BinaryReader(memory, Encoding.UTF8))
            {
                int count = Read7Bit(r);
                Require(count == 1, "Expected exactly one Texture2D content reader; got " + count);
                string reader = r.ReadString();
                int schema = r.ReadInt32();
                Require(reader.IndexOf("Texture2DReader", StringComparison.Ordinal) >= 0,
                    "Not a Texture2DReader: " + reader);
                Require(schema == 0, "Unexpected Texture2DReader schema version " + schema);
                t.Reader = reader;
                t.SharedResources = Read7Bit(r);
                Require(t.SharedResources == 0, "Unexpected shared resources");
                int root = Read7Bit(r);
                Require(root == 1, "Unexpected root type reader id " + root);
                t.Format = r.ReadInt32();
                t.Width = r.ReadInt32();
                t.Height = r.ReadInt32();
                int mipCount = r.ReadInt32();
                Require(t.Width > 0 && t.Width <= MaxSide &&
                        t.Height > 0 && t.Height <= MaxSide,
                        "Unexpected texture dimensions");
                Require(mipCount > 0 && mipCount < 20, "Bad mip count");
                Console.WriteLine("reader=" + reader + " schema=" + schema + " root=" + root);
                Console.WriteLine("surface_format=" + t.Format + " (" + SurfaceFormatName(t.Format) + ") size=" + t.Width + "x" + t.Height +
                    " mips=" + mipCount);
                for (int mip = 0; mip < mipCount; ++mip)
                {
                    int width = Math.Max(1, t.Width >> mip), height = Math.Max(1, t.Height >> mip);
                    int len = r.ReadInt32();
                    Require(len >= 0 && len <= memory.Length - memory.Position,
                        "Truncated mip " + mip + " length " + len);
                    byte[] raw = r.ReadBytes(len);
                    Require(raw.Length == len, "Truncated mip data");
                    Mip m = new Mip { Width = width, Height = height, Data = raw };
                    t.Mips.Add(m);
                    Console.WriteLine("mip[" + mip + "]=" + width + "x" + height +
                        " bytes=" + len + " sha256=" + Sha256(raw));
                }
                Require(memory.Position == memory.Length,
                    "Unexpected trailing XNB bytes: " + (memory.Length - memory.Position));
            }
        }
        ValidateMipLengths(t);
        return t;
    }

    static int Main(string[] args)
    {
        try
        {
            if ((args.Length != 2 || args[0] != "probe") &&
                (args.Length != 3 || args[0] != "decode"))
                throw new ArgumentException("Usage: XnbTextureDecode.exe probe <input.xnb> | decode <input.xnb> <output.png>");
            Texture t = ReadTexture(Path.GetFullPath(args[1]));
            if (args[0] == "probe") return 0;
            string dest = Path.GetFullPath(args[2]);
            EnsureSafeOutputPath(dest);
            string format = SurfaceFormatName(t.Format);
            byte[] bgra = DecodeMip(t.Mips[0], format);
            Console.WriteLine("decoded_format=BGRA8 width=" + t.Width + " height=" + t.Height +
                " pixel_sha256=" + Sha256(bgra));
            string dir = Path.GetDirectoryName(dest);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            SavePng(bgra, t.Width, t.Height, dest);
            Console.WriteLine("png=" + dest + " sha256=" + Sha256(File.ReadAllBytes(dest)));
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("ERROR: " + error);
            return 1;
        }
    }
}
