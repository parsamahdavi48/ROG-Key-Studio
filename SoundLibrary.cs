using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

public sealed class LibrarySound {
 public Clip Audio;
 public string Category="";
 public bool Favorite;
 public override string ToString(){return Audio.Title;}
 public bool Matches(string query,string category,bool favorites){
  if(favorites && !Favorite)return false;
  if(category!=null && !String.Equals(Category,category,StringComparison.OrdinalIgnoreCase))return false;
  return (Audio.Title+" "+Category).IndexOf(query.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;
 }
}

static class Catalog {
 public static void Remember(Settings settings,IEnumerable<Clip> clips){
  var known=new HashSet<string>(settings.Library.Select(v=>v.Audio.FileName),StringComparer.OrdinalIgnoreCase);
  foreach(var clip in clips){
   if(clip==null || String.IsNullOrWhiteSpace(clip.FileName) || !known.Add(clip.FileName))continue;
   var snapshot=clip.Copy();
   if(String.IsNullOrWhiteSpace(snapshot.Title))snapshot.Title=Path.GetFileNameWithoutExtension(snapshot.FileName);
   settings.Library.Add(new LibrarySound{Audio=snapshot});
  }
 }
 public static void RememberAssignments(Settings s){
  Remember(s,s.SoundSets.SelectMany(set=>set.Pads).SelectMany(slot=>slot.Voices));
  Remember(s,s.Keys.SelectMany(k=>k.Items.Concat(new[]{k.Single})));
 }
 public static void Scan(Settings s){
  RememberAssignments(s);
  string folder=Path.Combine(Settings.Dir,"Sounds");
  if(!Directory.Exists(folder))return;
  var files=new List<Clip>();
  foreach(string path in Directory.EnumerateFiles(folder,"*.wav")){
   string title=Path.GetFileNameWithoutExtension(path);
   Guid ignored;
   if(Guid.TryParse(title,out ignored))title="Saved sound "+title.Substring(0,6);
   files.Add(new Clip{FileName=Path.Combine("Sounds",Path.GetFileName(path)),Title=title});
  }
  Remember(s,files);
 }
 public static string UniqueName(Settings s,string requested){
  string name=String.IsNullOrWhiteSpace(requested)?"New set":requested.Trim();
  if(name.Length>40)name=name.Substring(0,40);
  string result=name;
  for(int n=2;s.SoundSets.Any(set=>String.Equals(set.Name,result,StringComparison.OrdinalIgnoreCase));n++){
   string suffix=" ("+n+")";
   result=name.Substring(0,Math.Min(name.Length,40-suffix.Length))+suffix;
  }
  return result;
 }
 public static void AppendSet(Settings s,PadSet set){
  set.Name=UniqueName(s,set.Name);
  s.SoundSets=s.SoundSets.Concat(new[]{set}).ToArray();
  s.SelectedSet=s.SoundSets.Length-1;
 }
 // Start on the main number grid, then use the decimal and operator keys.
 static readonly int[] order={7,8,9,4,5,6,1,2,3,0,10,11,12,13,14,15};
 public static void Fill(Settings s,IList<Clip> clips,string folder){
  if(clips.Count==0)return;
  int first=s.SelectedSet;
  for(int i=0;i<clips.Count;i++){
   if(i%order.Length==0 && (i!=0 || s.Bank.Pads.Any(p=>p.Voices.Count>0))){
    AppendSet(s,new PadSet{Name=folder});
    if(i==0)first=s.SelectedSet;
   }
   s.Bank.Pads[order[i%order.Length]].Add(new[]{clips[i].Copy()});
  }
  s.SelectedSet=first;
 }
}

partial class Studio {
 bool libraryOpen;
 Button libraryTab,assignSound;
 Label emptyResults;
 Button previewSound,favoriteSound,editSound;
 ListBox soundList;
 string query="",filterCategory,focusedSound;
 bool onlyFavorites;
 LibrarySound draggingSound;
 const string LibraryData="ROGKeyStudio.LibraryClip";
 string[] Categories(){
  return s.Library.Select(v=>v.Category).Where(t=>!String.IsNullOrWhiteSpace(t))
   .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t=>t,StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 LibrarySound PickedSound {get{return soundList==null?null:soundList.SelectedItem as LibrarySound;}}
 void FilterLibrary(){
  var matches=s.Library.Where(v=>v.Matches(query,filterCategory,onlyFavorites))
   .OrderBy(v=>v.Audio.Title,StringComparer.CurrentCultureIgnoreCase).ToList();
  soundList.BeginUpdate();
  soundList.Items.Clear();soundList.Items.AddRange(matches.ToArray());
  int pick=matches.FindIndex(v=>v.Audio.FileName==focusedSound);
  if(matches.Count!=0)soundList.SelectedIndex=Math.Max(0,pick);
  soundList.EndUpdate();soundList.Invalidate();
  emptyResults.Text=s.Library.Count==0?"Import audio files or drop a folder to get started.":"No sounds match your filters.";
  emptyResults.Visible=matches.Count==0;
  assignSound.Enabled=previewSound.Enabled=favoriteSound.Enabled=editSound.Enabled=matches.Count!=0;
  FavoriteCaption();
 }
 void FavoriteCaption(){
  favoriteSound.Text=PickedSound!=null && PickedSound.Favorite?"Unfavorite":"Favorite";
 }
 void AssignSound(LibrarySound source,int id){
  if(source==null)return;
  if(!File.Exists(Path.Combine(Settings.Dir,source.Audio.FileName)))throw new Exception("This sound file is unavailable.");
  padIndex=id;voiceIndex=Slot.Voices.Count;
  Slot.Add(new[]{source.Audio.Copy()});
  Change();UpdateTiles();
  if(assignSound!=null && !assignSound.IsDisposed)assignSound.Text=AssignCaption();
  note.Text="Added to Numpad "+PadKeys.Labels[id]+"   ·   Apply to save";
 }
 string AssignCaption(){return "Add to Numpad "+PadKeys.Labels[padIndex];}
 void LibraryPreview(){
  var item=PickedSound;if(item==null)return;
  pads.Stop.Set();new Wave(item.Audio).Play(item.Audio,100,s.MasterVolume);
 }
 void Favorite(){
  var item=PickedSound;if(item==null)return;
  item.Favorite=!item.Favorite;Change();FilterLibrary();
 }
 void DrawLibrary(){
  Catalog.Scan(s);
  string[] categories=Categories();
  if(filterCategory!=null && !categories.Contains(filterCategory))filterCategory=null;
  L(detail,"Find",0,0,39,29,10,dim,true);
  var search=Add(detail,new TextBox{Text=query,Font=F(11),BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Search sounds"},43,2,237,30);
  var favorites=Option(detail,"Favorites",294,0,118);favorites.Checked=onlyFavorites;
  var filter=Add(detail,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,AccessibleName="Filter category",
   BackColor=tile,ForeColor=white,Font=F(10)},0,40,268,28);
  filter.Items.Add("All categories");filter.Items.AddRange(categories);
  filter.SelectedIndex=filterCategory==null?0:1+Array.IndexOf(categories,filterCategory);
  B(detail,"+ Import files",278,36,134,34,()=>ChooseLibraryFiles());
  soundList=Add(detail,new ListBox{DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=30,IntegralHeight=false,
   BackColor=tile,ForeColor=white,Font=F(10),BorderStyle=BorderStyle.None,AccessibleName="Sound library"},0,79,412,184);
  soundList.DrawItem+=(o,e)=>{
   if(e.Index<0 || e.Index>=soundList.Items.Count)return;
   var item=(LibrarySound)soundList.Items[e.Index];
   bool selectedRow=(e.State&DrawItemState.Selected)!=0;
   using(var brush=new SolidBrush(selectedRow?highlight:tile))e.Graphics.FillRectangle(brush,e.Bounds);
   var flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
   int y=e.Bounds.Y;
   TextRenderer.DrawText(e.Graphics,item.Favorite?"★":"☆",soundList.Font,new Rectangle(6,y,26,30),item.Favorite?red:dim,flags);
   TextRenderer.DrawText(e.Graphics,item.Audio.Title,soundList.Font,new Rectangle(32,y,226,30),white,flags);
   TextRenderer.DrawText(e.Graphics,item.Category,soundList.Font,new Rectangle(261,y,e.Bounds.Width-269,30),dim,flags|TextFormatFlags.Right);
  };
  search.TextChanged+=(o,e)=>{query=search.Text;FilterLibrary();};
  filter.SelectionChangeCommitted+=(o,e)=>{filterCategory=filter.SelectedIndex==0?null:filter.Text;FilterLibrary();};
  favorites.CheckedChanged+=(o,e)=>{onlyFavorites=favorites.Checked;FilterLibrary();};
  soundList.SelectedIndexChanged+=(o,e)=>{if(PickedSound!=null)focusedSound=PickedSound.Audio.FileName;FavoriteCaption();};
  soundList.KeyDown+=(o,e)=>{
   if(e.KeyCode!=Keys.Space && e.KeyCode!=Keys.Enter)return;
   e.SuppressKeyPress=true;Safe(LibraryPreview);
  };
  soundList.DoubleClick+=(o,e)=>Safe(LibraryPreview);
  Point origin=Point.Empty;LibrarySound pressedSound=null;
  soundList.MouseDown+=(o,e)=>{
   origin=e.Location;pressedSound=null;
   if(e.Button!=MouseButtons.Left)return;
   int row=soundList.IndexFromPoint(origin);
   if(row<0)return;
   soundList.SelectedIndex=row;
   if(e.X<30)Favorite();else pressedSound=PickedSound;
  };
  soundList.MouseUp+=(o,e)=>pressedSound=null;
  soundList.MouseMove+=(o,e)=>{
   if(e.Button!=MouseButtons.Left || pressedSound==null || draggingSound!=null ||
      Math.Abs(e.X-origin.X)+Math.Abs(e.Y-origin.Y)<7)return;
   draggingSound=pressedSound;pressedSound=null;soundList.SelectedItem=draggingSound;
   try{soundList.DoDragDrop(new DataObject(LibraryData,"sound"),DragDropEffects.Copy);}
   finally{draggingSound=null;}
  };
  emptyResults=L(detail,"",0,79,412,184,10,dim);
  emptyResults.BackColor=tile;emptyResults.TextAlign=ContentAlignment.MiddleCenter;emptyResults.BringToFront();
  previewSound=B(detail,"Preview",0,271,93,35,LibraryPreview);
  B(detail,"Stop",100,271,66,35,StopSound);
  favoriteSound=B(detail,"Favorite",173,271,105,35,Favorite);
  editSound=B(detail,"Edit details",285,271,127,35,EditSound);
  assignSound=B(detail,AssignCaption(),0,314,412,40,()=>AssignSound(PickedSound,padIndex));Primary(assignSound);
  FilterLibrary();
 }
 void EditSound(){
  var sound=PickedSound;if(sound==null)return;
  using(var dialog=EditorDialog("Library details",410,237)){
   L(dialog,"Sound name",18,12,376,25,10,dim,true);
   var name=Add(dialog,new TextBox{Text=sound.Audio.Title,MaxLength=160,BackColor=tile,ForeColor=white,Font=F(11)},18,40,374,30);
   L(dialog,"Category   ·   Select or type a new one",18,78,376,26,10,dim,true);
   var category=Add(dialog,new ComboBox{FlatStyle=FlatStyle.Flat,Text=sound.Category,MaxLength=60,BackColor=tile,ForeColor=white,Font=F(11)},18,109,374,34);
   category.Items.AddRange(Categories());
   L(dialog,"Existing pad assignments keep their own names.",18,145,376,25,9,dim);
   ConfirmButtons(dialog);
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(String.IsNullOrWhiteSpace(name.Text))throw new Exception("Enter a sound name.");
   sound.Audio.Title=name.Text.Trim();sound.Category=category.Text.Trim();
   query="";filterCategory=null;Change();DrawDetails();
  }
 }
 void ChooseLibraryFiles(){
  using(var d=new OpenFileDialog{Filter="Audio files|"+AudioTypes,Multiselect=true})
   if(d.ShowDialog(this)==DialogResult.OK)ImportFiles(d.FileNames,false,null,true);
 }
 static bool Supported(string file){
  return AudioTypes.Split(';').Contains("*"+Path.GetExtension(file),StringComparer.OrdinalIgnoreCase);
 }
 void ChooseFolder(){
  using(var d=new FolderBrowserDialog{Description="Fill a sound set from an audio folder",ShowNewFolderButton=false})
   if(d.ShowDialog(this)==DialogResult.OK)ImportFolder(d.SelectedPath);
 }
 void ImportFolder(string path){
  var files=Directory.EnumerateFiles(path).Where(Supported).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
  if(files.Length==0)throw new Exception("No supported audio files found in this folder.");
  ImportFiles(files,false,new DirectoryInfo(path).Name);
 }
 bool DropSpecial(string[] paths){
  if(paths==null || paths.Length!=1)return false;
  if(Directory.Exists(paths[0])){ImportFolder(paths[0]);return true;}
  if(SoundPack.IsPack(paths[0])){OpenPack(paths[0]);return true;}
  return false;
 }
 void EnableDrops(Control parent){
  parent.AllowDrop=true;
  parent.DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  parent.DragDrop+=(o,e)=>Safe(()=>{
   var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(!DropSpecial(paths) && paths!=null && paths.All(Supported))ImportFiles(paths,false,null,true);
  });
 }
}
