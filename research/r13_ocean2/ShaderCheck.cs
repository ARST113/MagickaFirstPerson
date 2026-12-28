using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
internal static class ShaderCheck
{
    static int Main(string[] args)
    {
        string code=File.ReadAllText(args[0]);
        string head="internal const string Shader = @\"";
        int pos=code.IndexOf(head,StringComparison.Ordinal)+head.Length;
        int n=code.IndexOf("\";",pos,StringComparison.Ordinal);
        string shader=code.Substring(pos,n-pos);
        foreach (int sea in new int[] {0,1,2})
        {
            string src=sea>0?"#define HIGHLANDS_COAST 1\n"+shader:shader;
            if (sea==2) src="#define HIGHLANDS_AIRSHIP 1\n"+src;
            CompiledEffect compiled=Effect.CompileEffectFromSource(src,null,null,CompilerOptions.None,TargetPlatform.Windows);
            if (!compiled.Success) throw new Exception(compiled.ErrorsAndWarnings);
            Console.WriteLine("XNA 3.1 ps_3_0, scene variant {0}, bytes={1}",sea,compiled.GetEffectCode().Length);
            if(!String.IsNullOrEmpty(compiled.ErrorsAndWarnings))Console.WriteLine(compiled.ErrorsAndWarnings);
        }
        return 0;
    }
}
