using System;
using System.IO;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    // Generated enclosure vertices are stored in one canonical 60-byte layout:
    //   0 Position Vector3, 12 Normal Vector3, 24 UV Vector2, 32 Color Vector4,
    //   48 Tangent Vector3.
    // The runtime clones the material of a native level root, so the vertices
    // must match that root's own declaration (stride 60 single-texture roots,
    // stride 80 two-texture blend roots, ...). Elements are filled by usage;
    // every second UV set repeats the first, binormals are N x T. Formats this
    // code does not know are rejected instead of guessed.
    internal static class VertexLayout
    {
        internal const int CanonicalStride = 60;

        internal static int FormatSize(VertexElementFormat format)
        {
            switch (format)
            {
                case VertexElementFormat.Single: return 4;
                case VertexElementFormat.Vector2: return 8;
                case VertexElementFormat.Vector3: return 12;
                case VertexElementFormat.Vector4: return 16;
                case VertexElementFormat.Color: return 4;
                case VertexElementFormat.Byte4: return 4;
                default: return -1;
            }
        }

        internal static byte[] Convert(byte[] canonical, int count, VertexElement[] elements, int stride)
        {
            if (canonical == null || canonical.Length != count * CanonicalStride)
                throw new InvalidDataException("Canonical vertex data size mismatch");
            if (stride < 12 || stride > 256) throw new InvalidDataException("Unsupported vertex stride " + stride);
            bool position = false;
            foreach (VertexElement e in elements)
            {
                if (e.Stream != 0) throw new InvalidDataException("Multi-stream declaration");
                int size = FormatSize(e.VertexElementFormat);
                if (size < 0) throw new InvalidDataException("Unsupported vertex format " + e.VertexElementFormat);
                if (e.Offset < 0 || e.Offset + size > stride) throw new InvalidDataException("Element outside stride");
                if (e.VertexElementUsage == VertexElementUsage.Position && e.UsageIndex == 0) position = true;
            }
            if (!position) throw new InvalidDataException("Declaration has no position");

            byte[] output = new byte[count * stride];
            float[] v = new float[15];
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < 15; k++) v[k] = BitConverter.ToSingle(canonical, i * CanonicalStride + k * 4);
                float nx = v[3], ny = v[4], nz = v[5], tx = v[12], ty = v[13], tz = v[14];
                float bx = ny * tz - nz * ty, by = nz * tx - nx * tz, bz = nx * ty - ny * tx;
                int baseOffset = i * stride;
                foreach (VertexElement e in elements)
                {
                    int at = baseOffset + e.Offset;
                    switch (e.VertexElementUsage)
                    {
                        case VertexElementUsage.Position: Write(output, at, e.VertexElementFormat, v[0], v[1], v[2], 1f); break;
                        case VertexElementUsage.Normal: Write(output, at, e.VertexElementFormat, nx, ny, nz, 0f); break;
                        case VertexElementUsage.TextureCoordinate: Write(output, at, e.VertexElementFormat, v[6], v[7], 0f, 0f); break;
                        case VertexElementUsage.Color: Write(output, at, e.VertexElementFormat, v[8], v[9], v[10], v[11]); break;
                        case VertexElementUsage.Tangent: Write(output, at, e.VertexElementFormat, tx, ty, tz, 1f); break;
                        case VertexElementUsage.Binormal: Write(output, at, e.VertexElementFormat, bx, by, bz, 1f); break;
                        default: break; // weights/indices/others stay zero
                    }
                }
            }
            return output;
        }

        private static void Write(byte[] output, int at, VertexElementFormat format, float x, float y, float z, float w)
        {
            switch (format)
            {
                case VertexElementFormat.Single: Put(output, at, x); break;
                case VertexElementFormat.Vector2: Put(output, at, x); Put(output, at + 4, y); break;
                case VertexElementFormat.Vector3: Put(output, at, x); Put(output, at + 4, y); Put(output, at + 8, z); break;
                case VertexElementFormat.Vector4: Put(output, at, x); Put(output, at + 4, y); Put(output, at + 8, z); Put(output, at + 12, w); break;
                case VertexElementFormat.Color:
                    // XNA packed Color is stored B,G,R,A in memory.
                    output[at] = ToByte(z); output[at + 1] = ToByte(y); output[at + 2] = ToByte(x); output[at + 3] = ToByte(w); break;
                case VertexElementFormat.Byte4:
                    output[at] = ToByte(x); output[at + 1] = ToByte(y); output[at + 2] = ToByte(z); output[at + 3] = ToByte(w); break;
            }
        }

        private static byte ToByte(float value)
        {
            float c = value < 0f ? 0f : (value > 1f ? 1f : value);
            return (byte)(c * 255f + 0.5f);
        }

        private static void Put(byte[] output, int at, float value)
        {
            byte[] b = BitConverter.GetBytes(value);
            output[at] = b[0]; output[at + 1] = b[1]; output[at + 2] = b[2]; output[at + 3] = b[3];
        }
    }
}
