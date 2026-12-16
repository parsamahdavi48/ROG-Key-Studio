using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Studio {
 readonly PadLink pads;
 static readonly string[] PadModes={"Off","Instant toggle","Toggle + gestures"};
 bool IsPad {get{return index==3;}}
 int padIndex=7,voiceIndex;
 int liveIndex,lastStops;
 bool pendingSwitch;
 int dragSource=-1;
 PadSlot Slot {get{return s.Bank.Pads[padIndex];}}
 Label liveLabel,rogTile;
 Panel detail;
 readonly ToolTip padTips=new ToolTip{InitialDelay=350,ShowAlways=true};
 PadTile[] tiles=new PadTile[PadKeys.Count];
 int[] counts=new int[PadKeys.Count];
 int lastState=-2;
 long statusDue;
 string liveName;
 Icon padIcon;
 ToolStripMenuItem returnToNormal,setsMenu;

 string PadTip(){
  if(!s.Enabled)return "Turn on the ROG key in Preferences to use Sample Pad.";
  if(s.SamplePad==PadMode.Off)return "Choose a toggle mode to turn your numpad into a soundboard. Your gesture settings stay saved.";
  if(s.SamplePad==PadMode.Instant)return "Each ROG press switches instantly between sounds and typing. Double press and hold are paused.";
  return s.Keys[1].Mode!=0?"Tap ROG to switch after 300 ms. Double press and hold keep their assigned actions."
                            :"Tap ROG to switch. Double press and hold keep their assigned actions.";
 }

 [DllImport("user32.dll")]
 static extern bool DestroyIcon(IntPtr icon);
 Icon MakePadIcon(int number){
  using(var bmp=new Bitmap(32,32)){
   using(var g=Graphics.FromImage(bmp)){
    g.Clear(C(101,220,177));
    using(var font=new Font("Segoe UI",number<10?25:number<100?18:13,FontStyle.Bold,GraphicsUnit.Pixel))
     TextRenderer.DrawText(g,number.ToString(),font,new Rectangle(0,0,32,32),Color.FromArgb(17,25,34),TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   }
   IntPtr native=bmp.GetHicon();
   try{using(var icon=Icon.FromHandle(native))return (Icon)icon.Clone();}
   finally{DestroyIcon(native);}
  }
 }
 void AddPadMenu(ContextMenuStrip menu){
  setsMenu=new ToolStripMenuItem("Sound sets");
  menu.Items.Add(setsMenu);
  returnToNormal=new ToolStripMenuItem("Return to normal typing",null,(o,e)=>{Wave.Stop();pads.Normal.Set();});
  menu.Items.Add(returnToNormal);
  menu.Opening+=(o,e)=>{
   returnToNormal.Enabled=pads.State==1;
   setsMenu.Enabled=Enabled;
  };
 }
 void RefreshLive(Settings applied){
  liveSettings=Settings.Restore(applied.Snapshot());
  if(overlay!=null){overlay.Dispose();overlay=null;}
  liveIndex=applied.SelectedSet;
  liveName=(liveIndex+1)+" · "+applied.Bank.Name;
  var previous=padIcon;padIcon=MakePadIcon(liveIndex+1);
  while(setsMenu.DropDownItems.Count>0){
   var old=setsMenu.DropDownItems[0];if(old.Image!=null)old.Image.Dispose();old.Dispose();
  }
  for(int i=0;i<applied.SoundSets.Length;i++){
   int j=i;
   var item=new ToolStripMenuItem((i+1)+"   "+applied.SoundSets[i].Name.Replace("&","&&")){Checked=i==applied.SelectedSet};
   item.Image=Artwork.BitmapFor(applied.SoundSets[i].Artwork,SystemColors.MenuText);
   if(i<9)item.ShortcutKeyDisplayString="Ctrl + Num "+(i+1);
   item.Click+=(o,e)=>Safe(()=>SelectLiveSet(j));
   setsMenu.DropDownItems.Add(item);
  }
  ShowLiveState(pads.State);
  if(previous!=null)previous.Dispose();
 }
 void SelectLiveSet(int j,bool hotkey=false){
  var saved=Settings.Load();
  if(j<0 || j>=saved.SoundSets.Length || j==saved.SelectedSet)return;
  saved.SelectedSet=j;saved.Save();
  Wave.Stop();
  if(!hotkey)pads.SettingsChanged();
  RefreshLive(saved);
  // Tray commands always use the saved sets. A dirty editor remains a draft.
  if(!dirty){s=saved;voiceIndex=Slot.SingleIndex;Draw();ResetHistory();}
  else note.Text="Live set changed. Apply to use your edited set instead.";
 }
 void ShowLiveState(int value){
  lastState=value;
  bool on=value==1;
  tray.Icon=on?padIcon:Icon;
  string label=value<0?"Pad unavailable":on?"Pad active":"Normal typing";
  string text=Text+" · "+label+" · "+liveName;
  tray.Text=text.Length>63?text.Substring(0,62)+"…":text;
  liveLabel.Text=label+"   ·   "+liveName;
  liveLabel.ForeColor=value<0?red:on?positive:dim;
  if(rogTile!=null && !rogTile.IsDisposed)StyleRog();
 }
 void PollPads(){
  PollStudio();
  PollPackRequests();
  if(lastStops!=pads.Stops){lastStops=pads.Stops;Wave.Stop();}
  int requested=pads.RequestedBank;
  if(requested<0 || requested==liveIndex)pendingSwitch=false;
  else if(Enabled && !pendingSwitch){
   // The listener has already switched. Persist here without reloading
   // the listener or cutting off a sound that immediately followed Ctrl.
   pendingSwitch=true;
   try{SelectLiveSet(requested,true);pendingSwitch=false;}
   catch(Exception){note.Text="Could not save the shortcut selection. Check folder permissions.";}
  }
  int value=pads.State;
  if(value!=lastState){
   if(value==0 && lastState==1)Wave.Stop();
   ShowLiveState(value);
  }
  int interval=((value==1 || previewId>=0) && Visible && IsPad) || (overlay!=null && overlay.Visible)?33:value==1?80:150;
  if(poll.Interval!=interval)poll.Interval=interval;
  long now=DateTime.UtcNow.Ticks/TimeSpan.TicksPerMillisecond;
  if(Visible && now>=statusDue){Status();statusDue=now+600;}
  if(value!=1 && !IsPad)return;
  int elapsed=0,duration=0;
  int playing=-1;
  if(previewId>=0){
   elapsed=unchecked(Environment.TickCount-previewStarted);duration=previewDuration;
   if(elapsed>=duration || elapsed<0)previewId=-1;
   playing=previewId;
  }else if(value!=1)playing=-1;
  for(int i=0;i<PadKeys.Count;i++){
   int n=pads.Count(i);
   bool pressed=counts[i]!=n;
   counts[i]=n;
   if(pressed)Wave.Stop();
   if(!Visible || !IsPad || tiles[i]==null || tiles[i].IsDisposed)continue;
   if(pressed)tiles[i].LitUntil=now+165;
   tiles[i].Lit=value==1 && now<tiles[i].LitUntil;
   int d=duration;
   int ms=playing>=0?(playing==i?elapsed:-1):value==1?pads.Progress(s.SelectedSet,i,out d):-1;
   tiles[i].Playback(ms,d);
  }
 }

 void DrawPads(){
  var list=Add(body,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=white,Font=F(11,true),DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=25,AccessibleName="Sound set"},0,2,262,32);
  list.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   using(var fill=new SolidBrush((e.State&DrawItemState.Selected)!=0?highlight:tile))
    e.Graphics.FillRectangle(fill,e.Bounds);
   var bounds=e.Bounds;bounds.X+=6;bounds.Width-=10;
   using(var art=Artwork.BitmapFor(s.SoundSets[e.Index].Artwork,white))if(art!=null){
    e.Graphics.DrawImage(art,bounds.X,bounds.Y+2,21,21);bounds.X+=27;bounds.Width-=27;
   }
   TextRenderer.DrawText(e.Graphics,(string)list.Items[e.Index],list.Font,bounds,white,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter);
  };
  list.Items.AddRange(s.SoundSets.Select((set,n)=>(n+1)+"   "+set.Name).ToArray());
  list.SelectedIndex=s.SelectedSet;
  list.SelectionChangeCommitted+=(o,e)=>{
   if(s.SelectedSet==list.SelectedIndex)return;
   s.SelectedSet=list.SelectedIndex;voiceIndex=Slot.SingleIndex;Change();Draw();
  };
  Button manage=null;
  manage=B(body,"Set options  ▾",270,0,137,35,()=>ShowMenu(manage,menu=>{
   MenuAction(menu,"New set…",()=>EditSet("New"));
   MenuAction(menu,"Duplicate…",()=>EditSet("Duplicate"));
   MenuAction(menu,"Rename…",()=>EditSet("Rename"));
   MenuAction(menu,"Set icon…",()=>EditAppearance(true));
   menu.Items.Add(new ToolStripSeparator());
   MenuAction(menu,"Delete set…",RemoveSet,s.SoundSets.Length>1);
  }));
  padOptions=B(body,"Pad  ▾",415,0,108,35,()=>ShowMenu(padOptions,PadActions));
  padOptions.Font=F(9,true);
  B(body,"Import folder…",531,0,132,35,ChooseFolder);
  Button packs=null;
  packs=B(body,"Sound packs  ▾",671,0,145,35,()=>ShowMenu(packs,PackMenu));

  // The GL702VM has a single-width 0 below 2. The gap on its left
  // belongs to the right arrow and must not be part of the soundboard.
  rogTile=L(body,"ROG",0,51,89,56,11,red,true);
  rogTile.TextAlign=ContentAlignment.MiddleCenter;StyleRog();
  AddTile(11,1,0);AddTile(12,2,0);AddTile(13,3,0);
  for(int row=1;row<=3;row++)for(int col=0;col<3;col++)AddTile(10-3*row+col,col,row);
  AddTile(14,3,1);AddTile(15,3,3);AddTile(0,1,4);AddTile(10,2,4);
  Add(body,new Panel{BackColor=tile},389,51,1,356);
  detail=Add(body,new Panel(),404,51,412,360);EnableDrops(detail);
  L(body,"Ctrl + Num 1–9   Switch sets      Ctrl + Num 0   Stop",0,364,382,24,9,white,true);
  L(body,libraryOpen?"Drag a library sound onto a key.":"Drop a folder to fill a set. Right-click a key to style it.",0,387,382,23,9,dim);
  DrawDetails();
 }
 void StyleRog(){
  bool live=lastState==1;
  rogTile.BackColor=live?C(25,65,57):highlight;
  rogTile.ForeColor=live?C(101,220,177):red;
  rogTile.Text=live?"ROG\nON":"ROG";
 }
 void AddTile(int id,int col,int row){
  var t=tiles[id]=Add(body,new PadTile(PadKeys.Labels[id]),col*95,51+row*63,89,id>=14?119:56);
  t.Click+=(o,e)=>Safe(()=>SelectPad(id));
  t.DoubleClick+=(o,e)=>Safe(()=>{SelectPad(id);Preview();});
  t.KeyDown+=(o,e)=>{
   if(e.KeyCode==Keys.Space || e.KeyCode==Keys.Enter){
    e.SuppressKeyPress=true;
    Safe(()=>{SelectPad(id);if(e.KeyCode==Keys.Space)Preview();});
   }
  };
  Point origin=Point.Empty;
  t.MouseDown+=(o,e)=>origin=e.Location;
  t.MouseUp+=(o,e)=>{if(e.Button==MouseButtons.Right)Safe(()=>{SelectPad(id);EditAppearance(false);});};
  t.MouseMove+=(o,e)=>{
   if(e.Button!=MouseButtons.Left || !t.Capture)return;
   if(Math.Abs(e.X-origin.X)+Math.Abs(e.Y-origin.Y)<7)return;
   dragSource=id;
   try{t.DoDragDrop(new DataObject("ROGKeyStudio.Pad",id.ToString()),DragDropEffects.Move);}
   finally{dragSource=-1;t.Over=false;}
  };
  t.AllowDrop=true;
  t.DragEnter+=(o,e)=>{
   if(dragSource>=0 && e.Data.GetDataPresent("ROGKeyStudio.Pad"))e.Effect=DragDropEffects.Move;
   else if((draggingSound!=null && e.Data.GetDataPresent(LibraryData)) || e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;
   t.Over=e.Effect!=DragDropEffects.None;
  };
  t.DragLeave+=(o,e)=>t.Over=false;
  t.DragDrop+=(o,e)=>Safe(()=>{
   t.Over=false;
   if(dragSource>=0 && e.Data.GetDataPresent("ROGKeyStudio.Pad")){
    if(dragSource==id)return;
    s.Bank.Swap(dragSource,id);Change();padIndex=id;voiceIndex=Slot.SingleIndex;DrawDetails();
   }else if(draggingSound!=null && e.Data.GetDataPresent(LibraryData)){
    AssignSound(draggingSound,id);
   }else if(e.Data.GetDataPresent(DataFormats.FileDrop)){
    string[] paths=(string[])e.Data.GetData(DataFormats.FileDrop);
    if(DropSpecial(paths))return;
    if(paths==null || paths.Length==0 || paths.Any(path=>!File.Exists(path) ||
       !AudioTypes.Split(';').Contains("*"+Path.GetExtension(path),StringComparer.OrdinalIgnoreCase)))
     throw new Exception("Drop supported audio files on a pad.");
    SelectPad(id);ImportFiles(paths);
   }
  });
 }
 void SelectPad(int id){
  if(padIndex==id)return;
  padIndex=id;voiceIndex=Slot.SingleIndex;
  if(libraryOpen){UpdateTiles();assignSound.Text=AssignCaption();}else DrawDetails();
 }
 Button padOptions;
 void UpdateTiles(){
  padOptions.Text=Behaviors[(int)Slot.Action]+"  ▾";
  padTips.SetToolTip(padOptions,"Numpad "+PadKeys.Labels[padIndex]+" playback and style");
  for(int i=0;i<tiles.Length;i++){
   var pad=s.Bank.Pads[i];
   Clip c=pad.Mode==VoiceMode.Single?pad.Sound:pad.Voices.FirstOrDefault();
   string text=c==null?"Empty":String.IsNullOrWhiteSpace(c.Title)?"Untitled":c.Title;
   string badge=pad.Voices.Count>1?"×"+pad.Voices.Count:"";
   tiles[i].Describe(text,c!=null,i==padIndex,badge);StyleTile(tiles[i],pad);
   string hint=c==null?"Empty · Soft beep":Behaviors[(int)pad.Action]+"  ·  "+pad.Mode+"  ·  "+pad.Voices.Count+"\n"+
    String.Join("\n",pad.Voices.Take(10).Select((clip,n)=>(n+1)+". "+clip.Title))+(pad.Voices.Count>10?"\n…":"");
   padTips.SetToolTip(tiles[i],hint);
  }
 }
 void DrawDetails(){
  Wave.Stop();
  while(detail.Controls.Count>0)detail.Controls[0].Dispose();
  UpdateTiles();
  if(libraryOpen){DrawLibrary();return;}
  var slot=Slot;
  if(slot.Mode==VoiceMode.Single)voiceIndex=slot.SingleIndex;
  voiceIndex=Math.Max(0,Math.Min(voiceIndex,slot.Voices.Count-1));
  current=slot.Voices.Count==0?null:slot.Voices[voiceIndex];wave=null;
  L(detail,"Numpad "+PadKeys.Labels[padIndex],0,0,142,34,13,white,true);
  for(int m=0;m<3;m++){
   var mode=(VoiceMode)m;
   var button=B(detail,mode.ToString(),144+91*m,0,86,33,()=>{
    if(slot.Mode==mode)return;
    slot.Mode=mode;
    if(mode==VoiceMode.Single)slot.SingleIndex=voiceIndex;
    Change();DrawDetails();
   });
   if(slot.Mode==mode)Primary(button);
  }
  if(current==null){
   L(detail,"No voices assigned",0,71,412,38,15,white,true);
   L(detail,"Choose one or more files, or drop them on this key.\nEmpty pads play a soft beep.",0,115,412,60,10,dim);
   Primary(B(detail,"Add voices",0,192,202,40,Import));
   B(detail,"Preview beep",212,192,200,40,Preview);
   return;
  }
  var voices=Add(detail,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
   BackColor=tile,ForeColor=white,Font=F(10),DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=23,AccessibleName="Voice order"},0,43,228,30);
  voices.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?highlight:tile))
    e.Graphics.FillRectangle(brush,e.Bounds);
   var bounds=e.Bounds;bounds.X+=4;bounds.Width-=8;
   TextRenderer.DrawText(e.Graphics,(e.Index+1)+" / "+slot.Voices.Count+"   "+slot.Voices[e.Index].Title,voices.Font,bounds,white,
    TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  };
  voices.Items.AddRange(slot.Voices.ToArray());
  voices.SelectedIndex=voiceIndex;
  voices.SelectionChangeCommitted+=(o,e)=>{
   if(voices.SelectedIndex<0 || voices.SelectedIndex==voiceIndex)return;
   voiceIndex=voices.SelectedIndex;
   if(slot.Mode==VoiceMode.Single){slot.SingleIndex=voiceIndex;Change();}
   BeginInvoke(new Action(()=>{if(!voices.IsDisposed)DrawDetails();}));
  };
  B(detail,"↑",235,41,37,31,()=>MoveVoice(-1)).Enabled=voiceIndex>0;
  B(detail,"↓",278,41,37,31,()=>MoveVoice(1)).Enabled=voiceIndex<slot.Voices.Count-1;
  B(detail,"+ Add",322,41,90,31,Import);
  var name=Add(detail,new TextBox{Text=current.Title,MaxLength=80,BorderStyle=BorderStyle.FixedSingle,BackColor=tile,ForeColor=white,Font=F(11),AccessibleName="Sound name"},0,84,228,30);
  name.TextChanged+=(o,e)=>{current.Title=name.Text;voices.Invalidate();UpdateTiles();Change("title "+current.FileName);};
  B(detail,"Replace",235,81,80,31,()=>ChooseAudio(true));
  B(detail,"Remove",322,81,90,31,()=>{
   slot.Remove(voiceIndex);Change();DrawDetails();
  });
  try{
   wave=new Wave(current);
   if(current.Start<0 || current.Start>=wave.LengthMs ||
      (current.End!=0 && (current.End<=current.Start || current.End>wave.LengthMs)))throw new InvalidDataException();
  }
  catch{wave=null;L(detail,"Sound unavailable. Replace or remove this voice.",0,124,412,70,11,red);return;}
  Editor(detail,true);
 }

 void MoveVoice(int direction){
  int target=voiceIndex+direction;
  if(target<0 || target>=Slot.Voices.Count)return;
  Slot.Move(voiceIndex,target);voiceIndex=target;
  Change();DrawDetails();
 }
 void EditSet(string action){
  bool rename=action=="Rename",duplicate=action=="Duplicate";
  string suggestion=rename?s.Bank.Name:duplicate?s.Bank.Name+" copy":"New set";
  using(var dialog=new Form{Text=action+" sound set",BackColor=bg,ForeColor=white,Font=Font,StartPosition=FormStartPosition.CenterParent,
   ClientSize=new Size(382,160),FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false}){
   L(dialog,"SOUND SET NAME",20,12,340,24,9,dim,true);
   var name=Add(dialog,new TextBox{Text=suggestion,MaxLength=40,BackColor=tile,ForeColor=white,Font=F(12)},20,43,342,32);
   var ok=B(dialog,action=="New"?"Create":action,225,99,137,39,()=>dialog.DialogResult=DialogResult.OK);
   Primary(ok);
   var cancel=B(dialog,"Cancel",112,99,104,39,()=>dialog.DialogResult=DialogResult.Cancel);
   dialog.AcceptButton=ok;dialog.CancelButton=cancel;
   dialog.Shown+=(o,e)=>{name.Focus();name.SelectAll();};
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   string value=name.Text.Trim();
   if(value.Length==0 || s.SoundSets.Any(bank=>(!rename || bank!=s.Bank) && String.Equals(bank.Name,value,StringComparison.OrdinalIgnoreCase)))
    throw new Exception("Enter a unique name for this sound set.");
   if(rename){
    foreach(var rule in s.Profiles.Where(r=>r.Set==s.Bank.Name))rule.Set=value;
    s.Bank.Name=value;
   }
   else{
    var bank=duplicate?s.Bank.Copy(value):new PadSet{Name=value};
    s.SoundSets=s.SoundSets.Concat(new[]{bank}).ToArray();
    s.SelectedSet=s.SoundSets.Length-1;voiceIndex=Slot.SingleIndex;
   }
   Change();Draw();
  }
 }
 void RemoveSet(){
  if(s.SoundSets.Length<=1 || MessageBox.Show(this,"Delete “"+s.Bank.Name+"” and its assignments? Audio files will be kept.","Delete sound set",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  s.Profiles.RemoveAll(r=>r.Set==s.Bank.Name);
  s.SoundSets=s.SoundSets.Where(set=>set!=s.Bank).ToArray();
  s.SelectedSet=Math.Min(s.SoundSets.Length-1,s.SelectedSet);voiceIndex=Slot.SingleIndex;
  Change();Draw();
 }
}

sealed partial class PadTile:Control {
 readonly string key;
 readonly Font legend=new Font("Segoe UI",12,FontStyle.Bold);
 readonly Font caption=new Font("Segoe UI",9);
 string name,badge;
 bool assigned,selected,over,lit;
 public long LitUntil;
 public bool Lit {set{if(lit!=value){lit=value;Invalidate();}}}
 public bool Over {set{over=value;Invalidate();}}
 public PadTile(string key){
  this.key=key;
  Cursor=Cursors.Hand;TabStop=true;
  DoubleBuffered=true;AccessibleRole=AccessibleRole.PushButton;
  SetStyle(ControlStyles.StandardClick|ControlStyles.StandardDoubleClick|ControlStyles.Selectable,true);
 }
 public void Describe(string text,bool full,bool chosen,string count){
  name=text;assigned=full;selected=chosen;badge=count;
  AccessibleName="Numpad "+key+", "+text;
  Invalidate();
 }
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Over=true;}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Over=false;}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void Dispose(bool disposing){if(disposing){if(art!=null)art.Dispose();legend.Dispose();caption.Dispose();}base.Dispose(disposing);}
}
