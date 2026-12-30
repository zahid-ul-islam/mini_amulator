using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using System.Runtime.InteropServices;

namespace LiteDroid {
// Start suspended so every descendant, including QEMU, is owned before it can run.
public sealed class Job : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Startup {
        public int size; public IntPtr reserved,desktop,title;
        public int x,y,w,h,cols,rows,fill,flags; public short show,cb; public IntPtr extra,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Info { public IntPtr process,thread; public int pid,tid; }
    [StructLayout(LayoutKind.Sequential)] struct Security {public int length;public IntPtr descriptor;public int inherit;}
    [DllImport("kernel32",SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attr,string name);
    [DllImport("kernel32",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job,int type,IntPtr data,int size);
    [DllImport("kernel32",SetLastError=true)] static extern bool QueryInformationJobObject(IntPtr job,int type,IntPtr data,int size,IntPtr written);
    [DllImport("kernel32",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr proc);
    [DllImport("kernel32",SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr CreateFile(string name,uint access,int share,ref Security sa,int creation,int flags,IntPtr template);
    [DllImport("kernel32",SetLastError=true,CharSet=CharSet.Unicode)] static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr p,IntPtr t,bool inherit,uint flags,IntPtr env,string dir,ref Startup start,out Info info);
    [DllImport("kernel32")] static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr process,uint code);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    IntPtr handle;
    public Job() {
        handle=CreateJobObject(IntPtr.Zero,null);
        if(handle==IntPtr.Zero)throw new Win32Exception();
        // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION.BasicLimitInformation.LimitFlags
        var bytes=new byte[144];bytes[17]=0x20;
        var mem=Marshal.AllocHGlobal(bytes.Length);
        try {
            Marshal.Copy(bytes,0,mem,bytes.Length);
            if(!SetInformationJobObject(handle,9,mem,bytes.Length))throw new Win32Exception();
        } finally {Marshal.FreeHGlobal(mem);}
    }
    public Process Launch(string file,string args,string log) {
        var sa=new Security{length=Marshal.SizeOf(typeof(Security)),inherit=1};
        var output=CreateFile(Path.Combine(Profile.Root,log),0x40000000,3,ref sa,2,128,IntPtr.Zero);
        if(output==new IntPtr(-1))throw new Win32Exception();
        var si=new Startup{size=Marshal.SizeOf(typeof(Startup)),flags=256,output=output,error=output};
        Info pi;
        try {
            if(!CreateProcess(file,new StringBuilder(Tools.Quote(file)+" "+args),IntPtr.Zero,IntPtr.Zero,true,
                  0x08000004,IntPtr.Zero,Profile.Root,ref si,out pi))throw new Win32Exception();
        } finally {CloseHandle(output);}
        try {
            if(!AssignProcessToJobObject(handle,pi.process) || ResumeThread(pi.thread)==uint.MaxValue) {
                var err=new Win32Exception();TerminateProcess(pi.process,1);throw err;
            }
            return Process.GetProcessById(pi.pid);
        } finally { CloseHandle(pi.process);CloseHandle(pi.thread); }
    }
    public List<int> Pids() {
        var pids=new List<int>();
        if(handle==IntPtr.Zero)return pids;
        var mem=Marshal.AllocHGlobal(4096);
        try {
            if(QueryInformationJobObject(handle,3,mem,4096,IntPtr.Zero))
                for(int i=0;i<Marshal.ReadInt32(mem,4);i++)pids.Add((int)Marshal.ReadInt64(mem,8+i*8));
        } finally {Marshal.FreeHGlobal(mem);}
        return pids;
    }
    public void Dispose(){if(handle!=IntPtr.Zero){CloseHandle(handle);handle=IntPtr.Zero;}}
}
}
