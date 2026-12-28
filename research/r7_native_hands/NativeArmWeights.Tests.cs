// Synthetic exact encoding tests; no GPU, Content.Load or Magicka launch.
using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using FirstPersonMod.Research.Hands;

internal static class NativeArmWeightsTests
{
    private static int count;
    private static void Require(bool ok, string label)
    {
        count++;
        if (!ok) throw new Exception("FAIL test " + count + ": " + label);
    }
    private static bool Has(byte[] data, bool[] allowed, float threshold)
    {
        VertexElement indices = new VertexElement(0, 0,
            VertexElementFormat.Byte4, VertexElementMethod.Default,
            VertexElementUsage.BlendIndices, 0);
        VertexElement weights = new VertexElement(0, 4,
            VertexElementFormat.Byte4, VertexElementMethod.Default,
            VertexElementUsage.BlendWeight, 0);
        MethodInfo method = typeof(NativeArmSubsetTrial).GetMethod("HasArmInfluence",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (method == null) throw new Exception("Source private weight filter missing");
        return (bool)method.Invoke(null, new object[]
            { data, 0, indices, weights, allowed, threshold });
    }
    public static int Main()
    {
        try
        {
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender,
                ResolveEventArgs args)
            {
                string name = new AssemblyName(args.Name).Name;
                string path = name == "MagickaFirstPerson"
                    ? Path.Combine(Path.Combine(Path.Combine(
                        Path.Combine("FirstPersonMod", "research"),
                        "r7_native_hands"), "stage_probe"), "MagickaFirstPerson.dll")
                    : (name == "Magicka" ? "Magicka.exe" : name + ".dll");
                path = Path.GetFullPath(path);
                return File.Exists(path) ? Assembly.LoadFrom(path) : null;
            };
            bool[] allowed = new bool[80];
            allowed[2] = true;
            Require(Has(new byte[] {2,255,255,255,255,0,0,0},allowed,0.55f),
                "255 padding index acceptable at zero weight");
            Require(Has(new byte[] {2,1,0,255,128,127,0,0},allowed,0.5f),
                "first of two bone influences reaches threshold");
            Require(!Has(new byte[] {2,1,0,255,128,127,0,0},allowed,0.55f),
                "weight strictly below threshold rejected");
            Require(!Has(new byte[] {3,1,0,255,255,0,0,0},allowed,0.55f),
                "unselected bone not an arm");
            try
            {
                Has(new byte[] {255,1,0,0,255,0,0,0}, allowed, 0.55f);
                throw new Exception("invalid weighted bone was not rejected");
            }
            catch (TargetInvocationException e)
            {
                Require(e.InnerException is InvalidOperationException,
                    "nonzero invalid index fails closed");
            }
            Console.WriteLine("PASS native Byte4 skin weight scenarios=" + count);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.ToString());
            return 1;
        }
    }
}
