using System;
using Microsoft.Xna.Framework.Graphics;
class Api {static void Main() {
foreach(string s in new string[]{"ShaderCompiler","CompiledShader","PixelShader","GraphicsDevice"}) {
Type t=typeof(GraphicsDevice).Assembly.GetType("Microsoft.Xna.Framework.Graphics."+s);
if(t==null) continue;
foreach(System.Reflection.MemberInfo m in t.GetMembers())if((s=="GraphicsDevice"?m.Name.Contains("PixelShader"):m.Name.Contains("CompileFromSource")||m.Name.Contains("Code")||m.Name.Contains("ctor")||m.Name.Contains("Errors")||m.Name.Contains("Success")))Console.WriteLine(m);
}}}
