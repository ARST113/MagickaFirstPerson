// Offline, read-only XNA3.1 XNB4 -> Wavefront OBJ exporter.
// Build with the 32-bit .NET Framework 4 compiler; relies on the game's original
// locally installed XNA 3.1 native decompressor, accessed via reflection.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class XnbExport
{
    // Per-XNB reader IDs are assigned from each file's own manifest, not
    // assumed global. Some levels omit AdditiveEffectReader entirely.
    private static int sLevelReader, sBiTreeReader, sVertexDeclarationReader;
    private static int sVertexBufferReader, sIndexBufferReader;
    private static int sDeferredEffectReader, sAdditiveEffectReader;
    private sealed class Mesh
    {
        internal int Id, VertexCount, Stride, IndexCount, PrimitiveCount, IndexStart, Nodes, PositionOffset = -1, UvOffset = -1;
        internal byte UvFormat = 255;
        internal bool Visible, CastShadows, Index16, Additive, AlphaDisabled, AlphaMask; internal float Alpha;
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
        ObjectId(r, sVertexDeclarationReader);
        int count = r.ReadInt32();
        Require(count > 0 && count < 32, "Vertex element count " + count);
        for (int i = 0; i < count; i++)
        {
            short stream = r.ReadInt16();
            short offset = r.ReadInt16();
            byte format = r.ReadByte();
            byte method = r.ReadByte(); // XNA VertexElementMethod
            byte usage = r.ReadByte();
            byte usageIndex = r.ReadByte();
            // XNA 3.1 VertexElementUsage: Position=0, TextureCoordinate=5.
            // XNA 3.1 VertexElementFormat: Vector3=2, Vector2=1.
            // Both enum values decompiled from the installed 3.1.0.0 assembly.
            // Only stream 0, Default method and explicitly identified float
            // fields are exported; unknown/packed UV layouts fail closed.
            if (stream == 0 && method == 0 && usage == 0 && usageIndex == 0 && format == 2)
            {
                Require(mesh.PositionOffset < 0, "Duplicate position element on root " + mesh.Id);
                mesh.PositionOffset = offset;
            }
            if (stream == 0 && method == 0 && usage == 5 && usageIndex == 0)
            {
                Require(mesh.UvOffset < 0, "Duplicate UV0 element on root " + mesh.Id);
                mesh.UvOffset = offset;
                mesh.UvFormat = format;
            }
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
        Require(id == sDeferredEffectReader ||
                (sAdditiveEffectReader > 0 && id == sAdditiveEffectReader),
                "Unknown/incompatible effect reader ID " + id + " at " + r.BaseStream.Position);
        mesh.Additive = id == sAdditiveEffectReader;
        if (mesh.Additive)
        {
            SkipSingles(r, 3);
            r.ReadBoolean();
            r.ReadBoolean();
            mesh.Textures.Add(r.ReadString());
            return;
        }
        mesh.Alpha = r.ReadSingle(); // alpha
        r.ReadSingle(); // sharpness
        r.ReadBoolean(); // vertex colors
        r.ReadBoolean(); // reflectivity texture
        mesh.Textures.Add(r.ReadString()); // reflection cube
        mesh.AlphaDisabled = r.ReadBoolean(); // diffuse 0 alpha
        mesh.AlphaMask = r.ReadBoolean(); // alpha mask 0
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
        ObjectId(r, sVertexBufferReader);
        m.Vertices = ReadCheckedBytes(r, r.ReadInt32(), "vertex buffer");
        Require(m.VertexCount * (long)m.Stride == m.Vertices.Length, "Vertex buffer length mismatch at root " + id);
        ObjectId(r, sIndexBufferReader);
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

    private static bool HasUv(Mesh m)
    {
        // No format guessing: XNA 3.1 VertexElementFormat.Vector2 = 1.
        return m.UvOffset >= 0 && m.UvFormat == 1 && m.UvOffset + 8 <= m.Stride;
    }

    private static string MaterialName(Mesh m)
    {
        return "xnb_root_" + m.Id.ToString("D4", CultureInfo.InvariantCulture);
    }

    private static string TextureRole(Mesh m, int slot)
    {
        if (m.Additive) return "additive_diffuse" + slot;
        string[] roles = { "reflection_cube", "diffuse0", "material0", "normal0",
                           "diffuse1", "material1", "normal1" };
        return slot < roles.Length ? roles[slot] : "unknown" + slot;
    }

    private static void WriteOutputs(string inputPath, string outputPath, List<Mesh> meshes,
                                     bool visibleOnly, int animatedPartCount)
    {
        string obj = Path.GetFullPath(outputPath);
        Require(String.Equals(Path.GetExtension(obj), ".obj", StringComparison.OrdinalIgnoreCase),
                "Output filename must have .obj extension");
        string mtl = Path.ChangeExtension(obj, ".mtl");
        string manifest = Path.ChangeExtension(obj, ".export.json");
        Require(!String.Equals(obj, Path.GetFullPath(inputPath), StringComparison.OrdinalIgnoreCase),
                "Source and output must be different files");
        foreach (string path in new[] { obj, mtl, manifest })
        {
            Require(!File.Exists(path), "Refusing to overwrite: " + path);
            Require(Directory.Exists(Path.GetDirectoryName(path)), "Missing output directory: " + path);
        }

        // Validate all input ranges before creating outputs.
        int rootCount = 0, uvRoots = 0, skipped = 0, hidden = 0;
        long exportedVertices = 0, exportedFaces = 0;
        foreach (Mesh m in meshes)
        {
            if (!m.Visible) ++hidden;
            if (visibleOnly && !m.Visible) { ++skipped; continue; }
            Require(m.PositionOffset >= 0 && m.PositionOffset + 12 <= m.Stride,
                    "No supported Vector3 position at root " + m.Id);
            Require(m.VertexCount > 0 && m.VertexCount <= 2000000,
                    "Invalid vertex count root " + m.Id);
            for (int i = m.IndexStart; i < m.IndexStart + m.PrimitiveCount * 3; ++i)
                Require(Index(m, i) >= 0 && Index(m, i) < m.VertexCount,
                        "Out-of-range index root " + m.Id + " at " + i);
            if (HasUv(m)) ++uvRoots;
            ++rootCount;
            exportedVertices += m.VertexCount;
            exportedFaces += m.PrimitiveCount;
        }

        UTF8Encoding encoding = new UTF8Encoding(false);
        try
        {
            using (StreamWriter w = new StreamWriter(new FileStream(obj, FileMode.CreateNew), encoding))
            {
                w.WriteLine("# Magicka 1 XNA3.1 XNB4 geometry; original X/Y/Z, no axis transform.");
                w.WriteLine("# Original triangle index winding, no face reversal, no invented normals.");
                w.WriteLine("# Textures in this game are XNB and are intentionally not passed to map_Kd.");
                if (meshes.Count == 0)
                {
                    w.WriteLine("# NO_STATIC_BITREE_GEOMETRY: original XNB BiTreeModel has zero roots.");
                    w.WriteLine("# Animated level parts are separate XNB objects and are not exported as static triangles.");
                }
                w.WriteLine("mtllib " + Path.GetFileName(mtl));
                long vertexBase = 0, uvBase = 0;
                foreach (Mesh m in meshes)
                {
                    if (visibleOnly && !m.Visible) continue;
                    bool uv = HasUv(m);
                    w.WriteLine();
                    w.WriteLine("o root_" + m.Id.ToString("D4", CultureInfo.InvariantCulture) +
                                (m.Visible ? "_visible" : "_HIDDEN_IN_XNB"));
                    w.WriteLine("# source_root=" + m.Id + " visible=" + m.Visible +
                                " shadow=" + m.CastShadows + " additive=" + m.Additive +
                                " source_index_start=" + m.IndexStart +
                                " source_primitive_count=" + m.PrimitiveCount +
                                " uv0_format=" + m.UvFormat + " uv0_exported=" + uv);
                    w.WriteLine("usemtl " + MaterialName(m));
                    for (int k = 0; k < m.VertexCount; ++k)
                    {
                        w.Write("v ");
                        w.Write(Float(Component(m, k, 0))); w.Write(' ');
                        w.Write(Float(Component(m, k, 1))); w.Write(' ');
                        w.WriteLine(Float(Component(m, k, 2)));
                    }
                    if (uv)
                    {
                        for (int k = 0; k < m.VertexCount; ++k)
                        {
                            int offset = k * m.Stride + m.UvOffset;
                            float u = BitConverter.ToSingle(m.Vertices, offset);
                            float v = BitConverter.ToSingle(m.Vertices, offset + 4);
                            Require(!float.IsNaN(u) && !float.IsNaN(v) &&
                                    !float.IsInfinity(u) && !float.IsInfinity(v),
                                    "Nonfinite UV at root " + m.Id + " vertex " + k);
                            w.Write("vt "); w.Write(Float(u)); w.Write(' '); w.WriteLine(Float(v));
                        }
                    }
                    for (int i = m.IndexStart; i < m.IndexStart + m.PrimitiveCount * 3; i += 3)
                    {
                        w.Write("f");
                        for (int k = 0; k < 3; ++k)
                        {
                            int local = Index(m, i + k);
                            w.Write(' ');
                            w.Write(vertexBase + local + 1);
                            if (uv)
                            {
                                w.Write('/');
                                w.Write(uvBase + local + 1);
                            }
                        }
                        w.WriteLine();
                    }
                    vertexBase += m.VertexCount;
                    if (uv) uvBase += m.VertexCount;
                }
                w.Flush();
            }
            using (StreamWriter w = new StreamWriter(new FileStream(mtl, FileMode.CreateNew), encoding))
            {
                w.WriteLine("# Source XNB references preserved below; no decoded textures supplied.");
                w.WriteLine("# All materials are NON-TEXTURED PLACEHOLDERS for later Blender conversion.");
                foreach (Mesh m in meshes)
                {
                    if (visibleOnly && !m.Visible) continue;
                    w.WriteLine();
                    w.WriteLine("newmtl " + MaterialName(m));
                    w.WriteLine("# source_root_id " + m.Id + " visible " + m.Visible +
                                " effect " + (m.Additive ? "AdditiveEffect" : "RenderDeferredEffect"));
                    for (int t = 0; t < m.Textures.Count; ++t)
                        w.WriteLine("# xnb_ref_" + TextureRole(m, t) + " " +
                                    (String.IsNullOrEmpty(m.Textures[t]) ? "<none>" : m.Textures[t]));
                    w.WriteLine("Kd 0.800000 0.800000 0.800000");
                    w.WriteLine("d 1.000000");
                }
                w.Flush();
            }

            string sourceHash;
            using (SHA256 sha = SHA256.Create())
            using (FileStream s = File.OpenRead(inputPath))
                sourceHash = BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
            StringBuilder b = new StringBuilder();
            b.Append("{\n \"source_file\": ").Append(Quote(Path.GetFileName(inputPath)))
             .Append(",\n \"source_sha256\": ").Append(Quote(sourceHash))
             .Append(",\n \"obj\": ").Append(Quote(Path.GetFileName(obj)))
             .Append(",\n \"mtl\": ").Append(Quote(Path.GetFileName(mtl)))
             .Append(",\n \"coordinate_transform\": \"none; source XNA XYZ and winding\"\n")
             .Append(", \"original_hidden_roots\": ").Append(hidden)
             .Append(", \"source_bi_tree_root_count\": ").Append(meshes.Count)
             .Append(", \"has_static_bi_tree_geometry\": ").Append(meshes.Count > 0 ? "true" : "false")
             .Append(", \"source_animated_level_parts_declared\": ").Append(animatedPartCount)
             .Append(", \"animated_parts_exported\": false")
             .Append(", \"visible_only\": ").Append(visibleOnly ? "true" : "false")
             .Append(", \"exported_roots\": ").Append(rootCount)
             .Append(", \"exported_vertices\": ").Append(exportedVertices)
             .Append(", \"exported_triangles\": ").Append(exportedFaces)
             .Append(", \"roots_with_verified_float2_uv0\": ").Append(uvRoots)
             .Append(", \"roots\": [\n");
            for (int i = 0; i < meshes.Count; ++i)
            {
                Mesh m = meshes[i];
                b.Append("  {\"id\": ").Append(m.Id)
                 .Append(", \"exported\": ").Append((!visibleOnly || m.Visible) ? "true" : "false")
                 .Append(", \"visible_in_game\": ").Append(m.Visible ? "true" : "false")
                 .Append(", \"cast_shadows\": ").Append(m.CastShadows ? "true" : "false")
                 .Append(", \"effect\": ").Append(Quote(m.Additive ? "AdditiveEffect" : "RenderDeferredEffect"))
                 .Append(", \"material\": ").Append(Quote(MaterialName(m)))
                 .Append(", \"vertex_count\": ").Append(m.VertexCount)
                 .Append(", \"primitive_count\": ").Append(m.PrimitiveCount)
                 .Append(", \"index_start\": ").Append(m.IndexStart)
                 .Append(", \"vertex_stride\": ").Append(m.Stride)
                 .Append(", \"position_offset\": ").Append(m.PositionOffset)
                 .Append(", \"uv0_offset\": ").Append(m.UvOffset)
                 .Append(", \"uv0_xna_format\": ").Append(m.UvFormat)
                 .Append(", \"uv0_exported\": ").Append(HasUv(m) ? "true" : "false")
                 .Append(", \"bounds\": [[")
                 .Append(Float(m.Min[0])).Append(',').Append(Float(m.Min[1])).Append(',').Append(Float(m.Min[2]))
                 .Append("],[")
                 .Append(Float(m.Max[0])).Append(',').Append(Float(m.Max[1])).Append(',').Append(Float(m.Max[2]))
                 .Append("]], \"texture_refs\": [");
                for (int j = 0; j < m.Textures.Count; ++j)
                {
                    if (j != 0) b.Append(',');
                    b.Append("{\"role\":").Append(Quote(TextureRole(m, j)))
                     .Append(",\"xnb_ref\":").Append(Quote(m.Textures[j])).Append('}');
                }
                b.Append("]}").Append(i + 1 == meshes.Count ? "\n" : ",\n");
            }
            b.Append(" ]\n}\n");
            File.WriteAllText(manifest, b.ToString(), encoding);
            Console.WriteLine("obj=" + obj);
            Console.WriteLine("mtl=" + mtl);
            Console.WriteLine("manifest=" + manifest);
            Console.WriteLine("exported_roots=" + rootCount + " hidden_source_roots=" + hidden +
                              " skipped_roots=" + skipped + " vertices=" + exportedVertices +
                              " triangles=" + exportedFaces + " verified_uv_roots=" + uvRoots);
        }
        catch
        {
            // Outputs have been preflighted as nonexistent, so cleanup cannot
            // delete preexisting files. Game input is never opened for writing.
            foreach (string path in new[] { obj, mtl, manifest })
                if (File.Exists(path)) File.Delete(path);
            throw;
        }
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

    private static int FindReader(List<string> readers, string fullName, bool required)
    {
        int match = 0;
        for (int i = 0; i < readers.Count; ++i)
        {
            // Match assembly-qualified C# type names, without assuming their
            // ordering in the XNB type-reader manifest.
            if (readers[i].StartsWith(fullName + ",", StringComparison.Ordinal) ||
                String.Equals(readers[i], fullName, StringComparison.Ordinal))
            {
                Require(match == 0, "Duplicate XNB reader: " + fullName);
                match = i + 1;
            }
        }
        Require(!required || match > 0, "Required XNB reader absent: " + fullName);
        return match;
    }

    private static int Main(string[] args)
    {
        try
        {
        if (args.Length < 2 || args.Length > 3 ||
            (args.Length == 3 && args[2] != "--visible-only"))
            throw new ArgumentException("Usage: XnbExport.exe <read-only level.xnb> <new target.obj> [--visible-only]");
        bool visibleOnly = args.Length == 3;
        using (FileStream file = File.OpenRead(args[0]))
        using (BinaryReader header = new BinaryReader(file, Encoding.UTF8))
        {
            string magic = new string(header.ReadChars(3));
            char platform = (char)header.ReadByte();
            byte version = header.ReadByte();
            byte flags = header.ReadByte();
            int stored = header.ReadInt32();
            if (magic != "XNB" || platform != 'w' || version != 4)
                throw new InvalidDataException("Expected Windows XNB version 4");
            if (stored != file.Length) throw new InvalidDataException("Declared size != physical size");
            if ((flags & 0x7F) != 0) throw new InvalidDataException("Unsupported XNB flags 0x" + flags.ToString("X2"));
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
                    List<string> readers = new List<string>();
                    for (int i = 0; i < count; ++i)
                    {
                        string name = reader.ReadString();
                        int vers = reader.ReadInt32();
                        readers.Add(name);
                        Console.WriteLine("reader[" + (i + 1) + "]=" + name + " schema=" + vers);
                    }
                    sLevelReader = FindReader(readers, "Magicka.ContentReaders.LevelModelReader", true);
                    sBiTreeReader = FindReader(readers, "PolygonHead.Pipeline.BiTreeModelReader", true);
                    sVertexDeclarationReader = FindReader(readers, "Microsoft.Xna.Framework.Content.VertexDeclarationReader", true);
                    sVertexBufferReader = FindReader(readers, "Microsoft.Xna.Framework.Content.VertexBufferReader", true);
                    sIndexBufferReader = FindReader(readers, "Microsoft.Xna.Framework.Content.IndexBufferReader", true);
                    sDeferredEffectReader = FindReader(readers, "PolygonHead.Pipeline.RenderDeferredEffectReader", true);
                    sAdditiveEffectReader = FindReader(readers, "PolygonHead.Pipeline.AdditiveEffectReader", false);
                    int shared = Read7Bit(reader);
                    int rootType = Read7Bit(reader);
                    Console.WriteLine("shared=" + shared + " root_reader_id=" + rootType + " root_data_offset=" + memory.Position);
                    if (rootType != sLevelReader)
                        throw new InvalidDataException("Root must use this file's LevelModelReader ID " + sLevelReader);
                    int treeReader = Read7Bit(reader);
                    int rootCount = reader.ReadInt32();
                    Console.WriteLine("tree_reader_id=" + treeReader + " root_count=" + rootCount);
                    // BiTreeModel.Read (original PolygonHead 1.0) directly
                    // allocates an array of length num; ZERO is a valid
                    // non-static scene. 871 roots are present in the real
                    // ch_dungeons_ch2_s2.xnb; cap at 4096 and preflight
                    // the remaining decompressed payload against a minimal
                    // per-root serialized header to reject bogus counts.
                    const int MaximumRoots = 4096;
                    const int MinimumSerializedRootBytes = 64;
                    long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                    if (treeReader != sBiTreeReader || rootCount < 0 || rootCount > MaximumRoots ||
                        rootCount * (long)MinimumSerializedRootBytes > remaining)
                        throw new InvalidDataException("Unexpected BiTreeModel root count/reader");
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
                    // Magicka.Levels.LevelModel constructor reads the
                    // AnimatedLevelPart count IMMEDIATELY after the BiTree.
                    // This proves a zero-root model is genuinely empty in
                    // the static BiTree section; the following animated
                    // entities must not be misrepresented as static OBJ.
                    Require(reader.BaseStream.Length - reader.BaseStream.Position >= 4,
                            "Truncated LevelModel after BiTree roots");
                    int animatedParts = reader.ReadInt32();
                    Require(animatedParts >= 0 && animatedParts <= 100000,
                            "Invalid AnimatedLevelPart count after BiTree: " + animatedParts);
                    Console.WriteLine("animated_level_parts_declared=" + animatedParts +
                                      " (not decoded/exported as static OBJ)");
                    Console.WriteLine("model_end_offset=" + reader.BaseStream.Position + " remaining_payload=" + (reader.BaseStream.Length - reader.BaseStream.Position));
                    Console.WriteLine("visible_roots=" + visible + " shadow_roots=" + shadow + " additive_roots=" + additive);
                    Console.WriteLine("visible_triangles=" + triangles + " vertical=" + vertical + " upward=" + up + " downward=" + down);
                    foreach (Mesh m in meshes) Console.WriteLine("MATERIAL_FLAG\t" + m.Id + "\t" + m.AlphaDisabled + "\t" + m.AlphaMask + "\t" + m.Alpha.ToString("R", CultureInfo.InvariantCulture) + "\t" + m.Additive);
                }
            }
        }
        return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
