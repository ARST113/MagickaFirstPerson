using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;
using PolygonHead.Effects;
using PolygonHead.Models;

namespace MagickaFirstPerson
{
    // Generated render overlays only. Original scene content and collisions stay intact.
    // All construction, queueing and disposal occur on the renderer's graphics thread.
    internal sealed class SceneEnclosureGeometry : IDisposable
    {
        private readonly List<Mesh> meshes = new List<Mesh>();
        internal int TriangleCount;
        internal int MeshCount { get { return meshes.Count; } }

        internal static SceneEnclosureGeometry TryCreate(GameScene scene, GraphicsDevice device)
        {
            if (scene == null || device == null || scene.Model == null || scene.Model.Trees == null) return null;
            if (!SceneEnclosureSource.HasApprovedOverlay(scene.Name))
            {
                Trace("quarantined scene=" + scene.Name + " reason=unverified source rim, native render/depth opacity or gameplay route");
                return null;
            }
            SceneEnclosureGeometry result = new SceneEnclosureGeometry();
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string directory = Path.Combine(baseDir, "FirstPersonEnclosures");
                string index = Path.Combine(directory, "enclosures.index");
                if (!File.Exists(index)) return null;
                string binary = null;
                foreach (string line in File.ReadAllLines(index))
                {
                    string[] pair = line.Split('\t');
                    if (pair.Length == 2 && String.Equals(pair[0], scene.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (Path.GetFileName(pair[1]) != pair[1]) throw new InvalidDataException("Invalid enclosure filename");
                        binary = Path.Combine(directory, pair[1]);
                        break;
                    }
                }
                if (binary == null) return null;
                using (FileStream input = File.OpenRead(binary))
                using (BinaryReader reader = new BinaryReader(input))
                {
                    if (input.Length > 100000000 || reader.ReadInt32() != 0x434e454d || reader.ReadInt32() != 1)
                        throw new InvalidDataException("Unknown enclosure format");
                    int pathLength = reader.ReadInt32(), groupCount = reader.ReadInt32();
                    if (pathLength < 1 || pathLength > 1024 || groupCount < 1 || groupCount > 4096)
                        throw new InvalidDataException("Invalid enclosure header");
                    string relative = Encoding.UTF8.GetString(reader.ReadBytes(pathLength));
                    System.Reflection.FieldInfo modelField = typeof(GameScene).GetField("mModelName",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (modelField == null || !SceneEnclosureSource.Matches(baseDir,
                        scene.Content.RootDirectory, modelField.GetValue(scene) as string, relative))
                        throw new InvalidDataException("Enclosure source does not match current scene model");
                    string contentPath = Path.GetFullPath(Path.Combine(baseDir, relative.Replace('/', Path.DirectorySeparatorChar)));
                    string levelRoot = Path.GetFullPath(Path.Combine(baseDir, "Content\\Levels")) + Path.DirectorySeparatorChar;
                    if (!contentPath.StartsWith(levelRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(contentPath))
                        throw new InvalidDataException("Enclosure source is outside installed levels");
                    byte[] expected = reader.ReadBytes(32), actual;
                    using (SHA256 hash = SHA256.Create())
                    using (FileStream source = File.OpenRead(contentPath)) actual = hash.ComputeHash(source);
                    if (expected.Length != actual.Length) throw new InvalidDataException("Truncated source fingerprint");
                    for (int i = 0; i < actual.Length; i++)
                        if (expected[i] != actual[i]) throw new InvalidDataException("Source XNB fingerprint changed");
                    for (int i = 0; i < groupCount; i++)
                    {
                        int rootId = reader.ReadInt32(), vertexCount = reader.ReadInt32();
                        if (rootId < 0 || rootId >= scene.Model.Trees.Length || vertexCount < 3 || vertexCount > 60000 || vertexCount % 3 != 0)
                            throw new InvalidDataException("Invalid enclosure donor/count");
                        BiTreeRootNode root = scene.Model.Trees[rootId] as BiTreeRootNode;
                        if (root == null || !(root.Effect is RenderDeferredEffect))
                            throw new InvalidDataException("Incompatible native enclosure donor");
                        RenderDeferredEffect native = (RenderDeferredEffect)root.Effect;
                        if (native.DiffuseTexture0 == null) throw new InvalidDataException("Missing native enclosure texture");
                        byte[] vertices = reader.ReadBytes(vertexCount * VertexLayout.CanonicalStride);
                        if (vertices.Length != vertexCount * VertexLayout.CanonicalStride) throw new InvalidDataException("Truncated enclosure geometry");
                        // Into the donor's own layout (60-byte single, 80-byte blend roots...).
                        byte[] native_layout = VertexLayout.Convert(vertices, vertexCount,
                            root.VertexDeclaration.GetVertexElements(), root.VertexStride);
                        result.meshes.Add(new Mesh(device, root, vertices, native_layout, vertexCount));
                        result.TriangleCount += vertexCount / 3;
                    }
                    if (input.Position != input.Length) throw new InvalidDataException("Trailing enclosure data");
                }
                Trace("loaded scene=" + scene.Name + " meshes=" + result.MeshCount + " triangles=" + result.TriangleCount);
                return result;
            }
            catch (Exception e)
            {
                result.Dispose();
                Trace("rejected scene=" + scene.Name + " " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        private static void Trace(string message)
        {
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MagickaFirstPerson.geometry.log"), DateTime.UtcNow.ToString("u") + " enclosure " + message + Environment.NewLine); }
            catch { }
        }

        internal void Queue(Scene scene, DataChannel channel)
        {
            if (scene == null || channel == DataChannel.None) return;
            foreach (Mesh mesh in meshes) scene.AddRenderableObject(channel, mesh);
        }

        public void Dispose()
        {
            foreach (Mesh mesh in meshes) mesh.Dispose();
            meshes.Clear();
        }

        private sealed class Mesh : IRenderableObject, IDisposable
        {
            private VertexBuffer vertices;
            private IndexBuffer indices;
            private readonly VertexDeclaration declaration;
            private RenderDeferredMaterial material;
            private readonly int technique, count, vertexHashCode, stride;
            private readonly BoundingBox bounds;
            private bool disposed;

            internal Mesh(GraphicsDevice device, BiTreeRootNode donor, byte[] data, byte[] nativeLayout, int vertexCount)
            {
                count = vertexCount;
                stride = donor.VertexStride;
                declaration = donor.VertexDeclaration; // Owned by native content, never dispose.
                RenderDeferredEffect native = (RenderDeferredEffect)donor.Effect;
                material = new RenderDeferredMaterial();
                material.FetchFromEffect(native);
                material.WorldTransform = Matrix.Identity;
                // Generated ceilings sit far above the room lights and would
                // render pitch black; give generated surfaces a faint glow.
                material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0, RuntimeHooks.EnclosureEmissive);
                technique = native.ReflectionMap == null ? (native.DiffuseTexture1 == null ? 0 : 1) : (native.DiffuseTexture1 == null ? 2 : 3);
                Vector3 min = new Vector3(float.MaxValue), max = new Vector3(float.MinValue);
                using (MemoryStream source = new MemoryStream(data))
                using (BinaryReader reader = new BinaryReader(source))
                    for (int i = 0; i < count; i++)
                    {
                        float[] values = new float[15];
                        for (int k = 0; k < 15; k++)
                        {
                            values[k] = reader.ReadSingle();
                            if (float.IsNaN(values[k]) || float.IsInfinity(values[k]) || Math.Abs(values[k]) > 100000)
                                throw new InvalidDataException("Invalid generated vertex");
                        }
                        Vector3 p = new Vector3(values[0], values[1], values[2]);
                        min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                    }
                bounds = new BoundingBox(min - new Vector3(.01f), max + new Vector3(.01f));
                try
                {
                    vertices = new VertexBuffer(device, nativeLayout.Length, BufferUsage.None);
                    vertices.SetData<byte>(nativeLayout);
                    byte[] indexData = new byte[count * 2];
                    for (int i = 0; i < count; i++) { indexData[2*i] = (byte)i; indexData[2*i+1] = (byte)(i >> 8); }
                    indices = new IndexBuffer(device, indexData.Length, BufferUsage.None, IndexElementSize.SixteenBits);
                    indices.SetData<byte>(indexData);
                    vertexHashCode = vertices.GetHashCode();
                }
                catch { Dispose(); throw; }
            }
            public int Effect { get { return typeof(RenderDeferredEffect).GetHashCode(); } }
            public int Technique { get { return technique; } }
            public int DepthTechnique { get { return 4; } }
            public int ShadowTechnique { get { return -1; } }
            public VertexBuffer Vertices { get { return vertices; } }
            public IndexBuffer Indices { get { return indices; } }
            public VertexDeclaration VertexDeclaration { get { return declaration; } }
            public int VertexStride { get { return stride; } }
            public int VerticesHashCode { get { return vertexHashCode; } }
            public bool Cull(BoundingFrustum frustum) { return disposed || frustum == null || bounds.Contains(frustum) == ContainmentType.Disjoint; }
            public void Draw(Effect effect, BoundingFrustum frustum)
            {
                RenderDeferredEffect native = effect as RenderDeferredEffect;
                if (disposed || native == null) return;
                // The deferred renderer can already be using a nonzero
                // reference.  Resetting it to 0 after one enclosure mesh
                // contaminates the next native pass; restore the value found.
                int previousStencil = native.GraphicsDevice.RenderState.ReferenceStencil;
                native.GraphicsDevice.RenderState.ReferenceStencil = 1;
                try
                {
                    material.AssignToEffect(native); native.SwayEnabled = false; native.CommitChanges();
                    native.GraphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, count, 0, count/3);
                }
                finally { native.GraphicsDevice.RenderState.ReferenceStencil = previousStencil; }
            }
            public void DrawShadow(Effect effect, BoundingFrustum frustum)
            {
                RenderDeferredEffect native = effect as RenderDeferredEffect;
                if (disposed || native == null) return;
                material.AssignOpacityToEffect(native); native.CommitChanges();
                native.GraphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, count, 0, count/3);
            }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                if (vertices != null) { vertices.Dispose(); vertices = null; }
                if (indices != null) { indices.Dispose(); indices = null; }
            }
        }
    }
}
