using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
partial class Studio:Form {
 Color bg=C(19,20,25),rail=C(26,27,34),tile=C(38,40,49),red=C(245,55,78),white=C(245,245,249),dim=C(170,175,192);
 static Color C(int r,int g,int b){return Color.FromArgb(r,g,b);}
 Settings s=Settings.Load();
 BindingKey key{get{return s.Keys[index];}}
 int index=0,selected=0;
 string[] names={"Single press","Double press","Long press"},modes={"Off","Sound","Shuffle","Launch"};
 Button[] tabs=new Button[4],kind=new Button[4];
 Button enabled,start;
 bool active;
 Label state,note,title,tip;
 Panel body;
 NotifyIcon tray;
 System.Windows.Forms.Timer poll;
 EventWaitHandle request;
 static readonly string shortcutName=Path.GetFileName(Application.ExecutablePath).Equals("RogKeyChime.exe",StringComparison.OrdinalIgnoreCase)?"ROG Key Chime.lnk":"ROG Key Studio.lnk";
 string startup=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),shortcutName);
 string parked=Settings.Dir+shortcutName;
 bool dirty=false,exiting=false;
 Wave wave;
 Clip current;
 Font F(float n,bool bold=false){return new Font("Segoe UI",n,bold?FontStyle.Bold:FontStyle.Regular);}
 T Add<T>(Control p,T v,int x,int y,int w,int h) where T:Control{
  v.SetBounds(x,y,w,h);p.Controls.Add(v);return v;
 }
 Label L(Control p,string t,int x,int y,int w,int h,float size,Color color,bool bold=false){
  return Add(p,new Label{Text=t,Font=F(size,bold),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false},x,y,w,h);
 }
 Button B(Control p,string t,int x,int y,int w,int h,Action act){
  var b=Add(p,new Button{Text=t,Font=F(10,true),ForeColor=white,BackColor=tile,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseMnemonic=false},x,y,w,h);
  b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>Safe(act);return b;
 }
 void Safe(Action a){try{a();}catch(Exception e){MessageBox.Show(this,e.GetBaseException().Message,"ROG Key Studio",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
 Icon Logo(){
  using(var stream=typeof(Studio).Assembly.GetManifestResourceStream("Studio.ico"))
   return new Icon(stream,32,32);
 }
 public Studio(EventWaitHandle ev,PadLink link){
  pads=link;
  active=s.Enabled;request=ev;Text="ROG Key Studio";Icon=Logo();BackColor=bg;ForeColor=white;Font=F(10);
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(1048,646);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  var side=Add(this,new Panel{BackColor=rail},0,0,232,646);
  Add(side,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},17,24,37,37);
  L(side,"ROG KEY",62,18,164,31,16,white,true);L(side,"S T U D I O",64,48,150,18,8,red,true);
  state=L(side,"Connecting…",22,79,200,27,10,dim);
  L(side,"GESTURES",22,117,190,22,9,dim,true);
  L(side,"SOUNDBOARD",22,352,190,22,9,dim,true);
  for(int i=0;i<4;i++){
   int j=i;tabs[i]=B(side,"",12,i==3?383:146+i*65,208,59,()=>{index=j;selected=0;Draw();});
   tabs[i].TextAlign=ContentAlignment.MiddleLeft;tabs[i].Padding=new Padding(10,0,0,0);
  }
  L(side,"PREFERENCES",22,470,190,24,9,dim,true);
  enabled=B(side,"",14,503,204,40,()=>{s.Enabled=!s.Enabled;Change();});
  start=B(side,"",14,552,204,40,ToggleStart);
  L(side,"ROG   /   KEY STUDIO",22,606,200,26,9,dim);
  title=L(this,"",262,14,475,45,22,white,true);tip=L(this,"",264,60,752,26,10,dim);
  liveLabel=L(this,"",714,20,302,36,10,dim,true);liveLabel.TextAlign=ContentAlignment.MiddleRight;
  for(int i=0;i<4;i++){int j=i;kind[i]=B(this,modes[i],264+i*190,98,182,39,()=>{
   if(IsPad)s.SamplePad=(PadMode)j;else key.Mode=j;
   selected=0;Change();Draw();
  });}
  body=Add(this,new Panel(),264,158,752,404);
  Add(this,new Panel{BackColor=tile},264,566,752,1);
  note=L(this,"",264,582,495,44,9,dim);
  B(this,"Revert",778,584,92,40,()=>{s=Settings.Load();dirty=false;selected=0;Draw();});
  B(this,"Apply",882,584,134,40,Apply).BackColor=C(204,27,54);
  var menu=new ContextMenuStrip();
  menu.Items.Add("Open ROG Key Studio",null,(o,e)=>Open());
  AddPadMenu(menu);
  menu.Items.Add("Stop sound",null,(o,e)=>StopSound());
  menu.Items.Add("Exit",null,(o,e)=>{if(Confirm()){exiting=true;tray.Visible=false;Application.Exit();}});
  tray=new NotifyIcon{Icon=Icon,Text=Text,Visible=true,ContextMenuStrip=menu};
  tray.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left)Open();};
  RefreshLive(s);
  poll=new System.Windows.Forms.Timer{Interval=150};poll.Tick+=(o,e)=>{if(request.WaitOne(0))Open();PollPads();};poll.Start();
  FormClosing+=(o,e)=>{if(!exiting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Wave.Stop();Hide();}};
  Draw();Status();
  SystemEvents.PowerModeChanged+=PowerChanged;
 }
 void PowerChanged(object sender,PowerModeChangedEventArgs e){
  if(e.Mode==PowerModes.Suspend || e.Mode==PowerModes.Resume){
   Wave.Stop();pads.Normal.Set();
  }
 }
 void StopSound(){Wave.Stop();pads.Stop.Set();}
 void Status(){
  try{
   string t=File.ReadAllText(Settings.Dir+"status.txt");
   bool online=t.Contains("Connected")||t.Contains("Triggered");

   state.Text=!active?"●   Paused":online?"●   Connected":"●   Reconnecting";
   state.ForeColor=active&&online?C(101,220,177):dim;
  }catch{}
 }
 public void Open(){Show();WindowState=FormWindowState.Normal;Activate();BringToFront();Status();}
 protected override void Dispose(bool disposing){
  if(disposing && tray!=null){
   SystemEvents.PowerModeChanged-=PowerChanged;
   tray.ContextMenuStrip.Dispose();tray.Dispose();padIcon.Dispose();poll.Dispose();Wave.Stop();tray=null;
  }
  base.Dispose(disposing);
 }
 bool Confirm(){return !dirty || MessageBox.Show(this,"Discard unapplied changes and exit?","ROG Key Studio",MessageBoxButtons.YesNo)==DialogResult.Yes;}
 void ToggleStart(){
  if(File.Exists(startup))File.Move(startup,parked);
  else if(File.Exists(parked))File.Move(parked,startup);
  else {
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic shortcut=shell.CreateShortcut(startup);
   shortcut.TargetPath=Application.ExecutablePath;
   shortcut.WorkingDirectory=Settings.Dir;
   shortcut.Save();
  }
  RefreshLabels();note.Text="Sign-in preference saved."+(dirty?"  Other edits pending.":"");
 }
 void RefreshLabels(){
  for(int i=0;i<3;i++){
   var a=s.Keys[i];
   string desc=a.Mode==1?(a.Single==null?"Choose sound":a.Single.Title):a.Mode==2?"Shuffle  /  "+a.Items.Count+" clips":a.Mode==3?Path.GetFileNameWithoutExtension(a.Target):"Off";
   if(desc.Length>21)desc=desc.Substring(0,20)+"…";
   if(i==0 && s.SamplePad!=PadMode.Off)desc="Toggle Sample Pad";
   else if(s.SamplePad==PadMode.Instant)desc="Paused";
   tabs[i].Text=names[i]+"\n"+desc;
  }
  tabs[3].Text="Sample Pad\n"+PadModes[(int)s.SamplePad];
  for(int i=0;i<4;i++){
   tabs[i].BackColor=index==i?C(68,32,45):rail;tabs[i].ForeColor=index==i?white:dim;
   tabs[i].FlatAppearance.BorderSize=index==i?1:0;tabs[i].FlatAppearance.BorderColor=red;
  }
  enabled.Text="ROG key                  "+(s.Enabled?"ON":"OFF");enabled.ForeColor=s.Enabled?white:dim;
  start.Text="Start at sign-in       "+(File.Exists(startup)?"ON":"OFF");
  note.Text=dirty?"Unapplied changes":"Settings saved   ·   Close to keep running in tray";
  tip.Text=index==2?"Hold for 600 ms to trigger this action.":index==1?"Press twice within 300 ms. Single presses wait for the second tap.":s.Keys[1].Mode!=0?"Single presses wait 300 ms for a possible double press.":s.Keys[2].Mode!=0?"Plays on release so a long press can be detected.":"Triggers immediately when you press the key.";
  if(IsPad)tip.Text=PadTip();
  else if(s.SamplePad==PadMode.Instant || (index==0 && s.SamplePad==PadMode.Gestures))
   tip.Text="This action is saved. Turn off Sample Pad to use it with the ROG key.";
 }
 void Change(){dirty=true;RefreshLabels();}
 void Apply(){
  for(int i=0;i<3;i++){
   var a=s.Keys[i];
   if((a.Mode==1&&a.Single==null)||(a.Mode==2&&a.Items.Count==0)||(a.Mode==3&&!File.Exists(a.Target)))throw new Exception("Choose a file or turn off "+names[i].ToLower()+".");
  }
  s.Save();active=s.Enabled;dirty=false;RefreshLive(s);pads.Reload.Set();RefreshLabels();Status();
  if(!s.Enabled)StopSound();
 }
 void Draw(){
  Wave.Stop();while(body.Controls.Count>0)body.Controls[0].Dispose();
  title.Text=IsPad?"Sample Pad":names[index];RefreshLabels();
  int choice=IsPad?(int)s.SamplePad:key.Mode;
  for(int i=0;i<4;i++){
   kind[i].Visible=!IsPad || i<3;
   if(IsPad && i==3)continue;
   kind[i].Text=IsPad?PadModes[i]:modes[i];
   int step=IsPad?254:190;
   kind[i].SetBounds(264+i*step,98,step-(IsPad?10:8),39);
   kind[i].BackColor=choice==i?C(204,27,54):tile;kind[i].ForeColor=choice==i?white:dim;
  }
  if(IsPad){DrawPads();return;}
  if(key.Mode==0){
   L(body,"No action assigned",0,76,570,40,18,white,true);
   L(body,"Choose Sound, Shuffle or Launch above to assign this gesture.",0,122,580,35,11,dim);return;
  }
  if(key.Mode==3){
   L(body,"APPLICATION OR WINDOWS SHORTCUT",0,18,560,24,9,dim,true);
   Add(body,new TextBox{Text=key.Target,ReadOnly=true,BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,Multiline=true},0,55,580,68);
   B(body,"Browse…",0,141,143,40,()=>{using(var d=new OpenFileDialog{Filter="Apps and shortcuts|*.exe;*.lnk;*.url",DereferenceLinks=false})if(d.ShowDialog(this)==DialogResult.OK){key.Target=d.FileName;Change();Draw();}});
   L(body,"The selected app or shortcut opens when you use this gesture.",0,202,580,35,10,dim);return;
  }
  bool shuffle=key.Mode==2;
  L(body,shuffle?"RANDOM PLAYLIST":"SOUND FILE",0,0,228,24,9,dim,true);
  var list=Add(body,new ListBox{BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,Font=F(11),IntegralHeight=false,HorizontalScrollbar=true},0,31,591,74);
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=23;
  list.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   bool highlight=(e.State&DrawItemState.Selected)!=0;
   using(var paint=new SolidBrush(highlight?C(75,36,49):tile))e.Graphics.FillRectangle(paint,e.Bounds);
   var area=e.Bounds;area.X+=8;area.Width-=12;
   TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,area,white,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  };
  if(shuffle)list.Items.AddRange(key.Items.ToArray());else if(key.Single!=null)list.Items.Add(key.Single);
  B(body,shuffle?"+ Add files":"Choose file",603,31,149,34,Import);
  if(shuffle)B(body,"Remove",603,71,149,34,()=>{if(list.SelectedIndex>=0){key.Items.RemoveAt(list.SelectedIndex);Change();Draw();}});
  else B(body,"Restore FAH",603,71,149,34,()=>{key.Single=Settings.DefaultClip();Change();Draw();});
  if(list.Items.Count==0){L(body,"Add audio to start editing. You can select multiple files for Shuffle.",0,130,580,42,10,dim);return;}
  selected=Math.Min(list.Items.Count-1,Math.Max(0,selected));list.SelectedIndex=selected;
  list.SelectedIndexChanged+=(o,e)=>{if(list.SelectedIndex>=0 && !list.IsDisposed && list.SelectedIndex!=selected){selected=list.SelectedIndex;BeginInvoke(new Action(Draw));}};
  current=(Clip)list.SelectedItem;
  try{wave=new Wave(current);}catch{L(body,"Audio unavailable. Choose another file.",0,125,560,40,11,red);return;}
  Editor(body,false);
 }


 int Volume{
  get{return IsPad?Slot.Volume:key.Volume;}
  set{if(IsPad)Slot.Volume=value;else key.Volume=value;}
 }
 void Preview(){
  pads.Stop.Set();
  if(current==null)Wave.Play(PadAudio.Empty);
  else if(wave!=null)wave.Play(current,Volume);
 }
 void Editor(Control host,bool compact){
  int w=host.Width,top=compact?93:129,h=compact?68:116;
  var graph=Add(host,new PictureBox{BackColor=rail,Cursor=Cursors.Cross},0,top,w,h);
  int len=wave.LengthMs;
  int[] peaks=new int[w/2];int peak=1;
  for(int i=0;i<wave.data.Length-1;i+=2){
   int x=(int)((long)i*peaks.Length/wave.data.Length);int v=Math.Abs((int)BitConverter.ToInt16(wave.data,i));
   peaks[x]=Math.Max(peaks[x],v);peak=Math.Max(peak,v);
  }
  graph.Paint+=(o,e)=>{
   int left=(int)((long)current.Start*w/len),right=current.End==0?w:(int)((long)current.End*w/len);
   using(var fill=new SolidBrush(C(55,29,41)))using(var on=new Pen(red))using(var off=new Pen(dim)){
    e.Graphics.FillRectangle(fill,left,0,right-left,h);
    for(int x=0;x<peaks.Length*2;x+=2){
     int height=1+peaks[x/2]*(h/2-6)/peak;
     e.Graphics.DrawLine(x>=left&&x<right?on:off,x,h/2-height,x,h/2+height);
    }
    e.Graphics.DrawLine(on,left,0,left,h);e.Graphics.DrawLine(on,right-1,0,right-1,h);
   }
  };
  int y=top+h+11,second=compact?123:205;
  L(host,compact?"In":"Start (s)",0,y,compact?28:65,29,10,dim);
  L(host,compact?"Out":"End (s)",second,y,compact?35:65,29,10,dim);
  Func<int,int,NumericUpDown> num=(x,value)=>Add(host,new NumericUpDown{DecimalPlaces=3,Increment=0.01m,Maximum=len/1000m,Value=value/1000m,BackColor=tile,ForeColor=white,Font=F(10),BorderStyle=BorderStyle.FixedSingle},x,y+3,compact?86:110,30);
  var a=num(compact?28:69,current.Start);
  var b=num(second+(compact?35:65),current.End==0?len:current.End);
  a.Maximum=b.Value-0.001m;b.Minimum=a.Value+0.001m;
  EventHandler update=(o,e)=>{
   a.Maximum=b.Value-0.001m;b.Minimum=a.Value+0.001m;
   current.Start=(int)(a.Value*1000);current.End=b.Value==len/1000m?0:(int)(b.Value*1000);
   graph.Invalidate();Change();
  };
  a.ValueChanged+=update;b.ValueChanged+=update;
  bool leftEdge=false;
  MouseEventHandler drag=(o,e)=>{
   if(e.Button!=MouseButtons.Left)return;
   decimal val=Math.Round(Math.Max(0,Math.Min(w,e.X))*(decimal)len/(w*1000m),3);
   if(leftEdge)a.Value=Math.Min(val,a.Maximum);else b.Value=Math.Max(val,b.Minimum);
  };
  graph.MouseDown+=(o,e)=>{leftEdge=e.X*(decimal)len/(w*1000m)<=(a.Value+b.Value)/2;drag(o,e);};graph.MouseMove+=drag;
  int reset=compact?99:149;
  B(host,"Reset trim",w-reset,y-1,reset,32,()=>{a.Value=0;b.Value=len/1000m;});
  int vy=y+(compact?42:55),py=vy+(compact?44:0);
  var vol=L(host,"Volume   "+Volume+"%",0,vy,123,38,10,white,true);
  var slider=Add(host,new TrackBar{Minimum=0,Maximum=100,TickStyle=TickStyle.None,Value=Volume,BackColor=bg,SmallChange=1,LargeChange=5},118,vy+6,compact?w-118:340,34);
  slider.ValueChanged+=(o,e)=>{Volume=slider.Value;vol.Text="Volume   "+Volume+"%";Change();};
  B(host,"Preview",compact?0:w-258,py,compact?210:125,38,Preview);
  B(host,"Stop",compact?220:w-121,py,compact?w-220:121,38,StopSound);
  if(!compact)L(host,"Drag either end of the waveform to trim. Volume applies to this gesture.",0,363,w,28,9,dim);
 }
 const string AudioTypes="*.mp3;*.wav;*.ogg;*.m4a;*.aac;*.flac;*.opus;*.wma;*.webm";
 void Import(){
  using(var d=new OpenFileDialog{Filter="Audio files|"+AudioTypes,Multiselect=!IsPad && key.Mode==2}){
   if(d.ShowDialog(this)==DialogResult.OK)ImportFiles(d.FileNames);
  }
 }
 void ImportFiles(string[] files){
   if(files.Length==0 || (IsPad && files.Length!=1))throw new Exception("Drop one sound on a pad.");
   var destination=IsPad?Slot:null;
   string config=Settings.Dir+"converter.txt";
   string ff=File.Exists(config)?File.ReadAllText(config).Trim():"";
   if(!File.Exists(ff))ff=(Environment.GetEnvironmentVariable("PATH")??"").Split(';')
    .Where(folder=>Path.IsPathRooted(folder.Trim('"')))
    .Select(folder=>Path.Combine(folder.Trim('"'),"ffmpeg.exe")).FirstOrDefault(File.Exists);
   if(!File.Exists(ff))ff=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WinGet\Links\ffmpeg.exe");
   if(!File.Exists(ff))throw new Exception("FFmpeg is missing. Restore its path in converter.txt.");
   note.Text="Importing audio…";Enabled=false;UseWaitCursor=true;
   var job=new System.ComponentModel.BackgroundWorker();
   var clips=new List<Clip>();
   job.DoWork+=(o,e)=>{
    Directory.CreateDirectory(Settings.Dir+"Sounds");
    foreach(var file in files){
     var clip=new Clip{Title=Path.GetFileNameWithoutExtension(file),FileName=@"Sounds\"+Guid.NewGuid().ToString("N")+".wav"};
     string dest=Settings.Dir+clip.FileName;
     using(var p=Process.Start(new ProcessStartInfo(ff,"-nostdin -loglevel error -protocol_whitelist file -i \""+file+"\" -vn -map_metadata -1 -ac 1 -ar 44100 -c:a pcm_s16le \""+dest+"\""){UseShellExecute=false,CreateNoWindow=true})){
      if(!p.WaitForExit(60000)){p.Kill();throw new Exception("Audio conversion timed out.");}
      if(p.ExitCode!=0)throw new Exception("Unable to import "+clip.Title+".");
     }
     new Wave(clip);clips.Add(clip);
    }
   };
   job.RunWorkerCompleted+=(o,e)=>{
    Enabled=true;UseWaitCursor=false;RefreshLabels();
    if(e.Error!=null){MessageBox.Show(this,e.Error.Message,"Audio import");return;}
    if(destination!=null)destination.Sound=clips[0];
    else if(key.Mode==2){selected=key.Items.Count;key.Items.AddRange(clips);}else key.Single=clips[0];
    Change();Draw();
   };job.RunWorkerAsync();
 }
}
