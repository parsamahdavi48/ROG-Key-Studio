using System;
using System.IO;
using System.Diagnostics;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Media;
using System.Linq;
public class Clip {
 public string FileName,Title;
 public int Start,End;
 public bool MatchLevel,Fade;
 public Clip Copy(){return (Clip)MemberwiseClone();}
 public override string ToString(){return Title;}
}
public class BindingKey {
 public int Mode,Volume=100;
 public string Target="";
 public List<Clip> Items=new List<Clip>();
 public Clip Single;
 public Clip Pick(Random r){
  return Mode==1?Single:Mode==2 && Items.Count>0?Items[r.Next(Items.Count)]:null;
 }
}
public partial class Settings {
 public bool Enabled=true;
 public StudioTheme Theme;
 public List<LibrarySound> Library=new List<LibrarySound>();
 public int MasterVolume=100;
 public bool TrimImports=true,MatchImports=true,FadeImports=true;
 public PadMode SamplePad;
 public PadSet[] SoundSets;
 public int SelectedSet;
 [XmlIgnore] public PadSet Bank { get {return SoundSets[SelectedSet];} }
 public BindingKey[] Keys={new BindingKey(),new BindingKey(),new BindingKey()};
 public static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
 static string path=Dir+"settings.xml";
 static XmlSerializer xml=new XmlSerializer(typeof(Settings));
 public static Clip DefaultClip(){
  bool legacy=!File.Exists(Dir+"fah.wav") && File.Exists(Dir+"chime.wav");
  return new Clip{Title="FAH!",FileName=legacy?"chime.wav":"fah.wav"};
 }
 void InitializePads(){
  MasterVolume=Math.Max(0,Math.Min(100,MasterVolume));
  // Only the first load of a pre-pad configuration seeds the starter
  // set. Previously cleared pads stay empty when settings are reopened.
  if(SoundSets==null || SoundSets.Length==0){
   SoundSets=new[]{new PadSet()};
   for(int i=0;i<3;i++){
    var key=Keys[i];
    if(key.Mode==1 && key.Single!=null)
     SoundSets[0].Pads[7+i]=new PadSlot{Sound=key.Single,Volume=key.Volume}.Copy();
   }
  }
  if(SelectedSet<0 || SelectedSet>=SoundSets.Length)SelectedSet=0;
  foreach(var set in SoundSets)set.Normalize();
 }
 public static Settings Load(){
  if(File.Exists(path))using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
   var loaded=(Settings)xml.Deserialize(f);
   loaded.InitializePads();
   return loaded;
  }
  var s=new Settings();
  s.Keys[0].Mode=1;s.Keys[0].Single=DefaultClip();
  s.InitializePads();
  return s;
 }
 public void Save(){
  string temp=path+".new";
  using(var f=File.Create(temp))xml.Serialize(f,this);
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
}
public class Wave {
 public byte[] data;
 internal Wave(byte[] samples){data=samples;}
 public static byte[] Beep(int master=100){
  const int n=2646; // 60 ms at 44.1 kHz, with a soft attack and release
  var pcm=new byte[n*2];
  for(int i=0;i<n;i++){
   double envelope=Math.Min(1,i/180.0)*Math.Min(1,(n-i)/900.0);
   short sample=(short)(2600*envelope*Math.Sin(2*Math.PI*740*i/44100));
   pcm[i*2]=(byte)sample;pcm[i*2+1]=(byte)(sample>>8);
  }
  return new Wave(pcm).Render(new Clip(),100,master);
 }
 public int LengthMs {get{return (int)Math.Ceiling(data.Length/88.2);}}
 public Wave(Clip c){
  using(var r=new BinaryReader(File.OpenRead(Path.Combine(Settings.Dir,c.FileName)))){
   r.BaseStream.Position=12;
   while(r.BaseStream.Position+8<=r.BaseStream.Length){
    var tag=new string(r.ReadChars(4));int size=r.ReadInt32();
    if(size<0 || size>r.BaseStream.Length-r.BaseStream.Position)break;
    if(tag=="data" && size>1){data=r.ReadBytes(size);return;}
    r.BaseStream.Position+=size+(size%2);
   }
   throw new InvalidDataException("Cannot read this sound.");
  }
 }
 // Measure 5 ms blocks. Trim only the edges and leave a short margin
 // for consonants and room tone. A silent clip keeps its full length.
 const int BlockBytes=442;
 double BlockPower(int start,int end){
  double sum=0;
  for(int i=start;i<end;i+=2){
   double v=BitConverter.ToInt16(data,i);sum+=v*v;
  }
  return sum/((end-start)/2);
 }
 public void TrimSilence(Clip clip){
  int first=-1,last=0;
  double peakPower=0;
  for(int p=0;p<data.Length;p+=BlockBytes)
   peakPower=Math.Max(peakPower,BlockPower(p,Math.Min(p+BlockBytes,data.Length)));
  double threshold=Math.Max(64*64,peakPower/4000);
  for(int p=0;p<data.Length;p+=BlockBytes){
   int end=Math.Min(p+BlockBytes,data.Length);
   if(BlockPower(p,end)<threshold)continue;
   if(first<0)first=p;
   last=end;
  }
  if(first<0)return;
  clip.Start=Math.Max(0,(int)(first/88.2)-8);
  int finish=(int)Math.Ceiling(last/88.2)+20;
  clip.End=finish>=LengthMs?0:finish;
 }
 public void PrepareImport(Clip clip,Settings settings){
  if(settings.TrimImports)TrimSilence(clip);
  clip.MatchLevel=settings.MatchImports;
  clip.Fade=settings.FadeImports;
 }
 // Match active speech to a common RMS target, limited by 1 dB of
 // peak headroom and a maximum boost of 12 dB. Do not lift silence.
 double LevelGain(int start,int end){
  double peak=0,power=0;
  int samples=0;
  for(int i=start;i<end;i+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(data,i)));
  if(peak<128)return 1;
  double gate=Math.Max(64*64,peak*peak/10000);
  for(int p=start;p<end;p+=BlockBytes){
   int stop=Math.Min(p+BlockBytes,end);
   double block=BlockPower(p,stop);
   if(block<gate)continue;
   power+=block*(stop-p);samples+=stop-p;
  }
  return samples==0?1:Math.Min(29200/peak,Math.Min(4,4125/Math.Sqrt(power/samples)));
 }
 public byte[] Render(Clip c,int volume,int master=100){
  int start=(int)(c.Start*44.1)*2,end=c.End==0?data.Length:Math.Min(data.Length,(int)(c.End*44.1)*2);
  if(end<=start)throw new Exception("End must be after start.");
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write(0x46464952);w.Write(36+end-start);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);
   w.Write((short)1);w.Write((short)1);w.Write(44100);w.Write(88200);w.Write((short)2);w.Write((short)16);
   w.Write(0x61746164);w.Write(end-start);
   double gain=volume*master/10000.0;
   if(c.MatchLevel && gain>0)gain*=LevelGain(start,end);
   int fade=c.Fade?Math.Min(132,(end-start)/4):0;
   if(gain==1 && fade==0)w.Write(data,start,end-start);
   else for(int i=start;i<end;i+=2){
    double scale=gain;
    int edge=Math.Min(i-start,end-2-i)/2;
    if(edge<fade)scale*=edge/(double)fade;
    w.Write((short)Math.Max(short.MinValue,Math.Min(short.MaxValue,BitConverter.ToInt16(data,i)*scale)));
   }
   return m.ToArray();
  }
 }
 static SoundPlayer player;
 public static Action Stopped;
 public static int Duration(byte[] rendered){return (int)Math.Ceiling((rendered.Length-44)/88.2);}
 public static void Stop(){lock(typeof(Wave)){
  if(player!=null){player.Stop();player.Dispose();player=null;}
  if(Stopped!=null)Stopped();
 }}
 public void Play(Clip c,int volume,int master=100){Play(Render(c,volume,master));}
 public static void Play(byte[] rendered){
  lock(typeof(Wave)){Stop();player=new SoundPlayer(new MemoryStream(rendered));player.Load();player.Play();}
 }
}
class Gesture {
 bool down,waiting,fired,second;
 long pressed,deadline;
 Settings cfg;
 Random random=new Random();
 public Action<int> Test=null;
 public Action TogglePad;
 public void Configure(Settings settings){Reset();cfg=settings;}
 public void Reset(){down=waiting=fired=second=false;}
 public int Delay{get{return waiting || (down&&!fired)?10:500;}}
 void Fire(int index){
  if(index==0 && cfg.SamplePad!=PadMode.Off){TogglePad();return;}
  if(Test!=null){Test(index);return;}
  try{
   var key=cfg.Keys[index];var clip=key.Pick(random);
   if(clip!=null)new Wave(clip).Play(clip,key.Volume,cfg.MasterVolume);
   else if(key.Mode==3 && File.Exists(key.Target))Process.Start(new ProcessStartInfo(key.Target){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(key.Target)});
   else return;
   File.WriteAllText(Settings.Dir+"status.txt","Triggered "+index+" "+DateTime.Now);
  }catch(Exception e){File.AppendAllText(Settings.Dir+"recovery.log",DateTime.Now+" "+e.Message+Environment.NewLine);}
 }
 public void Tick(long now){
  if(waiting && now>=deadline){waiting=false;Fire(0);}
  if(down&&!fired && now-pressed>=600 && cfg.Keys[2].Mode!=0){fired=true;Fire(2);}
 }
 public void Input(bool press,long now){
  Tick(now);if(press==down)return;
  down=press;
  if(press){
   pressed=now;second=waiting;waiting=false;fired=!cfg.Enabled;
   if(fired)return;
   if(cfg.SamplePad==PadMode.Instant){fired=true;Fire(0);return;}
   if(cfg.Keys[2].Mode==0 && (second || cfg.Keys[1].Mode==0)){fired=true;Fire(second?1:0);}
  }else if(!fired){
   if(second)Fire(1);
   else if(cfg.Keys[1].Mode!=0){waiting=true;deadline=now+300;}
   else Fire(0);
  }
 }
}
