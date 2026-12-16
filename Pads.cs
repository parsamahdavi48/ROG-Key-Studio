using System;
using System.Linq;
using System.Threading;

public enum PadMode { Off, Instant, Gestures }

public sealed class PadSlot {
 public Clip Sound;
 public int Volume=100;

 public PadSlot Copy(){
  var c=Sound;
  return new PadSlot {Volume=Volume,Sound=c==null?null:new Clip{
   FileName=c.FileName,Title=c.Title,Start=c.Start,End=c.End
  }};
 }
}

public sealed class PadSet {
 public string Name="My sounds";
 public PadSlot[] Pads=Enumerable.Range(0,PadKeys.Count).Select(i=>new PadSlot()).ToArray();

 public void Normalize(){
  if(Pads==null || Pads.Length!=PadKeys.Count)Array.Resize(ref Pads,PadKeys.Count);
  for(int i=0;i<Pads.Length;i++){
   if(Pads[i]==null)Pads[i]=new PadSlot();
   Pads[i].Volume=Math.Min(100,Math.Max(0,Pads[i].Volume));
  }
 }
 public PadSet Copy(string name){
  return new PadSet{Name=name,Pads=Pads.Select(p=>p.Copy()).ToArray()};
 }
 public void Swap(int from,int to){
  var tmp=Pads[from];Pads[from]=Pads[to];Pads[to]=tmp;
 }
}

// Slots 0..9 are digits. Keep these IDs stable in settings.xml.
static class PadKeys {
 public const int Count=16;
 public static readonly string[] Labels={"0","1","2","3","4","5","6","7","8","9",".","/","*","-","+","Enter"};
 public static int FromScan(int scan,bool extended){
  if(extended)return scan==0x35?11:scan==0x1c?15:-1;
  switch(scan){
   case 0x52:return 0;
   case 0x4f:case 0x50:case 0x51:return scan-0x4e;
   case 0x4b:case 0x4c:case 0x4d:return scan-0x47;
   case 0x47:case 0x48:case 0x49:return scan-0x40;
   case 0x53:return 10;
   case 0x37:return 12;
   case 0x4a:return 13;
   case 0x4e:return 14;
   default:return -1;
  }
 }
}

// One trigger per physical down/up cycle. Never swallow the release of
// a press that was passed through before the pad became active.
sealed class PadInput {
 public bool Active;
 public int Held {get;private set;}
 public void Reset(){Active=false;Held=0;}
 public bool Handle(int index,bool up,out bool hit){
  hit=false;
  if(index<0 || index>=PadKeys.Count)return false;
  int bit=1<<index;
  if((Held&bit)!=0){
   if(up)Held&=~bit;
   return true;
  }
  if(!Active || up)return false;
  Held|=bit;hit=true;return true;
 }
}

sealed class PadAudio {
 public static readonly byte[] Empty=Wave.Beep();
 readonly Lazy<byte[]>[] sounds;
 public PadAudio(PadSet set,Action<string> report){
  sounds=set.Pads.Select(slot=>new Lazy<byte[]>(()=>{
   var clip=slot.Sound;
   if(clip==null)return Empty;
   try{return new Wave(clip).Render(clip,slot.Volume);}
   catch(Exception e){
    report("Cannot play "+clip.Title+": "+e.Message);
    return Empty;
   }
  })).ToArray();
 }
 public byte[] this[int i]{get{return sounds[i].Value;}}
 public void Preload(Func<bool> stillCurrent){
  ThreadPool.QueueUserWorkItem(delegate{
   for(int i=0;i<sounds.Length && stillCurrent();i++){
    var sound=sounds[i].Value;
   }
  });
 }
}
