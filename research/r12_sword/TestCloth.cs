using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
class TestCloth {
 static void Main(string[] args) {
 string src=System.IO.File.ReadAllText(args[0]);
 string name="string ClothShader = @\"";
 int start=src.IndexOf(name)+name.Length;
 string shader=src.Substring(start,src.IndexOf("\";",start)-start);
 CompiledShader compiled = ShaderCompiler.CompileFromSource(shader,null,null,CompilerOptions.None,"Main",ShaderProfile.PS_3_0,TargetPlatform.Windows);
 if (!compiled.Success) throw new InvalidOperationException(compiled.ErrorsAndWarnings);
 Console.WriteLine("PASS arm layer shader XNA 3.1 ps_3_0: {0} bytes",compiled.GetShaderCode().Length);
 }
}
