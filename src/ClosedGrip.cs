using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FirstPersonMod.Research.Hands
{
    // Each supported mesh has a barrel along -Z. Its attach0 is high
    // above the grip, so aiming that offset would pitch the barrel down.
    // Fit the handle's centre and rake once when equipment changes.
    internal struct HandgunSocket
    {
        internal readonly Matrix ItemToGrip;
        private readonly Matrix rest;

        private HandgunSocket(float y, float z, float slope, float scale)
        {
            float rake = (float)Math.Atan(slope);
            ItemToGrip = Matrix.CreateTranslation(0f,-y,-z) *
                Matrix.CreateScale(scale) * Matrix.CreateRotationX(rake);
            rest = Matrix.CreateRotationX(.035f-rake) * Matrix.CreateRotationY(.22f);
        }

        internal static bool TryFit(string name, float scale, out HandgunSocket socket)
        {
            socket = new HandgunSocket();
            if (String.IsNullOrEmpty(name)) return false;
            switch (name.ToLowerInvariant())
            {
                case "weapon_space_wizard_gun":
                    socket = new HandgunSocket(0f,-.019f,.45f,.86f*scale); break;
                case "weapon_pistol":
                    socket = new HandgunSocket(-.052f,.018f,.52f,1.05f*scale); break;
                case "weapon_sixshooter":
                    socket = new HandgunSocket(.005f,0f,.24f,.86f*scale); break;
                case "weapon_deathray":
                case "weapon_freeze_ray":
                    socket = new HandgunSocket(-.012f,0f,0f,.90f*scale); break;
                case "weapon_mat49":
                    socket = new HandgunSocket(-.016f,.013f,.40f,scale); break;
                case "weapon_phaser":
                    socket = new HandgunSocket(-.045f,.013f,.26f,.84f*scale); break;
                case "weapon_tentaclelazer":
                    socket = new HandgunSocket(-.032f,.016f,.20f,scale); break;
                case "weapon_timells_revenge":
                    socket = new HandgunSocket(.010f,-.003f,.21f,scale); break;
                case "weapon_gadget_remote_lighter":
                    socket = new HandgunSocket(-.028f,.012f,.10f,scale); break;
                default: return false; // Crossbow, arm cannon and other unusual shapes.
            }
            return true;
        }

        internal Matrix Grip(NativeFirstPersonAnimationTransform hand, Matrix projection)
        {
            Matrix socket = rest * NativeFirstPersonAnimation.CameraRotation(hand.Rotation);
            float aspect = projection.M22 / projection.M11;
            float depth = MathHelper.Clamp(.72654f*projection.M22,.85f,1.35f);
            socket.Translation = new Vector3(.80f*Math.Min(1f,aspect/1.53f),-.515f,-1.30f*depth) +
                hand.Translation;
            return socket;
        }
    }

    // A fitted leather glove in the item's attach frame. The shaft is Y,
    // +Z is the wrist. Mesh data is created only when the avatar is prepared.
    internal sealed class ClosedGrip : ArmMesh
    {
        private const int Sides = 12;
        internal readonly bool Pistol;

        internal sealed class Shape
        {
            internal readonly List<VertexPositionColor> V = new List<VertexPositionColor>();
            internal readonly List<short> I = new List<short>();
            private readonly float side;
            private readonly bool pistol;
            private readonly bool relaxed;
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
                        if (!relaxed && side < 0f)
                        {
                            float offset = MathHelper.Clamp((105-pos.Z)/60,0,1);
                            pos.X += 12*offset;
                            pos.Z += 11*offset;
                        }
                        else if (!relaxed && !pistol) pos.Y = pos.Y*.94f-9f; // clearance below the crossguard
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

            // The trigger finger follows the outside of the frame then
            // curls in above the guard. Three lower fingertips wrap to
            // the near side of the handle, under the opposing thumb.
            private void PistolHand(Vector3 leather)
            {
                Sweep(Vector3.Up,leather,
                    new Ring(53,  1,-49, 0, 0,.76f),
                    new Ring(61,  2,-33,22,70,.93f),
                    new Ring(65,  0, -9,28,81,1f),
                    new Ring(61, -3, 24,30,83,1f),
                    new Ring(48, -5, 48,38,80,.97f),
                    new Ring(25, -7, 68,47,77,.96f),
                    new Ring( 5, -8, 92,60,74,.91f),
                    new Ring( 0, -7,112,60,71,.84f),
                    new Ring( 0, -6,140, 0, 0,.75f));
                Sweep(Vector3.Up,leather,
                    new Ring( 56,51, 24, 0, 0,.74f),
                    new Ring( 64,61,  5,24,24,.98f),
                    new Ring( 64, 75,-20,22,22,1f),
                    new Ring( 58, 89,-51,20,20,.96f),
                    new Ring( 48, 98,-75,19,19,1f),
                    new Ring( 32,103,-83,18,18,1f),
                    new Ring(  9,104,-80,17,18,.91f),
                    new Ring( -9,104,-74,16,17,1f),
                    new Ring(-19,103,-65,12,13,.95f),
                    new Ring(-23,101,-59, 0, 0,.86f));
                for (int i=0; i<3; ++i)
                {
                    float y = i==0 ? 23 : i==1 ? -17 : -54;
                    float h = i==0 ? 23 : i==1 ? 22 : 20;
                    float b = i==2 ? 5 : 0;
                    Sweep(Vector3.Up,leather,
                        new Ring( 55,  y, 19, 0, 0,.78f),
                        new Ring( 64,  y,  1,24,h+2,.98f),
                        new Ring( 64,  y,-29,22,h+1,1f),
                        new Ring( 54,  y,-54+b,21,h,.94f),
                        new Ring( 31,  y,-69+b,20,h,1f),
                        new Ring(  4,  y,-73+b,20,h,.98f),
                        new Ring(-22,  y,-71+b,19,h,1.03f),
                        new Ring(-43,  y,-61+b,18,h,.93f),
                        new Ring(-54,y+1,-44+b,18,h,1f),
                        new Ring(-56,y+3,-24-b,18,h-1,1.09f),
                        new Ring(-55,y+4, -5-b,18,h-2,1.02f),
                        new Ring(-50,y+5,  9-b,15,h-4,.94f),
                        new Ring(-44,y+6, 18-b, 0,0,.85f));
                }
                // The pad and thumb emerge from the heel of the palm.
                Sweep(Vector3.Up,leather,
                    new Ring( 15,  0, 94, 0, 0,.75f),
                    new Ring( -5,  6, 89,34,53,.95f),
                    new Ring(-27, 21, 78,32,49,1f),
                    new Ring(-44, 37, 61,29,39,.99f),
                    new Ring(-55, 51, 39,26,31,1.04f),
                    new Ring(-62, 60, 12,24,26,1.02f),
                    new Ring(-68, 61,-15,22,24,.97f),
                    new Ring(-73, 56,-39,21,23,1.05f),
                    new Ring(-75, 43,-57,20,22,1.06f),
                    new Ring(-74, 31,-68,15,17,.97f),
                    new Ring(-71, 22,-74, 0, 0,.86f));
                // Continue the wrist inside the lining when recoil pulls
                // the sleeve away from the back of a steeply raked grip.
                Sweep(Vector3.Up,leather*.65f,
                    new Ring(0, -6,119, 0, 0,1f),
                    new Ring(0, -8,127,59,65,.93f),
                    new Ring(0,-14,149,58,62,.91f),
                    new Ring(0,-26,178,54,59,.86f),
                    new Ring(0,-38,208,50,53,.81f),
                    new Ring(0,-46,225, 0, 0,.72f));
                Cuff(leather);
            }

            internal Shape(bool left) : this(left,false) {}

            // The unarmed model includes its own narrow blue sleeve and a
            // two-pronged hand. Fit a separate, cuffless glove at the actual
            // wrist. Negative Z extends forward, positive Z enters the lining.
            private void RelaxedHand(Vector3 leather)
            {
                Sweep(Vector3.Up,leather,
                    new Ring(  7, 0,-123, 0, 0,.72f),
                    new Ring( 11, 0,-110,27,73,.94f),
                    new Ring( 13, 0, -89,38,86,1.04f),
                    new Ring( 12, 0, -54,46,80,1f),
                    new Ring(  5, 0, -27,52,71,.97f),
                    new Ring(  0, 0,   3,50,59,.93f),
                    new Ring(  0, 0,  37,47,56,.78f),
                    new Ring(  0, 0,  84,45,52,.59f),
                    new Ring(  0, 0, 118, 0, 0,.48f));
                for (int i=0; i<4; ++i)
                {
                    float y=61-40*i, spread=9-6*i;
                    float reach=i==0 ? 98 : i==1 ? 106 : i==2 ? 88 : 67;
                    float bend=34+15*i, r=i==3 ? 16 : 19;
                    Sweep(Vector3.Up,leather,
                        new Ring(16,y, -75,0,0,.76f),
                        new Ring(16,y, -95,r+5,r+3,1f),
                        new Ring(12,y+spread*.42f,-106-reach*.29f,r+2,r,.98f),
                        new Ring(7-bend*.13f,y+spread*.76f,-106-reach*.5f,r,r-1,.90f),
                        new Ring(2-bend*.32f,y+spread,-106-reach*.68f,r,r,1.02f),
                        new Ring(-bend*.75f,y+spread*1.25f,-105-reach*.88f,r-2,r-2,.94f),
                        new Ring(-bend,y+spread*1.36f,-104-reach,r-4,r-4,1f),
                        new Ring(-bend-7,y+spread*1.37f,-110-reach,r-7,r-7,1f),
                        new Ring(-bend-12,y+spread*1.38f,-113-reach,r-11,r-11,.98f),
                        new Ring(-bend-15,y+spread*1.39f,-115-reach,0,0,.90f));
                }
                Sweep(Vector3.Up,leather,
                    new Ring( -7, 10,  8, 0, 0,.76f),
                    new Ring(-18, 30,-19,32,37,.98f),
                    new Ring(-43, 48,-44,28,32,1f),
                    new Ring(-67, 63,-60,23,26,1f),
                    new Ring(-86, 74,-80,21,23,.93f),
                    new Ring(-95, 78,-99,20,21,1.03f),
                    new Ring(-96, 80,-116,15,16,.97f),
                    new Ring(-95, 80,-122,10,10,.97f),
                    new Ring(-94, 80,-126,0,0,.91f));
            }

            internal Shape(bool left, bool handgun) : this(left,handgun,false) {}
            internal Shape(bool left, bool handgun, bool open)
            {
                side = left ? -1f : 1f;
                relaxed = open;
                pistol = handgun && !left;
                light = Vector3.Normalize(new Vector3(-.72f*side,.94f,.42f));
                Vector3 leather = new Vector3(.31f,.193f,.125f);
                if (relaxed) { RelaxedHand(leather); return; }
                if (pistol) { PistolHand(leather); return; }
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
                Cuff(leather);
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

            private void Cuff(Vector3 leather)
            {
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
            }
        }

        internal ClosedGrip(GraphicsDevice device, bool left) : this(device,left,false) {}

        internal ClosedGrip(GraphicsDevice device, bool left, bool handgun) : this(device,left,handgun,false) {}
        internal ClosedGrip(GraphicsDevice device, bool left, bool handgun, bool open)
        {
            Pistol = handgun && !left;
            Shape mesh = new Shape(left,Pistol,open);
            Upload(device,mesh.V,mesh.I);
        }
    }

    // Both pieces use the same private viewmodel depth and colour passes.
    // Create GPU resources once, when equipment changes.
    internal abstract class ArmMesh : IDisposable
    {
        private VertexBuffer vertices;
        private IndexBuffer indices;
        private VertexDeclaration declaration;
        private BasicEffect effect;
        private int count, triangles;

        protected void Upload(GraphicsDevice device, List<VertexPositionColor> v, List<short> i)
        {
            count = v.Count;
            triangles = i.Count/3;
            try
            {
                effect = new BasicEffect(device,null);
                effect.VertexColorEnabled = true;
                declaration = new VertexDeclaration(device,VertexPositionColor.VertexElements);
                vertices = new VertexBuffer(device,typeof(VertexPositionColor),count,BufferUsage.WriteOnly);
                vertices.SetData<VertexPositionColor>(v.ToArray());
                indices = new IndexBuffer(device,typeof(short),i.Count,BufferUsage.WriteOnly);
                indices.SetData<short>(i.ToArray());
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
