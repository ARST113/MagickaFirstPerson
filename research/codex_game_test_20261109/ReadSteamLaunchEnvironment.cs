// Read-only diagnostics of selected Steam launch variables in the 32-bit game.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.IO;
class ReadSteamLaunchEnvironment
{
    [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool ReadProcessMemory(IntPtr process,IntPtr address,byte[] buffer,int count,out IntPtr read);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process,int kind,IntPtr data,int length,out int returned);
    static byte[] Read(IntPtr h,IntPtr p,int size)
    {
        byte[] b=new byte[size];IntPtr read;
        if(!ReadProcessMemory(h,p,b,size,out read))throw new Exception("ReadProcessMemory "+Marshal.GetLastWin32Error());
        return b;
    }
    static IntPtr Pointer(IntPtr h,IntPtr p,int offset)
    { return new IntPtr(BitConverter.ToInt32(Read(h,IntPtr.Add(p,offset),4),0)); }
    static int Main(string[] args)
    {
        if(IntPtr.Size!=4)throw new Exception("Compile as x86");
        IntPtr h=OpenProcess(0x410,false,int.Parse(args[0]));
        if(h==IntPtr.Zero)throw new Exception("OpenProcess "+Marshal.GetLastWin32Error());
        IntPtr info=Marshal.AllocHGlobal(24);
        try
        {
            int returned,status=NtQueryInformationProcess(h,0,info,24,out returned);
            if(status!=0)throw new Exception("NtQueryInformationProcess "+status);
            IntPtr peb=Marshal.ReadIntPtr(info,4);
            IntPtr parameters=Pointer(h,peb,0x10),environment=Pointer(h,parameters,0x48);
            byte[] block=new byte[65536];IntPtr count;
            ReadProcessMemory(h,environment,block,block.Length,out count);
            if(count.ToInt64()<2)throw new Exception("Environment unreadable");
            string data=Encoding.Unicode.GetString(block,0,(int)count.ToInt64());
            string[] allowed={"SteamAppId","SteamGameId","SteamOverlayGameId","SteamClientLaunch","SteamEnv","SteamPath","SteamClientDll"};
            Dictionary<string,string> launch=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string item in data.Split('\0'))
            {
                if(item.Length==0)break;
                int at=item.IndexOf('=');if(at<=0)continue;
                string key=item.Substring(0,at);
                if(String.Equals(key,"PATH",StringComparison.OrdinalIgnoreCase))
                {
                    launch["PATH"]=item.Substring(at+1);
                    Console.WriteLine("PATH_contains_Steam="+item.Substring(at+1).ToLowerInvariant().Contains(@"c:\program files (x86)\steam"));
                }
                foreach(string name in allowed)if(String.Equals(name,key,StringComparison.OrdinalIgnoreCase))launch[key]=item.Substring(at+1);
                if(key=="SteamAppUser"||key=="SteamUser"||key=="STEAMID")launch[key]=item.Substring(at+1);
                foreach(string name in allowed)if(String.Equals(name,key,StringComparison.OrdinalIgnoreCase))Console.WriteLine(item);
                if(key.StartsWith("Steam",StringComparison.OrdinalIgnoreCase)&&Array.Find(allowed,delegate(string n){return String.Equals(n,key,StringComparison.OrdinalIgnoreCase);})==null)
                    Console.WriteLine(key+"=<value not recorded>");
            }
            if(args.Length==2)
            {
                string run=Path.GetFullPath(args[1]);
                string mod=@"D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\dist\";
                if(!run.StartsWith(mod,StringComparison.OrdinalIgnoreCase)||!Directory.Exists(run))throw new Exception("Invalid isolated game folder");
                ProcessStartInfo start=new ProcessStartInfo(Path.Combine(run,"Magicka.exe"),"-window");
                start.WorkingDirectory=run;start.UseShellExecute=false;
                foreach(var pair in launch)start.EnvironmentVariables[pair.Key]=pair.Value;
                using(Process game=Process.Start(start))Console.WriteLine("Started isolated game PID="+game.Id+"; Steam context keys="+launch.Count);
            }
            return 0;
        }
        finally{Marshal.FreeHGlobal(info);CloseHandle(h);}
    }
}
