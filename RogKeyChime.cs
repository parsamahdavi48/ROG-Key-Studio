using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyProduct("ROG Key Studio")]
[assembly: System.Reflection.AssemblyTitle("ROG Key Studio")]
partial class RogKeyChime {
 static readonly string dir=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
 static EventWaitHandle pulse;
 static PadLink pads;
 static void Log(string message,bool status=false){
  try{
   string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+Process.GetCurrentProcess().Id+" "+message;
   if(status) File.WriteAllText(Path.Combine(dir,"status.txt"),line);
   string log=Path.Combine(dir,"recovery.log");
   if(File.Exists(log) && new FileInfo(log).Length>131072) File.WriteAllText(log,"");
   File.AppendAllText(log,line+Environment.NewLine);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static volatile bool quit;
 static void Watch(){
  int failures=0;
  while(!quit){
   var elapsed=Stopwatch.StartNew();
   try{
    string name=@"Local\RogChime_"+Guid.NewGuid().ToString("N");
    using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,name))
    using(var child=Process.Start(new ProcessStartInfo(exe,"--listen "+name+" "+Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true})){
     int missed=0;
     while(!child.HasExited){
      if(quit){child.Kill();child.WaitForExit();return;}
      if(signal.WaitOne(1000)){missed=0;continue;}
      if(++missed<10 || child.HasExited)continue;
      Log("No heartbeat for 10 seconds. Restarting listener "+child.Id);
      child.Kill();
      child.WaitForExit();
      break;
     }
     Log("Listener exited "+child.Id);
    }
   }catch(Exception e){Log(e.Message);}
   finally{pads.State=0;}
   failures=elapsed.Elapsed.TotalSeconds>30?0:Math.Min(5,failures+1);
   Thread.Sleep(500<<failures);
  }
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
 static extern SafeFileHandle CreateFile(string name,uint access,int share,IntPtr security,int mode,int flags,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool ReadFile(SafeFileHandle h,IntPtr b,int count,out int n,IntPtr ov);
 [DllImport("kernel32.dll")]
 static extern bool GetOverlappedResult(SafeFileHandle h,IntPtr ov,out int n,bool wait);
 [DllImport("kernel32.dll")]
 static extern bool CancelIoEx(SafeFileHandle h,IntPtr ov);
 [DllImport("kernel32.dll")]
 static extern ulong GetTickCount64();
 static void ReadKeys(SafeFileHandle h,PadListener listener){
  using(var ready=new ManualResetEvent(false)){
   var events=listener.Events(ready);
   var sound=listener.Gesture;
   IntPtr b=Marshal.AllocHGlobal(256),ov=Marshal.AllocHGlobal(32);
   bool pending=false;
   int n=0;
   try{
    Log("Connected",true);
    listener.Configure();
    ulong last=GetTickCount64();
    for(;;){
     pulse.Set();
     ulong now=GetTickCount64();
     if(now-last>4000){Log("Resuming. Reopening keyboard.");return;}
     last=now;
     sound.Tick((long)now);
     if(!pending){
      ready.Reset();
      for(int i=0;i<24;i+=8) Marshal.WriteInt64(ov,i,0);
      Marshal.WriteIntPtr(ov,24,ready.SafeWaitHandle.DangerousGetHandle());
      if(!ReadFile(h,b,256,out n,ov)){
       if(Marshal.GetLastWin32Error()!=997)return;
       pending=true;
      }
     }
     if(pending){
      if(!listener.ReadReady(events))continue;
      pending=false;
      if(!GetOverlappedResult(h,ov,out n,true))return;
     }
     if(n<2 || Marshal.ReadByte(b)!=0x5a)continue;
     int code=Marshal.ReadByte(b,1);
     if(code==0 || code==0x38)sound.Input(code==0x38,(long)GetTickCount64());
    }
   }finally{
    if(pending){CancelIoEx(h,ov);GetOverlappedResult(h,ov,out n,true);}
    Marshal.FreeHGlobal(b);Marshal.FreeHGlobal(ov);
    listener.Normal(true);
   }
  }
 }
 static void Listen(PadListener sound){
  using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceClasses\{4d1e55b2-f16f-11cf-88cb-001111000030}")){
   if(key==null)return;
   foreach(string id in key.GetSubKeyNames()){
    if(!id.StartsWith("##?#HID#VID_0B05&PID_1837&MI_01&Col01#",StringComparison.OrdinalIgnoreCase))continue;
    using(var h=CreateFile(@"\\?\"+id.Substring(4),0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
     if(h.IsInvalid)continue;
     ReadKeys(h,sound);
     return;
    }
   }
  }
 }
 [STAThread]
 static void Main(string[] args){
  bool first;
  if(args.Length==1 && args[0]=="--register-packs"){
   try{PackShell.Register();}catch(Exception e){Log(e.Message);Environment.ExitCode=1;}
   return;
  }
  string pack=args.Length==2 && args[0]=="--pack"?args[1]:args.Length==1 && SoundPack.IsPack(args[0])?args[0]:null;
  if(pack!=null){
   try{pack=Path.GetFullPath(pack);if(!PackShell.LocalPath(pack))throw new IOException("Copy this pack to a local folder first.");}
   catch(Exception e){System.Windows.Forms.MessageBox.Show(e.Message,"Sound pack");return;}
  }
  if(args.Length==0 || args[0]=="--show" || pack!=null){
   using(var guard=new Mutex(true,@"Local\RogKeyChime_Watch_1837",out first))
   using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\RogKeyShow1837")){
    if(!first){
      if(pack!=null)try{PackShell.Inbox.Forward(pack);}catch(Exception e){System.Windows.Forms.MessageBox.Show(e.Message,"Open the pack from Studio");}
     show.Set();return;
    }
    PackShell.Inbox.Start(pack);
    var monitor=new Thread(Watch){IsBackground=true};
    System.Windows.Forms.Application.EnableVisualStyles();
    System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
    using(pads=new PadLink(Process.GetCurrentProcess().Id))
    using(var ui=new Studio(show,pads)){
     monitor.Start();
     if(args.Length>0 || !File.Exists(dir+"settings.xml"))ui.Open();
     System.Windows.Forms.Application.Run();
     quit=true;
     monitor.Join(2000);
    }
   }
   return;
  }
  if(args.Length!=3 || args[0]!="--listen")return;
  using(var single=new Mutex(true,@"Local\RogKeyChime_1837",out first)){
   if(!first)return;
   using(pulse=EventWaitHandle.OpenExisting(args[1]))
   using(var parent=Process.GetProcessById(int.Parse(args[2])))
   using(pads=new PadLink(parent.Id)){
    new Thread(delegate(){parent.WaitForExit();Environment.Exit(0);}){IsBackground=true}.Start();
    Wave.Stopped=pads.EndPlayback;
    var sound=new PadListener(pads,message=>Log(message),Wave.Play);
    for(;;){
     pulse.Set();
     try{Listen(sound);}
     catch(Exception e){Log(e.Message);}
     Log("Waiting for keyboard. Retrying.",true);
     Thread.Sleep(1500);
    }
   }
  }
 }
}
