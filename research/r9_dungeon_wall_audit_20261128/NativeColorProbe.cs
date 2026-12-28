using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

internal static class NativeNormalProbe
{
    private sealed class Element
    {
        public short Stream, Offset;
        public byte Format, Method, Usage, UsageIndex;
    }

    private sealed class Mesh
    {
        public int Id, VertexCount, Stride, IndexStart, PrimitiveCount, PositionOffset = -1, NormalOffset = -1, ColorOffset = -1;
        public bool Index16, VertexColors;
        public float Sharpness, DiffuseR, DiffuseG, DiffuseB, Specular, SpecularPower, Emissive, NormalStrength, Reflectiveness;
        public byte[] Vertices, Indices;
        public List<Element> Declaration = new List<Element>();
    }

    private sealed class Hit
    {
        public double Distance;
        public int Triangle, MeshId;
        public int[] Ids;
        public float[][] Positions, Normals;
        public float[] GeometricNormal;
    }

    private static int levelReader, treeReader, declReader, vertexReader, indexReader, deferredReader, additiveReader;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private static int Seven(BinaryReader reader)
    {
        int value = 0;
        for (int i = 0; i < 5; i++)
        {
            byte b = reader.ReadByte();
            Check(i != 4 || (b & 0xf0) == 0, "invalid 7-bit value");
            value |= (b & 0x7f) << (7 * i);
            if ((b & 0x80) == 0) return value;
        }
        throw new InvalidDataException("unterminated 7-bit value");
    }

    private static void ObjectId(BinaryReader reader, int expected)
    {
        Check(Seven(reader) == expected, "unexpected reader at " + reader.BaseStream.Position);
    }

    private static int Find(List<string> names, string type, bool required)
    {
        int id = 0;
        for (int i = 0; i < names.Count; i++)
            if (names[i] == type || names[i].StartsWith(type + ",", StringComparison.Ordinal)) { Check(id == 0, "duplicate reader " + type); id = i + 1; }
        Check(!required || id > 0, "missing reader " + type);
        return id;
    }

    private static void Floats(BinaryReader reader, int count)
    {
        for (int i = 0; i < count; i++) reader.ReadSingle();
    }

    private static byte[] Bytes(BinaryReader reader, int count)
    {
        Check(count >= 0 && count <= reader.BaseStream.Length - reader.BaseStream.Position, "invalid byte count");
        byte[] data = reader.ReadBytes(count);
        Check(data.Length == count, "truncated bytes");
        return data;
    }

    private static void Node(BinaryReader reader, Mesh mesh, int depth)
    {
        Check(depth < 150, "tree depth");
        int count = reader.ReadInt32(), start = reader.ReadInt32();
        Check(start >= 0 && start + 3L * count <= mesh.Indices.Length / (mesh.Index16 ? 2 : 4), "tree range");
        Floats(reader, 6);
        if (depth == 0) { mesh.PrimitiveCount = count; mesh.IndexStart = start; }
        if (reader.ReadBoolean()) Node(reader, mesh, depth + 1);
        if (reader.ReadBoolean()) Node(reader, mesh, depth + 1);
    }

    private static Mesh ReadMesh(BinaryReader reader, int id)
    {
        Mesh mesh = new Mesh();
        mesh.Id = id;
        reader.ReadBoolean(); reader.ReadBoolean(); Floats(reader, 3);
        mesh.VertexCount = reader.ReadInt32(); mesh.Stride = reader.ReadInt32();
        Check(mesh.VertexCount > 0 && mesh.Stride >= 12 && mesh.Stride <= 256, "vertex layout");
        ObjectId(reader, declReader);
        int count = reader.ReadInt32();
        Check(count > 0 && count <= 32, "declaration count");
        for (int i = 0; i < count; i++)
        {
            Element e = new Element();
            e.Stream = reader.ReadInt16(); e.Offset = reader.ReadInt16();
            e.Format = reader.ReadByte(); e.Method = reader.ReadByte(); e.Usage = reader.ReadByte(); e.UsageIndex = reader.ReadByte();
            mesh.Declaration.Add(e);
            if (e.Stream == 0 && e.Method == 0 && e.Usage == 0 && e.UsageIndex == 0 && e.Format == 2)
            { Check(mesh.PositionOffset < 0 || mesh.PositionOffset == e.Offset, "position"); mesh.PositionOffset = e.Offset; }
            if (e.Stream == 0 && e.Method == 0 && e.Usage == 3 && e.UsageIndex == 0 && e.Format == 2)
            { Check(mesh.NormalOffset < 0 || mesh.NormalOffset == e.Offset, "normal"); mesh.NormalOffset = e.Offset; }
            if (e.Stream == 0 && e.Method == 0 && e.Usage == 10 && e.UsageIndex == 0 && e.Format == 3)
            { Check(mesh.ColorOffset < 0 || mesh.ColorOffset == e.Offset, "color"); mesh.ColorOffset = e.Offset; }
        }
        Check(mesh.PositionOffset >= 0 && mesh.PositionOffset + 12 <= mesh.Stride, "position range");
        ObjectId(reader, vertexReader);
        mesh.Vertices = Bytes(reader, reader.ReadInt32());
        Check(mesh.Vertices.Length == mesh.VertexCount * (long)mesh.Stride, "vertex bytes");
        ObjectId(reader, indexReader);
        mesh.Index16 = reader.ReadBoolean(); mesh.Indices = Bytes(reader, reader.ReadInt32());
        Check(mesh.Indices.Length % (mesh.Index16 ? 2 : 4) == 0, "index bytes");
        int effect = Seven(reader);
        Check(effect == deferredReader || (additiveReader > 0 && effect == additiveReader), "effect reader");
        if (effect == additiveReader)
        {
            Floats(reader, 3); reader.ReadBoolean(); reader.ReadBoolean(); reader.ReadString();
        }
        else
        {
            reader.ReadSingle();
            mesh.Sharpness = reader.ReadSingle();
            mesh.VertexColors = reader.ReadBoolean();
            reader.ReadBoolean(); reader.ReadString();
            reader.ReadBoolean(); reader.ReadBoolean();
            mesh.DiffuseR = reader.ReadSingle(); mesh.DiffuseG = reader.ReadSingle(); mesh.DiffuseB = reader.ReadSingle();
            mesh.Specular = reader.ReadSingle(); mesh.SpecularPower = reader.ReadSingle(); mesh.Emissive = reader.ReadSingle();
            mesh.NormalStrength = reader.ReadSingle(); mesh.Reflectiveness = reader.ReadSingle();
            reader.ReadString(); reader.ReadString(); reader.ReadString();
            if (reader.ReadBoolean())
            {
                reader.ReadBoolean(); reader.ReadBoolean(); Floats(reader, 8);
                reader.ReadString(); reader.ReadString(); reader.ReadString();
            }
        }
        Node(reader, mesh, 0);
        return mesh;
    }

    private static float F(byte[] data, int offset) { return BitConverter.ToSingle(data, offset); }
    private static int Index(Mesh mesh, int n)
    {
        int at = (mesh.IndexStart + n) * (mesh.Index16 ? 2 : 4);
        return mesh.Index16 ? BitConverter.ToUInt16(mesh.Indices, at) : BitConverter.ToInt32(mesh.Indices, at);
    }
    private static void Position(Mesh mesh, int index, float[] value)
    {
        int at = index * mesh.Stride + mesh.PositionOffset;
        value[0] = F(mesh.Vertices, at); value[1] = F(mesh.Vertices, at + 4); value[2] = F(mesh.Vertices, at + 8);
    }
    private static void Normal(Mesh mesh, int index, float[] value)
    {
        if (mesh.NormalOffset < 0) { value[0] = value[1] = value[2] = Single.NaN; return; }
        int at = index * mesh.Stride + mesh.NormalOffset;
        value[0] = F(mesh.Vertices, at); value[1] = F(mesh.Vertices, at + 4); value[2] = F(mesh.Vertices, at + 8);
    }
    private static void Color(Mesh mesh, int index, float[] value)
    {
        if (mesh.ColorOffset < 0) { value[0] = value[1] = value[2] = value[3] = Single.NaN; return; }
        int at = index * mesh.Stride + mesh.ColorOffset;
        value[0] = F(mesh.Vertices, at); value[1] = F(mesh.Vertices, at + 4);
        value[2] = F(mesh.Vertices, at + 8); value[3] = F(mesh.Vertices, at + 12);
    }
    private static string V(float[] value) { return String.Format(CultureInfo.InvariantCulture, "[{0:R}, {1:R}, {2:R}]", value[0], value[1], value[2]); }
    private static string V4(float[] value) { return String.Format(CultureInfo.InvariantCulture, "[{0:R}, {1:R}, {2:R}, {3:R}]", value[0], value[1], value[2], value[3]); }
    private static double Cross2(double ax, double az, double bx, double bz) { return ax * bz - az * bx; }

    private static bool Trace(Mesh mesh, double[] origin, double[] direction, out Hit nearest)
    {
        nearest = null;
        double best = 1e30;
        for (int tri = 0; tri < mesh.PrimitiveCount; tri++)
        {
            int[] ids = { Index(mesh, tri * 3), Index(mesh, tri * 3 + 1), Index(mesh, tri * 3 + 2) };
            float[][] p = new float[3][];
            for (int k = 0; k < 3; k++) { p[k] = new float[3]; Position(mesh, ids[k], p[k]); }
            double e1x = p[1][0] - p[0][0], e1y = p[1][1] - p[0][1], e1z = p[1][2] - p[0][2];
            double e2x = p[2][0] - p[0][0], e2y = p[2][1] - p[0][1], e2z = p[2][2] - p[0][2];
            double hx = direction[1] * e2z - direction[2] * e2y;
            double hy = direction[2] * e2x - direction[0] * e2z;
            double hz = direction[0] * e2y - direction[1] * e2x;
            double a = e1x * hx + e1y * hy + e1z * hz;
            if (Math.Abs(a) < 1e-10) continue;
            double f = 1.0 / a;
            double sx = origin[0] - p[0][0], sy = origin[1] - p[0][1], sz = origin[2] - p[0][2];
            double u = f * (sx * hx + sy * hy + sz * hz);
            if (u < -1e-8 || u > 1.0 + 1e-8) continue;
            double qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x;
            double v = f * (direction[0] * qx + direction[1] * qy + direction[2] * qz);
            if (v < -1e-8 || u + v > 1.0 + 1e-8) continue;
            double t = f * (e2x * qx + e2y * qy + e2z * qz);
            if (t <= 0.001 || t >= best || t > 80.0) continue;
            double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-12) continue;
            Hit hit = new Hit();
            hit.Distance = t; hit.Triangle = tri; hit.MeshId = mesh.Id; hit.Ids = ids; hit.Positions = p;
            hit.Normals = new float[3][]; hit.GeometricNormal = new float[] { (float)(nx / len), (float)(ny / len), (float)(nz / len) };
            for (int k = 0; k < 3; k++) { hit.Normals[k] = new float[3]; Normal(mesh, ids[k], hit.Normals[k]); }
            nearest = hit; best = t;
        }
        return nearest != null;
    }

    private static int Main(string[] args)
    {
        try
        {
            Check(args.Length == 5, "usage: NativeNormalProbe.exe <xnb> <root-id> <x> <y> <z>");
            string path = Path.GetFullPath(args[0]); int selected = int.Parse(args[1], CultureInfo.InvariantCulture);
            double px = double.Parse(args[2], CultureInfo.InvariantCulture), py = double.Parse(args[3], CultureInfo.InvariantCulture), pz = double.Parse(args[4], CultureInfo.InvariantCulture);
            byte[] raw = File.ReadAllBytes(path), expanded;
            using (MemoryStream file = new MemoryStream(raw, false))
            using (BinaryReader head = new BinaryReader(file, Encoding.UTF8))
            {
                Check(new string(head.ReadChars(3)) == "XNB" && head.ReadByte() == (byte)'w' && head.ReadByte() == 4, "XNB header");
                byte flags = head.ReadByte(); Check((flags & 0x7f) == 0, "flags"); int declared = head.ReadInt32(); Check(declared == raw.Length, "length");
                bool compressed = (flags & 0x80) != 0; int size = compressed ? head.ReadInt32() : declared - 10;
                Stream source = file;
                if (compressed)
                {
                    Assembly assembly = Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                    Type type = assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream", true);
                    source = (Stream)Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { file, declared - 14, size }, null);
                }
                using (MemoryStream output = new MemoryStream(size))
                {
                    byte[] buffer = new byte[8192];
                    int read;
                    while ((read = source.Read(buffer, 0, buffer.Length)) > 0) output.Write(buffer, 0, read);
                    Check(output.Length == size, "expanded size");
                    expanded = output.ToArray();
                }
            }
            List<Mesh> meshes = new List<Mesh>(); Mesh root = null;
            using (BinaryReader reader = new BinaryReader(new MemoryStream(expanded, false), Encoding.UTF8))
            {
                int count = Seven(reader); List<string> names = new List<string>();
                for (int i = 0; i < count; i++) { names.Add(reader.ReadString()); reader.ReadInt32(); }
                levelReader = Find(names, "Magicka.ContentReaders.LevelModelReader", true); treeReader = Find(names, "PolygonHead.Pipeline.BiTreeModelReader", true);
                declReader = Find(names, "Microsoft.Xna.Framework.Content.VertexDeclarationReader", true); vertexReader = Find(names, "Microsoft.Xna.Framework.Content.VertexBufferReader", true);
                indexReader = Find(names, "Microsoft.Xna.Framework.Content.IndexBufferReader", true); deferredReader = Find(names, "PolygonHead.Pipeline.RenderDeferredEffectReader", true);
                additiveReader = Find(names, "PolygonHead.Pipeline.AdditiveEffectReader", false);
                Seven(reader); ObjectId(reader, levelReader); ObjectId(reader, treeReader);
                int roots = reader.ReadInt32(); Check(selected >= -1 && selected < roots, "root id");
                for (int i = 0; i < roots; i++) { Mesh mesh = ReadMesh(reader, i); meshes.Add(mesh); if (i == selected) root = mesh; }
            }
            List<Mesh> searchMeshes = selected < 0 ? meshes : new List<Mesh>(new Mesh[] { root });
            if (root != null)
            {
                Console.WriteLine("root=" + root.Id + " stride=" + root.Stride + " positionOffset=" + root.PositionOffset + " normalOffset=" + root.NormalOffset + " colorOffset=" + root.ColorOffset + " vertices=" + root.VertexCount + " triangles=" + root.PrimitiveCount);
                Console.WriteLine("effect vertexColors=" + root.VertexColors + " diffuse=" + V4(new float[] { root.DiffuseR, root.DiffuseG, root.DiffuseB, 1f }) + " emissive=" + root.Emissive.ToString("R", CultureInfo.InvariantCulture) + " specular=" + root.Specular.ToString("R", CultureInfo.InvariantCulture));
                if (root.ColorOffset >= 0)
                {
                    float[] min = { Single.PositiveInfinity, Single.PositiveInfinity, Single.PositiveInfinity, Single.PositiveInfinity };
                    float[] max = { Single.NegativeInfinity, Single.NegativeInfinity, Single.NegativeInfinity, Single.NegativeInfinity };
                    double[] sum = { 0, 0, 0, 0 };
                    for (int i = 0; i < root.VertexCount; i++)
                    {
                        float[] color = new float[4]; Color(root, i, color);
                        for (int c = 0; c < 4; c++) { min[c] = Math.Min(min[c], color[c]); max[c] = Math.Max(max[c], color[c]); sum[c] += color[c]; }
                    }
                    Console.WriteLine("colorMin=" + V4(min) + " colorMax=" + V4(max) + " colorAvg=" + V4(new float[] { (float)(sum[0] / root.VertexCount), (float)(sum[1] / root.VertexCount), (float)(sum[2] / root.VertexCount), (float)(sum[3] / root.VertexCount) }));
                }
                foreach (Element e in root.Declaration) Console.WriteLine("element stream=" + e.Stream + " offset=" + e.Offset + " format=" + e.Format + " method=" + e.Method + " usage=" + e.Usage + " usageIndex=" + e.UsageIndex);
            }
            else Console.WriteLine("roots=" + searchMeshes.Count);
            int matches = 0;
            foreach (Mesh mesh in searchMeshes)
            {
                for (int tri = 0; tri < mesh.PrimitiveCount && matches < 8; tri++)
                {
                    int[] ids = { Index(mesh, tri * 3), Index(mesh, tri * 3 + 1), Index(mesh, tri * 3 + 2) };
                    float[][] p = new float[3][]; float[][] n = new float[3][];
                    for (int k = 0; k < 3; k++) { p[k] = new float[3]; n[k] = new float[3]; Position(mesh, ids[k], p[k]); Normal(mesh, ids[k], n[k]); }
                    if (Math.Abs(p[0][1] - py) > 0.02 || Math.Abs(p[1][1] - py) > 0.02 || Math.Abs(p[2][1] - py) > 0.02) continue;
                    double minX = Math.Min(p[0][0], Math.Min(p[1][0], p[2][0])), maxX = Math.Max(p[0][0], Math.Max(p[1][0], p[2][0]));
                    double minZ = Math.Min(p[0][2], Math.Min(p[1][2], p[2][2])), maxZ = Math.Max(p[0][2], Math.Max(p[1][2], p[2][2]));
                    if (px < minX - 1e-5 || px > maxX + 1e-5 || pz < minZ - 1e-5 || pz > maxZ + 1e-5) continue;
                    double d0 = Cross2(p[1][0] - p[0][0], p[1][2] - p[0][2], px - p[0][0], pz - p[0][2]);
                    double d1 = Cross2(p[2][0] - p[1][0], p[2][2] - p[1][2], px - p[1][0], pz - p[1][2]);
                    double d2 = Cross2(p[0][0] - p[2][0], p[0][2] - p[2][2], px - p[2][0], pz - p[2][2]);
                    if ((d0 < -1e-7 && d1 < -1e-7 && d2 < -1e-7) || (d0 > 1e-7 && d1 > 1e-7 && d2 > 1e-7))
                    {
                        double ux = p[1][0] - p[0][0], uy = p[1][1] - p[0][1], uz = p[1][2] - p[0][2];
                        double vx = p[2][0] - p[0][0], vy = p[2][1] - p[0][1], vz = p[2][2] - p[0][2];
                        double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        Console.WriteLine("root=" + mesh.Id + " triangle=" + tri + " indices=" + ids[0] + "," + ids[1] + "," + ids[2] + " geometricNormal=[" + (nx / len).ToString("R", CultureInfo.InvariantCulture) + "," + (ny / len).ToString("R", CultureInfo.InvariantCulture) + "," + (nz / len).ToString("R", CultureInfo.InvariantCulture) + "]");
                        for (int k = 0; k < 3; k++) { float[] color = new float[4]; Color(mesh, ids[k], color); Console.WriteLine("  vertex=" + ids[k] + " position=" + V(p[k]) + " normal=" + V(n[k]) + " color=" + V4(color)); }
                        matches++;
                    }
                }
                if (matches >= 8) break;
            }
            Console.WriteLine("matches=" + matches);
            double[] rayOrigin = { px, py + 1.6, pz };
            double[][] directions = {
                new double[] { 1, 0, 0 }, new double[] { -1, 0, 0 },
                new double[] { 0, 0, 1 }, new double[] { 0, 0, -1 },
                new double[] { 0, 1, 0 }, new double[] { 0, -1, 0 },
                new double[] { 0.7071067811865475, 0, 0.7071067811865475 },
                new double[] { -0.7071067811865475, 0, -0.7071067811865475 }
            };
            string[] rayNames = { "+X", "-X", "+Z", "-Z", "+Y", "-Y", "+X+Z", "-X-Z" };
            for (int d = 0; d < directions.Length; d++)
            {
                Hit nearest = null;
                foreach (Mesh mesh in searchMeshes)
                {
                    Hit candidate;
                    if (Trace(mesh, rayOrigin, directions[d], out candidate) && (nearest == null || candidate.Distance < nearest.Distance)) nearest = candidate;
                }
                if (nearest != null)
                {
                    Console.WriteLine("ray=" + rayNames[d] + " root=" + nearest.MeshId + " distance=" + nearest.Distance.ToString("R", CultureInfo.InvariantCulture) + " triangle=" + nearest.Triangle + " geometricNormal=" + V(nearest.GeometricNormal));
                    Mesh hitMesh = null;
                    foreach (Mesh mesh in searchMeshes) if (mesh.Id == nearest.MeshId) hitMesh = mesh;
                    for (int k = 0; k < 3; k++) { float[] color = new float[4]; Color(hitMesh, nearest.Ids[k], color); Console.WriteLine("  vertex=" + nearest.Ids[k] + " position=" + V(nearest.Positions[k]) + " normal=" + V(nearest.Normals[k]) + " color=" + V4(color)); }
                }
                else Console.WriteLine("ray=" + rayNames[d] + " no_hit_within_80m");
            }
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
