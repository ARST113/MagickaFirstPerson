using System;
using System.Runtime.InteropServices;
public static class MagDialMouse
{
  [StructLayout(LayoutKind.Sequential)] struct Point {public int x,y;}
  [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
  [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
  [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
  [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
  public static void Move(IntPtr h,int x,int y) {
    Rect r;
    if(h==IntPtr.Zero || h!=GetForegroundWindow() || !GetClientRect(h,out r) ||
       Math.Abs(x)>=r.right/2 || Math.Abs(y)>=r.bottom/2)throw new Exception("client");
    Point p=new Point(); p.x=x+r.right/2; p.y=y+r.bottom/2;
    if(!ClientToScreen(h,ref p) || !SetCursorPos(p.x,p.y))throw new Exception("pos");
  }
  public static void Extra(int n,bool down) {
    if(n!=1 && n!=2)throw new Exception("button");
    mouse_event(down?0x80u:0x100u,0,0,(uint)n,UIntPtr.Zero);
  }
}
