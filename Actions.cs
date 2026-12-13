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
public class Settings {
 public bool Enabled=true;
 public BindingKey[] Keys={new BindingKey(),new BindingKey(),new BindingKey()};
 public static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
 static string path=Dir+"settings.xml";
 static XmlSerializer xml=new XmlSerializer(typeof(Settings));
 public static Settings Load(){
  if(File.Exists(path))using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))return (Settings)xml.Deserialize(f);
  var s=new Settings();
  s.Keys[0].Mode=1;s.Keys[0].Single=new Clip{FileName="chime.wav",Title="Two-note chime"};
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
 public byte[] Render(Clip c,int volume){
  int start=(int)(c.Start*44.1)*2,end=c.End==0?data.Length:Math.Min(data.Length,(int)(c.End*44.1)*2);
  if(end<=start)throw new Exception("End must be after start.");
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write(0x46464952);w.Write(36+end-start);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);
   w.Write((short)1);w.Write((short)1);w.Write(44100);w.Write(88200);w.Write((short)2);w.Write((short)16);
   w.Write(0x61746164);w.Write(end-start);
   if(volume==100)w.Write(data,start,end-start);
   else for(int i=start;i<end;i+=2)w.Write((short)(BitConverter.ToInt16(data,i)*volume/100));
   return m.ToArray();
  }
 }
 static SoundPlayer player;
 public static void Stop(){lock(typeof(Wave))if(player!=null){player.Stop();player.Dispose();player=null;}}
 public void Play(Clip c,int volume){
  lock(typeof(Wave)){Stop();player=new SoundPlayer(new MemoryStream(Render(c,volume)));player.Load();player.Play();}
 }
}
class Gesture {
 bool down,waiting,fired,second;
 long pressed,deadline;
 Settings cfg;
 Random random=new Random();
 public Action<int> Test=null;
 public void Reset(){down=waiting=fired=second=false;}
 public int Delay{get{return waiting || (down&&!fired)?10:500;}}
 void Fire(int index){
  if(Test!=null){Test(index);return;}
  try{
   var key=cfg.Keys[index];var clip=key.Pick(random);
   if(clip!=null)new Wave(clip).Play(clip,key.Volume);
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
   cfg=Settings.Load();pressed=now;second=waiting;waiting=false;fired=!cfg.Enabled;
   if(fired)return;
   if(cfg.Keys[2].Mode==0 && (second || cfg.Keys[1].Mode==0)){fired=true;Fire(second?1:0);}
  }else if(!fired){
   if(second)Fire(1);
   else if(cfg.Keys[1].Mode!=0){waiting=true;deadline=now+300;}
   else Fire(0);
  }
 }
}
