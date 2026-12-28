// Offline disassembly of embedded shader byte arrays; no GraphicsDevice/game.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
[ComImport,Guid("8BA5FB08-5195-40E2-AC58-0D989C3A0102"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ID3DXBuffer {
 [PreserveSig] IntPtr GetBufferPointer();
 [PreserveSig] uint GetBufferSize();
}
class ShaderAlphaProbe {
 [DllImport("d3dx9_43.dll",CallingConvention=CallingConvention.StdCall)]
 static extern int D3DXDisassembleShader(byte[] code,int colors,IntPtr comments,out ID3DXBuffer text);
 static int Main(string[] args) {
  try {
   Assembly asm=Assembly.Load(File.ReadAllBytes(args[0]));
   Directory.CreateDirectory(args[1]);
   foreach(string name in new string[]{"RenderDeferredEffectWOVTCode","RenderDeferredEffectWVTCode"}) {
    Type type=asm.GetType("PolygonHead.Effects."+name,true);
    byte[] code=(byte[])type.GetField("CODE",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).GetValue(null);
    File.WriteAllBytes(Path.Combine(args[1],name+".bin"),code);
    int count=0;
    for(int i=0;i+8<code.Length;i++) {
     if(BitConverter.ToUInt32(code,i)!=0xFFFF0300) continue;
     int at=i+4;
     while(at+4<=code.Length) {
      uint token=BitConverter.ToUInt32(code,at);
      if(token==0x0000FFFF) break;
      int size=(token&65535)==65534?(int)((token>>16)&32767):(int)((token>>24)&15);
      // Zero operands are valid for flow-control opcodes (else/endif/ret).
      if(size>32767) {at=code.Length;break;}
      at+=(1+size)*4;
     }
     if(at+4>code.Length) continue;
     byte[] shader=new byte[at+4-i];Array.Copy(code,i,shader,0,shader.Length);
     ID3DXBuffer output;
     int hr=D3DXDisassembleShader(shader,0,IntPtr.Zero,out output);
     if(hr<0) throw new COMException("Disassembly",hr);
     string text=Marshal.PtrToStringAnsi(output.GetBufferPointer(),(int)output.GetBufferSize()).TrimEnd('\0');
     Marshal.ReleaseComObject(output);
     string path=Path.Combine(args[1],name+"_ps_"+count.ToString("D3")+".asm");
     File.WriteAllText(path,text);
     Console.WriteLine(name+" shader="+count+" offset="+i+" size="+shader.Length+" texkill="+text.Contains("texkill"));
     count++;i=at+3;
    }
    Console.WriteLine(name+" decoded_pixel_shaders="+count);
   }
   return 0;
  } catch(Exception error) {Console.Error.WriteLine(error);return 1;}
 }
}
