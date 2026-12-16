using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using NAudio.Wave;

static class LiveTests {
 static void Check(bool ok,string name){Tests.Check(ok,name);}
 internal static byte[] Pulse(){
  byte[] buffer=new byte[88200*2];
  for(int i=0;i<88200;i++){
   short sample=(short)((i>=4410 && i<22050 || i>=48510 && i<70560)?(i%200<100?19000:-19000):0);
   buffer[i*2]=(byte)sample;buffer[i*2+1]=(byte)(sample>>8);
  }
  return buffer;
 }
 public static void Run(bool device){
  var data=Pulse();var audio=new Wave(data);
  var parts=Slicer.Detect(audio,-35,300);
  Check(parts.Count==2 && parts[0].Start==80 && parts[0].End==580 && parts[1].Start==1080,"two phrases with quiet margins");
  Check(Slicer.Detect(audio,-35,750).Count==1 && Slicer.Detect(new Wave(new byte[88200]),-35,300).Count==1,"gap threshold and silence");
  Check(Slicer.Split(parts,0,200) && parts.Count==3 && !Slicer.Split(parts,0,0),"manual slice and invalid split");
  Slicer.Merge(parts,0);Check(parts.Count==2 && parts[0].End==580,"merge");
  var raw=new MemoryStream();
  using(var writer=new BinaryWriter(raw,System.Text.Encoding.UTF8,true))
   for(int i=0;i<48000;i++){writer.Write(.5f);writer.Write(.25f);}
  var converted=MonoSource.Convert(raw,WaveFormat.CreateIeeeFloatWaveFormat(48000,2));
  Check(Math.Abs(converted.LengthMs-1000)<=2 && Math.Abs(BitConverter.ToInt16(converted.data,4410)-12288)<40,"capture stereo downmix and rate conversion");
  var pcm=MonoSource.Convert(new MemoryStream(data),new WaveFormat(44100,16,1));
  Check(Math.Abs(pcm.LengthMs-2000)<=2,"mono PCM capture");
  var mixer=new PadMixer();var output=new byte[200];
  var tiny=new Wave(Enumerable.Range(0,10).SelectMany(i=>BitConverter.GetBytes((short)20000)).ToArray()).Render(new Clip(),100);
  mixer.Start(2,PlayAction.HoldLoop,tiny);mixer.Read(output,0,200);
  Check(output[198]!=0 && mixer.Active(2),"hold loop wraps repeatedly");
  mixer.Start(3,PlayAction.Overlap,tiny);mixer.Read(output,0,4);
  Check(BitConverter.ToInt16(output,0)==32767 && mixer.Active(2) && mixer.Active(3),"mix with saturation");
  mixer.Release(2);mixer.Read(output,0,200);
  Check(mixer.Idle && output[199]==0,"release and natural stop");
  mixer.Start(1,PlayAction.Hold,tiny);mixer.Start(3,PlayAction.Restart,tiny);mixer.Release(1);
  Check(mixer.Active(3) && !mixer.Active(1),"late release cannot stop newer sound");
  mixer.Stop();
  if(device){
   using(var sink=new WasapiOut(AudioClientShareMode.Shared,true,35)){
    sink.Init(mixer);sink.Play();Thread.Sleep(280);
    Check(sink.PlaybackState==PlaybackState.Playing,"silent WASAPI output");
    sink.Stop();
   }
   Console.WriteLine("Passed: opened Windows playback endpoint with silence");
  }
  var prefs=Settings.Load();
  Check(prefs.Bank.Pads.All(p=>p.Action==PlayAction.Restart) && !prefs.AutoSets && prefs.RecordKey==0,"backward-compatible defaults");
  prefs.Profiles.Add(new AppRule{Program="Example.exe",Set=prefs.Bank.Name});
  Check(prefs.MatchSet("example.exe")==-1,"rules opt in");
  prefs.AutoSets=true;var restore=Settings.Restore(prefs.Snapshot());
  Check(restore.MatchSet("EXAMPLE.exe")==prefs.SelectedSet && restore.MatchSet("other.exe")==-1,"profile matching and persistence");
  var edit=new EditHistory();edit.Reset(restore);restore.MasterVolume=43;edit.Remember(restore,"volume");
  restore.MasterVolume=42;edit.Remember(restore,"volume");
  Check(edit.Move(-1).MasterVolume==prefs.MasterVolume && !edit.CanUndo && edit.Move(1).MasterVolume==42,"coalesced undo and redo");
  int skipped;
  var entries=new[]{new LibrarySound{Audio=new Clip{FileName="fah.wav"}},new LibrarySound{Audio=new Clip{FileName=@"Sounds\Unused.wav"}},new LibrarySound{Audio=new Clip{FileName="absent.wav"}}};
  Check(Studio.Duplicates(entries,out skipped).Single().Length==2 && skipped==1,"decoded duplicates and unavailable files");
  Check(StudioRelease.Parse("{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v1.5.3\"}")==new Version(1,5,3),"parse stable update");
  var invalid=false;
  try{StudioRelease.Parse("{\"draft\":false,\"prerelease\":true,\"tag_name\":\"v1.6.0\"}");}catch(InvalidDataException){invalid=true;}
  Check(invalid,"skip prereleases");
  var bank=new PadSet{Name="Private edits"};
  var first=new Clip{Title="First",FileName="fah.wav",Start=90,End=145,MatchLevel=true,Fade=true};
  var second=first.Copy();second.Start=220;second.End=320;
  bank.Pads[0].Action=PlayAction.HoldLoop;bank.Pads[0].Add(new[]{first,second,first.Copy()});
  string path=Settings.Dir+"trim.rogpack";SoundPack.Export(bank,path,true);
  var exported=SoundPack.Import(path).Pads[0];var trimmed=exported.Voices;
  Check(exported.Action==PlayAction.HoldLoop && trimmed[0].FileName!=trimmed[1].FileName && trimmed[0].FileName==trimmed[2].FileName,"distinct private assets and action");
  for(int k=0;k<2;k++){
   var original=bank.Pads[0].Voices[k];var wav=new Wave(trimmed[k]);
   Check(trimmed[k].Start==0 && trimmed[k].End==0 && wav.data.Length<=8822 && wav.Render(trimmed[k],86).SequenceEqual(new Wave(original).Render(original,86)),"trimmed export sample identity");
  }
  Check(first.Start==90 && first.End==145,"source preserved");
  Console.WriteLine("Passed: slicing, recording formats, playback mixing, profiles, history, duplicate detection, updates and trimmed-only pack privacy");
 }
}

sealed partial class PadListener {
 public static void TestActions(){
  using(var link=new PadLink(System.Diagnostics.Process.GetCurrentProcess().Id)){
   var log=new List<byte[]>();
   var listener=new PadListener(link,Console.WriteLine,log.Add);
   listener.Configure();var slot=listener.settings.Bank.Pads[8];
   slot.Sound=new Clip{Title="Short",FileName="fah.wav",End=110};
   slot.Add(new[]{new Clip{Title="Long",FileName="fah.wav",End=220}});
   slot.Mode=VoiceMode.Shuffle;listener.LoadBank(listener.settings.SelectedSet);
   var hit=new PadCommand(8,false);var release=new PadCommand(8,false,true);
   listener.Dispatch(hit);listener.Dispatch(release);listener.Dispatch(new PadCommand(15,true));listener.Dispatch(hit);
   Tests.Check(log[0]==log[1] && log[2]!=log[1],"exact replay preserves shuffle");
   foreach(var mode in new[]{PlayAction.Toggle,PlayAction.Loop,PlayAction.Hold,PlayAction.HoldLoop}){
    listener.StopVoices();slot.Action=mode;listener.Dispatch(hit);listener.Dispatch(release);
    bool held=mode==PlayAction.Hold || mode==PlayAction.HoldLoop;
    Tests.Check(listener.mixer.Idle==held,"mode release "+mode);
    if(!held){listener.Dispatch(hit);Tests.Check(listener.mixer.Idle,"second press stops "+mode);}
   }
   slot.Action=PlayAction.Overlap;listener.Dispatch(hit);listener.Dispatch(hit);
   listener.Shortcut(0);Tests.Check(listener.mixer.Idle,"stop all layers");
   Console.WriteLine("Passed: exact replay, Hold, Toggle, Loop, Hold to loop and stop-all dispatch");
  }
 }
}

partial class Studio {
 Action<Form> onDialog;
 partial void PrepareDialog(Form dialog){
  if(onDialog==null)return;
  dialog.StartPosition=FormStartPosition.Manual;
  dialog.Location=new Point(-5000,-5000);
  dialog.Shown+=(o,e)=>{
   var action=onDialog;onDialog=null;
   try{action(dialog);}finally{if(dialog.DialogResult==DialogResult.None)dialog.DialogResult=DialogResult.Cancel;}
  };
 }
 void CheckDialog(string file,Action open,Action<Form> probe=null){
  Exception error=null;
  onDialog=form=>{
   try{
    using(var bitmap=new Bitmap(form.Width,form.Height)){
     form.DrawToBitmap(bitmap,form.ClientRectangle);bitmap.Save(Settings.Dir+file+".png");
    }
    Tests.Check(form.Controls.Cast<Control>().All(c=>c.Right<=form.ClientSize.Width && c.Bottom<=form.ClientSize.Height),"dialog bounds "+file);
    if(probe!=null)probe(form);
   }catch(Exception problem){error=problem;}
  };
  open();if(error!=null)throw error;
  Tests.Check(onDialog==null,"show "+file);
 }
 void TestLiveEditor(){
  var saved=File.ReadAllBytes(Settings.Dir+"settings.xml");
  CheckDialog("Profiles",EditProfiles);
  CheckDialog("OverlayOptions",OverlaySettings);
  CheckDialog("RecorderOptions",RecordingSettings);
  CheckDialog("Recent",ShowRecent);
  CheckDialog("Take",()=>ReviewRecording(new Wave(LiveTests.Pulse())));
  var sample=new Clip{Title="Sample",FileName="fah.wav"};
  CheckDialog("Slices",()=>EditSlices(sample,new Wave(LiveTests.Pulse())),form=>{
   var list=form.Controls.OfType<ListBox>().Single();
   Tests.Check(list.Items.Count==2,"two detected clips in editor");
   list.SelectedIndex=1;
   form.Controls.OfType<TextBox>().Single().Text="Second";
   form.Controls.OfType<NumericUpDown>().Single(v=>v.AccessibleName=="Start in milliseconds").Value=1100;
   Tests.Check(((Slice)list.Items[1]).Name=="Second" && ((Slice)list.Items[1]).Start==1100,"slice editor name and trim");
   list.SelectedIndex=0;
   form.Controls.OfType<Button>().Single(b=>b.Text=="Merge with next").PerformClick();
   Tests.Check(list.Items.Count==1,"merge from editor");
  });
  int before=s.Bank.Pads[5].Voices.Count;
  StoreRecording(new Wave(new byte[88200]),new Clip{Title="Offline recording"},5);
  Tests.Check(Slot.Voices.Count==before+1 && File.Exists(Settings.Dir+Slot.Sound.FileName),"recording stored on selected pad");
  StepEdit(-1);Tests.Check(Slot.Voices.Count==before,"undo assignment");
  StepEdit(1);Tests.Check(Slot.Voices.Count==before+1,"redo assignment");
  SaveDraft();
  Tests.Check(Settings.Restore(File.ReadAllBytes(Settings.Dir+"studio.draft")).Bank.Pads[5].Voices.Count==before+1 &&
    saved.SequenceEqual(File.ReadAllBytes(Settings.Dir+"settings.xml")),"draft separate from saved settings");
  using(var display=new KeyOverlay(pads,s))
  using(var bitmap=new Bitmap(display.Width,display.Height)){
   display.DrawToBitmap(bitmap,display.ClientRectangle);bitmap.Save(Settings.Dir+"Overlay.png");
  }
  Revert();Tests.Check(!File.Exists(Settings.Dir+"studio.draft") && !dirty,"revert clears recovery");
  Console.WriteLine("Passed: recording to pad, undo, redo, draft isolation, overlay drawing, revert");
 }
}
