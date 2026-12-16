using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

public enum PadMode { Off, Instant, Gestures }

public enum VoiceMode { Single, Shuffle, Cycle }
public enum PlayAction { Restart, Hold, Toggle, Loop, HoldLoop, Overlap }

public sealed class PadSlot {
 public PlayAction Action;
 public int Tint=-1;
 public string Artwork="";
 public int Volume=100;
 public VoiceMode Mode;
 public int SingleIndex;
 public List<Clip> Voices=new List<Clip>();

 // v1.1 stored one <Sound>. Read that format, but only write the
 // ordered collection so moving or removing a voice can't duplicate it.
 public Clip Sound {
  get{return Voices.Count==0?null:Voices[SingleIndex];}
  set{Voices.Clear();SingleIndex=0;if(value!=null)Voices.Add(value);}
 }
 public bool ShouldSerializeSound(){return false;}
 public void Normalize(){
  Voices.RemoveAll(c=>c==null);
  SingleIndex=Math.Max(0,Math.Min(SingleIndex,Voices.Count-1));
  Volume=Math.Min(100,Math.Max(0,Volume));
 }
 public PadSlot Copy(){
  return new PadSlot{Action=Action,Tint=Tint,Artwork=Artwork,Volume=Volume,Mode=Mode,SingleIndex=SingleIndex,Voices=Voices.Select(c=>c.Copy()).ToList()};
 }
 public void Add(IEnumerable<Clip> clips){
  int first=Voices.Count;
  Voices.AddRange(clips);
  if(Voices.Count>1 && Mode==VoiceMode.Single)Mode=VoiceMode.Cycle;
  if(Voices.Count>first)SingleIndex=first;
 }
 public void Move(int from,int to){
  var single=Sound;
  var clip=Voices[from];Voices.RemoveAt(from);Voices.Insert(to,clip);
  SingleIndex=Voices.IndexOf(single);
 }
 public void Remove(int index){
  Voices.RemoveAt(index);
  if(index<SingleIndex)SingleIndex--;
  Normalize();
 }
}

public sealed class PadSet {
 public string Name="My sounds";
 public string Artwork="";
 public PadSlot[] Pads=Enumerable.Range(0,PadKeys.Count).Select(i=>new PadSlot()).ToArray();

 public void Normalize(){
  if(Pads==null || Pads.Length!=PadKeys.Count)Array.Resize(ref Pads,PadKeys.Count);
  for(int i=0;i<Pads.Length;i++){
   if(Pads[i]==null)Pads[i]=new PadSlot();
   Pads[i].Normalize();
  }
 }
 public PadSet Copy(string name){
  return new PadSet{Name=name,Artwork=Artwork,Pads=Pads.Select(p=>p.Copy()).ToArray()};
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

// Random/cycle position is runtime state, never part of the saved layout.
sealed class PadAudio {
 public static readonly byte[] Empty=Wave.Beep();
 readonly byte[] beep;
 readonly PadSet set;
 readonly Lazy<byte[]>[][] sounds;
 readonly int[] last=Enumerable.Repeat(-1,PadKeys.Count).ToArray();
 readonly Random random=new Random();
 public PadAudio(PadSet set,Action<string> report,int master=100){
  this.set=set;
  beep=master==100?Empty:Wave.Beep(master);
  sounds=set.Pads.Select(slot=>slot.Voices.Select(clip=>new Lazy<byte[]>(()=>{
   try{return new Wave(clip).Render(clip,slot.Volume,master);}
   catch(Exception e){
    report("Cannot play "+clip.Title+": "+e.Message);
    return beep;
   }
  })).ToArray()).ToArray();
 }
 public int Last(int i){return last[i];}
 public bool IsFallback(byte[] buffer){return buffer==beep;}
 int Pick(int i){
  int count=sounds[i].Length;
  var slot=set.Pads[i];
  if(count<=1)return 0;
  if(slot.Mode==VoiceMode.Single)return slot.SingleIndex;
  if(slot.Mode==VoiceMode.Cycle)return (last[i]+1)%count;
  if(last[i]<0)return random.Next(count);
  int next=random.Next(count-1);
  return next>=last[i]?next+1:next;
 }
 public byte[] this[int i]{
  get{
   if(sounds[i].Length==0)return beep;
   last[i]=Pick(i);
   return sounds[i][last[i]].Value;
  }
 }
 public void Preload(Func<bool> stillCurrent){
  ThreadPool.QueueUserWorkItem(delegate{
   // Warm each active pad before extra variations. Accessing the cache
   // directly leaves the first cycle position unchanged.
   for(int pass=0;pass<2;pass++)for(int i=0;i<sounds.Length;i++){
    var slot=set.Pads[i];
    int first=slot.Mode==VoiceMode.Single?slot.SingleIndex:0;
    for(int j=0;j<sounds[i].Length;j++){
     if(!stillCurrent())return;
     if((pass==0)!=(j==first) || (pass==1 && slot.Mode==VoiceMode.Single))continue;
     var rendered=sounds[i][j].Value;
    }
   }
  });
 }
}
