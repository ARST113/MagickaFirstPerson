// Offline, read-only probe of XNB 4 assets. It does not modify or load the game.
// Build with the 32-bit .NET Framework 4 compiler; relies on the game's original
// locally installed XNA 3.1 native decompressor, accessed via reflection.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class XnbProbe
{
    private sealed class Mesh
    {
        internal int Id, VertexCount, Stride, IndexCount, PrimitiveCount, IndexStart, Nodes, PositionOffset = -1;
        internal bool Visible, CastShadows, Index16, Additive;
        internal float[] Min = new float[3], Max = new float[3];
        internal byte[] Vertices, Indices;
        internal List<string> Textures = new List<string>();
        internal long PositionTriangles, VerticalTriangles, HorizontalTriangles, BackwardTriangles, DegenerateTriangles;
    }

    private sealed class Anchor
    {
        internal string Name;
        internal float X, Y, Z;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private static int ObjectId(BinaryReader r, int expected)
    {
        int id = Read7Bit(r);
        Require(id == expected, "Reader ID " + id + ", expected " + expected + ", at " + r.BaseStream.Position);
        return id;
    }

    private static void ReadVertexDeclaration(BinaryReader r, Mesh mesh)
    {
        ObjectId(r, 3);
        int count = r.ReadInt32();
        Require(count > 0 && count < 32, "Vertex element count " + count);
        for (int i = 0; i < count; i++)
        {
            short stream = r.ReadInt16();
            short offset = r.ReadInt16();
            byte format = r.ReadByte();
            r.ReadByte(); // method
            byte usage = r.ReadByte();
            byte usageIndex = r.ReadByte();
            if (stream == 0 && usage == 0 && usageIndex == 0 && format == 2)
                mesh.PositionOffset = offset;
        }
    }

    private static byte[] ReadCheckedBytes(BinaryReader r, int size, string name)
    {
        Require(size >= 0 && size < 30 * 1024 * 1024 && size <= r.BaseStream.Length - r.BaseStream.Position, "Invalid " + name + " length " + size);
        byte[] bytes = r.ReadBytes(size);
        Require(bytes.Length == size, "Truncated " + name);
        return bytes;
    }

    private static void ReadEffect(BinaryReader r, Mesh mesh)
    {
        int id = Read7Bit(r);
        Require(id == 6 || id == 7, "Unknown effect type " + id + " at " + r.BaseStream.Position);
        mesh.Additive = id == 7;
        if (id == 7)
        {
            SkipSingles(r, 3);
            r.ReadBoolean();
            r.ReadBoolean();
            mesh.Textures.Add(r.ReadString());
            return;
        }
        r.ReadSingle(); // alpha
        r.ReadSingle(); // sharpness
        r.ReadBoolean(); // vertex colors
        r.ReadBoolean(); // reflectivity texture
        mesh.Textures.Add(r.ReadString()); // reflection cube
        r.ReadBoolean(); // diffuse 0 alpha
        r.ReadBoolean(); // alpha mask 0
        SkipSingles(r, 3); // diffuse RGB
        SkipSingles(r, 5); // spec, spec power, emissive, normal, reflectiveness
        for (int i = 0; i < 3; i++) mesh.Textures.Add(r.ReadString()); // diffuse, material, normal
        bool second = r.ReadBoolean();
        if (second)
        {
            r.ReadBoolean();
            r.ReadBoolean();
            SkipSingles(r, 8);
            for (int i = 0; i < 3; i++) mesh.Textures.Add(r.ReadString());
        }
    }

    private static void SkipSingles(BinaryReader r, int count)
    {
        for (int i = 0; i < count; i++) r.ReadSingle();
    }

    private static void ReadNode(BinaryReader r, Mesh mesh, int depth)
    {
        Require(depth < 100, "Excess BiTree depth");
        ++mesh.Nodes;
        int tris = r.ReadInt32();
        int start = r.ReadInt32();
        Require(tris >= 0 && start >= 0 && start + (long)tris * 3 <= mesh.IndexCount, "Index bounds on mesh " + mesh.Id + ": " + start + "+" + tris * 3 + "/" + mesh.IndexCount);
        float[] min = new float[3], max = new float[3];
        for (int k = 0; k < 3; ++k) min[k] = r.ReadSingle();
        for (int k = 0; k < 3; ++k) max[k] = r.ReadSingle();
        Require(min[0] <= max[0] && min[1] <= max[1] && min[2] <= max[2], "Invalid bounds on mesh " + mesh.Id);
        if (depth == 0)
        {
            mesh.PrimitiveCount = tris;
            mesh.IndexStart = start;
            mesh.Min = min;
            mesh.Max = max;
        }
        bool a = r.ReadBoolean();
        if (a) ReadNode(r, mesh, depth + 1);
        bool b = r.ReadBoolean();
        if (b) ReadNode(r, mesh, depth + 1);
    }

    private static int Index(Mesh m, int index)
    {
        int offset = index * (m.Index16 ? 2 : 4);
        return m.Index16 ? BitConverter.ToUInt16(m.Indices, offset) : BitConverter.ToInt32(m.Indices, offset);
    }

    private static float Component(Mesh m, int index, int axis)
    {
        return BitConverter.ToSingle(m.Vertices, index * m.Stride + m.PositionOffset + axis * 4);
    }

    private static void CountTriangles(Mesh m)
    {
        if (m.PositionOffset < 0 || m.Stride < m.PositionOffset + 12) return;
        for (int i = m.IndexStart; i < m.IndexStart + m.PrimitiveCount * 3; i += 3)
        {
            int a = Index(m, i), b = Index(m, i + 1), c = Index(m, i + 2);
            Require(a >= 0 && b >= 0 && c >= 0 && a < m.VertexCount && b < m.VertexCount && c < m.VertexCount, "Out-of-range vertex index on mesh " + m.Id);
            double x1 = Component(m, b, 0) - Component(m, a, 0);
            double y1 = Component(m, b, 1) - Component(m, a, 1);
            double z1 = Component(m, b, 2) - Component(m, a, 2);
            double x2 = Component(m, c, 0) - Component(m, a, 0);
            double y2 = Component(m, c, 1) - Component(m, a, 1);
            double z2 = Component(m, c, 2) - Component(m, a, 2);
            double nx = y1 * z2 - z1 * y2;
            double ny = z1 * x2 - x1 * z2;
            double nz = x1 * y2 - y1 * x2;
            double magnitude = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (magnitude < 0.000001) { ++m.DegenerateTriangles; continue; }
            ++m.PositionTriangles;
            double yup = ny / magnitude;
            if (Math.Abs(yup) < 0.25) ++m.VerticalTriangles;
            else if (yup > 0.75) ++m.HorizontalTriangles;
            else if (yup < -0.75) ++m.BackwardTriangles;
        }
    }

    private static Mesh ReadMesh(BinaryReader r, int id)
    {
        Mesh m = new Mesh();
        m.Id = id;
        m.Visible = r.ReadBoolean();
        m.CastShadows = r.ReadBoolean();
        SkipSingles(r, 3); // sway, entity influence, ground level
        m.VertexCount = r.ReadInt32();
        m.Stride = r.ReadInt32();
        Require(m.VertexCount > 0 && m.Stride >= 12 && m.Stride < 512, "Invalid mesh vertex count/stride at root " + id);
        ReadVertexDeclaration(r, m);
        ObjectId(r, 4);
        m.Vertices = ReadCheckedBytes(r, r.ReadInt32(), "vertex buffer");
        Require(m.VertexCount * (long)m.Stride == m.Vertices.Length, "Vertex buffer length mismatch at root " + id);
        ObjectId(r, 5);
        m.Index16 = r.ReadBoolean();
        m.Indices = ReadCheckedBytes(r, r.ReadInt32(), "index buffer");
        Require(m.Indices.Length % (m.Index16 ? 2 : 4) == 0, "Index buffer length mismatch");
        m.IndexCount = m.Indices.Length / (m.Index16 ? 2 : 4);
        ReadEffect(r, m);
        ReadNode(r, m, 0);
        CountTriangles(m);
        return m;
    }

    private static string Float(float f) { return f.ToString("R", CultureInfo.InvariantCulture); }
    private static string Quote(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

    private static void WriteInventory(string inputPath, List<Mesh> meshes)
    {
        StringBuilder b = new StringBuilder();
        b.AppendLine("{ \"source\": " + Quote(Path.GetFileName(inputPath)) + ", \"roots\": [");
        for (int i = 0; i < meshes.Count; i++)
        {
            Mesh m = meshes[i];
            b.Append(" { \"id\": ").Append(m.Id).Append(", \"visible\": ").Append(m.Visible ? "true" : "false")
             .Append(", \"cast_shadows\": ").Append(m.CastShadows ? "true" : "false")
             .Append(", \"additive\": ").Append(m.Additive ? "true" : "false")
             .Append(", \"vertices\": ").Append(m.VertexCount)
             .Append(", \"stride\": ").Append(m.Stride)
             .Append(", \"triangles\": ").Append(m.PrimitiveCount)
             .Append(", \"nodes\": ").Append(m.Nodes)
             .Append(", \"normals_verified_triangles\": ").Append(m.PositionTriangles)
             .Append(", \"vertical_triangles\": ").Append(m.VerticalTriangles)
             .Append(", \"upward_triangles\": ").Append(m.HorizontalTriangles)
             .Append(", \"downward_triangles\": ").Append(m.BackwardTriangles)
             .Append(", \"degenerate_triangles\": ").Append(m.DegenerateTriangles)
             .Append(", \"bounds\": [[")
             .Append(Float(m.Min[0])).Append(',').Append(Float(m.Min[1])).Append(',').Append(Float(m.Min[2])).Append("],[")
             .Append(Float(m.Max[0])).Append(',').Append(Float(m.Max[1])).Append(',').Append(Float(m.Max[2])).Append("]]")
             .Append(", \"textures\": [");
            for (int j = 0; j < m.Textures.Count; j++)
            {
                if (j > 0) b.Append(',');
                b.Append(Quote(m.Textures[j]));
            }
            b.Append("] }");
            b.AppendLine(i + 1 == meshes.Count ? "" : ",");
        }
        b.AppendLine("] }");
        string path = Path.Combine(Path.GetDirectoryName(typeof(XnbProbe).Assembly.Location), "INVENTORY_" + Path.GetFileNameWithoutExtension(inputPath) + ".json");
        File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
        Console.WriteLine("inventory=" + path);
    }

    private static List<Anchor> ReportLocatorSamples(byte[] data, long afterMeshes)
    {
        // Locator layout: named 7-bit UTF-8 string, Matrix (16 floats), radius.
        // A signature search is diagnostic only; names are accepted when a
        // plausible homogeneous transform follows them in the nonmesh suffix.
        string[] names = { "start0", "start1", "move0", "move1", "spawn_teacher0", "camera_stairs", "exit" };
        List<Anchor> anchors = new List<Anchor>();
        foreach (string name in names)
        {
            byte[] pattern = Encoding.ASCII.GetBytes(name);
            for (long k = afterMeshes + 1; k + pattern.Length + 68 < data.Length; ++k)
            {
                int i = (int)k;
                if (data[i - 1] != pattern.Length) continue;
                bool found = true;
                for (int j = 0; j < pattern.Length; j++) if (data[i + j] != pattern[j]) { found = false; break; }
                if (!found) continue;
                int p = i + pattern.Length;
                float m11 = BitConverter.ToSingle(data, p), m44 = BitConverter.ToSingle(data, p + 60);
                float x = BitConverter.ToSingle(data, p + 48), y = BitConverter.ToSingle(data, p + 52), z = BitConverter.ToSingle(data, p + 56);
                float radius = BitConverter.ToSingle(data, p + 64);
                if (Math.Abs(m44 - 1f) < 0.002f && Math.Abs(m11) <= 1.1f && Math.Abs(x) < 10000 && Math.Abs(y) < 10000 && Math.Abs(z) < 10000 && radius >= 0 && radius < 10000)
                {
                    Console.WriteLine("locator_candidate=" + name + " xyz=(" + Float(x) + "," + Float(y) + "," + Float(z) + ") r=" + Float(radius) + " offset=" + i);
                    Anchor a = new Anchor();
                    a.Name = name; a.X = x; a.Y = y; a.Z = z;
                    anchors.Add(a);
                }
            }
        }
        return anchors;
    }

    // Unoriented vertical ray, so missing above-surface detection is independent
    // of graphics CullMode. Uses the exact author's world-space triangles.
    private static bool HitFromVertical(Mesh m, float x, float z, float eyeY, bool above, ref float nearest)
    {
        if (!m.Visible || m.PositionOffset < 0 || m.Stride < m.PositionOffset + 12) return false;
        if (x < m.Min[0] || x > m.Max[0] || z < m.Min[2] || z > m.Max[2]) return false;
        if (above && m.Max[1] <= eyeY) return false;
        if (!above && m.Min[1] >= eyeY) return false;
        bool found = false;
        for (int i = m.IndexStart; i < m.IndexStart + 3 * m.PrimitiveCount; i += 3)
        {
            int a = Index(m, i), b = Index(m, i + 1), c = Index(m, i + 2);
            double ax = Component(m, a, 0), az = Component(m, a, 2);
            double bx = Component(m, b, 0), bz = Component(m, b, 2);
            double cx = Component(m, c, 0), cz = Component(m, c, 2);
            double det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
            if (Math.Abs(det) < 1e-7) continue;
            double u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det;
            double v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det;
            double w = 1.0 - u - v;
            if (u < -1e-6 || v < -1e-6 || w < -1e-6) continue;
            double y = u * Component(m, a, 1) + v * Component(m, b, 1) + w * Component(m, c, 1);
            if (above && y >= eyeY + 0.1 && y < nearest) { nearest = (float)y; found = true; }
            if (!above && y <= eyeY - 0.1 && y > nearest) { nearest = (float)y; found = true; }
        }
        return found;
    }

    private static void ReportAboveCoverage(List<Mesh> meshes, List<Anchor> anchors)
    {
        foreach (Anchor a in anchors)
        {
            if (a.Name != "start0" && a.Name != "move0" && a.Name != "camera_stairs") continue;
            int rays = 0, aboveHits = 0, belowHits = 0;
            float sampleEye = a.Y + 1.5f; // diagnostic probe; actual eye depends on capsule
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -2; iz <= 2; iz++)
                {
                    float x = a.X + ix * 1.5f, z = a.Z + iz * 1.5f;
                    float above = float.MaxValue, below = float.MinValue;
                    bool aHit = false, bHit = false;
                    foreach (Mesh m in meshes)
                    {
                        aHit |= HitFromVertical(m, x, z, sampleEye, true, ref above);
                        bHit |= HitFromVertical(m, x, z, sampleEye, false, ref below);
                    }
                    ++rays;
                    if (aHit) ++aboveHits;
                    if (bHit) ++belowHits;
                    if (ix == 0 && iz == 0)
                        Console.WriteLine("vertical_centre=" + a.Name + " eyeY=" + Float(sampleEye) + " above=" + (aHit ? Float(above) : "none") + " below=" + (bHit ? Float(below) : "none"));
                }
            Console.WriteLine("vertical_5x5=" + a.Name + " above=" + aboveHits + "/" + rays + " below=" + belowHits + "/" + rays + " spacing=1.5");
        }
    }

    private static int Read7Bit(BinaryReader r)
    {
        int value = 0;
        for (int i = 0; i < 5; ++i)
        {
            byte b = r.ReadByte();
            if (i == 4 && (b & 0xf0) != 0) throw new InvalidDataException("Bad 7-bit number");
            value |= (b & 0x7f) << (7 * i);
            if ((b & 0x80) == 0) return value;
        }
        throw new InvalidDataException("Bad 7-bit number");
    }

    private static void Main(string[] args)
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
                using (SHA256 sha = SHA256.Create())
                    Console.WriteLine("expanded_sha256=" + BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant());
                memory.Position = 0;
                using (BinaryReader reader = new BinaryReader(memory, Encoding.UTF8))
                {
                    int count = Read7Bit(reader);
                    if (count < 0 || count > 256) throw new InvalidDataException("Implausible reader count: " + count);
                    Console.WriteLine("reader_count=" + count);
                    for (int i = 0; i < count; ++i)
                    {
                        string name = reader.ReadString();
                        int vers = reader.ReadInt32();
                        Console.WriteLine("reader[" + (i + 1) + "]=" + name + " schema=" + vers);
                    }
                    int shared = Read7Bit(reader);
                    int rootType = Read7Bit(reader);
                    Console.WriteLine("shared=" + shared + " root_reader_id=" + rootType + " root_data_offset=" + memory.Position);
                    if (rootType < 1 || rootType > count) throw new InvalidDataException("Root type index outside manifest");
                    int treeReader = Read7Bit(reader);
                    int rootCount = reader.ReadInt32();
                    Console.WriteLine("tree_reader_id=" + treeReader + " root_count=" + rootCount);
                    if (treeReader != 2 || rootCount <= 0 || rootCount > 500) throw new InvalidDataException("Unexpected BiTreeModel root count/reader");
                    List<Mesh> meshes = new List<Mesh>();
                    int visible = 0, shadow = 0, additive = 0;
                    long triangles = 0, vertical = 0, up = 0, down = 0;
                    for (int k = 0; k < rootCount; ++k)
                    {
                        Mesh m = ReadMesh(reader, k);
                        meshes.Add(m);
                        if (m.Visible) ++visible;
                        if (m.CastShadows) ++shadow;
                        if (m.Additive) ++additive;
                        if (m.Visible) { triangles += m.PrimitiveCount; vertical += m.VerticalTriangles; up += m.HorizontalTriangles; down += m.BackwardTriangles; }
                    }
                    Console.WriteLine("model_end_offset=" + reader.BaseStream.Position + " remaining_payload=" + (reader.BaseStream.Length - reader.BaseStream.Position));
                    Console.WriteLine("visible_roots=" + visible + " shadow_roots=" + shadow + " additive_roots=" + additive);
                    Console.WriteLine("visible_triangles=" + triangles + " vertical=" + vertical + " upward=" + up + " downward=" + down);
                    List<Anchor> anchors = ReportLocatorSamples(data, reader.BaseStream.Position);
                    ReportAboveCoverage(meshes, anchors);
                    WriteInventory(args[0], meshes);
                }
            }
        }
    }
}
