// Strict, sequential, read-only decoder for the three remaining source XNB.
// No suffix scanning, no visible OBJ fallback, no game or ContentManager launch.
// Every LevelModel section is read in native order and shared resources must end at EOF.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static partial class SequentialLevelModelDecoder
{
    private sealed class ParseFailure : Exception
    {
        internal readonly long Offset;
        internal readonly string Context;
        internal ParseFailure(long offset, string context, string detail)
            : base(detail) { Offset = offset; Context = context; }
    }

    private sealed class VertexDecl
    {
        internal int Stride;
        internal int Position = -1;
        internal int Color = -1;
    }

    private sealed class NativeBuffer
    {
        internal byte[] Data;
        internal bool Index16;
        internal int IndexCount { get { return Data.Length / (Index16 ? 2 : 4); } }
    }

    private sealed class Mesh
    {
        internal string Kind;
        internal int Slot, VertexCount, TriangleCount, Boundary, NonManifold, Offset, End;
        internal bool Present;
        internal float[] Min = new float[] { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
        internal float[] Max = new float[] { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
        internal string DataSha = "";
    }

    private sealed class LiquidInfo
    {
        internal int Offset, Vertices, Triangles;
        internal string Type;
        internal bool Collision;
    }

    private sealed class ForceInfo
    {
        internal int Offset, Vertices, Triangles;
    }

    private sealed class Result
    {
        internal string Path, ExpectedSha, SourceSha, ExpandedSha, Status, Error = "", ErrorContext = "";
        internal long ErrorOffset = -1, ExpandedLength;
        internal int ReaderCount, ListReader, LevelReader, SharedCount, PayloadStart;
        internal int BiTreeStart, BiTreeEnd, BiTreeRoots;
        internal int AnimatedStart, AnimatedEnd, RootAnimatedParts, TotalAnimatedParts;
        internal int LightsStart, LightsEnd, Lights;
        internal int EffectsStart, EffectsEnd, Effects;
        internal int PhysicsStart, PhysicsEnd, PhysicsEntities;
        internal int WatersStart, WatersEnd, Waters, WaterMeshes, LavaMeshes;
        internal int ForceFieldsStart, ForceFieldsEnd, ForceFields;
        internal int CollisionOffset, TriggersStart, TriggersEnd, Triggers;
        internal int LocatorsStart, LocatorsEnd, Locators;
        internal int NavStart, NavEnd, NavVertices, NavTriangles;
        internal int SharedStart, SharedEnd;
        internal int AnimatedCollisions, AnimatedNavMeshes;
        internal bool CameraPresent;
        internal int PresentCollisionSlots;
        internal long CollisionTriangles, CameraTriangles;
        internal readonly List<Mesh> Meshes = new List<Mesh>();
        internal readonly List<LiquidInfo> Liquids = new List<LiquidInfo>();
        internal readonly List<ForceInfo> Forces = new List<ForceInfo>();
        internal readonly List<int> ModelEffectRefs = new List<int>();
    }

    private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    private static BinaryReader R;
    private static List<string> Readers;
    private static StreamWriter Trace;
    private static Result Current;
    private static readonly List<string> Contexts = new List<string>();
    private static int LevelReader, TreeReader, DeclReader, VbReader, IbReader;
    private static int DeferredReader, AdditiveReader, ModelReader, StringReader, ListReader, VectorReader;
    private static int WaterReader, LavaReader, SharedCount;
    private static int PartSerial;

    private static void Require(bool value, string detail)
    {
        if (!value) throw new ParseFailure(R.BaseStream.Position, CurrentContext(), detail);
    }

    private static string CurrentContext()
    {
        StringBuilder b = new StringBuilder();
        for (int i = 0; i < Contexts.Count; i++)
        {
            if (i != 0) b.Append(" -> ");
            b.Append(Contexts[i]);
        }
        return b.Length == 0 ? "XNB" : b.ToString();
    }

    private static void Enter(string context) { Contexts.Add(context); }
    private static void Leave() { Contexts.RemoveAt(Contexts.Count - 1); }

    private static int Seven()
    {
        int start = (int)R.BaseStream.Position;
        int value = 0;
        for (int i = 0; i < 5; i++)
        {
            int b = R.ReadByte();
            Require(i != 4 || (b & 0xf0) == 0, "invalid 5-byte 7-bit field starting at " + start);
            value |= (b & 127) << (7 * i);
            if ((b & 128) == 0) return value;
        }
        throw new ParseFailure(start, CurrentContext(), "unterminated 7-bit field");
    }

    private static int Reader(string prefix, bool required)
    {
        int found = 0;
        for (int i = 0; i < Readers.Count; i++)
        {
            string name = Readers[i];
            if (name == prefix || name.StartsWith(prefix + ",", StringComparison.Ordinal))
            {
                Require(found == 0, "duplicate native reader " + prefix);
                found = i + 1;
            }
        }
        Require(!required || found != 0, "missing native reader " + prefix);
        return found;
    }

    private static string ReaderName(int id)
    {
        return id > 0 && id <= Readers.Count ? Readers[id - 1] : "<invalid reader " + id + ">";
    }

    private static void ExpectReader(int expected, string field)
    {
        int start = (int)R.BaseStream.Position;
        int actual = Seven();
        Require(actual == expected, field + " reader ID mismatch: expected " + expected +
            " (" + ReaderName(expected) + "), got " + actual + " (" + ReaderName(actual) + ") at " + start);
    }

    private static int Count(int maximum, string field)
    {
        int start = (int)R.BaseStream.Position;
        int n = R.ReadInt32();
        Require(n >= 0 && n <= maximum, field + " invalid Int32 count " + n + " at " + start);
        return n;
    }

    private static int I32(string field)
    {
        int start = (int)R.BaseStream.Position;
        int n = R.ReadInt32();
        Require(n >= 0, field + " negative Int32 " + n + " at " + start);
        return n;
    }

    private static float F(string field)
    {
        int start = (int)R.BaseStream.Position;
        float n = R.ReadSingle();
        Require(!float.IsNaN(n) && !float.IsInfinity(n) && Math.Abs(n) < 1.0e7f,
            field + " nonfinite/implausible float at " + start);
        return n;
    }

    private static void Floats(int count, string field) { for (int i = 0; i < count; i++) F(field); }
    private static void Vector(string field) { Floats(3, field); }
    private static void Matrix(string field) { Floats(16, field); }

    private static bool Bool(string field)
    {
        int start = (int)R.BaseStream.Position;
        int b = R.ReadByte();
        Require(b <= 1, field + " invalid native bool " + b + " at " + start);
        return b == 1;
    }

    private static string Str(string field)
    {
        int start = (int)R.BaseStream.Position;
        int n = Seven();
        Require(n >= 0 && n <= 2048 && n <= R.BaseStream.Length - R.BaseStream.Position,
            field + " invalid string length " + n + " at " + start);
        byte[] bytes = R.ReadBytes(n);
        Require(bytes.Length == n, field + " truncated string at " + start);
        return Encoding.UTF8.GetString(bytes);
    }

    private static string ObjectString(string field)
    {
        int start = (int)R.BaseStream.Position;
        int id = Seven();
        if (id == 0) return null;
        Require(id == StringReader, field + " expected null/StringReader, got " + id +
            " (" + ReaderName(id) + ") at " + start);
        return Str(field);
    }

    private static void Tag(string field) { ObjectString(field + " tag"); }

    private static byte[] Bytes(int size, string field)
    {
        int start = (int)R.BaseStream.Position;
        Require(size >= 0 && size <= 150 * 1024 * 1024 && size <= R.BaseStream.Length - R.BaseStream.Position,
            field + " invalid/truncated byte count " + size + " at " + start);
        byte[] data = R.ReadBytes(size);
        Require(data.Length == size, field + " short byte read at " + start);
        return data;
    }

    private static void SkipBytes(long size, string field)
    {
        int start = (int)R.BaseStream.Position;
        Require(size >= 0 && size <= R.BaseStream.Length - R.BaseStream.Position,
            field + " skip outside payload: " + size + " at " + start);
        R.BaseStream.Position += size;
    }

    private static VertexDecl ParseVertexDecl(string field)
    {
        Enter(field);
        try
        {
            ExpectReader(DeclReader, field);
            int n = Count(32, field + " element count");
            Require(n > 0, field + " empty vertex declaration");
            VertexDecl d = new VertexDecl();
            for (int i = 0; i < n; i++)
            {
                int start = (int)R.BaseStream.Position;
                short stream = R.ReadInt16();
                short offset = R.ReadInt16();
                int format = R.ReadByte();
                int method = R.ReadByte();
                int usage = R.ReadByte();
                int usageIndex = R.ReadByte();
                Require(stream >= 0 && stream < 16 && offset >= 0 && offset < 4096 && format <= 16,
                    field + " invalid vertex element at " + start);
                int size = FormatSize(format);
                d.Stride = Math.Max(d.Stride, offset + size);
                if (stream == 0 && method == 0 && usage == 0 && usageIndex == 0)
                {
                    Require(d.Position < 0, field + " duplicate Position0");
                    Require(format == 2, field + " Position0 is not Vector3");
                    d.Position = offset;
                }
                if (stream == 0 && usage == 3) d.Color = offset;
            }
            Require(d.Stride > 0 && d.Stride <= 512, field + " invalid inferred stride " + d.Stride);
            return d;
        }
        finally { Leave(); }
    }

    private static int FormatSize(int format)
    {
        switch (format)
        {
            case 0: return 4;
            case 1: return 8;
            case 2: return 12;
            case 3: return 16;
            case 4: return 4;
            case 5: return 4;
            case 6: return 4;
            case 7: return 8;
            case 8: return 16;
            case 9: return 4;
            case 10: return 8;
            case 11: return 4;
            case 12: return 8;
            case 13: return 4;
            case 14: return 4;
            case 15: return 4;
            case 16: return 8;
            default: throw new ParseFailure(R.BaseStream.Position, CurrentContext(), "unknown vertex format " + format);
        }
    }

    private static NativeBuffer ParseNativeBuffer(int expected, string field)
    {
        Enter(field);
        try
        {
            ExpectReader(expected, field);
            NativeBuffer b = new NativeBuffer();
            if (expected == IbReader) b.Index16 = Bool(field + " 16-bit indices");
            int start = (int)R.BaseStream.Position;
            int n = R.ReadInt32();
            b.Data = Bytes(n, field);
            if (expected == IbReader)
                Require(n % (b.Index16 ? 2 : 4) == 0, field + " unaligned index bytes at " + start);
            return b;
        }
        finally { Leave(); }
    }

    private static int Index(NativeBuffer b, int i, string field)
    {
        int at = i * (b.Index16 ? 2 : 4);
        Require(i >= 0 && at >= 0 && at + (b.Index16 ? 2 : 4) <= b.Data.Length,
            field + " index outside source buffer");
        return b.Index16 ? BitConverter.ToUInt16(b.Data, at) : BitConverter.ToInt32(b.Data, at);
    }

    private static void ReadDeferredEffect(string field)
    {
        Floats(2, field + " alpha/sharpness");
        Bool(field + " vertex colors");
        Bool(field + " material reflectiveness");
        Str(field + " reflection cube");
        Bool(field + " diffuse0 alpha disabled");
        Bool(field + " alpha mask0");
        Floats(3 + 5, field + " layer0");
        for (int i = 0; i < 3; i++) Str(field + " layer0 texture " + i);
        if (Bool(field + " second layer"))
        {
            Bool(field + " diffuse1 alpha disabled");
            Bool(field + " alpha mask1");
            Floats(8, field + " layer1");
            for (int i = 0; i < 3; i++) Str(field + " layer1 texture " + i);
        }
    }

    private static void ReadAdditiveEffect(string field)
    {
        Floats(3, field + " color tint");
        Bool(field + " vertex colors");
        Bool(field + " texture enabled");
        Str(field + " texture");
    }

    private static void ReadWaterEffect(string field)
    {
        Str(field + " reflection cube");
        Floats(1 + 2 + 2 + 1 + 3 + 3 + 1 + 1 + 1, field + " water parameters");
        Str(field + " bottom texture");
        Str(field + " water normal");
        Floats(1 + 3 + 1 + 1 + 1, field + " ice parameters");
        Str(field + " ice diffuse");
        Str(field + " ice normal");
    }

    private static void ReadLavaEffect(string field)
    {
        Floats(1 + 2 + 2 + 1 + 1 + 1 + 1 + 1, field + " lava parameters");
        Str(field + " tone map");
        Str(field + " temp map");
        Str(field + " mask map");
        Floats(3 + 1 + 1 + 1 + 1, field + " rock parameters");
        Str(field + " rock texture");
        Str(field + " rock normal");
    }

    private static string ReadLiquidEffect(string field)
    {
        int start = (int)R.BaseStream.Position;
        int id = Seven();
        if (id == WaterReader && WaterReader != 0) { ReadWaterEffect(field + " RenderDeferredLiquidEffect"); return "Water"; }
        if (id == LavaReader && LavaReader != 0) { ReadLavaEffect(field + " LavaEffect"); return "Lava"; }
        throw new ParseFailure(start, CurrentContext(), field + " unsupported liquid Effect reader ID " + id +
            " (" + ReaderName(id) + ")");
    }

    private static void ReadEffectObject(string field)
    {
        int start = (int)R.BaseStream.Position;
        int id = Seven();
        if (id == DeferredReader && DeferredReader != 0) ReadDeferredEffect(field + " RenderDeferredEffect");
        else if (id == AdditiveReader && AdditiveReader != 0) ReadAdditiveEffect(field + " AdditiveEffect");
        else throw new ParseFailure(start, CurrentContext(), field + " unsupported Effect reader ID " + id +
            " (" + ReaderName(id) + ")");
    }

    private static void BiTree(string field)
    {
        Enter(field);
        try
        {
            ExpectReader(TreeReader, field);
            int roots = Count(4096, field + " root count");
            Current.BiTreeRoots = roots;
            for (int i = 0; i < roots; i++) BiTreeRoot(i);
        }
        finally { Leave(); }
    }

    private static void BiTreeRoot(int id)
    {
        string field = "LevelModel.BiTreeModel.root[" + id + "]";
        Enter(field);
        try
        {
            Bool(field + " visible"); Bool(field + " cast shadows");
            Floats(3, field + " sway/entity influence/ground level");
            int vertices = I32(field + " vertex count");
            int stride = I32(field + " vertex stride");
            Require(vertices <= 2000000 && stride <= 512 && (vertices == 0 || stride >= 12),
                field + " invalid vertices/stride " + vertices + "/" + stride);
            VertexDecl decl = ParseVertexDecl(field + " declaration");
            Require(decl.Position >= 0 && decl.Position + 12 <= stride, field + " missing/invalid Position0");
            NativeBuffer vb = ParseNativeBuffer(VbReader, field + " vertex buffer");
            Require((long)vertices * stride == vb.Data.Length, field + " vertex count/stride/byte mismatch");
            NativeBuffer ib = ParseNativeBuffer(IbReader, field + " index buffer");
            ReadEffectObject(field + " effect");
            BiTreeNode(field + " node", ib, 0);
        }
        finally { Leave(); }
    }

    private static void BiTreeNode(string field, NativeBuffer ib, int depth)
    {
        Require(depth < 256, field + " excessive BiTree depth");
        int triangles = I32(field + " primitive count");
        int start = I32(field + " index start");
        Require(start + 3L * triangles <= ib.IndexCount, field + " index range outside source IBO");
        Vector(field + " bounds min"); Vector(field + " bounds max");
        if (Bool(field + " child A")) BiTreeNode(field + ".childA", ib, depth + 1);
        if (Bool(field + " child B")) BiTreeNode(field + ".childB", ib, depth + 1);
    }

    private static int BoneRef(int boneCount, string field)
    {
        int start = (int)R.BaseStream.Position;
        int id = boneCount + 1 > 255 ? R.ReadInt32() : R.ReadByte();
        Require(id >= 0 && id <= boneCount, field + " invalid BoneRef " + id + " at " + start);
        return id - 1;
    }

    private static void Model(string field)
    {
        Enter(field);
        try
        {
            ExpectReader(ModelReader, field);
            int bones = Count(2048, field + " bone count");
            for (int i = 0; i < bones; i++)
            {
                ObjectString(field + " bone[" + i + "] name");
                Matrix(field + " bone[" + i + "] transform");
            }
            for (int i = 0; i < bones; i++)
            {
                BoneRef(bones, field + " bone[" + i + "] parent");
                int children = Count(bones, field + " bone[" + i + "] child count");
                for (int j = 0; j < children; j++) BoneRef(bones, field + " bone[" + i + "] child[" + j + "]");
            }
            int declarations = Count(1024, field + " declaration count");
            VertexDecl[] decls = new VertexDecl[declarations];
            for (int i = 0; i < declarations; i++) decls[i] = ParseVertexDecl(field + " declaration[" + i + "]");
            int meshes = Count(10000, field + " mesh count");
            for (int m = 0; m < meshes; m++)
            {
                string mf = field + ".mesh[" + m + "]";
                Enter(mf);
                try
                {
                    string name = ObjectString(mf + " name");
                    Require(!String.IsNullOrEmpty(name), mf + " null/empty ModelMesh name");
                    BoneRef(bones, mf + " parent bone");
                    Floats(4, mf + " bounding sphere");
                    NativeBuffer vb = ParseNativeBuffer(VbReader, mf + " vertex buffer");
                    NativeBuffer ib = ParseNativeBuffer(IbReader, mf + " index buffer");
                    Tag(mf);
                    int parts = Count(10000, mf + " meshpart count");
                    for (int p = 0; p < parts; p++)
                    {
                        string pf = mf + ".part[" + p + "]";
                        int streamOffset = I32(pf + " stream offset");
                        int baseVertex = I32(pf + " base vertex");
                        int vertexCount = I32(pf + " vertex count");
                        int startIndex = I32(pf + " index start");
                        int triangleCount = I32(pf + " primitive count");
                        int declarationIndex = I32(pf + " declaration index");
                        Require(declarationIndex < declarations, pf + " declaration index outside source table");
                        VertexDecl d = decls[declarationIndex];
                        Require(d.Position >= 0 && d.Position + 12 <= d.Stride, pf + " declaration lacks Vector3 Position0");
                        Require(streamOffset + (long)(baseVertex + vertexCount) * d.Stride <= vb.Data.Length,
                            pf + " vertex range outside source VBO");
                        Require(startIndex + 3L * triangleCount <= ib.IndexCount, pf + " index range outside source IBO");
                        for (int i = 0; i < triangleCount * 3; i++)
                        {
                            int index = Index(ib, startIndex + i, pf); RecordPoint(name,vb.Data,streamOffset+(baseVertex+index)*d.Stride+d.Position);
                            Require(index >= 0 && index < vertexCount, pf + " ModelMeshPart index outside NumVertices");
                        }
                        Tag(pf);
                        int effectStart = (int)R.BaseStream.Position;
                        int effect = Seven();
                        Require(effect > 0 && effect <= SharedCount, pf + " invalid shared Effect ID " + effect +
                            " at " + effectStart + "; shared count=" + SharedCount);
                        Current.ModelEffectRefs.Add(effect);
                    }
                }
                finally { Leave(); }
            }
            BoneRef(bones, field + " root bone");
            Tag(field);
        }
        finally { Leave(); }
    }

    private static void AnimatedPart(string field, int depth)
    {
        Require(depth < 64 && ++PartSerial <= 10000, "animated LevelPart recursion/count limit");
        Current.TotalAnimatedParts++;
        Enter(field);
        try
        {
            int partOffset = (int)R.BaseStream.Position;
            string name = Str(field + " name");
            Require(!String.IsNullOrEmpty(name), field + " empty AnimatedLevelPart name");
            Trace.WriteLine("ANIMATED_PART name=" + Safe(name) + " depth=" + depth + " offset=" + partOffset);
            Bool(field + " affect shields");
            BeginPart(name,depth); Model(field + " model");
            Trace.WriteLine("ANIMATED_SECTION name=" + Safe(name) + " model_end=" + R.BaseStream.Position);
            int settings = Count(100000, field + " mesh settings count");
            for (int i = 0; i < settings; i++)
            {
                var label=Str(field + " mesh setting[" + i + "] name");
                if(!Bool(field + " mesh setting[" + i + "] visible"))RecordHidden(label);
                Bool(field + " mesh setting[" + i + "] cast shadows");
            }
            Trace.WriteLine("ANIMATED_SECTION name=" + Safe(name) + " mesh_settings=" + settings + " end=" + R.BaseStream.Position);
            int liquids = Count(100000, field + " liquids count");
            for (int i = 0; i < liquids; i++) Liquid(field + ".liquid[" + i + "]");
            Trace.WriteLine("ANIMATED_SECTION name=" + Safe(name) + " liquids=" + liquids + " end=" + R.BaseStream.Position);
            int locators = Count(100000, field + " locators count");
            for (int i = 0; i < locators; i++)
            {
                Str(field + " locator[" + i + "] name");
                Matrix(field + " locator[" + i + "] transform");
                F(field + " locator[" + i + "] radius");
            }
            Trace.WriteLine("ANIMATED_SECTION name=" + Safe(name) + " locators=" + locators + " end=" + R.BaseStream.Position);
            F(field + " animation duration");
            int frames = Count(100000, field + " animation keyframe count");
            Require(frames > 0, field + " empty AnimationChannel would fail native GetTransform");
            for (int i = 0; i < frames; i++)
            {
                float time = F(field + " keyframe[" + i + "] time");
                if (i == 0) Require(time == 0.0f, field + " first authored keyframe is not time zero");
                CaptureFrame(i,frames,time); Vector(field + " keyframe[" + i + "] translation");
                Floats(4, field + " keyframe[" + i + "] orientation");
                Vector(field + " keyframe[" + i + "] scale");
            }
            Trace.WriteLine("ANIMATED_SECTION name=" + Safe(name) + " animation_frames=" + frames + " end=" + R.BaseStream.Position);
            int effects = Count(100000, field + " effects count");
            for (int i = 0; i < effects; i++) VisualEffect(field + ".effect[" + i + "]");
            int lights = Count(100000, field + " lights count");
            for (int i = 0; i < lights; i++)
            {
                Str(field + " light[" + i + "] name");
                Matrix(field + " light[" + i + "] transform");
            }
            Trace.WriteLine("ANIMATED_SECTION name=" + Safe(name) + " effects=" + effects + " lights=" + lights +
                " collision_bool_offset=" + R.BaseStream.Position);
            if (Bool(field + " collision present"))
            {
                R.ReadByte(); // native CollisionMaterials byte
                Mesh m = ReadMeshInternal(field + " collision", 0, "AnimatedLevelPart.CollisionSkin", false, false);
                if (m.Present) Current.AnimatedCollisions++;
            }
            if (Bool(field + " animated NavMesh present"))
            {
                NavMeshData(field + " animated NavMesh");
                Current.AnimatedNavMeshes++;
            }
            FinishPart(); int children = Count(100000, field + " child count");
            Trace.WriteLine("ANIMATED_PART_END name=" + Safe(name) + " children=" + children + " offset=" + R.BaseStream.Position);
            for (int i = 0; i < children; i++) AnimatedPart(field + ".child[" + i + "]", depth + 1);
        }
        finally { Leave(); }
    }

    private static void Liquid(string field)
    {
        Enter(field);
        try
        {
            int offset = (int)R.BaseStream.Position;
            string type = ReadLiquidEffect(field + " effect");
            NativeBuffer vb = ParseNativeBuffer(VbReader, field + " vertex buffer");
            NativeBuffer ib = ParseNativeBuffer(IbReader, field + " index buffer");
            VertexDecl decl = ParseVertexDecl(field + " declaration");
            Require(decl.Position >= 0 && decl.Position + 12 <= decl.Stride, field + " missing Vector3 Position0");
            Require(decl.Color >= 0 && decl.Color + 4 <= decl.Stride, field + " missing Color element");
            int stride = I32(field + " stride");
            int vertices = I32(field + " vertex count");
            int triangles = I32(field + " primitive count");
            Require(stride > 0 && stride <= 512 && vertices <= 2000000 && triangles <= 2000000,
                field + " invalid liquid stride/counts");
            Require((long)vertices * stride == vb.Data.Length, field + " liquid VBO size/count/stride mismatch");
            Require(3L * triangles <= ib.IndexCount, field + " liquid IBO too small");
            bool collision = Bool(field + " collision enabled");
            Bool(field + " freezable");
            Bool(field + " auto freeze");
            for (int i = 0; i < triangles * 3; i++)
            {
                int index = Index(ib, i, field);
                Require(index >= 0 && index < vertices, field + " liquid index outside vertex set");
            }
            LiquidInfo liquid = new LiquidInfo();
            liquid.Offset = offset; liquid.Type = type; liquid.Vertices = vertices;
            liquid.Triangles = triangles; liquid.Collision = collision;
            Current.Liquids.Add(liquid);
            if (type == "Water") Current.WaterMeshes++; else Current.LavaMeshes++;
            Trace.WriteLine("LIQUID " + Safe(Current.Path) + " offset=" + offset + " end=" + R.BaseStream.Position +
                " type=" + type + " vertices=" + vertices + " triangles=" + triangles + " collision=" + collision);
        }
        finally { Leave(); }
    }

    private static void VisualEffect(string field)
    {
        Str(field + " ID"); Vector(field + " position"); Vector(field + " forward");
        F(field + " range"); Str(field + " effect");
    }

    private static void LevelLight(string field)
    {
        Str(field + " name");
        Vector(field + " position"); Vector(field + " direction");
        int type = R.ReadInt32();
        int variation = R.ReadInt32();
        Require(type == 0 || type == 1 || type == 2, field + " unsupported native LightType " + type);
        Require(variation >= 0 && variation <= 4, field + " unsupported native LightVariationType " + variation);
        Floats(1, field + " range/radius");
        Bool(field + " attenuation"); Floats(2, field + " cutoff/sharpness");
        Vector(field + " diffuse"); Vector(field + " ambient");
        Floats(3, field + " specular/variation");
        I32(field + " shadow map size");
        Bool(field + " cast shadows");
    }

    private static void ForceField(string field)
    {
        Enter(field);
        try
        {
            int offset = (int)R.BaseStream.Position;
            Vector(field + " color");
            Floats(6, field + " width/alpha/falloff/radius/ripple/distortion");
            Bool(field + " vertex color enabled");
            Str(field + " displacement external reference");
            F(field + " TTL");
            NativeBuffer vb = ParseNativeBuffer(VbReader, field + " vertex buffer");
            NativeBuffer ib = ParseNativeBuffer(IbReader, field + " index buffer");
            VertexDecl decl = ParseVertexDecl(field + " declaration");
            Require(decl.Position >= 0 && decl.Position + 12 <= decl.Stride, field + " missing Vector3 Position0");
            int stride = I32(field + " stride");
            int vertices = I32(field + " vertex count");
            int triangles = I32(field + " primitive count");
            Require(stride > 0 && stride <= 512 && vertices <= 2000000 && triangles <= 2000000,
                field + " invalid ForceField stride/counts");
            Require((long)vertices * stride == vb.Data.Length, field + " ForceField VBO size/count/stride mismatch");
            Require(3L * triangles <= ib.IndexCount, field + " ForceField IBO too small");
            for (int i = 0; i < triangles * 3; i++)
            {
                int index = Index(ib, i, field);
                Require(index >= 0 && index < vertices, field + " ForceField index outside vertex set");
            }
            ForceInfo force = new ForceInfo();
            force.Offset = offset; force.Vertices = vertices; force.Triangles = triangles;
            Current.Forces.Add(force);
            Trace.WriteLine("FORCE_FIELD " + Safe(Current.Path) + " offset=" + offset + " end=" + R.BaseStream.Position +
                " vertices=" + vertices + " triangles=" + triangles);
        }
        finally { Leave(); }
    }

    private static Mesh ReadMesh(string field, int slot, string kind, bool store)
    {
        return ReadMeshInternal(field, slot, kind, store, true);
    }

    private static Mesh ReadMeshInternal(string field, int slot, string kind, bool store, bool hasPresenceFlag)
    {
        Enter(field);
        try
        {
            Mesh m = new Mesh();
            m.Kind = kind; m.Slot = slot; m.Offset = (int)R.BaseStream.Position;
            m.Present = true;
            if (hasPresenceFlag) m.Present = Bool(field + " present");
            if (m.Present)
            {
                ExpectReader(ListReader, field + " List<Vector3>");
                m.VertexCount = Count(1000000, field + " vertex count");
                Require(12L * m.VertexCount <= R.BaseStream.Length - R.BaseStream.Position, field + " truncated vertices");
                float[,] triV = new float[m.VertexCount,3]; for (int i = 0; i < m.VertexCount; i++)
                {
                    for (int axis = 0; axis < 3; axis++)
                    {
                        float v = F(field + " vertex[" + i + "]");
                        triV[i,axis]=v; m.Min[axis] = Math.Min(m.Min[axis], v); m.Max[axis] = Math.Max(m.Max[axis], v);
                    }
                }
                m.TriangleCount = Count(2000000, field + " triangle count");
                Require(m.TriangleCount == 0 || m.VertexCount > 0, field + " triangles with zero vertices");
                Require(12L * m.TriangleCount <= R.BaseStream.Length - R.BaseStream.Position, field + " truncated triangles");
                Dictionary<ulong, int> edges = new Dictionary<ulong, int>();
                for (int i = 0; i < m.TriangleCount; i++)
                {
                    int a = R.ReadInt32(), b = R.ReadInt32(), c = R.ReadInt32();
                    Require(a >= 0 && b >= 0 && c >= 0 && a < m.VertexCount && b < m.VertexCount && c < m.VertexCount,
                        field + " triangle[" + i + "] index outside vertex set");
                    if (kind=="LevelModel.CollisionSkin" || (kind == "AnimatedLevelPart.CollisionSkin" && active.Name.StartsWith("island"))) Console.WriteLine((kind=="LevelModel.CollisionSkin" ? "static"+slot:active.Name)+"\t"+string.Join("\t",new float[]{triV[a,0],triV[a,1],triV[a,2],triV[b,0],triV[b,1],triV[b,2],triV[c,0],triV[c,1],triV[c,2]}));
                    Edge(edges, a, b); Edge(edges, b, c); Edge(edges, c, a);
                }
                foreach (int incidence in edges.Values)
                {
                    if (incidence == 1) m.Boundary++; else if (incidence > 2) m.NonManifold++;
                }
            }
            m.End = (int)R.BaseStream.Position;
            R.BaseStream.Position = m.Offset;
            byte[] raw = R.ReadBytes(m.End - m.Offset);
            Require(raw.Length == m.End - m.Offset, field + " short SHA reread");
            if (m.Present) m.DataSha = Hash(raw);
            R.BaseStream.Position = m.End;
            if (store) Current.Meshes.Add(m);
            return m;
        }
        finally { Leave(); }
    }

    private static void Edge(Dictionary<ulong, int> edges, int a, int b)
    {
        uint lo = (uint)Math.Min(a, b), hi = (uint)Math.Max(a, b);
        ulong key = ((ulong)lo << 32) | hi;
        int n; edges.TryGetValue(key, out n); edges[key] = n + 1;
    }

    private static void NavMeshData(string field)
    {
        Enter(field);
        try
        {
            int nv = R.ReadUInt16();
            Require(12L * nv <= R.BaseStream.Length - R.BaseStream.Position, field + " truncated vertices");
            for (int i = 0; i < nv; i++) Vector(field + " vertex[" + i + "]");
            int nt = R.ReadUInt16();
            Require(25L * nt <= R.BaseStream.Length - R.BaseStream.Position, field + " truncated triangles");
            for (int i = 0; i < nt; i++)
            {
                int a = R.ReadUInt16(), b = R.ReadUInt16(), c = R.ReadUInt16();
                int na = R.ReadUInt16(), nb = R.ReadUInt16(), nc = R.ReadUInt16();
                Require(a < nv && b < nv && c < nv, field + " triangle[" + i + "] vertex index outside set");
                Require((na == 65535 || na < nt) && (nb == 65535 || nb < nt) && (nc == 65535 || nc < nt),
                    field + " triangle[" + i + "] neighbour index outside set");
                Floats(3, field + " triangle[" + i + "] costs");
                R.ReadByte(); // MovementProperties flags
            }
        }
        finally { Leave(); }
    }

    private static void NavMesh(string field)
    {
        Enter(field);
        try
        {
            int start = (int)R.BaseStream.Position;
            Current.NavVertices = R.ReadUInt16();
            for (int i = 0; i < Current.NavVertices; i++) Vector(field + " vertex[" + i + "]");
            Current.NavTriangles = R.ReadUInt16();
            for (int i = 0; i < Current.NavTriangles; i++)
            {
                int a = R.ReadUInt16(), b = R.ReadUInt16(), c = R.ReadUInt16();
                int na = R.ReadUInt16(), nb = R.ReadUInt16(), nc = R.ReadUInt16();
                Require(a < Current.NavVertices && b < Current.NavVertices && c < Current.NavVertices,
                    field + " triangle[" + i + "] vertex index outside set");
                Require((na == 65535 || na < Current.NavTriangles) && (nb == 65535 || nb < Current.NavTriangles) &&
                    (nc == 65535 || nc < Current.NavTriangles), field + " triangle[" + i + "] neighbour index outside set");
                Floats(3, field + " triangle[" + i + "] costs");
                R.ReadByte();
            }
            Current.NavStart = start; Current.NavEnd = (int)R.BaseStream.Position;
        }
        finally { Leave(); }
    }

    private static void SharedResources(string field)
    {
        Enter(field);
        try
        {
            Current.SharedStart = (int)R.BaseStream.Position;
            for (int i = 0; i < SharedCount; i++)
            {
                string sf = field + "[" + i + "]";
                int start = (int)R.BaseStream.Position;
                int id = Seven();
                if (id == 0) { Trace.WriteLine("SHARED " + i + " null offset=" + start); continue; }
                Require(id > 0 && id <= Readers.Count, sf + " invalid reader ID " + id + " at " + start);
                if (id == DeferredReader) ReadDeferredEffect(sf + " RenderDeferredEffect");
                else if (id == AdditiveReader && AdditiveReader != 0) ReadAdditiveEffect(sf + " AdditiveEffect");
                else if (id == WaterReader && WaterReader != 0) ReadWaterEffect(sf + " RenderDeferredLiquidEffect");
                else if (id == LavaReader && LavaReader != 0) ReadLavaEffect(sf + " LavaEffect");
                else throw new ParseFailure(start, CurrentContext(), sf + " unsupported shared reader ID " + id +
                    " (" + ReaderName(id) + ")");
                Trace.WriteLine("SHARED " + i + " reader=" + id + " name=" + ReaderName(id) +
                    " offset=" + start + " end=" + R.BaseStream.Position);
            }
            Current.SharedEnd = (int)R.BaseStream.Position;
            Require(R.BaseStream.Position == R.BaseStream.Length, "shared resources stopped at " + R.BaseStream.Position +
                ", payload EOF is " + R.BaseStream.Length + "; trailing bytes=" + (R.BaseStream.Length - R.BaseStream.Position));
        }
        finally { Leave(); }
    }

    private static void LevelModel()
    {
        Enter("LevelModel");
        try
        {
            ExpectReader(LevelReader, "LevelModel root");
            Current.BiTreeStart = (int)R.BaseStream.Position; BiTree("LevelModel.BiTreeModel"); Current.BiTreeEnd = (int)R.BaseStream.Position;
            Current.AnimatedStart = (int)R.BaseStream.Position;
            int animated = Count(100000, "LevelModel animated part count");
            Current.RootAnimatedParts = animated;
            for (int i = 0; i < animated; i++) AnimatedPart("LevelModel.animatedPart[" + i + "]", 0);
            Current.AnimatedEnd = (int)R.BaseStream.Position;

            Current.LightsStart = (int)R.BaseStream.Position;
            Current.Lights = Count(100000, "LevelModel light count");
            for (int i = 0; i < Current.Lights; i++) LevelLight("LevelModel.light[" + i + "]");
            Current.LightsEnd = (int)R.BaseStream.Position;

            Current.EffectsStart = (int)R.BaseStream.Position;
            Current.Effects = Count(100000, "LevelModel visual effect count");
            for (int i = 0; i < Current.Effects; i++) VisualEffect("LevelModel.effect[" + i + "]");
            Current.EffectsEnd = (int)R.BaseStream.Position;

            Current.PhysicsStart = (int)R.BaseStream.Position;
            Current.PhysicsEntities = Count(100000, "LevelModel physics entity count");
            for (int i = 0; i < Current.PhysicsEntities; i++)
            {
                Matrix("LevelModel.physicsEntity[" + i + "] start transform");
                Str("LevelModel.physicsEntity[" + i + "] external template");
            }
            Current.PhysicsEnd = (int)R.BaseStream.Position;

            Current.WatersStart = (int)R.BaseStream.Position;
            Current.Waters = Count(100000, "LevelModel liquid count");
            for (int i = 0; i < Current.Waters; i++) Liquid("LevelModel.liquid[" + i + "]");
            Current.WatersEnd = (int)R.BaseStream.Position;

            Current.ForceFieldsStart = (int)R.BaseStream.Position;
            Current.ForceFields = Count(100000, "LevelModel ForceField count");
            for (int i = 0; i < Current.ForceFields; i++) ForceField("LevelModel.forceField[" + i + "]");
            Current.ForceFieldsEnd = (int)R.BaseStream.Position;

            Current.CollisionOffset = (int)R.BaseStream.Position;
            for (int i = 0; i < 10; i++)
            {
                Mesh m = ReadMesh("LevelModel.CollisionSkin.slot[" + i + "]", i, "LevelModel.CollisionSkin", true);
                if (m.Present) Current.PresentCollisionSlots++;
                Current.CollisionTriangles += m.TriangleCount;
            }
            Mesh camera = ReadMesh("LevelModel.CameraMesh", 10, "LevelModel.CameraMesh", true);
            Current.CameraPresent = camera.Present; Current.CameraTriangles = camera.TriangleCount;

            Current.TriggersStart = (int)R.BaseStream.Position;
            Current.Triggers = Count(50000, "LevelModel TriggerArea count");
            for (int i = 0; i < Current.Triggers; i++)
            {
                Str("LevelModel.trigger[" + i + "] name"); Floats(10, "LevelModel.trigger[" + i + "]");
            }
            Current.TriggersEnd = (int)R.BaseStream.Position;

            Current.LocatorsStart = (int)R.BaseStream.Position;
            Current.Locators = Count(50000, "LevelModel Locator count");
            for (int i = 0; i < Current.Locators; i++)
            {
                Str("LevelModel.locator[" + i + "] name"); Matrix("LevelModel.locator[" + i + "] transform");
                F("LevelModel.locator[" + i + "] radius");
            }
            Current.LocatorsEnd = (int)R.BaseStream.Position;
            NavMesh("LevelModel.NavMesh");
            SharedResources("LevelModel.sharedResources");
            Current.Status = "EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF";
        }
        finally { Leave(); }
    }

    private static byte[] Decompress(string path, int expectedLength)
    {
        using (FileStream f = File.OpenRead(path))
        using (BinaryReader h = new BinaryReader(f, Encoding.UTF8))
        {
            RequireStatic(new string(h.ReadChars(3)) == "XNB" && h.ReadByte() == 'w' && h.ReadByte() == 4,
                "not original Windows XNB4");
            byte flags = h.ReadByte();
            RequireStatic((flags & 127) == 0, "unsupported XNB flags");
            int stored = h.ReadInt32();
            RequireStatic(stored == f.Length, "stored XNB length mismatch");
            int expanded = (flags & 128) != 0 ? h.ReadInt32() : stored - 10;
            RequireStatic(expanded >= 0 && expanded <= expectedLength,
                "unsafe/unexpected expanded length " + expanded);
            Stream d = f;
            if ((flags & 128) != 0)
            {
                Assembly a = Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t = a.GetType("Microsoft.Xna.Framework.Content.DecompressStream", true);
                d = (Stream)Activator.CreateInstance(t, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null, new object[] { f, stored - 14, expanded }, null);
            }
            using (MemoryStream memory = new MemoryStream(expanded))
            {
                byte[] buf = new byte[65536]; int n;
                while ((n = d.Read(buf, 0, buf.Length)) > 0)
                {
                    memory.Write(buf, 0, n);
                    RequireStatic(memory.Length <= expanded, "native decompressor overflow");
                }
                RequireStatic(memory.Length == expanded, "native decompression length mismatch");
                return memory.ToArray();
            }
        }
    }

    private static string Hash(byte[] data)
    {
        using (SHA256 s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(data)).Replace("-", "");
    }

    private static string HashFile(string path)
    {
        using (FileStream f = File.OpenRead(path))
        using (SHA256 s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(f)).Replace("-", "");
    }

    private static void ReadHeader(byte[] expanded)
    {
        R = new BinaryReader(new MemoryStream(expanded, false), Encoding.UTF8);
        int n = Seven();
        Require(n > 0 && n <= 256, "invalid reader manifest count " + n);
        Readers = new List<string>(n);
        for (int i = 0; i < n; i++)
        {
            string name = Str("reader[" + i + "] name");
            R.ReadInt32();
            Readers.Add(name);
            Trace.WriteLine("READER " + (i + 1) + " " + name);
        }
        Current.ReaderCount = n;
        LevelReader = Reader("Magicka.ContentReaders.LevelModelReader", true);
        TreeReader = Reader("PolygonHead.Pipeline.BiTreeModelReader", true);
        DeclReader = Reader("Microsoft.Xna.Framework.Content.VertexDeclarationReader", true);
        VbReader = Reader("Microsoft.Xna.Framework.Content.VertexBufferReader", true);
        IbReader = Reader("Microsoft.Xna.Framework.Content.IndexBufferReader", true);
        DeferredReader = Reader("PolygonHead.Pipeline.RenderDeferredEffectReader", true);
        AdditiveReader = Reader("PolygonHead.Pipeline.AdditiveEffectReader", false);
        ModelReader = Reader("Microsoft.Xna.Framework.Content.ModelReader", false);
        StringReader = Reader("Microsoft.Xna.Framework.Content.StringReader", false);
        ListReader = Reader("Microsoft.Xna.Framework.Content.ListReader`1[[Microsoft.Xna.Framework.Vector3", true);
        VectorReader = Reader("Microsoft.Xna.Framework.Content.Vector3Reader", false);
        WaterReader = Reader("PolygonHead.Pipeline.RenderDeferredLiquidEffectReader", false);
        LavaReader = Reader("PolygonHead.Pipeline.LavaEffectReader", false);
        Current.ListReader = ListReader; Current.LevelReader = LevelReader;
        SharedCount = Seven();
        Require(SharedCount >= 0 && SharedCount < 10000, "invalid shared resource count " + SharedCount);
        Current.SharedCount = SharedCount;
        Trace.WriteLine("HEADER readers=" + n + " shared=" + SharedCount + " payload_start=" + R.BaseStream.Position);
        Current.PayloadStart = (int)R.BaseStream.Position;
    }

    private static void RunOne(string path, string expectedSha, string outputDir)
    {
        Current = new Result(); Current.Path = path; Current.ExpectedSha = expectedSha;
        Contexts.Clear(); PartSerial = 0; Readers = null; R = null;
        string tracePath = Path.Combine(outputDir, SafeFile(Path.GetFileNameWithoutExtension(path)) + ".trace.log");
        using (Trace = new StreamWriter(new FileStream(tracePath, FileMode.CreateNew), new UTF8Encoding(false)))
        {
            Trace.WriteLine("SOURCE " + path);
            Trace.WriteLine("EXPECTED_SHA256 " + expectedSha);
            try
            {
                Current.SourceSha = HashFile(path);
                RequireStatic(Current.SourceSha.Equals(expectedSha, StringComparison.OrdinalIgnoreCase),
                    "original source SHA mismatch: expected " + expectedSha + ", got " + Current.SourceSha);
                byte[] expanded = Decompress(path, 150 * 1024 * 1024);
                Current.ExpandedLength = expanded.Length;
                Current.ExpandedSha = Hash(expanded);
                string expandedPath = Path.Combine(outputDir, "expanded_" + Current.SourceSha.Substring(0, 16) + "_" +
                    SafeFile(Path.GetFileNameWithoutExtension(path)) + ".bin");
                File.WriteAllBytes(expandedPath, expanded);
                Trace.WriteLine("SOURCE_SHA256 " + Current.SourceSha);
                Trace.WriteLine("EXPANDED_SHA256 " + Current.ExpandedSha + " length=" + expanded.Length);
                ReadHeader(expanded);
                LevelModel();
                Trace.WriteLine("PASS EOF=" + R.BaseStream.Position + " length=" + R.BaseStream.Length);
            }
            catch (ParseFailure ex)
            {
                Current.Status = "FAIL_CLOSED_SEQUENTIAL";
                Current.ErrorOffset = ex.Offset; Current.ErrorContext = ex.Context; Current.Error = ex.Message;
            }
            catch (Exception ex)
            {
                Current.Status = "FAIL_CLOSED_SEQUENTIAL";
                Current.ErrorOffset = R == null ? -1 : R.BaseStream.Position;
                Current.ErrorContext = CurrentContext();
                Current.Error = ex.GetType().Name + ": " + ex.Message;
            }
            Trace.WriteLine("RESULT status=" + Current.Status + " offset=" + Current.ErrorOffset +
                " context=" + Current.ErrorContext + " error=" + Current.Error);
            Trace.Flush();
        }
        if (Current.Status == "EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF")
        {
            WriteMeshRows(Current, outputDir);
            WriteObj(Current, outputDir);
        }
    }

    private static void WriteMeshRows(Result r, string outputDir)
    {
        string path = Path.Combine(outputDir, "sequential_verified_meshes.tsv");
        bool header = !File.Exists(path);
        using (StreamWriter w = new StreamWriter(new FileStream(path, header ? FileMode.CreateNew : FileMode.Append), new UTF8Encoding(false)))
        {
            if (header) w.WriteLine("xnb_path\txnb_sha256\texpanded_sha256\tmesh_kind\tslot_index\tpresent\tmesh_byte_offset\tvertices\ttriangles\tindex_boundary_edges\tindex_nonmanifold_edges\tserialized_mesh_sha256\tmin_x\tmin_y\tmin_z\tmax_x\tmax_y\tmax_z\tphysical_block_offset\tlevelmodel_payload_end\tnav_vertices\tnav_triangles\ttrigger_count\tlocator_count");
            foreach (Mesh m in r.Meshes)
                w.WriteLine(String.Join("\t", new string[] { r.Path, r.SourceSha, r.ExpandedSha, m.Kind, m.Slot.ToString(CI),
                    m.Present ? "true" : "false", m.Offset.ToString(CI), m.VertexCount.ToString(CI), m.TriangleCount.ToString(CI),
                    m.Boundary.ToString(CI), m.NonManifold.ToString(CI), m.DataSha,
                    Float(m.Min[0]), Float(m.Min[1]), Float(m.Min[2]), Float(m.Max[0]), Float(m.Max[1]), Float(m.Max[2]),
                    r.CollisionOffset.ToString(CI), r.NavEnd.ToString(CI), r.NavVertices.ToString(CI), r.NavTriangles.ToString(CI),
                    r.Triggers.ToString(CI), r.Locators.ToString(CI) }));
        }
    }

    private static void WriteObj(Result r, string outputDir)
    {
        string objDir = Path.Combine(outputDir, "sequential_obj");
        if (!Directory.Exists(objDir)) Directory.CreateDirectory(objDir);
        string path = Path.Combine(objDir, r.SourceSha.Substring(0, 16) + "_" + SafeFile(Path.GetFileNameWithoutExtension(r.Path)) + ".obj");
        Require(!File.Exists(path), "refusing to overwrite OBJ " + path);
        byte[] expanded = File.ReadAllBytes(Path.Combine(outputDir, "expanded_" + r.SourceSha.Substring(0, 16) + "_" +
            SafeFile(Path.GetFileNameWithoutExtension(r.Path)) + ".bin"));
        using (BinaryReader reader = new BinaryReader(new MemoryStream(expanded, false), Encoding.UTF8))
        using (StreamWriter w = new StreamWriter(new FileStream(path, FileMode.CreateNew), new UTF8Encoding(false)))
        {
            w.WriteLine("# Original Magicka LevelModel physics, Y-up XYZ, exact native index winding");
            w.WriteLine("# Full sequential LevelModel and shared resources verified to EOF before export");
            w.WriteLine("# source_xnb_sha256=" + r.SourceSha);
            w.WriteLine("# expanded_xnb_sha256=" + r.ExpandedSha);
            int objBase = 0;
            foreach (Mesh m in r.Meshes)
            {
                if (!m.Present) continue;
                w.WriteLine("o " + (m.Kind == "LevelModel.CameraMesh" ? "camera_mesh" : "collision_slot_" + m.Slot));
                w.WriteLine("# serialized_mesh_sha256=" + m.DataSha);
                w.WriteLine("# mesh_byte_offset=" + m.Offset);
                reader.BaseStream.Position = m.Offset + 1;
                Require(SevenReader(reader) == ListReader, "OBJ source List reader mismatch");
                int nv = reader.ReadInt32();
                Require(nv == m.VertexCount, "OBJ source vertex count mismatch");
                for (int i = 0; i < nv; i++)
                    w.WriteLine("v " + Float(reader.ReadSingle()) + " " + Float(reader.ReadSingle()) + " " + Float(reader.ReadSingle()));
                int nt = reader.ReadInt32();
                Require(nt == m.TriangleCount, "OBJ source triangle count mismatch");
                for (int i = 0; i < nt; i++)
                    w.WriteLine("f " + (reader.ReadInt32() + objBase + 1) + " " +
                        (reader.ReadInt32() + objBase + 1) + " " + (reader.ReadInt32() + objBase + 1));
                objBase += nv;
            }
        }
    }

    private static int SevenReader(BinaryReader reader)
    {
        int value = 0;
        for (int i = 0; i < 5; i++)
        {
            int b = reader.ReadByte();
            if (i == 4 && (b & 0xf0) != 0) throw new InvalidDataException("invalid OBJ 7-bit reader");
            value |= (b & 127) << (7 * i);
            if ((b & 128) == 0) return value;
        }
        throw new InvalidDataException("unterminated OBJ 7-bit reader");
    }

    private static string Float(float f) { return float.IsInfinity(f) ? "" : f.ToString("R", CI); }
    private static string Safe(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
    private static string SafeFile(string s) { return (s ?? "").Replace('/', '_').Replace('\\', '_'); }
    private static string Json(string s) { return "\"" + Safe(s).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

    private static void WriteProofPins(List<Result> results, string outputDir)
    {
        using (StreamWriter w = new StreamWriter(new FileStream(Path.Combine(outputDir, "sequential_proof_pins.tsv"), FileMode.CreateNew), new UTF8Encoding(false)))
        {
            w.WriteLine("xnb_path\tsource_sha256\texpanded_sha256\texpanded_length\tstatus\tlist_reader_id\tshared_count\tpayload_start\tbitree_start\tbitree_end\tanimated_start\tanimated_end\tlights_start\tlights_end\teffects_start\teffects_end\tphysics_start\tphysics_end\tliquids_start\tliquids_end\tforcefields_start\tforcefields_end\tcollision_start\ttriggers_start\ttriggers_end\tlocators_start\tlocators_end\tnav_start\tnav_end\tshared_start\tshared_end\tbitree_roots\tanimated_parts\tlights\teffects\tphysics_entities\tliquids\twater_meshes\tlava_meshes\tforcefields\tpresent_collision_slots\tcamera_present\tnav_vertices\tnav_triangles\ttriggers\tlocators");
            foreach (Result r in results)
                w.WriteLine(String.Join("\t", new string[] { r.Path, r.SourceSha, r.ExpandedSha, r.ExpandedLength.ToString(CI), r.Status,
                    r.ListReader.ToString(CI), r.SharedCount.ToString(CI), r.PayloadStart.ToString(CI), r.BiTreeStart.ToString(CI), r.BiTreeEnd.ToString(CI),
                    r.AnimatedStart.ToString(CI), r.AnimatedEnd.ToString(CI), r.LightsStart.ToString(CI), r.LightsEnd.ToString(CI),
                    r.EffectsStart.ToString(CI), r.EffectsEnd.ToString(CI), r.PhysicsStart.ToString(CI), r.PhysicsEnd.ToString(CI),
                    r.WatersStart.ToString(CI), r.WatersEnd.ToString(CI), r.ForceFieldsStart.ToString(CI), r.ForceFieldsEnd.ToString(CI),
                    r.CollisionOffset.ToString(CI), r.TriggersStart.ToString(CI), r.TriggersEnd.ToString(CI), r.LocatorsStart.ToString(CI),
                    r.LocatorsEnd.ToString(CI), r.NavStart.ToString(CI), r.NavEnd.ToString(CI), r.SharedStart.ToString(CI), r.SharedEnd.ToString(CI),
                    r.BiTreeRoots.ToString(CI), r.TotalAnimatedParts.ToString(CI), r.Lights.ToString(CI), r.Effects.ToString(CI),
                    r.PhysicsEntities.ToString(CI), r.Waters.ToString(CI), r.WaterMeshes.ToString(CI), r.LavaMeshes.ToString(CI),
                    r.ForceFields.ToString(CI), r.PresentCollisionSlots.ToString(CI), r.CameraPresent ? "true" : "false",
                    r.NavVertices.ToString(CI), r.NavTriangles.ToString(CI), r.Triggers.ToString(CI), r.Locators.ToString(CI) }));
        }
    }

    private static void WriteReport(List<Result> results, string outputDir)
    {
        int pass = 0, fail = 0;
        foreach (Result r in results) if (r.Status == "EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF") pass++; else fail++;
        StringBuilder b = new StringBuilder();
        b.Append("{\n  \"schema\": 1,\n  \"mode\": \"offline_read_only_sequential_no_suffix_scan_no_game\",\n");
        b.Append("  \"source_count\": ").Append(results.Count).Append(",\n  \"verified\": ").Append(pass).Append(",\n  \"fail_closed\": ").Append(fail).Append(",\n  \"sources\": [\n");
        for (int i = 0; i < results.Count; i++)
        {
            Result r = results[i];
            b.Append("    {\"path\": ").Append(Json(r.Path)).Append(", \"source_sha256\": ").Append(Json(r.SourceSha));
            b.Append(", \"expanded_sha256\": ").Append(Json(r.ExpandedSha)).Append(", \"expanded_length\": ").Append(r.ExpandedLength);
            b.Append(", \"status\": ").Append(Json(r.Status)).Append(", \"error_offset\": ").Append(r.ErrorOffset);
            b.Append(", \"error_context\": ").Append(Json(r.ErrorContext)).Append(", \"error\": ").Append(Json(r.Error));
            b.Append(", \"offsets\": {\"bitree_start\": ").Append(r.BiTreeStart).Append(", \"bitree_end\": ").Append(r.BiTreeEnd);
            b.Append(", \"animated_start\": ").Append(r.AnimatedStart).Append(", \"animated_end\": ").Append(r.AnimatedEnd);
            b.Append(", \"lights_start\": ").Append(r.LightsStart).Append(", \"lights_end\": ").Append(r.LightsEnd);
            b.Append(", \"effects_start\": ").Append(r.EffectsStart).Append(", \"effects_end\": ").Append(r.EffectsEnd);
            b.Append(", \"physics_start\": ").Append(r.PhysicsStart).Append(", \"physics_end\": ").Append(r.PhysicsEnd);
            b.Append(", \"liquids_start\": ").Append(r.WatersStart).Append(", \"liquids_end\": ").Append(r.WatersEnd);
            b.Append(", \"forcefields_start\": ").Append(r.ForceFieldsStart).Append(", \"forcefields_end\": ").Append(r.ForceFieldsEnd);
            b.Append(", \"collision_start\": ").Append(r.CollisionOffset).Append(", \"triggers_start\": ").Append(r.TriggersStart);
            b.Append(", \"triggers_end\": ").Append(r.TriggersEnd).Append(", \"locators_start\": ").Append(r.LocatorsStart);
            b.Append(", \"locators_end\": ").Append(r.LocatorsEnd).Append(", \"nav_start\": ").Append(r.NavStart);
            b.Append(", \"nav_end\": ").Append(r.NavEnd).Append(", \"shared_start\": ").Append(r.SharedStart);
            b.Append(", \"shared_end\": ").Append(r.SharedEnd).Append("}");
            b.Append(", \"counts\": {\"bitree_roots\": ").Append(r.BiTreeRoots).Append(", \"root_animated_parts\": ").Append(r.RootAnimatedParts);
            b.Append(", \"total_animated_parts\": ").Append(r.TotalAnimatedParts).Append(", \"lights\": ").Append(r.Lights);
            b.Append(", \"effects\": ").Append(r.Effects).Append(", \"physics_entities\": ").Append(r.PhysicsEntities);
            b.Append(", \"liquids\": ").Append(r.Waters).Append(", \"water_meshes\": ").Append(r.WaterMeshes);
            b.Append(", \"lava_meshes\": ").Append(r.LavaMeshes).Append(", \"forcefields\": ").Append(r.ForceFields);
            b.Append(", \"present_collision_slots\": ").Append(r.PresentCollisionSlots).Append(", \"camera_present\": ").Append(r.CameraPresent ? "true" : "false");
            b.Append(", \"collision_triangles\": ").Append(r.CollisionTriangles).Append(", \"camera_triangles\": ").Append(r.CameraTriangles);
            b.Append(", \"triggers\": ").Append(r.Triggers).Append(", \"locators\": ").Append(r.Locators);
            b.Append(", \"nav_vertices\": ").Append(r.NavVertices).Append(", \"nav_triangles\": ").Append(r.NavTriangles);
            b.Append(", \"shared_resources\": ").Append(r.SharedCount).Append(", \"animated_collisions\": ").Append(r.AnimatedCollisions);
            b.Append(", \"animated_navmeshes\": ").Append(r.AnimatedNavMeshes).Append("}}");
            b.Append(i + 1 == results.Count ? "\n" : ",\n");
        }
        b.Append("  ]\n}\n");
        File.WriteAllText(Path.Combine(outputDir, "sequential_report.json"), b.ToString(), new UTF8Encoding(false));
    }

    private static int Main(string[] args)
    {
        try
        {
            RequireStatic(args.Length == 2, "Usage SequentialLevelModelDecoder.exe pinned.tsv NEW_output_directory");
            string outputDir = Path.GetFullPath(args[1]);
            RequireStatic(!Directory.Exists(outputDir) && !File.Exists(outputDir), "output directory must be new: " + outputDir);
            RequireStatic(Directory.Exists(Path.GetDirectoryName(outputDir)), "missing output parent");
            Directory.CreateDirectory(outputDir);
            List<Result> results = new List<Result>();
            using (StreamWriter source = new StreamWriter(new FileStream(Path.Combine(outputDir, "sequential_sources.tsv"), FileMode.CreateNew), new UTF8Encoding(false)))
            {
                source.WriteLine("xnb_path\texpected_sha256\tsource_sha256\texpanded_sha256\texpanded_length\tstatus\terror_offset\terror_context\terror\treader_count\tlist_reader_id\tshared_count\tbitree_roots\tanimated_parts\twaters\tlava\tforcefields\tcollision_offset\tpresent_collision_slots\tcamera_present\tnav_vertices\tnav_triangles\ttriggers\tlocators\tshared_start\tshared_end");
                bool header = true;
                foreach (string line in File.ReadAllLines(args[0], Encoding.UTF8))
                {
                    if (header) { header = false; continue; }
                    if (line.Trim().Length == 0) continue;
                    string[] p = line.Split('\t');
                    RequireStatic(p.Length >= 2 && p[1].Length == 64, "bad pinned TSV row");
                    RunOne(p[0], p[1], outputDir);
                    Result r = Current;
                    results.Add(r);
                    source.WriteLine(String.Join("\t", new string[] { r.Path, r.ExpectedSha, r.SourceSha, r.ExpandedSha,
                        r.ExpandedLength.ToString(CI), r.Status, r.ErrorOffset.ToString(CI), Safe(r.ErrorContext), Safe(r.Error),
                        r.ReaderCount.ToString(CI), r.ListReader.ToString(CI), r.SharedCount.ToString(CI), r.BiTreeRoots.ToString(CI),
                        r.TotalAnimatedParts.ToString(CI), r.WaterMeshes.ToString(CI), r.LavaMeshes.ToString(CI), r.ForceFields.ToString(CI),
                        r.CollisionOffset.ToString(CI), r.PresentCollisionSlots.ToString(CI), r.CameraPresent ? "true" : "false",
                        r.NavVertices.ToString(CI), r.NavTriangles.ToString(CI), r.Triggers.ToString(CI), r.Locators.ToString(CI),
                        r.SharedStart.ToString(CI), r.SharedEnd.ToString(CI) }));
                    source.Flush();
                    Console.WriteLine("SEQUENTIAL_XNB " + Path.GetFileName(r.Path) + " status=" + r.Status +
                        " offset=" + r.ErrorOffset + " context=" + r.ErrorContext + " error=" + r.Error);
                }
            }
            WriteProofPins(results, outputDir);
            WriteReport(results, outputDir);
            Console.WriteLine("SEQUENTIAL_REPORT " + Path.Combine(outputDir, "sequential_report.json"));
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("FAIL_CLOSED " + e);
            return 1;
        }
    }

    private static void RequireStatic(bool value, string detail)
    {
        if (!value) throw new InvalidDataException(detail);
    }
}
