using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

public partial class Settings {
 public int OverlayMode=1,Corner=3,Scale=100,Opacity=90,Timeout=4;
}

// A display-only layered window. Mouse and keyboard input stay in the app
// underneath, even when this is displayed over the editor.
sealed class KeyOverlay:Form {
 readonly PadLink link;
 readonly Settings settings;
 readonly Bitmap[] icons=new Bitmap[16];
 readonly int[] flashes=new int[16],seen=new int[16],voices=new int[16];
 readonly Font label=new Font("Segoe UI",9,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font legend=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font heading=new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly StringFormat center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
 int since;
 bool armed,animating;
 public void HighlightVoice(int id,int voice){voices[id]=voice;animating=true;}
 public KeyOverlay(PadLink link,Settings settings){
  this.link=link;this.settings=settings;
  ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;
  StartPosition=FormStartPosition.Manual;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  Opacity=Math.Min(.99,Math.Max(.25,settings.Opacity/100.0));
  int scale=Math.Max(70,Math.Min(settings.Scale,180));
  ClientSize=new Size(312*scale/100,254*scale/100);
  for(int i=0;i<16;i++){
   seen[i]=link.Count(i);
   var p=settings.Bank.Pads[i];icons[i]=Artwork.BitmapFor(p.Artwork,PadTile.Contrast(Surface(p)));
   flashes[i]=unchecked(Environment.TickCount-500);
  }
 }
 protected override CreateParams CreateParams {
  get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x80000|0x20|0x80;return c;}
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 void Place(){
  var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
  Location=new Point((settings.Corner&1)==0?screen.Left+16:screen.Right-Width-16,
                     (settings.Corner&2)==0?screen.Top+16:screen.Bottom-Height-16);
 }
 public void UpdateState(bool on){
  if(!on){if(Visible)Hide();armed=false;return;}
  int now=Environment.TickCount;
  if(!armed){armed=true;since=now;Place();}
  bool playing=false;
  for(int i=0;i<16;i++){
   int count=link.Count(i);
   if(count!=seen[i]){seen[i]=count;flashes[i]=now;since=now;}
   int duration;
   if(unchecked((uint)(now-flashes[i]))<165 || link.Progress(settings.SelectedSet,i,out duration)>=0)playing=true;
  }
  if(settings.OverlayMode==1 && unchecked((uint)(now-since))>=settings.Timeout*1000){
   if(Visible)Hide();return;
  }
  if(!Visible){Show();animating=true;}
  if(playing || animating)Invalidate();
  animating=playing;
 }
 Color Surface(PadSlot slot){
  if(slot.Tint>=0)return Color.FromArgb(slot.Tint|unchecked((int)0xff000000));
  if(settings.Theme==StudioTheme.Light)return slot.Voices.Count>0?Color.White:Color.FromArgb(221,227,237);
  return slot.Voices.Count==0?Color.FromArgb(31,34,44):settings.Theme==StudioTheme.Dark?Color.FromArgb(38,59,85):Color.FromArgb(52,53,65);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  g.ScaleTransform(Width/312f,Height/254f);
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  bool light=settings.Theme==StudioTheme.Light;
  Color accent=settings.Theme==StudioTheme.ROG?Color.FromArgb(220,35,67):Color.FromArgb(38,103,197);
  g.Clear(light?Color.FromArgb(236,240,247):Color.FromArgb(17,20,28));
  g.DrawString((settings.SelectedSet+1)+"   •   "+settings.Bank.Name,heading,light?Brushes.Black:Brushes.White,new RectangleF(6,3,300,26),center);
  using(var brush=new SolidBrush(accent)){
   g.FillRectangle(brush,8,31,71,39);
   g.DrawString("ROG  ON",label,Brushes.White,new RectangleF(8,31,71,39),center);
  }
  for(int i=0;i<16;i++){
   int col=i==0?1:i<10?(i-1)%3:i==10?2:i<14?i-10:3;
   int row=i==0 || i==10?4:i<10?3-(i-1)/3:i<14?0:i==14?1:3;
   int x=8+col*75,y=31+row*43,h=i>=14?82:39;
   var p=settings.Bank.Pads[i];
   bool lit=unchecked((uint)(Environment.TickCount-flashes[i]))<165;
   Color surface=lit?accent:Surface(p);
   using(var fill=new SolidBrush(surface))g.FillRectangle(fill,x,y,71,h);
   int mid=y+h/2;
   using(var ink=new SolidBrush(PadTile.Contrast(surface))){
    if(icons[i]!=null)g.DrawImage(icons[i],x+5,mid-16,15,15);
    g.DrawString(PadKeys.Labels[i],legend,ink,new RectangleF(x,mid-18,71,19),center);
    var clip=p.Mode==VoiceMode.Single?p.Sound:p.Voices.Count>voices[i]?p.Voices[voices[i]]:null;
    g.DrawString(clip==null?"—":clip.Title,label,ink,new RectangleF(x+2,mid,67,15),center);
    int length,at=link.Progress(settings.SelectedSet,i,out length);
    if(at>=0)g.FillRectangle(ink,x,y+h-3,Math.Max(1,71f*at/length),3);
   }
  }
 }
 protected override void Dispose(bool disposing){
  if(disposing){foreach(var img in icons)if(img!=null)img.Dispose();label.Dispose();legend.Dispose();heading.Dispose();center.Dispose();}
  base.Dispose(disposing);
 }
}

partial class Studio {
 KeyOverlay overlay;
 ComboBox Choice(Control form,string name,string[] labels,int value,int x,int y,int w){
  var box=Add(form,new ComboBox{BackColor=tile,ForeColor=white,FlatStyle=FlatStyle.Flat,Font=F(10),
    DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=name},x,y,w,30);
  box.Items.AddRange(labels);box.SelectedIndex=Math.Max(0,Math.Min(labels.Length-1,value));return box;
 }
 NumericUpDown Number(Control form,string name,int value,int low,int high,int x,int y,int width){
  return Add(form,new NumericUpDown{Minimum=low,Maximum=high,Value=Math.Max(low,Math.Min(high,value)),
   BackColor=tile,ForeColor=white,Font=F(11),AccessibleName=name},x,y,width,30);
 }
 void OverlaySettings(){
  using(var dlg=EditorDialog("Floating keypad",468,361)){
   string[] rows={"Show keypad","Screen position","Size (%)","Opacity (%)","Hide after (seconds)"};
   for(int i=0;i<rows.Length;i++)L(dlg,rows[i],20,19+i*43,206,29,10,white,true);
   var mode=Choice(dlg,rows[0],new[]{"Off","Show briefly","Pin while active"},s.OverlayMode,230,20,216);
   var corner=Choice(dlg,rows[1],new[]{"Top left","Top right","Bottom left","Bottom right"},s.Corner,230,63,216);
   var size=Number(dlg,rows[2],s.Scale,70,180,230,106,110);
   var opacity=Number(dlg,rows[3],s.Opacity,25,99,230,149,110);
   var seconds=Number(dlg,rows[4],s.Timeout,1,60,230,192,110);
   seconds.Enabled=mode.SelectedIndex==1;
   mode.SelectedIndexChanged+=(o,e)=>seconds.Enabled=mode.SelectedIndex==1;
   L(dlg,"Appears on the screen with your pointer when you activate a set. Brief mode also appears on each key press.",20,227,422,64,10,dim);
   ConfirmButtons(dlg);
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   s.OverlayMode=mode.SelectedIndex;s.Corner=corner.SelectedIndex;
   s.Scale=(int)size.Value;s.Opacity=(int)opacity.Value;s.Timeout=(int)seconds.Value;
   Change();
  }
 }
}
