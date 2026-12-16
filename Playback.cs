using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;
using NAudio.Wave;

// All rendered pads share the same 44.1 kHz mono format. The audio thread
// reads memory only. Keep the number of overlapping voices bounded.
sealed class PadMixer : IWaveProvider {
 sealed class Channel {
  public int Key,Position=44;
  public byte[] Samples;
  public PlayAction Mode;
  public bool Repeats {get{return Mode==PlayAction.Loop || Mode==PlayAction.HoldLoop;}}
 }
 readonly List<Channel> channels=new List<Channel>();
 readonly WaveFormat format=new WaveFormat(44100,16,1);
 int[] sums=new int[4096];
 public WaveFormat WaveFormat {get{return format;}}
 public bool Active(int id){lock(channels)return channels.Any(v=>v.Key==id);}
 public bool Idle {get{lock(channels)return channels.Count==0;}}
 public void Stop(){lock(channels)channels.Clear();}
 public void Release(int key){
  lock(channels)channels.RemoveAll(v=>v.Key==key && (v.Mode==PlayAction.Hold || v.Mode==PlayAction.HoldLoop));
 }
 public void Start(int key,PlayAction mode,byte[] samples){
  if(samples.Length<=44 || samples.Length%2!=0)throw new ArgumentException("Invalid PCM samples.");
  lock(channels){
   if(mode!=PlayAction.Overlap)channels.Clear();
   if(channels.Count>=16)channels.RemoveAt(0);
   channels.Add(new Channel{Key=key,Mode=mode,Samples=samples});
  }
 }
 public int Read(byte[] destination,int offset,int count){
  int frames=count/2;
  if(sums.Length<frames)sums=new int[frames];
  Array.Clear(sums,0,frames);
  lock(channels){
   for(int j=channels.Count-1;j>=0;j--){
    var ch=channels[j];var src=ch.Samples;
    for(int i=0;i<frames;i++){
     sums[i]+=(short)(src[ch.Position] | src[ch.Position+1]<<8);
     ch.Position+=2;
     if(ch.Position==src.Length){
      if(ch.Repeats)ch.Position=44;
      else{channels.RemoveAt(j);break;}
     }
    }
   }
  }
  for(int i=0;i<frames;i++){
   int v=Math.Min(32767,Math.Max(-32768,sums[i]));
   destination[offset++]=(byte)v;destination[offset++]=(byte)(v>>8);
  }
  return frames*2;
 }
}

sealed partial class PadLink {
 // One slot per pad for simultaneous progress. Negative durations mean loop.
 const int Tracks=PlayingOffset,Sequence=Tracks+PadKeys.Count*12,History=Sequence+4;
 public const int Capacity=32;
 const int SharedSize=History+Capacity*20;
 public void StartTrack(int bank,int pad,int duration,bool repeat){
  int at=Tracks+pad*12;
  view.Write(at,0);view.Write(at+4,bank);view.Write(at+8,Environment.TickCount);
  view.Write(at,repeat?-duration:duration);
 }
 public void ClearTrack(int pad){view.Write(Tracks+pad*12,0);}
 public int Progress(int bank,int pad,out int duration){
  int at=Tracks+pad*12;
  int len=view.ReadInt32(at);duration=Math.Abs(len);
  if(len==0 || view.ReadInt32(at+4)!=bank)return -1;
  int elapsed=unchecked(Environment.TickCount-view.ReadInt32(at+8));
  if(elapsed<0 || (len>0 && elapsed>=len))return -1;
  return elapsed%duration;
 }
 public int Latest {get{return view.ReadInt32(Sequence);}}
 public void RememberHit(int revision,int bank,int pad,int voice){
  int n=Latest+1,at=History+(n%Capacity)*20;
  view.Write(at,0);view.Write(at+4,revision);view.Write(at+8,bank);view.Write(at+12,pad);view.Write(at+16,voice);
  view.Write(at,n);view.Write(Sequence,n);
 }
 public bool TryReadHit(int n,out int bank,out int pad,out int voice){
  int at=History+(n%Capacity)*20;
  int check=view.ReadInt32(at);
  bank=view.ReadInt32(at+8);pad=view.ReadInt32(at+12);voice=view.ReadInt32(at+16);
  return check==n && view.ReadInt32(at)==n && view.ReadInt32(at+4)==Revision;
 }
}

sealed partial class PadListener {
 readonly PadMixer mixer=new PadMixer();
 WasapiOut output;
 int lastBusy;
 byte[] lastVoice;
 int lastPad,lastBank,lastIndex;
 void ReleaseOutput(){
  var old=output;output=null;
  if(old!=null){try{old.Dispose();}catch(Exception e){log(e.Message);}}
 }
 void MaintainOutput(){
  if(output==null)return;
  if(output.PlaybackState==PlaybackState.Stopped){StopVoices();ReleaseOutput();}
  else if(!mixer.Idle)lastBusy=Environment.TickCount;
  else if(unchecked(Environment.TickCount-lastBusy)>2000)ReleaseOutput();
 }
 public void StopVoices(){
  mixer.Stop();link.EndPlayback();
 }
 void Dispatch(PadCommand command){
  int key=command.Key;
  if(command.Up){
   mixer.Release(key);
   if(!mixer.Active(key))link.ClearTrack(key);
   return;
  }
  if(command.Shortcut){Shortcut(key);return;}
  int bank=settings.SelectedSet;
  int voice;
  PlayAction mode;
  byte[] rendered;
  if(command.Replay){
   if(lastVoice==null)return;
   rendered=lastVoice;key=lastPad;bank=lastBank;voice=lastIndex;mode=PlayAction.Restart;
  }else{
   mode=settings.Bank.Pads[key].Action;
   if((mode==PlayAction.Toggle || mode==PlayAction.Loop) && mixer.Active(key)){
    StopVoices();link.StopPreview();return;
   }
   rendered=audio[key];voice=audio.Last(key);
   if(voice<0 || audio.IsFallback(rendered)){mode=PlayAction.Restart;voice=-1;}
  }
  if(mode!=PlayAction.Overlap){Wave.Stop();StopVoices();}
  if(play==null){
   MaintainOutput();
   if(output==null){
    try{
     output=new WasapiOut(AudioClientShareMode.Shared,true,35);
     output.Init(mixer);output.Play();
    }catch{ReleaseOutput();throw;}
   }
   lastBusy=Environment.TickCount;
  }else play(rendered);
  mixer.Start(key,mode,rendered);
  if(bank==settings.SelectedSet)link.Flash(key);
  link.StartTrack(bank,key,Wave.Duration(rendered),mode==PlayAction.Loop || mode==PlayAction.HoldLoop);
  if(voice>=0){
   lastVoice=rendered;lastPad=key;lastBank=bank;lastIndex=voice;
   link.RememberHit(revision,bank,key,voice);
  }
 }
}
