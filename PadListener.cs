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
  map=MemoryMappedFile.CreateOrOpen(prefix+"display",4*(PadKeys.Count+8));
  view=map.CreateViewAccessor();
  Reload=new EventWaitHandle(false,EventResetMode.AutoReset,prefix+"reload");
  Normal=new EventWaitHandle(false,EventResetMode.AutoReset,prefix+"normal");
  Stop=new EventWaitHandle(false,EventResetMode.AutoReset,prefix+"stop");
 }
 // 0 = normal, 1 = pad active, -1 = keyboard hook unavailable
 public int State {get{return view.ReadInt32(0);} set{view.Write(0,value);}}
 public int Count(int i){return view.ReadInt32(4*(i+1));}
 public void Flash(int i){view.Write(4*(i+1),unchecked(Count(i)+1));}
 // The tray is the sole settings writer. Mark hotkey changes with the
 // revision that supplied the bank order to avoid replaying a stale switch.
 const int RevisionOffset=4*(PadKeys.Count+1),BankOffset=RevisionOffset+4,StopOffset=BankOffset+4;
 public int Revision {get{return view.ReadInt32(RevisionOffset);}}
 public void SettingsChanged(){
  view.Write(RevisionOffset,(Revision+1)&0xffffff);
  view.Write(BankOffset,0);
  Reload.Set();
 }
 public void Switched(int revision,int index){view.Write(BankOffset,(revision<<8)|(index+1));}
 public int RequestedBank {
  get{
   int value=view.ReadInt32(BankOffset);
   return ((uint)value>>8)==Revision?(value&255)-1:-1;
  }
 }
 public int Stops {get{return view.ReadInt32(StopOffset);}}
 public void StopPreview(){view.Write(StopOffset,unchecked(Stops+1));}
 const int PlayingOffset=StopOffset+4;
 public void BeginPlayback(int bank,int pad,int duration){
  EndPlayback();
  view.Write(PlayingOffset+4,bank);
  view.Write(PlayingOffset+8,Environment.TickCount);
  view.Write(PlayingOffset+12,duration);
  view.Write(PlayingOffset,pad+1);
 }
 public void EndPlayback(){view.Write(PlayingOffset,0);}
 public int Playing(int bank,out int elapsed,out int duration){
  int pad=view.ReadInt32(PlayingOffset)-1;
  elapsed=unchecked(Environment.TickCount-view.ReadInt32(PlayingOffset+8));
  duration=view.ReadInt32(PlayingOffset+12);
  return view.ReadInt32(PlayingOffset+4)==bank && elapsed>=0 && elapsed<duration?pad:-1;
 }
 public void Dispose(){
  Reload.Dispose();Normal.Dispose();Stop.Dispose();view.Dispose();map.Dispose();
 }
}

struct PadCommand {
 public readonly int Key;
 public readonly bool Shortcut;
 public PadCommand(int key,bool ctrl){Key=key;Shortcut=ctrl && key>=0 && key<=9;}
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
 [DllImport("user32.dll")]
 static extern short GetAsyncKeyState(int key);

 readonly PadInput input=new PadInput();
 readonly HookProc callback;
 readonly Action<PadCommand> onHit;
 int controls;
 Control dispatcher;
 IntPtr handle;
 public PadKeyboard(Action<PadCommand> onHit){
  this.onHit=onHit;callback=Filter;
 }
 void UpdateControl(bool right,bool up){
  int bit=right?2:1;
  controls=up?controls&~bit:controls|bit;
 }
 IntPtr Filter(int code,IntPtr message,ref KeyEvent key){
  if(code==0 && (key.flags&Injected)==0){
   if(key.scan==0x1d)UpdateControl((key.flags&Extended)!=0,(key.flags&KeyUp)!=0);
   int index=PadKeys.FromScan(key.scan,(key.flags&Extended)!=0);
   bool hit;
   if(input.Handle(index,(key.flags&KeyUp)!=0,out hit)){
    if(hit)onHit(new PadCommand(index,controls!=0 && (key.flags&32)==0));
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
   if(active){
    Attach();
    // A Ctrl key may already be down when the ROG key arms the pad.
    UpdateControl(false,GetAsyncKeyState(0xa2)>=0);
    UpdateControl(true,GetAsyncKeyState(0xa3)>=0);
   }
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
 readonly ConcurrentQueue<PadCommand> pending=new ConcurrentQueue<PadCommand>();
 volatile PadAudio audio;
 Settings settings;
 int revision;
 public readonly Gesture Gesture=new Gesture();
 public PadListener(PadLink link,Action<string> log,Action<byte[]> play){
  this.link=link;this.log=log;
  this.play=play;
  keyboard=new PadKeyboard(i=>{pending.Enqueue(i);hit.Set();});
  Gesture.TogglePad=Toggle;
 }
 public void Configure(){
  revision=link.Revision;
  settings=Settings.Load();
  Gesture.Configure(settings);
  if(!settings.Enabled || settings.SamplePad==PadMode.Off){
   Normal();audio=null;
  }else{
   Stop();
   LoadBank(settings.SelectedSet);
  }
 }
 void LoadBank(int index){
  settings.SelectedSet=index;
  var next=new PadAudio(settings.Bank,log,settings.MasterVolume);
  audio=next;
  next.Preload(()=>audio==next);
 }
 void Shortcut(int number){
  int index=number-1;
  if(index>=settings.SoundSets.Length || index==settings.SelectedSet)return;
  // Do not drain the queue. The next press may already be waiting.
  Wave.Stop();link.StopPreview();
  if(index<0)return;
  LoadBank(index);
  link.Switched(revision,index);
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
  PadCommand unused;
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
    PadCommand command;
    while(pending.TryDequeue(out command)){
     if(link.State!=1 || audio==null)continue;
     int i=command.Key;
     if(command.Shortcut){Shortcut(i);continue;}
     link.Flash(i);
     try{
      var rendered=audio[i];play(rendered);
      link.BeginPlayback(settings.SelectedSet,i,Wave.Duration(rendered));
     }
     catch(Exception e){log("Pad playback: "+e.Message);}
    }
    break;
  }
  return false;
 }
}
