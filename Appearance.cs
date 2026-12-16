using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public enum StudioTheme { ROG, Dark, Light }

// Packs carry a fixed-size pixel buffer, never a path or an external image link.
static class Artwork {
 const int Size=48,Bytes=Size*Size*4;
 public static readonly string[] Symbols={"★","♥","♫","✦","◆","☀","☁","⚡","✿","☎","●","▲","♛","☻","✈","⚑"};
 public static bool Valid(string mark){
  if(String.IsNullOrEmpty(mark) || Symbols.Contains(mark))return true;
  if(mark.Length!=Bytes*4/3)return false;
  try{return Convert.FromBase64String(mark).Length==Bytes;}catch(FormatException){return false;}
 }
 public static string Thumbnail(Image image){
  using(var bmp=new Bitmap(Size,Size,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(bmp)){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    float scale=Size/(float)Math.Max(image.Width,image.Height);
    float w=image.Width*scale,h=image.Height*scale;
    g.DrawImage(image,(Size-w)/2,(Size-h)/2,w,h);
   }
   var data=bmp.LockBits(new Rectangle(0,0,Size,Size),ImageLockMode.ReadOnly,bmp.PixelFormat);
   var raw=new byte[Bytes];Marshal.Copy(data.Scan0,raw,0,raw.Length);bmp.UnlockBits(data);
   return Convert.ToBase64String(raw);
  }
 }
 public static Bitmap BitmapFor(string mark,Color ink){
  if(String.IsNullOrEmpty(mark) || !Valid(mark))return null;
  var bmp=new Bitmap(Size,Size,PixelFormat.Format32bppArgb);
  if(mark.Length<=2){
   using(var g=Graphics.FromImage(bmp))
   using(var font=new Font("Segoe UI Symbol",36,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var brush=new SolidBrush(ink))
   using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    g.DrawString(mark,font,brush,new RectangleF(0,0,Size,Size),format);
   }
  }else{
   var data=bmp.LockBits(new Rectangle(0,0,Size,Size),ImageLockMode.WriteOnly,bmp.PixelFormat);
   Marshal.Copy(Convert.FromBase64String(mark),0,data.Scan0,Bytes);bmp.UnlockBits(data);
  }
  return bmp;
 }
}

partial class Studio {
 Color primary,highlight,positive;
 Button themeButton,applyButton;
 void Palette(StudioTheme theme){
  if(theme==StudioTheme.Light){
   bg=C(248,249,252);rail=C(231,235,243);tile=C(222,227,237);
   white=C(25,35,55);dim=C(77,89,111);red=C(26,82,185);primary=C(28,81,180);
   highlight=C(201,219,255);positive=C(5,110,81);
  }else if(theme==StudioTheme.Dark){
   bg=C(16,23,34);rail=C(22,32,46);tile=C(36,50,69);
   white=C(239,246,255);dim=C(167,188,211);red=C(109,183,255);primary=C(30,96,180);
   highlight=C(35,64,98);positive=C(91,219,179);
  }else{
   bg=C(19,20,25);rail=C(26,27,34);tile=C(38,40,49);
   white=C(245,245,249);dim=C(170,175,192);red=C(245,55,78);primary=C(204,27,54);
   highlight=C(68,32,45);positive=C(101,220,177);
  }
 }
 void Primary(Button b){b.BackColor=primary;b.ForeColor=Color.White;}
 Color[] ThemeColors(){return new[]{bg,rail,tile,white,dim,red,primary,highlight,positive};}
 void Restyle(Control c,Color[] from,Color[] to){
  int back=Array.IndexOf(from,c.BackColor),ink=Array.IndexOf(from,c.ForeColor);
  if(back>=0)c.BackColor=to[back];
  if(ink>=0)c.ForeColor=to[ink];
  foreach(Control child in c.Controls)Restyle(child,from,to);
 }
 void RefreshTheme(){
  var before=ThemeColors();
  Palette(s.Theme);Restyle(this,before,ThemeColors());
  themeButton.Text="Theme      "+s.Theme+"   ▾";Primary(applyButton);
  Draw();ShowLiveState(pads.State);Status();
 }
 void SelectTheme(StudioTheme theme){
  if(s.Theme==theme)return;
  s.Theme=theme;Change();RefreshTheme();
 }
 void ShowMenu(Button anchor,Action<ContextMenuStrip> populate){
  var menu=new ContextMenuStrip();
  populate(menu);menu.Closed+=(o,e)=>BeginInvoke(new Action(menu.Dispose));
  menu.Show(anchor,new Point(0,anchor.Height));
 }
 void MenuAction(ContextMenuStrip menu,string label,Action action,bool enabled=true){
  menu.Items.Add(label,null,(o,e)=>Safe(action)).Enabled=enabled;
 }
 void ThemeMenu(){
  ShowMenu(themeButton,menu=>{
   foreach(StudioTheme value in Enum.GetValues(typeof(StudioTheme))){
    StudioTheme choice=value;
    var entry=new ToolStripMenuItem(choice.ToString()){Checked=s.Theme==choice};
    entry.Click+=(o,e)=>SelectTheme(choice);menu.Items.Add(entry);
   }
  });
 }
 Form EditorDialog(string caption,int w,int h){
  var dialog=new Form{Text=caption,Font=Font,BackColor=bg,ForeColor=white,ShowInTaskbar=false,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
   AutoScaleMode=AutoScaleMode.None,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(w,h)};
  dialog.Load+=(o,e)=>dialog.ClientSize=new Size(w,h);
  PrepareDialog(dialog);
  return dialog;
 }
 partial void PrepareDialog(Form dialog);
 void ConfirmButtons(Form dialog){
  int x=dialog.ClientSize.Width-142,y=dialog.ClientSize.Height-54;
  var accept=B(dialog,"Done",x,y,124,36,()=>dialog.DialogResult=DialogResult.OK);
  Primary(accept);
  dialog.AcceptButton=accept;
  dialog.CancelButton=B(dialog,"Cancel",x-116,y,104,36,()=>dialog.DialogResult=DialogResult.Cancel);
 }
 void EditAppearance(bool bank){
  var target=s.Bank;var slot=Slot;
  int tint=slot.Tint;
  string mark=bank?target.Artwork:slot.Artwork;
  using(var dlg=EditorDialog(bank?"Sound set icon":"Numpad "+PadKeys.Labels[padIndex]+" appearance",438,bank?311:407)){
   var preview=Add(dlg,new Panel(),18,18,73,62);
   preview.Paint+=(o,e)=>{
    Color surface=bank || tint<0?tile:Color.FromArgb(tint|unchecked((int)0xff000000));
    var ink=PadTile.Contrast(surface);
    e.Graphics.Clear(surface);
    using(var img=Artwork.BitmapFor(mark,ink)){
     if(img!=null)e.Graphics.DrawImage(img,15,10,42,42);
     else TextRenderer.DrawText(e.Graphics,bank?"Set":PadKeys.Labels[padIndex],dlg.Font,preview.ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
   };
   B(dlg,"Choose image…",106,18,180,36,()=>{
    using(var d=new OpenFileDialog{Filter="Image files|*.png;*.jpg;*.jpeg;*.bmp;*.ico"}){
     if(d.ShowDialog(dlg)!=DialogResult.OK)return;
     if(new FileInfo(d.FileName).Length>16*1024*1024)throw new Exception("Choose an image smaller than 16 MB.");
     using(var image=Image.FromFile(d.FileName))mark=Artwork.Thumbnail(image);
     preview.Invalidate();
    }
   });
   B(dlg,"No icon",296,18,124,36,()=>{mark="";preview.Invalidate();});
   L(dlg,"Or choose a symbol below.",106,55,303,28,9,dim);
   for(int i=0;i<Artwork.Symbols.Length;i++){
    string symbol=Artwork.Symbols[i];
    var b=B(dlg,symbol,18+(i%8)*51,98+(i/8)*48,45,41,()=>{mark=symbol;preview.Invalidate();});
    b.Font=new Font("Segoe UI Symbol",15);
   }
   if(!bank){
    L(dlg,"PAD COLOR",18,201,168,24,9,dim,true);
    int[] colors={0xd33550,0xe57835,0xe4b534,0x2bae85,0x159bb4,0x3d72ce,0x8958c7,0xd5489f};
    for(int i=0;i<colors.Length;i++){
     int value=colors[i];
     var swatch=B(dlg,"",18+i*51,232,45,37,()=>{tint=value;preview.Invalidate();});
     swatch.BackColor=Color.FromArgb(value|unchecked((int)0xff000000));
     swatch.AccessibleName="Color #"+value.ToString("X6");
    }
    B(dlg,"Custom color…",18,281,157,35,()=>{
     using(var d=new ColorDialog{FullOpen=true,Color=tint<0?red:Color.FromArgb(tint|unchecked((int)0xff000000))}){
      if(d.ShowDialog(dlg)==DialogResult.OK){tint=d.Color.ToArgb()&0xffffff;preview.Invalidate();}
     }
    });
    B(dlg,"Theme default",186,281,151,35,()=>{tint=-1;preview.Invalidate();});
   }
   ConfirmButtons(dlg);
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   if(bank)target.Artwork=mark;
   else{slot.Tint=tint;slot.Artwork=mark;}
   Change();Draw();
  }
 }
 void StyleTile(PadTile t,PadSlot pad){
  t.Style(pad,rail,tile,white,dim,red,primary,highlight);
 }
}

sealed partial class PadTile {
 Bitmap art;
 Color surface,stroke,ink,muted,accent,pressed,normal;
 string artKey;
 int progress=-1;
 public static Color Contrast(Color color){
  double luma=color.R*.299+color.G*.587+color.B*.114;
  return luma>146?Color.FromArgb(16,22,33):Color.White;
 }
 static Color Blend(Color a,Color b,int percent){
  return Color.FromArgb((a.R*(100-percent)+b.R*percent)/100,(a.G*(100-percent)+b.G*percent)/100,(a.B*(100-percent)+b.B*percent)/100);
 }
 public void Style(PadSlot pad,Color rail,Color tile,Color text,Color secondary,Color edge,Color primary,Color highlight){
  normal=rail;accent=edge;pressed=primary;
  bool custom=pad.Tint>=0;
  surface=custom?Color.FromArgb(pad.Tint|unchecked((int)0xff000000)):selected?highlight:assigned?tile:Blend(rail,tile,42);
  ink=custom?Contrast(surface):text;
  muted=custom?ink:secondary;
  stroke=selected?edge:Blend(surface,ink,17);
  string cache=pad.Artwork+":"+ink.ToArgb();
  if(cache!=artKey){
   if(art!=null)art.Dispose();
   art=Artwork.BitmapFor(pad.Artwork,ink);artKey=cache;
  }
  Invalidate();
 }
 public void Playback(int elapsed,int duration){
  int next=duration<=0 || elapsed<0 || elapsed>=duration?-1:(int)((long)elapsed*Width/duration);
  if(progress!=next){progress=next;Invalidate();}
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  var color=lit?Color.White:ink;
  g.Clear(lit?pressed:over?Blend(surface,ink,12):surface);
  using(var pen=new Pen(stroke,selected?2:1))g.DrawRectangle(pen,1,1,Width-2,Height-2);
  var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
  int center=Height/2;
  if(art!=null)g.DrawImage(art,5,center-22,20,20);
  TextRenderer.DrawText(g,key,legend,new Rectangle(art==null?3:24,center-23,art==null?Width-6:Width-30,25),color,flags);
  if(!String.IsNullOrEmpty(badge))TextRenderer.DrawText(g,badge,caption,new Rectangle(Width-29,2,26,15),color,flags);
  TextRenderer.DrawText(g,name,caption,new Rectangle(5,center+1,Width-10,19),lit || assigned?color:muted,flags);
  if(progress>=0){
   using(var track=new SolidBrush(normal))g.FillRectangle(track,2,Height-6,Width-4,4);
   using(var bar=new SolidBrush(accent))g.FillRectangle(bar,2,Height-6,Math.Min(Width-4,progress+1),4);
  }
  if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8));
 }
}
