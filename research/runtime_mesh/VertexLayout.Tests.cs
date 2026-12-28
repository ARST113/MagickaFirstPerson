using System;
using Microsoft.Xna.Framework.Graphics;
using MagickaFirstPerson;

internal static class VertexLayoutTests
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception(what); }
    static float F(byte[] b, int at) { return BitConverter.ToSingle(b, at); }
    static VertexElement E(short offset, VertexElementFormat f, VertexElementUsage u, byte index)
    { return new VertexElement(0, offset, f, VertexElementMethod.Default, u, index); }

    static int Main()
    {
        float[] v = { 1, 2, 3, 0, 1, 0, 0.25f, 0.75f, 1, 1, 1, 1, 1, 0, 0 };
        byte[] canonical = new byte[60 * 2];
        for (int n = 0; n < 2; n++)
            for (int k = 0; k < 15; k++) Buffer.BlockCopy(BitConverter.GetBytes(v[k] + (k < 3 ? n : 0)), 0, canonical, n * 60 + k * 4, 4);

        VertexElement[] d60 = {
            E(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            E(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            E(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
            E(32, VertexElementFormat.Vector4, VertexElementUsage.Color, 0),
            E(48, VertexElementFormat.Vector3, VertexElementUsage.Tangent, 0) };
        byte[] same = VertexLayout.Convert(canonical, 2, d60, 60);
        for (int i = 0; i < same.Length; i++) Check(same[i] == canonical[i], "stride-60 layout must be identity at byte " + i);

        // A two-texture blend layout: second UV set and binormal added.
        VertexElement[] d80 = {
            E(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            E(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            E(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
            E(32, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1),
            E(40, VertexElementFormat.Vector4, VertexElementUsage.Color, 0),
            E(56, VertexElementFormat.Vector3, VertexElementUsage.Tangent, 0),
            E(68, VertexElementFormat.Vector3, VertexElementUsage.Binormal, 0) };
        byte[] b = VertexLayout.Convert(canonical, 2, d80, 80);
        Check(b.Length == 160, "size");
        Check(F(b, 80) == 2 && F(b, 84) == 3 && F(b, 88) == 4, "second vertex position");
        Check(F(b, 16) == 1, "normal y");
        Check(F(b, 24) == 0.25f && F(b, 28) == 0.75f, "uv0");
        Check(F(b, 32) == 0.25f && F(b, 36) == 0.75f, "uv1 repeats uv0");
        Check(F(b, 40) == 1 && F(b, 52) == 1, "color");
        Check(F(b, 56) == 1 && F(b, 60) == 0, "tangent");
        // N=(0,1,0) x T=(1,0,0) = (0,0,-1)
        Check(F(b, 68) == 0 && F(b, 72) == 0 && F(b, 76) == -1, "binormal = N x T");

        VertexElement[] packed = {
            E(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            E(12, VertexElementFormat.Color, VertexElementUsage.Color, 0) };
        byte[] c = VertexLayout.Convert(canonical, 2, packed, 16);
        Check(c[12] == 255 && c[15] == 255, "packed color");

        bool rejected = false;
        try
        {
            VertexLayout.Convert(canonical, 2, new VertexElement[] {
                E(0, VertexElementFormat.HalfVector4, VertexElementUsage.Position, 0) }, 8);
        }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected, "unknown formats are rejected, never guessed");
        Console.WriteLine("PASS vertex layout: " + checks + " checks (identity 60, blend 80, packed colour, reject unknown)");
        return 0;
    }
}
