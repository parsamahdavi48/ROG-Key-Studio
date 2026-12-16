using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;

class Tests {
 public static void Check(bool ok,string name){
  if(!ok)throw new Exception("Failed: "+name);
 }
 static void TestGestures(){
  var s=Settings.Load();
  var c=s.Keys[0].Single;
  Check(s.Enabled && s.Keys[0].Mode==1 && c.FileName=="fah.wav" && s.Keys[1].Mode==0 && s.Keys[2].Mode==0,"first run");
  var wave=new Wave(c);
  Check(wave.Render(c,100).Skip(44).SequenceEqual(wave.data),"default sound");
  var log=new List<int>();
  var g=new Gesture{Test=log.Add,TogglePad=()=>log.Add(3)};
  g.Configure(s);
  g.Input(true,0);g.Input(false,50);
  s.Keys[1].Mode=s.Keys[2].Mode=1;
  g.Input(true,100);g.Input(false,150);g.Tick(451);
  g.Input(true,500);g.Input(false,540);g.Input(true,700);g.Input(false,750);
  g.Input(true,1000);g.Tick(1600);g.Input(false,1700);
  s.Enabled=false;g.Input(true,2000);g.Input(false,2010);g.Tick(2400);
  Check(log.SequenceEqual(new[]{0,0,1,2}),"existing gestures, disabled listener");
  log.Clear();
  s.Enabled=true;s.SamplePad=PadMode.Instant;g.Configure(s);
  g.Input(true,0);Check(log.SequenceEqual(new[]{3}),"instant on press");
  g.Input(true,5);g.Tick(650);g.Input(false,700);g.Input(true,730);g.Input(false,740);g.Tick(1100);
  Check(log.SequenceEqual(new[]{3,3}),"instant toggle twice with no double/hold");
  s.SamplePad=PadMode.Gestures;g.Configure(s);log.Clear();
  g.Input(true,0);g.Input(false,30);g.Tick(329);Check(log.Count==0,"double tap wait");
  g.Tick(330);g.Input(true,400);g.Input(false,450);g.Input(true,600);g.Input(false,620);
  g.Input(true,1000);g.Tick(1600);g.Input(false,1700);
  Check(log.SequenceEqual(new[]{3,1,2}),"combined mode");
  g.Input(true,2000);g.Input(false,2050);s.Enabled=false;g.Configure(s);g.Tick(3000);
  g.Input(true,3100);g.Input(false,3120);g.Tick(3500);
  Check(log.Count==3,"cancel pending toggle when disabled");
  Console.WriteLine("Passed: original gestures, instant and combined modes");
 }

 static void TestKeys(){
  var input=new PadInput();
  int[] codes={0x52,0x4f,0x50,0x51,0x4b,0x4c,0x4d,0x47,0x48,0x49,0x53,0xe035,0x37,0x4a,0x4e,0xe01c};
  bool hit;
  for(int i=0;i<codes.Length;i++){
   int scan=codes[i]&255;bool ext=codes[i]>255;
   Check(PadKeys.FromScan(scan,ext)==i,"physical keypad "+i);
   Check(PadKeys.FromScan(scan,!ext)==-1,"extended flag "+i);
   Check(!input.Handle(i,false,out hit) && !hit,"pass through "+i);
   input.Active=true;
   Check(!input.Handle(i,true,out hit),"orphan release");
   Check(input.Handle(i,false,out hit) && hit,"first press");
   Check(input.Handle(i,false,out hit) && !hit,"no auto-repeat");
   Check(input.Handle(i,true,out hit) && !hit,"release");
   Check(input.Handle(i,false,out hit) && hit,"retrigger");
   input.Active=false;
   Check(input.Handle(i,false,out hit) && !hit && input.Handle(i,true,out hit) && !hit,"held through toggle");
  }
  Check(input.Held==0,"all keys up");
  for(int i=1;i<=255;i++)foreach(bool ext in new[]{false,true})
   if(!codes.Contains(i+(ext?0xe000:0)))Check(PadKeys.FromScan(i,ext)==-1,"non-pad key "+i);
  Check(Enumerable.Range(0,16).All(i=>PadKeys.Labels[i]!=null),"pad labels");
  Console.WriteLine("Passed: all 16 scan codes independent of Num Lock, modifiers, repeats, releases and non-pad keys");
 }

 static void TestSettings(){
  File.WriteAllText(Settings.Dir+"settings.xml","<Settings><Enabled>true</Enabled><Keys>"+
   "<BindingKey><Mode>1</Mode><Volume>78</Volume><Single><FileName>fah.wav</FileName><Title>Chime</Title><Start>30</Start><End>300</End></Single></BindingKey>"+
   "<BindingKey><Mode>2</Mode><Items><Clip><Title>Random</Title><FileName>fah.wav</FileName></Clip></Items></BindingKey>"+
   "<BindingKey><Mode>3</Mode><Target>demo.lnk</Target></BindingKey></Keys></Settings>");
  var s=Settings.Load();
  Check(s.SamplePad==PadMode.Off && s.Bank.Pads.Length==16 && s.Bank.Pads.Count(p=>p.Sound!=null)==1,"legacy settings default off");
  Check(s.Bank.Pads[7].Sound!=s.Keys[0].Single && s.Bank.Pads[7].Sound.Title=="Chime" && s.Bank.Pads[7].Volume==78,"independent starter assignment");
  var set=s.Bank;set.Name="Reactions";set.Pads[7].Volume=53;
  var copy=set.Copy("Music");
  copy.Swap(7,8);copy.Pads[8].Sound.Title="Copy";copy.Pads[8].Sound.Start=75;
  s.SoundSets=new[]{set,copy};s.SelectedSet=1;s.SamplePad=PadMode.Gestures;s.Save();
  s=Settings.Load();
  Check(s.SoundSets.Length==2 && s.Bank.Name=="Music" && s.Bank.Pads[8].Volume==53 && s.Bank.Pads[7].Sound==null,"save, duplicate, swap, restore");
  Check(s.SoundSets[0].Pads[7].Sound.Start==30 && s.Keys[0].Volume==78 && s.Keys[1].Items[0].Title=="Random" && s.Keys[2].Target=="demo.lnk","preserve original settings");
  Check(s.SamplePad==PadMode.Gestures && s.Bank.Pads[8].Sound.Start==75,"mode and trims");
  var errors=new List<string>();var bank=s.Bank;
  bank.Pads[0].Sound=new Clip{FileName="missing.wav",Title="Missing"};
  var audio=new PadAudio(bank,errors.Add);
  Check(audio[0]==PadAudio.Empty && errors.Count==1 && audio[1]==PadAudio.Empty,"missing and empty pad fallback");
  Check(PadAudio.Empty.Length==44+2646*2 && PadAudio.Empty.Skip(44).Any(b=>b!=0),"60ms beep");
  Check(audio[8].SequenceEqual(new Wave(bank.Pads[8].Sound).Render(bank.Pads[8].Sound,53)) && audio[8]==audio[8],"cached volume and trim");
  Console.WriteLine("Passed: legacy settings, independent sound sets, trim, volume, beep, missing clips and reuse");
 }
 static int Peak(byte[] data){
  int result=0;
  for(int i=44;i<data.Length;i+=2)result=Math.Max(result,Math.Abs((int)BitConverter.ToInt16(data,i)));
  return result;
 }
 static void TestSmartAudio(){
  var pcm=new byte[88200];
  for(int i=8820;i<35280;i++){
   short value=(short)((i%64<32)?1500:-1500);
   pcm[i*2]=(byte)value;pcm[i*2+1]=(byte)(value>>8);
  }
  var wave=new Wave(pcm);
  var source=pcm.ToArray();
  var clip=new Clip();
  var preferences=Settings.Load();
  wave.PrepareImport(clip,preferences);
  Check(clip.Start>=185 && clip.Start<200 && clip.End>800 && clip.End<=830,"smart trim preserves speech margins");
  // The two blocks straddling the padded edges include some silence.
  // Check within 1% here, then check exact gain on the solid region.
  Check(clip.MatchLevel && clip.Fade && Math.Abs(Peak(wave.Render(clip,100))-4125)<42,"balance active speech");
  clip.Start=250;clip.End=700;
  byte[] shaped=wave.Render(clip,100);
  Check(BitConverter.ToInt16(shaped,44)==0 && BitConverter.ToInt16(shaped,shaped.Length-2)==0 && Peak(shaped)==4125,"short fades on trimmed edges");
  Check(Peak(wave.Render(clip,50,40))==825 && Peak(wave.Render(clip,100,0))==0,"pad and master gains multiply");
  Check(source.SequenceEqual(pcm),"nondestructive processing");
  preferences.TrimImports=preferences.MatchImports=preferences.FadeImports=false;
  var plain=new Clip();
  wave.PrepareImport(plain,preferences);
  Check(wave.Render(plain,100).Skip(44).SequenceEqual(source),"disabled import processing");
  var silent=new Wave(new byte[1200]);var test=new Clip{MatchLevel=true,Fade=true};
  silent.TrimSilence(test);
  Check(test.Start==0 && test.End==0 && Peak(silent.Render(test,100))==0,"silence remains silent");
  var soft=new Wave(Enumerable.Repeat((byte)0,4410).ToArray());
  for(int i=0;i<soft.data.Length;i+=2)soft.data[i]=120;
  soft.TrimSilence(test);
  Check(Peak(soft.Render(test,100))==120,"quiet voice preserved");
  pcm[44000]=255;pcm[44001]=127;
  Check(Peak(wave.Render(clip,100))<=29200,"peak headroom");
  Check(Peak(Wave.Beep(0))==0 && Peak(Wave.Beep(50))<=Peak(Wave.Beep())/2+1,"master scales beep");
  Console.WriteLine("Passed: silence margins, quiet and silent clips, gain limiting, fades and master volume");
 }
 static void TestVoices(){
  var s=Settings.Load();
  byte[] saved=File.ReadAllBytes(Settings.Dir+"settings.xml");
  try{
   // v1.1 kept exactly one Sound element on each populated slot.
   File.WriteAllText(Settings.Dir+"settings.xml","<Settings><SamplePad>Gestures</SamplePad><SoundSets><PadSet><Name>Old</Name><Pads>"+
    "<PadSlot><Sound><FileName>fah.wav</FileName><Title>First</Title><Start>20</Start><End>140</End></Sound><Volume>75</Volume></PadSlot>"+
    "</Pads></PadSet></SoundSets></Settings>");
   s=Settings.Load();
   var slot=s.Bank.Pads[0];
   Check(s.MasterVolume==100 && s.TrimImports && s.MatchImports && s.FadeImports && slot.Mode==VoiceMode.Single && slot.Voices.Count==1 &&
    slot.Sound.Start==20 && !slot.Sound.MatchLevel && !slot.Sound.Fade && slot.Volume==75,"v1.1 compatibility");
   var two=slot.Sound.Copy();two.Title="Second";two.End=240;two.Fade=true;
   var three=slot.Sound.Copy();three.Title="Third";three.End=340;three.MatchLevel=true;
   slot.Add(new[]{two,three});
   var audio=new PadAudio(s.Bank,Console.WriteLine);
   var one=audio[0];var second=audio[0];var third=audio[0];
   Check(one.Length<second.Length && second.Length<third.Length && audio[0]==one,"ordered cycle and wrap");
   slot.Mode=VoiceMode.Shuffle;
   byte[] previous=one;
   var distinct=new HashSet<byte[]>();
   for(int i=0;i<250;i++){
    var choice=audio[0];Check(choice!=previous,"shuffle repeats");previous=choice;distinct.Add(choice);
   }
   Check(distinct.Count==3,"all voices shuffled");
   slot.Mode=VoiceMode.Single;slot.SingleIndex=1;
   Check(audio[0]==second && audio[0]==second,"selected single voice");
   slot.Move(1,0);
   Check(slot.Sound==two && slot.SingleIndex==0,"reorder tracks single selection");
   var copy=slot.Copy();copy.Voices[0].Title="Copy";copy.Remove(1);
   Check(slot.Sound.Title=="Second" && slot.Voices.Count==3 && copy.Voices.Count==2,"duplicate isolates voice edits");
   s.MasterVolume=37;s.FadeImports=false;s.Save();s=Settings.Load();slot=s.Bank.Pads[0];
   Check(slot.Voices.Count==3 && slot.Sound.Fade && slot.Voices[2].MatchLevel && s.MasterVolume==37 && !s.FadeImports,"multi-voice XML round trip");
   var muted=new PadAudio(s.Bank,Console.WriteLine,0);
   Check(Peak(muted[0])==0 && Peak(muted[1])==0,"master mutes loaded voices and empty pads");
   slot.Remove(2);slot.Remove(1);slot.Mode=VoiceMode.Shuffle;
   var single=new PadAudio(s.Bank,Console.WriteLine);
   Check(single[0]==single[0],"shuffle with one voice");
   slot.Remove(0);s.Save();
   Check(Settings.Load().Bank.Pads[0].Sound==null,"empty slot persists");
  }finally{File.WriteAllBytes(Settings.Dir+"settings.xml",saved);}
  Console.WriteLine("Passed: v1.1 upgrade, voice modes, reorder, remove, copy and v1.2 persistence");
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length==3 && args[0]=="--listen"){RogKeyChime.TestWorker(args);return 0;}
   Studio.TestMode=true;
   Application.EnableVisualStyles();
   if(args.Contains("--preview")){
    Studio.TestPanel(true);return 0;
   }
   if(!Path.GetFileName(Settings.Dir.TrimEnd(Path.DirectorySeparatorChar)).StartsWith("RogKeyTests-"))throw new Exception("Run test.ps1 in an isolated directory.");
   TestGestures();TestKeys();TestSettings();TestSmartAudio();TestVoices();
   LibraryTests.Run();
   LiveTests.Run(args.Contains("--audio"));
   PadListener.TestActions();
   Studio.TestPanel(false,args.Contains("--import"));
   PadListener.TestRouting(args.Contains("--hook"));
   if(args.Contains("--recovery"))RogKeyChime.TestRecovery();
   return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}

partial class Studio {
 internal static void TestPanel(bool preview,bool import=false){
  using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
  using(var link=new PadLink(Process.GetCurrentProcess().Id))
  using(var ui=new Studio(signal,link)){
   ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-5000,-5000);
   ui.Show();Application.DoEvents();
   ui.Snapshot("Gestures");
   ui.tabs[3].PerformClick();
   Tests.Check(ui.IsPad && ui.tiles.Length==16 && ui.tiles.All(t=>t.Visible),"pad page");
   ui.Snapshot("Pads");
   ui.SelectPad(4);ui.Snapshot("Empty");
   if(preview)return;
   ui.SelectPad(8);
   ui.detail.Controls.OfType<TextBox>().Single().Text="Changed";
   Tests.Check(ui.dirty && ui.Slot.Sound.Title=="Changed","label edited");
   ui.kind[1].PerformClick();
   ui.s.Keys[2].Mode=0;ui.Apply();
   Tests.Check(link.Reload.WaitOne(0) && Settings.Load().Bank.Pads[8].Sound.Title=="Changed","apply and notify");
   link.Switched(link.Revision,0);ui.PollPads();
   Tests.Check(ui.liveIndex==0 && !link.Reload.WaitOne(0),"hotkey persists without restarting audio");
   Tests.Check(ui.s.SelectedSet==0 && Settings.Load().SelectedSet==0 && ui.s.SamplePad==PadMode.Instant,"tray switch");
   ui.SelectPad(7);ui.detail.Controls.OfType<TextBox>().Single().Text="Draft";
   ui.SelectLiveSet(1);
   Tests.Check(ui.dirty && ui.Slot.Sound.Title=="Draft" && Settings.Load().SoundSets[0].Pads[7].Sound.Title=="Chime","tray preserves draft");
   Tests.Check(link.RequestedBank==-1 && ui.liveIndex==1,"tray overrides old keyboard request");
   link.Switched(link.Revision-1,0);ui.PollPads();
   Tests.Check(ui.liveIndex==1 && ui.Slot.Sound.Title=="Draft","stale shortcut ignored");
   link.State=1;link.Flash(7);ui.PollPads();
   Tests.Check(ui.tiles[7].LitUntil>0 && ui.tray.Icon==ui.padIcon,"live feedback");
   ui.Snapshot("Active");
   using(var bitmap=ui.padIcon.ToBitmap())bitmap.Save(Settings.Dir+"Tray.png");
   ui.returnToNormal.PerformClick();Tests.Check(link.Normal.WaitOne(0),"tray return command");
   foreach(var mode in new[]{Microsoft.Win32.PowerModes.Suspend,Microsoft.Win32.PowerModes.Resume}){
    ui.PowerChanged(null,new Microsoft.Win32.PowerModeChangedEventArgs(mode));
    Tests.Check(link.Normal.WaitOne(0),"sleep and resume return command");
   }
   link.State=0;ui.PollPads();
   Tests.Check(ui.tray.Icon==ui.Icon,"tray reset");
   ui.dragSource=7;
   ui.tiles[10].TestDrop(new DataObject("ROGKeyStudio.Pad","7"));
   ui.dragSource=-1;
   Tests.Check(ui.Slot.Sound.Title=="Draft" && ui.s.Bank.Pads[7].Sound==null,"pad drag and swap");
   if(import){
    File.Copy(Settings.Dir+"fah.wav",Settings.Dir+"two.wav");
    ui.tiles[0].TestDrop(new DataObject(DataFormats.FileDrop,new[]{Settings.Dir+"fah.wav",Settings.Dir+"two.wav"}));
    var timer=Stopwatch.StartNew();
    while(!ui.Enabled && timer.ElapsedMilliseconds<10000){Application.DoEvents();Thread.Sleep(15);}
    Tests.Check(ui.Enabled && ui.padIndex==0 && ui.Slot.Sound.Title=="fah" && File.Exists(Settings.Dir+ui.Slot.Sound.FileName)
     && ui.Slot.Voices.Count==2 && ui.Slot.Mode==VoiceMode.Cycle && ui.Slot.Sound.MatchLevel && ui.Slot.Sound.Fade,"file drop and FFmpeg conversion");
    ui.MoveVoice(1);
    ui.detail.Controls.OfType<Button>().Single(b=>b.Text=="Shuffle").PerformClick();
    ui.master.Value=72;
    Tests.Check(ui.Slot.Voices[1].Title=="fah" && ui.Slot.Mode==VoiceMode.Shuffle && ui.s.MasterVolume==72,"voice controls and master slider");
    ui.Snapshot("Voices");
    Console.WriteLine("Passed: multi-file import through FFmpeg, editor playback modes, master and reorder");
   }
   ui.TestLibrary(import);
   ui.TestLiveEditor();
   Console.WriteLine("Passed: editor, apply, tray set switch, draft preservation, pad feedback and return command");
  }
 }
 void Snapshot(string name){
  Application.DoEvents();
  using(var image=new Bitmap(Width,Height)){
   DrawToBitmap(image,new Rectangle(0,0,Width,Height));image.Save(Settings.Dir+name+".png");
  }
 }
}

sealed partial class PadTile {
 public void TestDrop(IDataObject data){
  var args=new DragEventArgs(data,0,0,0,DragDropEffects.Copy|DragDropEffects.Move,DragDropEffects.None);
  OnDragEnter(args);Tests.Check(args.Effect!=DragDropEffects.None,"drag accepted");OnDragDrop(args);
 }
}

sealed partial class PadKeyboard {
 public void TestCtrl(bool right,bool up){UpdateControl(right,up);}
 public void TestNative(){
  StartPump();
  dispatcher.Invoke(new Action(delegate{
   // Probe installation without consuming any live keyboard input.
   Tests.Check(!input.Active,"passive hook check");
   Attach();
   Remove();
  }));
  Console.WriteLine("Passed: Windows keyboard hook installed and removed in pass-through mode");
 }
 public void SimulateHit(int scan){
  input.Active=true;
  var key=new KeyEvent{scan=scan};
  Tests.Check(Filter(0,IntPtr.Zero,ref key)==(IntPtr)1,"consumed down");
  Filter(0,IntPtr.Zero,ref key);
  key.flags=KeyUp;
  Tests.Check(Filter(0,IntPtr.Zero,ref key)==(IntPtr)1,"consumed up");
 }
}

sealed partial class PadListener {
 public static void TestRouting(bool native){
  int id=Process.GetCurrentProcess().Id;
  using(var tray=new PadLink(id))
  using(var child=new PadLink(id))
  using(var ready=new ManualResetEvent(false)){
   var played=new List<byte[]>();
   var listener=new PadListener(child,Console.WriteLine,played.Add);
   if(native)listener.keyboard.TestNative();
   listener.Configure();
   var handles=listener.Events(ready);
   child.State=1;
   int before=tray.Count(8);
   listener.keyboard.SimulateHit(0x48);
   listener.keyboard.SimulateHit(0x48);
   listener.keyboard.SimulateHit(0x47);
   listener.ReadReady(handles);
   Tests.Check(played.Count==3 && played[0]==played[1] && played[0]!=PadAudio.Empty && played[2]==PadAudio.Empty && tray.Count(8)==before+2,"repeat, retrigger and beep dispatch");
   var config=Settings.Load();config.SelectedSet=0;config.Save();tray.Reload.Set();
   listener.ReadReady(handles);
   listener.keyboard.SimulateHit(0x47);listener.ReadReady(handles);
   Tests.Check(tray.State==1 && played.Count==4 && played[3]!=PadAudio.Empty,"switch while active");
   var keyboard=listener.keyboard;
   keyboard.TestCtrl(false,false);
   keyboard.SimulateHit(0x50); // Ctrl + 2
   keyboard.TestCtrl(false,true);
   keyboard.SimulateHit(0x48); // hit 8 before any tray processing
   listener.ReadReady(handles);
   Tests.Check(played.Count==5 && played.Last()!=PadAudio.Empty && tray.RequestedBank==1 && tray.Count(2)==0,"ordered hotkey and voice");
   keyboard.TestCtrl(true,false);
   keyboard.SimulateHit(0x49); // no ninth set
   listener.ReadReady(handles);
   Tests.Check(played.Count==5 && tray.RequestedBank==1,"absent set consumed quietly");
   int stops=tray.Stops;
   keyboard.SimulateHit(0x52); // Ctrl + 0
   listener.ReadReady(handles);
   Tests.Check(played.Count==5 && tray.State==1 && tray.Stops==stops+1,"stop retains active set without beep");
   keyboard.SimulateHit(0x4f);listener.ReadReady(handles);
   Tests.Check(tray.RequestedBank==0 && played.Count==5,"right Ctrl switches");
   keyboard.TestCtrl(true,true);keyboard.SimulateHit(0x52);listener.ReadReady(handles);
   Tests.Check(played.Count==6 && played.Last()==PadAudio.Empty,"regular zero after Ctrl release");
   config.SoundSets=Enumerable.Range(1,9).Select(i=>new PadSet{Name="Bank "+i}).ToArray();
   config.Save();tray.SettingsChanged();listener.ReadReady(handles);
   keyboard.TestCtrl(false,false);
   int[] digits={0x4f,0x50,0x51,0x4b,0x4c,0x4d,0x47,0x48,0x49};
   for(int n=8;n>=0;n--){
    keyboard.SimulateHit(digits[n]);listener.ReadReady(handles);
    Tests.Check(tray.RequestedBank==n && played.Count==6 && listener.settings.SelectedSet==n,"Ctrl + numpad "+(n+1));
   }
   keyboard.TestCtrl(false,true);
   tray.Normal.Set();listener.ReadReady(handles);
   Tests.Check(tray.State==0,"tray normal command");
   listener.Normal(true);
   Console.WriteLine("Passed: keypad dispatch, live set reload, tray commands and matched feedback");
  }
 }
}

partial class RogKeyChime {
 internal static void TestWorker(string[] args){
  using(var parent=Process.GetProcessById(int.Parse(args[2])))
  using(var link=new PadLink(parent.Id))
  using(var beat=EventWaitHandle.OpenExisting(args[1])){
   new Thread(delegate(){parent.WaitForExit();Environment.Exit(0);}){IsBackground=true}.Start();
   if(!File.Exists(dir+"frozen")){
    link.State=1;File.WriteAllText(dir+"frozen","1");
    Thread.Sleep(Timeout.Infinite);
   }
   File.WriteAllText(dir+"recovered",link.State.ToString());
   while(true){beat.Set();Thread.Sleep(100);}
  }
 }
 internal static void TestRecovery(){
  using(pads=new PadLink(Process.GetCurrentProcess().Id)){
   var monitor=new Thread(Watch){IsBackground=true};
   monitor.Start();
   try{
    var elapsed=Stopwatch.StartNew();
    while(!File.Exists(dir+"recovered") && elapsed.ElapsedMilliseconds<22000)Thread.Sleep(100);
    Tests.Check(File.Exists(dir+"recovered") && File.ReadAllText(dir+"recovered")=="0" && File.ReadAllText(dir+"recovery.log").Contains("No heartbeat"),"watchdog recovery");
    Console.WriteLine("Passed: watchdog restarted a frozen child with normal typing restored");
   }finally{quit=true;monitor.Join(2500);}
  }
 }
}
