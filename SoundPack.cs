using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Serialization;

[XmlRoot("RogSoundPack")]
public sealed class PackManifest {
 public int Version;
 public PadSet Set;
}

// A pack has no execution or launch actions. Only its declared 16-pad
// layout and canonical PCM assets can enter the app, under fresh local IDs.
static class SoundPack {
 const int MaxClip=64*1024*1024,MaxTotal=256*1024*1024,MaxXml=2*1024*1024,MaxVoices=1024;
 static readonly XmlSerializer serializer=new XmlSerializer(typeof(PackManifest));
 public static bool IsPack(string path){
  return !String.IsNullOrWhiteSpace(path) && path.EndsWith(".rogpack",StringComparison.OrdinalIgnoreCase);
 }
 static void Require(bool condition,string message){
  if(!condition)throw new InvalidDataException(message);
 }
 static IEnumerable<Clip> Voices(PadSet set){return set.Pads.SelectMany(p=>p.Voices);}
 static void Validate(PadSet set){
  Require(set!=null && !String.IsNullOrWhiteSpace(set.Name) && set.Name.Length<=80 &&
          set.Pads!=null && set.Pads.Length==16 && Artwork.Valid(set.Artwork),"Invalid set or icon.");
  foreach(var slot in set.Pads){
   Require(slot!=null && slot.Voices!=null && slot.Volume>=0 && slot.Volume<=100 &&
           slot.Tint>=-1 && slot.Tint<=0xffffff && Artwork.Valid(slot.Artwork) &&
           slot.SingleIndex>=0 && slot.SingleIndex<Math.Max(1,slot.Voices.Count),"Invalid pad settings.");
   foreach(var c in slot.Voices)Require(c!=null && !String.IsNullOrWhiteSpace(c.FileName) &&
    c.Title!=null && c.Title.Length<=512 && c.Start>=0 && (c.End==0 || c.End>c.Start),"Invalid voice settings.");
  }
  Require(Voices(set).Count()<=MaxVoices,"A pack can contain up to 1,024 voices.");
 }
 static string AssetName(int n){return "audio/"+n.ToString("D4",System.Globalization.CultureInfo.InvariantCulture)+".wav";}
 static void Write(ZipArchive zip,string name,byte[] bytes){
  using(var output=zip.CreateEntry(name,CompressionLevel.Optimal).Open())output.Write(bytes,0,bytes.Length);
 }
 static byte[] Read(ZipArchiveEntry entry,int max){
  Require(entry!=null && entry.Length>0 && entry.Length<=max,"Missing or oversized pack entry.");
  byte[] bytes=new byte[(int)entry.Length];
  using(var stream=entry.Open()){
   int offset=0;
   while(offset<bytes.Length){
    int n=stream.Read(bytes,offset,bytes.Length-offset);
    Require(n>0,"Incomplete sound pack.");
    offset+=n;
   }
   Require(stream.ReadByte()==-1,"Unexpected data in sound pack.");
  }
  return bytes;
 }
 static void ValidateTrim(Clip voice,int bytes){
  int len=(int)Math.Ceiling((bytes-44)/88.2);
  Require(voice.Start<len && voice.End<=len,"A voice is trimmed outside its audio.");
 }
 public static void Export(PadSet source,string path,bool trimmedOnly=false){
  Require(IsPack(path),"Choose a .rogpack filename.");
  var set=source.Copy(source.Name);Validate(set);
  string temp=path+"."+Guid.NewGuid().ToString("N")+".new";
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
   using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
    long total=0;
    int nextAsset=0;
    var groups=Voices(set).GroupBy(c=>new{Path=c.FileName.ToUpperInvariant(),Start=trimmedOnly?c.Start:0,End=trimmedOnly?c.End:0}).ToArray();
    foreach(var group in groups){
     string file=group.First().FileName;
     string name=AssetName(nextAsset++);
     Require(file=="fah.wav" || file=="chime.wav" ||
       (String.Equals(Path.GetDirectoryName(file),"Sounds",StringComparison.OrdinalIgnoreCase) &&
       String.Equals(Path.GetExtension(file),".wav",StringComparison.OrdinalIgnoreCase)),"Export only supports local Studio audio.");
     var info=new FileInfo(Path.Combine(Settings.Dir,file));
     Require(info.Exists,"Missing audio. Replace the missing sound before exporting.");
     Require(info.Length<=(trimmedOnly?2*MaxClip:MaxClip) && (info.Attributes&FileAttributes.ReparsePoint)==0,"Use a local sound up to 64 MB, or up to 128 MB when exporting trimmed clips.");
     // Rebuild the WAV header to avoid carrying tags and original file paths.
     var original=new Wave(group.First());
     foreach(var clip in group)ValidateTrim(clip,original.data.Length+44);
     byte[] canonical=original.Render(new Clip{Start=group.Key.Start,End=group.Key.End},100);
     Require(canonical.Length<=MaxClip,"Each exported sound must be 64 MB or smaller.");
     total+=canonical.Length;
     Require(total<=MaxTotal,"The pack exceeds 256 MB of uncompressed audio.");
     Write(zip,name,canonical);
     foreach(var clip in group){
      if(trimmedOnly){clip.Start=0;clip.End=0;}
      clip.FileName=name;
     }
    }
    using(var meta=new MemoryStream()){
     serializer.Serialize(meta,new PackManifest{Version=set.Pads.Any(p=>p.Action!=PlayAction.Restart)?2:1,Set=set});
     Require(meta.Length<=MaxXml,"The sound set description is too large.");
     Write(zip,"set.xml",meta.ToArray());
    }
   }
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void CheckWav(byte[] bytes){
  Require(bytes.Length>=46 && bytes.Length%2==0,"Invalid WAV length.");
  using(var r=new BinaryReader(new MemoryStream(bytes))){
   Require(r.ReadInt32()==0x46464952 && r.ReadInt32()==bytes.Length-8 && r.ReadInt32()==0x45564157 &&
           r.ReadInt32()==0x20746d66 && r.ReadInt32()==16 && r.ReadInt16()==1 && r.ReadInt16()==1 &&
           r.ReadInt32()==44100 && r.ReadInt32()==88200 && r.ReadInt16()==2 && r.ReadInt16()==16 &&
           r.ReadInt32()==0x61746164 && r.ReadInt32()==bytes.Length-44,"Unsupported pack audio. Use a Studio-exported pack.");
  }
 }
 public static PadSet Import(string path){
  Require(IsPack(path) && File.Exists(path),"Choose an existing .rogpack file.");
  Require(new FileInfo(path).Length<=MaxTotal+2*MaxXml,"Sound pack is too large.");
  var created=new List<string>();
  try{
   using(var input=File.OpenRead(path))
   using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){
    Require(zip.Entries.Count<=MaxVoices+1,"Too many files in sound pack.");
    var meta=Read(zip.GetEntry("set.xml"),MaxXml);
    PackManifest manifest;
    var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MaxXml};
    using(var reader=XmlReader.Create(new MemoryStream(meta),options))manifest=(PackManifest)serializer.Deserialize(reader);
    Require(manifest!=null && (manifest.Version==1 || manifest.Version==2),"Unsupported sound pack version.");
    var set=manifest.Set;Validate(set);
    var files=Voices(set).GroupBy(c=>c.FileName,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.ToArray());
    Require(zip.Entries.Count==files.Count+1,"Unexpected or duplicate pack entries.");
    long total=0;
    for(int i=0;i<files.Count;i++){
     string key=AssetName(i);
     var asset=zip.GetEntry(key);
     Require(files.ContainsKey(key) && asset!=null,"Invalid audio reference in pack.");
     total+=asset.Length;
     Require(asset.Length<=MaxClip && total<=MaxTotal,"Pack exceeds audio size limits.");
     foreach(var clip in files[key])ValidateTrim(clip,(int)asset.Length);
    }
    // Never extract by archive name. Roll back only new files from this attempt.
    Directory.CreateDirectory(Path.Combine(Settings.Dir,"Sounds"));
    for(int i=0;i<files.Count;i++){
     string key=AssetName(i);
     byte[] audio=Read(zip.GetEntry(key),MaxClip);
     CheckWav(audio);
     string relative=Path.Combine("Sounds",Guid.NewGuid().ToString("N")+".wav");
     string full=Path.Combine(Settings.Dir,relative);
     using(var output=new FileStream(full,FileMode.CreateNew,FileAccess.Write)){
      created.Add(full);output.Write(audio,0,audio.Length);
     }
     foreach(var clip in files[key])clip.FileName=relative;
    }
    return set;
   }
  }catch{
   foreach(string f in created)try{File.Delete(f);}catch(IOException){}catch(UnauthorizedAccessException){}
   throw;
  }
 }
}
