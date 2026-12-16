using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

sealed class RecordingIndicator:Form {
 protected override bool ShowWithoutActivation{get{return true;}}
}

public partial class Settings {
 public bool UseMic;
 public int RecordKey;
}

// WASAPI devices can expose more than two channels. Downmix before the
// band-limited resampler, keeping the rest of Studio at 44.1 kHz mono PCM.
sealed class MonoSource:ISampleProvider {
 readonly ISampleProvider source;
 readonly WaveFormat format;
 float[] samples=new float[0];
 public MonoSource(ISampleProvider source){
  this.source=source;
  format=WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate,1);
 }
 public WaveFormat WaveFormat{get{return format;}}
 public int Read(float[] buffer,int offset,int count){
  int channels=source.WaveFormat.Channels;
  if(samples.Length<count*channels)samples=new float[count*channels];
  int frames=source.Read(samples,0,count*channels)/channels;
  for(int i=0;i<frames;i++){
   float value=0;
   for(int c=0;c<channels;c++)value+=samples[i*channels+c];
   buffer[offset+i]=value/channels;
  }
  return frames;
 }
 public static Wave Convert(Stream stream,WaveFormat format){
  if(stream.Length==0)throw new InvalidDataException("No audio was captured. Play audio or check the selected input.");
  stream.Position=0;
  using(var raw=new RawSourceWaveStream(stream,format))
  using(var pcm=new MemoryStream()){
   var mono=new MonoSource(raw.ToSampleProvider());
   var provider=new SampleToWaveProvider16(new WdlResamplingSampleProvider(mono,44100));
   var block=new byte[16384];int n;
   while((n=provider.Read(block,0,block.Length))>0)pcm.Write(block,0,n);
   if(pcm.Length<90)throw new InvalidDataException("The recording was too short.");
   return new Wave(pcm.ToArray());
  }
 }
}

partial class Studio {
 const int HotkeyId=0x5247;
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 static readonly Keys[] RecordKeys={Keys.None,Keys.R,Keys.F6,Keys.F7,Keys.F8,Keys.F9,Keys.F10,Keys.F11,Keys.F12};
 WasapiCapture capture;
 MemoryStream recorded;
 Stopwatch recordingClock;
 bool reviewing,ending,keyRegistered;
 ToolStripMenuItem recordMenu;
 Form indicator;
 Button indicatorStop;
 void RecordingSettings(){
  using(var dlg=EditorDialog("Recorder settings",480,293)){
   L(dlg,"Record from",19,15,442,25,10,dim,true);
   var src=Choice(dlg,"Recording source",new[]{"Computer audio  ·  default output","Microphone  ·  default input"},s.UseMic?1:0,19,47,442);
   L(dlg,"Global start and stop shortcut",19,90,442,25,10,dim,true);
   var shortcut=Choice(dlg,"Recording shortcut",RecordKeys.Select(k=>k==Keys.None?"Off":"Ctrl + Alt + "+k).ToArray(),s.RecordKey,19,121,442);
   L(dlg,"Click Apply to enable the shortcut. Recording stops after five minutes or 128 MB. You can review or discard each take.",19,157,438,68,10,dim);
   ConfirmButtons(dlg);
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   s.RecordKey=shortcut.SelectedIndex;s.UseMic=src.SelectedIndex==1;Change();
  }
 }
 void SyncRecorderKey(){
  if(keyRegistered){UnregisterHotKey(Handle,HotkeyId);keyRegistered=false;}
  int key=s.RecordKey;
  if(key<=0 || key>=RecordKeys.Length)return;
  keyRegistered=RegisterHotKey(Handle,HotkeyId,0x4003,(uint)RecordKeys[key]);
  if(!keyRegistered)note.Text="Recorder shortcut in use. Choose another in Tools.";
 }
 protected override void WndProc(ref Message message){
  if(message.Msg==0x0312 && message.WParam.ToInt32()==HotkeyId){
   if(capture!=null)StopRecording();
   else if(Enabled && !reviewing && !exiting)Safe(()=>StartRecording(liveSettings.UseMic));
   return;
  }
  base.WndProc(ref message);
 }
 void AddRecordingMenu(ContextMenuStrip menu){
  recordMenu=new ToolStripMenuItem("Record audio…",null,(o,e)=>Safe(RecordCommand));menu.Items.Add(recordMenu);
  menu.Opening+=(o,e)=>recordMenu.Enabled=capture!=null || (Enabled && !reviewing);
 }
 void RecordCommand(){
  if(capture!=null){StopRecording();return;}
  if(reviewing || !Enabled)return;
  Open();
  ShowMenu(record,m=>{
   MenuAction(m,"Record computer audio",()=>StartRecording(false));
   MenuAction(m,"Record microphone",()=>StartRecording(true));
   m.Items.Add(new ToolStripSeparator());
   MenuAction(m,"Recorder settings…",RecordingSettings);
  });
 }
 void StartRecording(bool microphone){
  if(capture!=null || pendingTake!=null || reviewing || !Enabled)return;
  StopSound();
  var device=microphone?new WasapiCapture():new WasapiLoopbackCapture();
  var bytes=new MemoryStream();capture=device;recorded=bytes;ending=false;
  try{
   var fmt=device.WaveFormat;
   device.DataAvailable+=(o,e)=>{
    if(bytes.Length+e.BytesRecorded>128L*1024*1024){device.StopRecording();return;}
    bytes.Write(e.Buffer,0,e.BytesRecorded);
   };
   device.RecordingStopped+=(o,e)=>{
    try{BeginInvoke(new Action(()=>FinishRecording(device,bytes,fmt,e.Exception)));}
    catch(InvalidOperationException){bytes.Dispose();}
   };
   indicator=new RecordingIndicator{Text="Recording",FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
     ShowInTaskbar=false,TopMost=true,BackColor=Color.FromArgb(151,17,42),ClientSize=new Size(332,45)};
   var area=Screen.FromPoint(Cursor.Position).WorkingArea;
   indicator.Location=new Point(area.Left+(area.Width-332)/2,area.Top+13);
   indicatorStop=B(indicator,"",0,0,332,45,StopRecording);
   indicatorStop.BackColor=indicator.BackColor;indicatorStop.ForeColor=Color.White;
   indicator.FormClosing+=(o,e)=>{if(capture!=null && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;StopRecording();}};
   recordingClock=Stopwatch.StartNew();
   recordMenu.Text="Stop recording";record.Text="■  Stop";PollRecording();
   indicator.Show();device.StartRecording();
  }catch{DisposeCapture();throw;}
 }
 void PollRecording(){
  if(capture==null || ending)return;
  var time=recordingClock.Elapsed;
  if(time.TotalMinutes>=5){StopRecording();return;}
  string source=capture is WasapiLoopbackCapture?"PC AUDIO":"MICROPHONE";
  indicatorStop.Text="●  "+source+"      "+time.ToString(@"mm\:ss")+"       ■   STOP";
 }
 void StopRecording(){
  if(capture==null || ending)return;
  ending=true;indicatorStop.Text="Finishing recording…";capture.StopRecording();
 }
 void DisposeCapture(){
  var old=capture;capture=null;
  if(indicator!=null){indicator.Dispose();indicator=null;}
  if(old!=null)old.Dispose();
  if(recorded!=null){recorded.Dispose();recorded=null;}
  recordMenu.Text="Record audio…";record.Text="●  Record";
 }
 void DisposeRecording(){
  if(pendingTake!=null)pendingTake.Dispose();
  if(keyRegistered && IsHandleCreated)UnregisterHotKey(Handle,HotkeyId);
  if(capture!=null)DisposeCapture();
 }
 void FinishRecording(WasapiCapture sender,MemoryStream bytes,WaveFormat format,Exception failure){
  if(capture!=sender)return;
  recorded=null;DisposeCapture();
  if(failure!=null){bytes.Dispose();MessageBox.Show(this,failure.Message,"Recording interrupted");return;}
  pendingTake=bytes;pendingFormat=format;
  TryReview();
 }
 MemoryStream pendingTake;
 WaveFormat pendingFormat;
 void TryReview(){
  if(pendingTake==null || !Enabled || reviewing || exiting)return;
  var take=pendingTake;pendingTake=null;var fmt=pendingFormat;
  Open();
  RunFileJob("Preparing recording…","Recorder",()=>{using(take)return MonoSource.Convert(take,fmt);},ReviewRecording);
 }
 void ReviewRecording(Wave audio){
  reviewing=true;
  try{
   var clip=new Clip{Title="Recording "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")};
   audio.PrepareImport(clip,s);
   using(var dlg=EditorDialog("Review recording",564,372)){
    L(dlg,"Recording name",19,12,523,26,10,dim,true);
    var name=Add(dlg,new TextBox{Text=clip.Title,MaxLength=100,BackColor=tile,ForeColor=white,Font=F(11)},19,42,524,31);
    L(dlg,"Save to library and optionally add to "+s.Bank.Name,19,83,525,27,10,dim,true);
    var target=Choice(dlg,"Assign recording",new[]{"Library only"}.Concat(PadKeys.Labels.Select(t=>"Numpad "+t)).ToArray(),IsPad?padIndex+1:0,19,115,524);
    var trim=Option(dlg,"Trim silence",20,162,156);trim.Checked=s.TrimImports;
    var match=Option(dlg,"Match volume",196,162,168);match.Checked=s.MatchImports;
    var fade=Option(dlg,"Soften edges",379,162,160);fade.Checked=s.FadeImports;
    var time=L(dlg,"",19,196,520,31,10,dim);
    Action update=()=>{
     clip.Start=clip.End=0;if(trim.Checked)audio.TrimSilence(clip);
     clip.MatchLevel=match.Checked;clip.Fade=fade.Checked;
     time.Text=(((clip.End==0?audio.LengthMs:clip.End)-clip.Start)/1000.0).ToString("0.00")+" seconds   ·   Fine-tune trims in Sample Pad after saving.";
    };
    trim.CheckedChanged+=(o,e)=>update();update();
    B(dlg,"Preview",19,240,123,36,()=>{update();pads.Stop.Set();audio.Play(clip,100,s.MasterVolume);});
    B(dlg,"Stop",151,240,97,36,StopSound);
    dlg.CancelButton=B(dlg,"Discard",264,311,117,40,()=>dlg.DialogResult=DialogResult.Cancel);
    Primary(B(dlg,"Save take",393,311,150,40,()=>{
     if(String.IsNullOrWhiteSpace(name.Text))throw new Exception("Give your recording a name.");
     clip.Title=name.Text.Trim();update();dlg.DialogResult=DialogResult.OK;
    }));
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    StoreRecording(audio,clip,target.SelectedIndex-1);
   }
  }finally{reviewing=false;Wave.Stop();}
 }
 void StoreRecording(Wave audio,Clip clip,int destination){
  Directory.CreateDirectory(Path.Combine(Settings.Dir,"Sounds"));
  clip.FileName=Path.Combine("Sounds",Guid.NewGuid().ToString("N")+".wav");
  var data=audio.Render(new Clip(),100);
  using(var file=new FileStream(Path.Combine(Settings.Dir,clip.FileName),FileMode.CreateNew,FileAccess.Write))file.Write(data,0,data.Length);
  Catalog.Remember(s,new[]{clip});index=3;libraryOpen=destination<0;
  if(libraryOpen){query="";onlyFavorites=false;filterCategory=null;focusedSound=clip.FileName;}
  else{padIndex=destination;voiceIndex=Slot.Voices.Count;Slot.Add(new[]{clip.Copy()});}
  Change();Draw();
 }
}
