using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// One session per tray process. Only pad feedback and state cross the process
// boundary. Commands wake the HID reader even while an overlapped read is pending.
sealed class PadLink : IDisposable {
 readonly MemoryMappedFile map;
 readonly MemoryMappedViewAccessor view;
 public readonly EventWaitHandle Reload,Normal,Stop;
 public PadLink(int parent){
  string prefix=@"Local\RogKeyPad_"+parent+"_";
  map=MemoryMappedFile.CreateOrOpen(prefix+"display",4*(PadKeys.Count+1));
  view=map.CreateViewAccessor();
  Reload=new EventWaitHandle(false,EventResetMode.AutoReset,prefix+"reload");
  Normal=new EventWaitHandle(false,EventResetMode.AutoReset,prefix+"normal");
  Stop=new EventWaitHandle(false,EventResetMode.AutoReset,prefix+"stop");
 }
 // 0 = normal, 1 = pad active, -1 = keyboard hook unavailable
 public int State {get{return view.ReadInt32(0);} set{view.Write(0,value);}}
 public int Count(int i){return view.ReadInt32(4*(i+1));}
 public void Flash(int i){view.Write(4*(i+1),unchecked(Count(i)+1));}
 public void Dispose(){
  Reload.Dispose();Normal.Dispose();Stop.Dispose();view.Dispose();map.Dispose();
 }
}

// All hook operations, including removal, run on one dedicated message loop.
// Never read files, load settings, play audio or wait in the hook callback.
sealed partial class PadKeyboard {
 const int WH_KEYBOARD_LL=13, Extended=1, Injected=16, KeyUp=128;
 [StructLayout(LayoutKind.Sequential)]
 struct KeyEvent {public int vk,scan,flags,time;public UIntPtr extra;}
 delegate IntPtr HookProc(int code,IntPtr message,ref KeyEvent key);
 [DllImport("user32.dll",SetLastError=true)]
 static extern IntPtr SetWindowsHookExW(int type,HookProc callback,IntPtr module,uint thread);
 [DllImport("user32.dll")]
 static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("user32.dll")]
 static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,ref KeyEvent key);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr GetModuleHandle(string name);

 readonly PadInput input=new PadInput();
 readonly HookProc callback;
 readonly Action<int> onHit;
 Control dispatcher;
 IntPtr handle;
 public PadKeyboard(Action<int> onHit){
  this.onHit=onHit;callback=Filter;
 }
 IntPtr Filter(int code,IntPtr message,ref KeyEvent key){
  if(code==0 && (key.flags&Injected)==0){
   int index=PadKeys.FromScan(key.scan,(key.flags&Extended)!=0);
   bool hit;
   if(input.Handle(index,(key.flags&KeyUp)!=0,out hit)){
    if(hit)onHit(index);
    if(!input.Active && input.Held==0)Remove();
    return (IntPtr)1;
   }
  }
  return CallNextHookEx(handle,code,message,ref key);
 }
 void Remove(){
  if(handle!=IntPtr.Zero){UnhookWindowsHookEx(handle);handle=IntPtr.Zero;}
 }
 void Attach(){
  if(handle!=IntPtr.Zero)return;
  handle=SetWindowsHookExW(WH_KEYBOARD_LL,callback,GetModuleHandle(null),0);
  if(handle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
 }
 void StartPump(){
  using(var ready=new ManualResetEvent(false)){
   var thread=new Thread(delegate(){
    using(dispatcher=new Control()){
     var window=dispatcher.Handle;
     ready.Set();
     Application.Run();
    }
   }){IsBackground=true,Name="Sample Pad input"};
   thread.SetApartmentState(ApartmentState.STA);
   thread.Start();
   ready.WaitOne();
  }
 }
 public void SetActive(bool active,bool disconnected=false){
  if(dispatcher==null){
   if(!active)return;
   StartPump();
  }
  dispatcher.Invoke(new Action(delegate{
   if(active)Attach();
   if(disconnected)input.Reset();
   input.Active=active;
   // Drain just the keys already held when returning to normal typing.
   if(!active && input.Held==0)Remove();
  }));
 }
}

sealed partial class PadListener {
 readonly PadLink link;
 readonly PadKeyboard keyboard;
 readonly Action<string> log;
 readonly Action<byte[]> play;
 readonly AutoResetEvent hit=new AutoResetEvent(false);
 readonly ConcurrentQueue<int> pending=new ConcurrentQueue<int>();
 volatile PadAudio audio;
 public readonly Gesture Gesture=new Gesture();
 public PadListener(PadLink link,Action<string> log,Action<byte[]> play){
  this.link=link;this.log=log;
  this.play=play;
  keyboard=new PadKeyboard(i=>{pending.Enqueue(i);hit.Set();});
  Gesture.TogglePad=Toggle;
 }
 public void Configure(){
  var settings=Settings.Load();
  Gesture.Configure(settings);
  if(!settings.Enabled || settings.SamplePad==PadMode.Off){
   Normal();audio=null;
  }else{
   var next=new PadAudio(settings.Bank,log);
   audio=next;
   next.Preload(()=>audio==next);
   Stop();
  }
 }
 public void Normal(bool disconnected=false){
  keyboard.SetActive(false,disconnected);
  link.State=0;
  if(disconnected)audio=null;
  Stop();
  Gesture.Reset();
 }
 void Toggle(){
  if(link.State==1){
   // Keep the gesture's down flag until the matching ROG release.
   keyboard.SetActive(false);link.State=0;Stop();
  }else if(audio!=null){
   try{Stop();keyboard.SetActive(true);link.State=1;}
   catch(Exception e){link.State=-1;log("Cannot enable Sample Pad: "+e.GetBaseException().Message);}
  }
 }
 void Stop(){
  int unused;
  while(pending.TryDequeue(out unused)){}
  Wave.Stop();
 }
 public WaitHandle[] Events(WaitHandle ready){
  return new WaitHandle[]{link.Reload,link.Normal,link.Stop,ready,hit};
 }
 public bool ReadReady(WaitHandle[] events){
  switch(WaitHandle.WaitAny(events,Gesture.Delay)){
   case 0:Configure();break;
   case 1:Normal();break;
   case 2:Stop();break;
   case 3:return true;
   case 4:
    int i;
    while(pending.TryDequeue(out i)){
     if(link.State!=1 || audio==null)continue;
     link.Flash(i);
     try{play(audio[i]);}
     catch(Exception e){log("Pad playback: "+e.Message);}
    }
    break;
  }
  return false;
 }
}
