using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FirstPersonMod.Research.Hands;

class GripTests
{
    static int Main()
    {
        try { Check(); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }

    static void Check()
    {
        foreach (bool left in new bool[]{false,true})
        {
            ClosedGrip.Shape shape = new ClosedGrip.Shape(left);
            if (shape.V.Count >= 32768 || shape.I.Count%3!=0 || shape.I.Count==0)
                throw new Exception("Invalid index buffer");
            foreach (short i in shape.I) if (i<0 || i>=shape.V.Count)
                throw new Exception("Index out of bounds");
            bool[,] wrap = new bool[4,8];
            foreach (VertexPositionColor v in shape.V)
            {
                Vector3 p = v.Position;
                if (!(p.LengthSquared()<.0625f)) throw new Exception("Unbounded vertex");
                if (left) { p.X-=.012f; p.Z-=.011f; }
                float r = (float)Math.Sqrt(p.X*p.X+p.Z*p.Z);
                if (r<.018f) throw new Exception("Shaft axis pierced");
                int sector = (int)Math.Floor((Math.Atan2(p.X,p.Z)+Math.PI)*4/Math.PI)%8;
                for (int j=0;j<4;j++)
                {
                    float y = .071f-.048f*j;
                    if (!left) y=y*.94f-.009f;
                    if (Math.Abs(p.Y-y)<.018f && r<.095f) wrap[j,sector]=true;
                }
            }
            foreach (bool covered in wrap) if(!covered) throw new Exception("Open grip sector");
            Console.WriteLine("PASS closed grip left={0}, vertices={1}, 32 finger sectors",left,shape.V.Count);
        }
    }
}
