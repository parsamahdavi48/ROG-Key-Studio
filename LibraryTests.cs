using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;

static class LibraryTests {
 static void Check(bool ok,string name){Tests.Check(ok,name);}
 public static void Run(){
  var s=Settings.Load();
  string root=Settings.Dir, pack=root+"Music.rogpack";
  string store=Path.Combine(root,"Sounds");Directory.CreateDirectory(store);
  string unused=Path.Combine(store,"Unused.wav");
  File.Copy(root+"fah.wav",unused,true);
  Catalog.Scan(s);Catalog.Scan(s);
  Check(s.Library.Count(x=>x.Audio.FileName=="fah.wav")==1 && s.Library.Any(x=>x.Audio.Title=="Unused"),"catalog includes unused and assigned audio, deduplicated");
  var item=s.Library.First(x=>x.Audio.Title=="Unused");item.Favorite=true;item.Category="Reactions";
  Check(item.Matches("eAct","Reactions",true) && !item.Matches("Used","Music",true),"case insensitive search and favorite filters");
  var old=s.Bank;int firstCount=s.SoundSets.Length;
  var clips=Enumerable.Range(1,18).Select(i=>new Clip{Title="Sound "+i,FileName="fah.wav"}).ToList();
  Catalog.Fill(s,clips,"Music");
  Check(s.SoundSets.Length==firstCount+2 && s.Bank!=old && s.Bank.Name=="Music (2)" && s.Bank.Pads[7].Sound.Title=="Sound 1" &&
   s.Bank.Pads[15].Sound.Title=="Sound 16" && s.SoundSets.Last().Pads[8].Sound.Title=="Sound 18","folder spillover, order, non-overwrite and names");
  Catalog.AppendSet(s,new PadSet{Name="Blank"});var blank=s.Bank;
  Catalog.Fill(s,clips.Take(1).ToList(),"Loop");
  Check(blank==s.Bank && s.Bank.Pads[7].Voices.Count==1,"empty set filled in place");
  var bank=s.Bank;
  using(var bmp=new Bitmap(80,40)){
   using(var g=Graphics.FromImage(bmp))g.Clear(Color.SkyBlue);
   bank.Artwork=Artwork.Thumbnail(bmp);
  }
  using(var icon=Artwork.BitmapFor(bank.Artwork,Color.Black))Check(icon!=null && icon.GetPixel(22,22).B>180,"thumbnail transport");
  var pad=bank.Pads[7];pad.Artwork="★";pad.Tint=0x508dd1;pad.Volume=61;
  pad.Add(new[]{new Clip{Title="Alternate",FileName="fah.wav",Start=15,End=163,MatchLevel=true,Fade=true},
   new Clip{Title="Second file",FileName=@"Sounds\Unused.wav"}});
  pad.Mode=VoiceMode.Shuffle;
  Check(bank.Copy("Twin").Artwork==bank.Artwork && pad.Copy().Tint==pad.Tint && pad.Copy().Artwork=="★","duplicate appearance");
  SoundPack.Export(bank,pack);
  Check(pad.Voices[0].FileName=="fah.wav","export never mutates live set");
  using(var f=File.OpenRead(pack))using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
   Check(zip.Entries.Count==3,"only two unique assets and one manifest");
   using(var r=new StreamReader(zip.GetEntry("set.xml").Open())){
    var xml=r.ReadToEnd();
    Check(!xml.Contains("Unused.wav") && !xml.Contains("fah.wav") && !xml.Contains("Reactions") && !xml.Contains("Launch") &&
     !xml.Contains("Library") && !xml.Contains("MasterVolume"),"no source paths, library or unrelated settings exported");
   }
  }
  var copied=SoundPack.Import(pack);var restored=copied.Pads[7];
  Check(copied.Artwork==bank.Artwork && restored.Artwork=="★" && restored.Tint==pad.Tint && restored.Volume==61 &&
   restored.Voices.Count==3 && restored.Mode==VoiceMode.Shuffle && restored.Voices[1].Start==15 &&
   restored.Voices[1].End==163 && restored.Voices[1].Fade && restored.Voices[1].MatchLevel,"multi-voice portable round trip");
  Check(restored.Voices[0].FileName==restored.Voices[1].FileName && restored.Voices[0].FileName!=restored.Voices[2].FileName &&
    new Wave(restored.Voices[0]).data.SequenceEqual(new Wave(pad.Voices[0]).data),"remapped audio and PCM integrity");
  int before=Directory.GetFiles(store).Length;
  foreach(string problem in new[]{"extra","missing","bad-wav","bad-reference","bad-xml"}){
   string file=root+problem+".rogpack";File.Copy(pack,file,true);
   using(var f=File.Open(file,FileMode.Open,FileAccess.ReadWrite))using(var zip=new ZipArchive(f,ZipArchiveMode.Update)){
    if(problem=="extra")zip.CreateEntry("../unrelated.txt");
    if(problem=="missing")zip.GetEntry("audio/0001.wav").Delete();
    if(problem=="bad-wav")using(var stream=zip.GetEntry("audio/0001.wav").Open())stream.WriteByte(0);
    if(problem.StartsWith("bad-") && problem!="bad-wav"){
     var meta=zip.GetEntry("set.xml");string xml;
     using(var reader=new StreamReader(meta.Open()))xml=reader.ReadToEnd();
     meta.Delete();
     using(var writer=new StreamWriter(zip.CreateEntry("set.xml").Open()))
      writer.Write(problem=="bad-reference"?xml.Replace("audio/0000.wav","../fah.wav"):"<!DOCTYPE broken><RogSoundPack/>");
    }
   }
   bool failed=false;
   try{SoundPack.Import(file);}catch(InvalidDataException){failed=true;}catch(InvalidOperationException){failed=true;}
   Check(failed && Directory.GetFiles(store).Length==before && !File.Exists(root+"unrelated.txt"),"reject bad pack and roll back "+problem);
  }
  var bytes=File.ReadAllBytes(root+"settings.xml");
  try{
   s.Theme=StudioTheme.Light;s.Save();var reloaded=Settings.Load();
   Check(reloaded.Theme==s.Theme && reloaded.Library.Any(i=>i.Favorite && i.Category=="Reactions") &&
    reloaded.Bank.Artwork==bank.Artwork && reloaded.Bank.Pads[7].Tint==pad.Tint,"visual and library settings persisted");
  }finally{File.WriteAllBytes(root+"settings.xml",bytes);}
  using(var link=new PadLink(Process.GetCurrentProcess().Id)){
   link.BeginPlayback(0,7,1200);int elapsed,duration;
   Check(link.Playing(0,out elapsed,out duration)==7 && duration==1200 && link.Playing(1,out elapsed,out duration)==-1,"progress scope");
   link.EndPlayback();Check(link.Playing(0,out elapsed,out duration)==-1,"progress cancellation");
  }
  Check(PackShell.LocalPath(pack) && !PackShell.LocalPath(@"\\external\pack.rogpack") && !PackShell.LocalPath(root+"unrelated.exe"),"pack file type");
  string channel="RogPackTests_"+Guid.NewGuid().ToString("N");
  var inbox=new PackInbox(channel);
  inbox.Start(pack);
  string received=null;
  Check(inbox.Next(out received) && received==pack,"pack on first launch");
  var next=root+"Studio ۲.rogpack";
  new PackInbox(channel).Forward(next);
  Check(SpinWait.SpinUntil(()=>inbox.Next(out received),3000) && received==next,"pack forwarded to running Studio");
  Console.WriteLine("Passed: library discovery, favorites, folder overflow, theme persistence, playback tracking, pack round trip, rejection and rollback");
 }
}

sealed partial class PadTile {
 public int ProgressPixels {get{return progress;}}
}

partial class Studio {
 void TestProgress(string snapshot){
  pads.State=1;
  pads.BeginPlayback(s.SelectedSet,1,1000);
  Thread.Sleep(120);PollPads();
  Tests.Check(tiles[1].ProgressPixels>0 && tiles[2].ProgressPixels<0,"playing key advances");
  Snapshot(snapshot);
  pads.EndPlayback();pads.State=0;PollPads();
  Tests.Check(tiles[1].ProgressPixels==-1,"stopped key progress resets");
 }
 void TestLibrary(bool import){
  libraryTab.PerformClick();
  Tests.Check(libraryOpen && soundList.Items.Count>0,"library reachable");
  var entry=PickedSound;entry.Category="FX";entry.Favorite=false;Favorite();
  query="fx";onlyFavorites=true;FilterLibrary();
  Tests.Check(soundList.Items.Count==1 && PickedSound==entry,"filtered library");
  query="no such sound";FilterLibrary();
  Tests.Check(emptyResults.Visible && !assignSound.Enabled && !previewSound.Enabled,"empty filter feedback");
  query="fx";FilterLibrary();
  int count=s.Bank.Pads[1].Voices.Count;
  draggingSound=entry;
  tiles[1].TestDrop(new DataObject(LibraryData,"sound"));draggingSound=null;
  Tests.Check(Slot.Voices.Count==count+1 && Slot.Voices.Last()!=entry.Audio,"dragged independent library assignment");
  query="";onlyFavorites=false;
  s.Bank.Artwork="♫";Slot.Artwork="★";Slot.Tint=0x3067bd;
  SelectTheme(StudioTheme.Light);
  TestProgress("LibraryLight");
  tabs[3].PerformClick();SelectTheme(StudioTheme.Dark);
  TestProgress("PadDark");
  SelectTheme(StudioTheme.ROG);
  int banks=s.SoundSets.Length;
  OpenPack(Settings.Dir+"Music.rogpack");
  var waiting=Stopwatch.StartNew();
  while(!Enabled && waiting.ElapsedMilliseconds<10000){Application.DoEvents();Thread.Sleep(20);}
  Tests.Check(s.SoundSets.Length==banks+1 && s.Bank.Pads[7].Artwork=="★" && dirty,"pack opened as new draft");
  Snapshot("Pack");
  if(import){
   var folder=Directory.CreateDirectory(Settings.Dir+"Collection").FullName;
   foreach(var name in new[]{"B","A"})File.Copy(Settings.Dir+"fah.wav",Path.Combine(folder,name+".wav"),true);
   tiles[1].TestDrop(new DataObject(DataFormats.FileDrop,new[]{folder}));

   var timer=Stopwatch.StartNew();
   while(!Enabled && timer.ElapsedMilliseconds<15000){Application.DoEvents();Thread.Sleep(20);}

   Tests.Check(Enabled && s.Bank.Name=="Collection" && s.Bank.Pads[7].Sound.Title=="A" && s.Bank.Pads[8].Sound.Title=="B","folder drop via FFmpeg");
   int before=Directory.GetFiles(Settings.Dir+"Sounds").Length;
   string bad=Path.Combine(folder,"broken.wav");
   File.WriteAllText(bad,"bad audio");
   bool failed=false;
   try{ConvertAudio(ConverterPath(),new[]{Path.Combine(folder,"A.wav"),bad});}
   catch(Exception e){failed=e.Message.Contains("Unable to import broken");}
   Tests.Check(failed && Directory.GetFiles(Settings.Dir+"Sounds").Length==before,"partial import removes only new files");
  }
  Console.WriteLine("Passed: library drag and filter, custom keypad, all three themes, pack draft and folder controls");
 }
}
