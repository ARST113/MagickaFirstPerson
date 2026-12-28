using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FirstPersonMod.Research.Hands;

class ArmMaterialTests
{
    static void Main()
    {
        CompiledShader shader = ShaderCompiler.CompileFromSource(
            NativeArmSubsetTrial.ClothShader, null, null, CompilerOptions.None,
            "Main", ShaderProfile.PS_3_0, TargetPlatform.Windows);
        if (!shader.Success || shader.GetShaderCode().Length == 0)
            throw new InvalidOperationException(shader.ErrorsAndWarnings);
        Console.WriteLine("PASS XNA 3.1 arm material, two native maps, ps_3_0, {0} bytes",
            shader.GetShaderCode().Length);
    }
}
