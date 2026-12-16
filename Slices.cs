using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

sealed class Slice {
 public int Start,End;
 public bool Keep=true;
 public string Name="";
 public override string ToString(){
  return (Keep?"✓   ":"–   ")+Start.ToString("000000")+"   →   "+End.ToString("000000")+" ms    "+Name;
 }
}

static class Slicer {
 // Classify short windows by their RMS level relative to this recording.
 // Keep a little room around each phrase for consonants and breaths.
 public static List<Slice> Detect(Wave audio,int db,int pause){
  const int bytes=882;
  var power=new double[(audio.data.Length+bytes-1)/bytes];
  double peak=0;
  for(int i=0;i<power.Length;i++){
   int first=i*bytes,last=Math.Min(first+bytes,audio.data.Length);
   double sum=0;
   for(int j=first;j+1<last;j+=2){double v=BitConverter.ToInt16(audio.data,j);sum+=v*v;}
   power[i]=sum*2/(last-first);peak=Math.Max(peak,power[i]);
  }
  double threshold=Math.Max(32*32,peak*Math.Pow(10,db/10.0));
  int start=-1,end=0;
  var result=new List<Slice>();
  for(int i=0;i<=power.Length;i++){
   bool active=i<power.Length && power[i]>=threshold;
   if(active){
    if(start<0)start=i*10;
    end=(i+1)*10;
   }
   if(start>=0 && (i==power.Length || (i+1)*10-end>=pause)){
    if(end-start>=40)result.Add(new Slice{Start=Math.Max(0,start-20),End=Math.Min(audio.LengthMs,end+Math.Min(80,pause/2))});
    start=-1;
   }
  }
  if(result.Count==0)result.Add(new Slice{End=audio.LengthMs});
  return result;
 }
 public static bool Split(List<Slice> parts,int i,int at){
  if(i<0 || i>=parts.Count || at<=parts[i].Start || at>=parts[i].End)return false;
  var original=parts[i];
  parts.Insert(i+1,new Slice{Start=at,End=original.End,Keep=original.Keep});
  original.End=at;return true;
 }
 public static void Merge(List<Slice> parts,int i){
  if(i<0 || i+1>=parts.Count)return;
  parts[i].End=parts[i+1].End;parts.RemoveAt(i+1);
 }
 public static Clip MakeClip(Clip source,Slice slice,int n){
  var clip=source.Copy();clip.Start=slice.Start;clip.End=slice.End;
  clip.Title=String.IsNullOrWhiteSpace(slice.Name)?source.Title+" "+n.ToString("00"):slice.Name.Trim();
  return clip;
 }
}

partial class Studio {
 void SliceCommand(){
  Catalog.Scan(s);
  var sounds=s.Library.OrderBy(x=>x.Audio.Title,StringComparer.CurrentCultureIgnoreCase).ToArray();
  if(sounds.Length==0){MessageBox.Show(this,"Import a sound in Sound library or record a take first.","Slice audio");return;}
  var chosen=libraryOpen && PickedSound!=null?PickedSound.Audio:IsPad?Slot.Sound:current;
  int pick=chosen==null?0:Array.FindIndex(sounds,x=>x.Audio.FileName==chosen.FileName);
  using(var dlg=EditorDialog("Slice a recording",538,205)){
   L(dlg,"Source recording",18,15,498,28,11,white,true);
   var select=Choice(dlg,"Library recording",sounds.Select(x=>x.Audio.Title).ToArray(),pick,18,53,500);
   L(dlg,"The slicer uses the full recording. Existing pad trims stay intact.",18,94,500,42,10,dim);
   ConfirmButtons(dlg);
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   var source=sounds[select.SelectedIndex].Audio.Copy();
   RunFileJob("Reading waveform…","Slice recording",()=>{
    if(new FileInfo(Path.Combine(Settings.Dir,source.FileName)).Length>128*1024*1024)throw new Exception("Choose a recording smaller than 128 MB.");
    return new Wave(source);
   },audio=>EditSlices(source,audio));
  }
 }
 void EditSlices(Clip source,Wave audio){
  StopSound();
  try{
   using(var dlg=EditorDialog("Slice audio  ·  "+source.Title,844,570)){
    L(dlg,"Pause (ms)",18,17,89,30,10,dim,true);
    var gap=Number(dlg,"Minimum pause",380,100,5000,110,18,91);gap.Increment=50;
    L(dlg,"Threshold (dB)",224,17,124,30,10,dim,true);
    var db=Number(dlg,"Silence threshold",-34,-70,-6,349,18,77);
    var graph=Add(dlg,new PictureBox{BackColor=rail,Cursor=Cursors.Cross,AccessibleName="Slice boundaries"},20,69,804,137);
    L(dlg,"Double-click to split. Drag an edge to adjust. A lower threshold keeps quieter speech.",20,209,804,31,10,dim);
    var list=Add(dlg,new ListBox{IntegralHeight=false,Font=F(10),BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,AccessibleName="Detected clips"},20,250,386,245);
    L(dlg,"Clip name",424,244,390,25,10,dim,true);
    var name=Add(dlg,new TextBox{BackColor=tile,ForeColor=white,Font=F(10),MaxLength=120,AccessibleName="Slice name"},424,273,400,29);
    L(dlg,"In (ms)",424,313,72,30,10,dim,true);
    L(dlg,"Out (ms)",619,313,83,30,10,dim,true);
    var begin=Number(dlg,"Start in milliseconds",0,0,audio.LengthMs,496,313,112);
    var end=Number(dlg,"End in milliseconds",audio.LengthMs,0,audio.LengthMs,711,313,113);
    var keep=Option(dlg,"Keep this clip",424,357,186);
    var summary=L(dlg,"",20,514,476,35,10,dim,true);
    List<Slice> parts=null;
    var peaks=new int[graph.Width];int peak=1;
    for(int j=0;j<audio.data.Length-1;j+=2){
     int pixel=(int)((long)j*peaks.Length/audio.data.Length);
     int sample=Math.Abs((int)BitConverter.ToInt16(audio.data,j));
     peaks[pixel]=Math.Max(sample,peaks[pixel]);peak=Math.Max(sample,peak);
    }
    Func<int,int> xFor=ms=>(int)((long)ms*graph.Width/audio.LengthMs);
    Func<int,int> msFor=x=>(int)((long)Math.Max(0,Math.Min(graph.Width,x))*audio.LengthMs/graph.Width);
    bool sync=false;
    Action refresh=()=>{
     int count=parts.Count(p=>p.Keep);
     summary.Text=count+" of "+parts.Count+" clips selected    ·    "+(s.Bank.Pads.Any(p=>p.Voices.Count>0)?"Creates a new set":"Fills this empty set");
     graph.Invalidate();
    };
    Action load=()=>{
     int i=list.SelectedIndex;if(sync || i<0)return;
     sync=true;
     var p=parts[i];
     name.Text=p.Name;keep.Checked=p.Keep;
     begin.Minimum=0;begin.Maximum=audio.LengthMs;end.Minimum=0;end.Maximum=audio.LengthMs;
     begin.Value=p.Start;end.Value=p.End;
     begin.Minimum=i==0?0:parts[i-1].End;begin.Maximum=p.End-1;
     end.Minimum=p.Start+1;end.Maximum=i==parts.Count-1?audio.LengthMs:parts[i+1].Start;
     sync=false;refresh();
    };
    Action<int> fill=pick=>{
     sync=true;list.BeginUpdate();list.Items.Clear();list.Items.AddRange(parts.ToArray());
     list.SelectedIndex=Math.Min(pick,parts.Count-1);list.EndUpdate();sync=false;load();
    };
    Action detect=()=>{parts=Slicer.Detect(audio,(int)db.Value,(int)gap.Value);fill(0);};
    B(dlg,"Detect pauses",448,14,162,37,()=>{
     if(MessageBox.Show(dlg,"Replace the current cuts and clip names?","Detect pauses",MessageBoxButtons.YesNo)==DialogResult.Yes)detect();
    });
    B(dlg,"One full clip",622,14,202,37,()=>{parts=new List<Slice>{new Slice{End=audio.LengthMs}};fill(0);});
    EventHandler update=(o,e)=>{
     int i=list.SelectedIndex;if(sync || i<0)return;
     sync=true;var p=parts[i];p.Name=name.Text;p.Keep=keep.Checked;
     p.Start=(int)begin.Value;p.End=(int)end.Value;
     begin.Maximum=p.End-1;end.Minimum=p.Start+1;
     list.Items[i]=p;list.SelectedIndex=i;sync=false;refresh();
    };
    list.SelectedIndexChanged+=(o,e)=>load();
    name.TextChanged+=update;keep.CheckedChanged+=update;begin.ValueChanged+=update;end.ValueChanged+=update;
    graph.Paint+=(o,e)=>{
     if(parts==null)return;
     var g=e.Graphics;int h=graph.Height;
     for(int i=0;i<parts.Count;i++){
      var p=parts[i];int left=xFor(p.Start),right=xFor(p.End);
      using(var fillColor=new SolidBrush(i==list.SelectedIndex?highlight:p.Keep?tile:rail))
       g.FillRectangle(fillColor,left,0,Math.Max(1,right-left),h);
      using(var pen=new Pen(i==list.SelectedIndex?red:dim,i==list.SelectedIndex?2:1)){
       g.DrawLine(pen,left,0,left,h);g.DrawLine(pen,right-1,0,right-1,h);
      }
     }
     using(var line=new Pen(dim))for(int x=0;x<peaks.Length;x+=2){
      int height=(h/2-6)*peaks[x]/peak;g.DrawLine(line,x,h/2-height,x,h/2+height);
     }
    };
    int edge=0;
    graph.MouseDown+=(o,e)=>{
     int at=msFor(e.X);edge=0;
     int i=parts.FindIndex(p=>p.Start<=at && at<=p.End);
     if(i<0)i=list.SelectedIndex;
     if(i<0)return;
     list.SelectedIndex=i;
     if(Math.Abs(xFor(parts[i].Start)-e.X)<7)edge=-1;
     else if(Math.Abs(xFor(parts[i].End)-e.X)<7)edge=1;
    };
    graph.MouseMove+=(o,e)=>{
     if(e.Button!=MouseButtons.Left || edge==0)return;
     var control=edge<0?begin:end;
     control.Value=Math.Max(control.Minimum,Math.Min(control.Maximum,msFor(e.X)));
    };
    graph.MouseDoubleClick+=(o,e)=>{
     int i=list.SelectedIndex;edge=0;
     if(Slicer.Split(parts,i,msFor(e.X)))fill(i+1);
    };
    B(dlg,"Merge with next",619,352,205,34,()=>{int i=list.SelectedIndex;Slicer.Merge(parts,i);fill(i);});
    Action preview=()=>{
     int i=list.SelectedIndex;if(i<0)return;
     pads.Stop.Set();audio.Play(Slicer.MakeClip(source,parts[i],i+1),100,s.MasterVolume);
    };
    list.DoubleClick+=(o,e)=>Safe(preview);
    B(dlg,"Preview",424,400,193,39,preview);
    B(dlg,"Stop",629,400,195,39,StopSound);
    L(dlg,"Unchecked clips are skipped. The original file stays in your library.",424,446,400,54,10,dim);
    dlg.CancelButton=B(dlg,"Cancel",523,513,116,38,()=>dlg.DialogResult=DialogResult.Cancel);
    Primary(B(dlg,"Fill pads",650,513,174,38,()=>{
     if(!parts.Any(p=>p.Keep))throw new Exception("Select at least one clip.");
     dlg.DialogResult=DialogResult.OK;
    }));
    detect();
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    var clips=parts.Where(p=>p.Keep).Select((p,i)=>Slicer.MakeClip(source,p,i+1)).ToList();
    Catalog.Fill(s,clips,source.Title);index=3;libraryOpen=false;padIndex=7;voiceIndex=0;Change();Draw();
   }
  }finally{Wave.Stop();}
 }
}
