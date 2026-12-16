using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.IO;
using System.Net;
using System.Web.Script.Serialization;

public partial class Settings {
 public bool AutoUpdate;
}

static class StudioRelease {
 public const string Page="https://github.com/parsamahdavi48/ROG-Key-Studio/releases/latest";
 public static Version Parse(string body){
  var fields=new JavaScriptSerializer{MaxJsonLength=262144}.Deserialize<Dictionary<string,object>>(body);
  Version v;
  if((bool)fields["draft"] || (bool)fields["prerelease"] || !Version.TryParse(((string)fields["tag_name"]).TrimStart('v'),out v))
   throw new InvalidDataException("Invalid release information.");
  return v;
 }
 public static Version Latest(){
  // Older Framework targets inherit TLS 1.0. Leave modern OS defaults alone.
  if(ServicePointManager.SecurityProtocol!=SecurityProtocolType.SystemDefault)
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var request=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/parsamahdavi48/ROG-Key-Studio/releases/latest");
  request.UserAgent="ROG-Key-Studio/1.4";request.Timeout=9000;request.ReadWriteTimeout=9000;
  request.AllowAutoRedirect=false;
  using(var response=request.GetResponse())
  using(var reader=new StreamReader(response.GetResponseStream())){
   var chars=new char[262144];int count=reader.ReadBlock(chars,0,chars.Length);
   if(count==chars.Length)throw new InvalidDataException();
   return Parse(new string(chars,0,count));
  }
 }
}

partial class Studio {
 internal static bool TestMode=false;
 static readonly string[] Behaviors={"Restart","Hold","Toggle","Loop","Hold to loop","Overlap"};
 readonly List<RecentVoice> recent=new List<RecentVoice>();
 int readHit;
 Button record,toolsButton;
 bool checking;
 long nextUpdate;
 sealed class RecentVoice {
  public Clip Voice;
  public string Set;
  public int Key,Volume;
  public override string ToString(){return Set+"    /    "+PadKeys.Labels[Key]+"    ·    "+Voice.Title;}
 }
 void SetupTools(){
  record=B(this,"●  Record",505,19,111,36,RecordCommand);record.ForeColor=red;
  B(this,"Slice…",624,19,79,36,SliceCommand);
  toolsButton=B(this,"Tools  ▾",711,19,91,36,()=>ShowMenu(toolsButton,ToolsMenu));
 }
 void ToolsMenu(ContextMenuStrip menu){
  MenuAction(menu,"Floating keypad…",OverlaySettings);
  MenuAction(menu,"Application profiles…",EditProfiles);
  MenuAction(menu,"Recorder settings…",RecordingSettings);
  menu.Items.Add(new ToolStripSeparator());
  MenuAction(menu,"Recently played…",ShowRecent);
  MenuAction(menu,"Find duplicate sounds…",FindDuplicates);
  menu.Items.Add(new ToolStripSeparator());
  MenuAction(menu,"Check for updates…",()=>CheckUpdate(true));
  var auto=new ToolStripMenuItem("Check automatically each day"){Checked=s.AutoUpdate};
  auto.Click+=(o,e)=>{s.AutoUpdate=!s.AutoUpdate;Change();};menu.Items.Add(auto);
 }
 void PadActions(ContextMenuStrip menu){
  MenuAction(menu,"Pad style…",()=>EditAppearance(false));
  menu.Items.Add(new ToolStripSeparator());
  for(int i=0;i<Behaviors.Length;i++){
   var mode=(PlayAction)i;
   var item=new ToolStripMenuItem(Behaviors[i]){Checked=Slot.Action==mode};
   item.Click+=(o,e)=>{if(Slot.Action==mode)return;Slot.Action=mode;Change();DrawDetails();};
   menu.Items.Add(item);
  }
 }
 void PollStudio(){
  if(liveSettings==null || exiting)return;
  if(!TestMode && liveSettings.OverlayMode!=0 && overlay==null && pads.State==1)overlay=new KeyOverlay(pads,liveSettings);
  int latest=pads.Latest;
  if(latest-readHit>PadLink.Capacity)readHit=latest-PadLink.Capacity;
  while(readHit<latest){
   int bank,id,n;
   if(!pads.TryReadHit(++readHit,out bank,out id,out n) || bank<0 || bank>=liveSettings.SoundSets.Length || id<0 || id>=16)continue;
   var set=liveSettings.SoundSets[bank];
   var slot=set.Pads[id];
   if(n<0 || n>=slot.Voices.Count)continue;
   if(overlay!=null && bank==liveIndex)overlay.HighlightVoice(id,n);
   recent.Insert(0,new RecentVoice{Voice=slot.Voices[n].Copy(),Set=set.Name,Key=id,Volume=slot.Volume});
   if(recent.Count>30)recent.RemoveAt(30);
  }
  if(TestMode)return;
  TryReview();
  PollProfiles();
  if(overlay!=null)overlay.UpdateState(pads.State==1);
  PollRecording();
  if(liveSettings.AutoUpdate && DateTime.UtcNow.Ticks>=nextUpdate)ScheduleUpdate();
 }
 void ShowRecent(){
  var items=recent.ToArray();
  using(var dlg=EditorDialog("Recently played",536,382)){
   L(dlg,"Ctrl + Numpad Enter repeats the last voice in Sample Pad.",18,12,505,33,10,white,true);
   var list=Add(dlg,new ListBox{BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,Font=F(11),IntegralHeight=false,AccessibleName="Recent pad voices"},18,56,500,246);
   list.Items.AddRange(items);
   if(items.Length>0)list.SelectedIndex=0;
   else{list.Visible=false;L(dlg,"Play a pad to start your session history.",18,65,498,36,11,dim);}
   Action replay=()=>{
    var item=list.SelectedItem as RecentVoice;if(item==null)return;
    pads.Stop.Set();new Wave(item.Voice).Play(item.Voice,item.Volume,s.MasterVolume);
   };
   list.DoubleClick+=(o,e)=>Safe(replay);
   B(dlg,"Replay",18,326,104,36,replay).Enabled=items.Length>0;
   B(dlg,"Stop",130,326,82,36,StopSound);
   B(dlg,"Close",406,326,112,36,dlg.Close);
   dlg.ShowDialog(this);Wave.Stop();
  }
 }
 internal static List<LibrarySound[]> Duplicates(IEnumerable<LibrarySound> sounds,out int skipped){
  var groups=new Dictionary<string,List<LibrarySound>>();skipped=0;
  using(var sha=SHA256.Create()){
   foreach(var item in sounds){
    try{
     string id=Convert.ToBase64String(sha.ComputeHash(new Wave(item.Audio).data));
     if(!groups.ContainsKey(id))groups.Add(id,new List<LibrarySound>());
     groups[id].Add(item);
    }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}catch(InvalidDataException){skipped++;}
   }
  }
  return groups.Values.Where(g=>g.Count>1).Select(g=>g.ToArray()).ToList();
 }
 void FindDuplicates(){
  Catalog.Scan(s);int skipped=0;
  var clips=s.Library.ToArray();
  RunFileJob("Comparing library audio…","Duplicate scan",()=>Duplicates(clips,out skipped),groups=>{
   using(var dlg=EditorDialog("Duplicate sounds",554,402)){
    L(dlg,groups.Count+" matching groups    ·    "+skipped+" unreadable files",18,12,518,32,11,white,true);
    L(dlg,"Compares the full audio before trims. All files and assignments are kept.",18,44,518,33,9,dim);
    var list=Add(dlg,new ListBox{BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,Font=F(10),IntegralHeight=false,AccessibleName="Matching audio"},18,87,518,236);
    var entries=new List<LibrarySound>();
    for(int i=0;i<groups.Count;i++)foreach(var item in groups[i]){
     list.Items.Add((i+1)+"   ·   "+item.Audio.Title+"   /   "+Path.GetFileNameWithoutExtension(item.Audio.FileName).Substring(0,Math.Min(6,Path.GetFileNameWithoutExtension(item.Audio.FileName).Length)));
     entries.Add(item);
    }
    if(entries.Count>0)list.SelectedIndex=0;
    var open=B(dlg,"Show in library",18,346,170,36,()=>{
     focusedSound=entries[list.SelectedIndex].Audio.FileName;query="";filterCategory=null;onlyFavorites=false;
     index=3;libraryOpen=true;Draw();dlg.Close();
    });
    open.Enabled=entries.Count>0;
    B(dlg,"Close",418,346,118,36,dlg.Close);
    dlg.ShowDialog(this);
   }
  });
 }
 void ScheduleUpdate(){
  if(!liveSettings.AutoUpdate || checking)return;
  try{nextUpdate=File.GetLastWriteTimeUtc(Settings.Dir+"update.checked").AddDays(1).Ticks;}
  catch(Exception){nextUpdate=0;}
  if(nextUpdate<=DateTime.UtcNow.Ticks)CheckUpdate(false);
 }
 void CheckUpdate(bool manual){
  if(checking)return;
  checking=true;nextUpdate=DateTime.UtcNow.AddDays(1).Ticks;
  if(manual)note.Text="Checking GitHub for updates…";
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   Version version=null;
   try{version=StudioRelease.Latest();File.WriteAllText(Settings.Dir+"update.checked",version.ToString());}catch(Exception){}
   try{BeginInvoke(new Action(()=>{
    checking=false;
    if(exiting || tray==null)return;
    var current=typeof(Studio).Assembly.GetName().Version;
    if(manual){
     RefreshLabels();
     if(version==null){MessageBox.Show(this,"Could not reach GitHub. Try again later.","Check for updates");return;}
     if(version<=current){MessageBox.Show(this,"Studio "+current.ToString(3)+" is up to date.","Check for updates");return;}
     if(MessageBox.Show(this,"Studio "+version+" is available. Open the GitHub release page?","Update available",MessageBoxButtons.YesNo)==DialogResult.Yes)
      Safe(()=>Process.Start(StudioRelease.Page));
    }else if(liveSettings.AutoUpdate && version!=null && version>current)
     tray.ShowBalloonTip(6000,"Studio "+version+" is available","Choose Tools → Check for updates to view this release.",ToolTipIcon.Info);
   }));}catch(InvalidOperationException){}
  });
 }
}
