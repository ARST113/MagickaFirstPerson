using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FirstPersonMod.Research.Hands
{
    // A fitted leather glove in the item's attach frame. The shaft is Y,
    // +Z is the wrist. Mesh data is created only when the avatar is prepared.
    internal sealed class ClosedGrip : IDisposable
    {
        private VertexBuffer vertices;
        private IndexBuffer indices;
        private VertexDeclaration declaration;
        private BasicEffect effect;
        private int count, triangles;
        private const int Sides = 12;

        internal sealed class Shape
        {
            internal readonly List<VertexPositionColor> V = new List<VertexPositionColor>();
            internal readonly List<short> I = new List<short>();
            private readonly float side;
            private readonly Vector3 light;
            private struct Ring
            {
                internal Vector3 center;
                internal float width, height, shade;
                internal Ring(float x,float y,float z,float w,float h,float tint)
                {
                    center = new Vector3(x,y,z);
                    width = w; height = h; shade = tint;
                }
            }

            // Sweep a closed, variable elliptical section through each joint.
            // Darken flexion creases and the parts sheltered by the shaft.
            private void Sweep(Vector3 up, Vector3 leather, params Ring[] path)
            {
                int start = V.Count;
                for (int j=0; j<path.Length; ++j)
                {
                    Ring r = path[j];
                    Vector3 tangent = Vector3.Normalize(path[Math.Min(j+1,path.Length-1)].center -
                        path[Math.Max(j-1,0)].center);
                    Vector3 across = Vector3.Normalize(Vector3.Cross(up,tangent));
                    Vector3 vertical = Vector3.Cross(tangent,across);
                    for (int k=0; k<Sides; ++k)
                    {
                        float a = MathHelper.TwoPi*k/Sides;
                        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                        Vector3 pos = r.center + across*(r.width*c) + vertical*(r.height*s);
                        Vector3 n = Vector3.Normalize(across*(c*r.height)+vertical*(s*r.width));
                        if (j==0) n = -tangent;
                        if (j==path.Length-1) n = tangent;
                        pos.X *= side;
                        if (side < 0f)
                        {
                            float offset = MathHelper.Clamp((105-pos.Z)/60,0,1);
                            pos.X += 12*offset;
                            pos.Z += 11*offset;
                        }
                        else pos.Y = pos.Y*.94f-9f; // clearance below the crossguard
                        n.X *= side;
                        float lit = Math.Max(0f,Vector3.Dot(light,n));
                        float shade = r.shade*(.53f + .56f*lit + .13f*lit*lit*lit*lit);
                        V.Add(new VertexPositionColor(pos*.001f,new Color(leather*shade)));
                        if (j==0) continue;
                        short v = (short)(start+j*Sides+k);
                        short w = (short)(start+j*Sides+(k+1)%Sides);
                        I.Add((short)(v-Sides)); I.Add(v); I.Add(w);
                        I.Add((short)(v-Sides)); I.Add(w); I.Add((short)(w-Sides));
                    }
                }
            }

            internal Shape(bool left)
            {
                side = left ? -1f : 1f;
                light = Vector3.Normalize(new Vector3(-.72f*side,.94f,.42f));
                Vector3 leather = new Vector3(.31f,.193f,.125f);
                float r = left ? 38 : 43;
                // Taper from the broad metacarpals to the native wrist at z=100.
                Sweep(Vector3.Up, leather,
                    new Ring(r+13,0,-40,0,0,.74f),
                    new Ring(r+19,0,-27,22,82,.94f),
                    new Ring(r+20,0,-3,29,100,1f),
                    new Ring(r+16,0,26,34,101,1f),
                    new Ring(r-1,-1,53,43,96,.97f),
                    new Ring(14,-4,78,59,86,.91f),
                    new Ring(1,-6,106,61,73,.83f),
                    new Ring(0,-6,130,54,67,.77f),
                    new Ring(0,-6,145,0,0,.72f));
                for (int i=0; i<4; ++i)
                {
                    float y = 71-48*i;
                    float h = i==3 ? 22 : 26;
                    float bend = i==3 ? 9 : i==0 ? 2 : 0;
                    float b = r+19-bend;
                    Sweep(Vector3.Up,leather,
                        new Ring(r+17,y,20,0,0,.8f),
                        new Ring(r+23,y,1,25,h+2,.98f),
                        new Ring(r+16,y,-32,26,h+1,1.04f),
                        new Ring(r-6,y,-b+5,24,h,1f),
                        new Ring(14,y,-b,22,h,.96f),
                        new Ring(-13,y,-b,23,h,1.04f),
                        new Ring(-r+3,y+1,-b+6,21,h,.98f),
                        new Ring(-b+4,y+2,-30,20,h-1,.88f),
                        new Ring(-b,y+3,-6,21,h-1,.98f),
                        new Ring(-b+1,y+4,10,19,h-2,.87f),
                        new Ring(-b+6,y+5,26,18,h-3,.93f),
                        new Ring(-r+6,y+6,43,16,h-5,.84f),
                        new Ring(-r+17,y+6,49,10,13,.75f),
                        new Ring(-r+21,y+6,51,0,0,.68f));
                }
                // Opposed thumb crosses the ends of the first two fingers.
                Sweep(Vector3.Up,leather,
                    new Ring(18,8,90,0,0,.76f),
                    new Ring(-6,18,89,35,52,.96f),
                    new Ring(-30,35,80,34,48,1f),
                    new Ring(-r-3,58,66,33,38,1.02f),
                    new Ring(-r-28,72,48,31,34,1.05f),
                    new Ring(-r-44,71,26,27,30,1f),
                    new Ring(-r-49,59,5,26,30,.97f),
                    new Ring(-r-50,45,-13,25,28,1.06f),
                    new Ring(-r-45,35,-29,21,24,1f),
                    new Ring(-r-38,29,-39,14,16,.91f),
                    new Ring(-r-32,26,-45,0,0,.87f));
                Sweep(Vector3.Up,leather*.65f,
                    new Ring(0,-6,97,0,0,1),
                    new Ring(0,-6,103,68,83,1.13f),
                    new Ring(0,-6,111,72,84,1),
                    new Ring(0,-6,134,71,81,.9f),
                    new Ring(0,-6,138,69,79,1),
                    new Ring(0,-6,143,0,0,1));
                Sweep(Vector3.Up,new Vector3(.66f,.45f,.18f),
                    new Ring(0,-6,107,69,81,.63f),
                    new Ring(0,-6,109,73,85,1.2f),
                    new Ring(0,-6,115,74,86,.88f),
                    new Ring(0,-6,117,69,80,.65f));
                // Reinforced panel follows the back of the hand during a cut.
                Sweep(Vector3.Up,leather*1.1f,
                    new Ring(r+40,0,-15,0,0,.62f),
                    new Ring(r+44,0,-7,7,61,.86f),
                    new Ring(r+43,-1,9,10,78,1.05f),
                    new Ring(r+42,-2,25,11,77,.96f),
                    new Ring(r+35,-3,44,12,70,.85f),
                    new Ring(r+23,-4,68,10,54,.96f),
                    new Ring(r+13,-5,83,0,0,.65f));
            }
        }

        internal ClosedGrip(GraphicsDevice device, bool left)
        {
            Shape mesh = new Shape(left);
            count = mesh.V.Count;
            triangles = mesh.I.Count/3;
            try
            {
                effect = new BasicEffect(device,null);
                effect.VertexColorEnabled = true;
                declaration = new VertexDeclaration(device,VertexPositionColor.VertexElements);
                vertices = new VertexBuffer(device,typeof(VertexPositionColor),count,BufferUsage.WriteOnly);
                vertices.SetData<VertexPositionColor>(mesh.V.ToArray());
                indices = new IndexBuffer(device,typeof(short),mesh.I.Count,BufferUsage.WriteOnly);
                indices.SetData<short>(mesh.I.ToArray());
            }
            catch { Dispose(); throw; }
        }

        internal void Draw(GraphicsDevice device,Matrix socket,Matrix projection,float visibility)
        {
            effect.World = socket;
            effect.Projection = projection;
            effect.View = Matrix.Identity;
            effect.Alpha = visibility;
            device.Vertices[0].SetSource(vertices,0,VertexPositionColor.SizeInBytes);
            device.VertexDeclaration = declaration;
            device.Indices = indices;
            effect.Begin(SaveStateMode.SaveState);
            try
            {
                foreach (EffectPass pass in effect.CurrentTechnique.Passes)
                {
                    pass.Begin();
                    try { device.DrawIndexedPrimitives(PrimitiveType.TriangleList,0,0,count,0,triangles); }
                    finally { pass.End(); }
                }
            }
            finally { effect.End(); }
        }

        public void Dispose()
        {
            if (indices!=null) indices.Dispose();
            if (vertices!=null) vertices.Dispose();
            if (declaration!=null) declaration.Dispose();
            if (effect!=null) effect.Dispose();
        }
    }
}
