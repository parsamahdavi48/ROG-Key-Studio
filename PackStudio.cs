using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Opening a pack from Explorer also works with a hidden, already-running
// tray instance. Accept local file paths only, scoped to this user/session.
static class PackShell {
 const string Program="ROGKeyStudio.SoundPack";
 static readonly SecurityIdentifier user=WindowsIdentity.GetCurrent().User;
 public static readonly PackInbox Inbox=new PackInbox("RogKeyPack_"+user.Value+"_"+Process.GetCurrentProcess().SessionId);
 [DllImport("shell32.dll")]
 static extern void SHChangeNotify(int action,uint flags,IntPtr first,IntPtr second);
 public static void Register(){
  using(var ext=Registry.ClassesRoot.OpenSubKey(".rogpack")){
   string current=ext==null?null:ext.GetValue("") as string;
   if(!String.IsNullOrEmpty(current) && current!=Program)throw new InvalidOperationException("Another app already opens .rogpack files. Use Import pack instead.");
  }
  using(var root=Registry.CurrentUser.CreateSubKey(@"Software\Classes")){
   using(var key=root.CreateSubKey(Program)){
    key.SetValue("","ROG Key Studio sound pack");
    using(var icon=key.CreateSubKey("DefaultIcon"))icon.SetValue("","\""+Application.ExecutablePath+"\",0");
    using(var open=key.CreateSubKey(@"shell\open\command"))open.SetValue("","\""+Application.ExecutablePath+"\" --pack \"%1\"");
   }
   using(var extension=root.CreateSubKey(".rogpack"))extension.SetValue("",Program);
  }
  SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
 }
 public static bool LocalPath(string path){
  return SoundPack.IsPack(path) && path.Length>=4 && path.Length<=30000 && Char.IsLetter(path[0]) &&
    path[1]==':' && path[2]=='\\' && path.IndexOf(':',2)<0 && path.IndexOfAny(Path.GetInvalidPathChars())<0;
 }
}

sealed class PackInbox {
 readonly string pipeName;
 readonly ConcurrentQueue<string> requests=new ConcurrentQueue<string>();
 public PackInbox(string name){pipeName=name;}
 public void Forward(string path){
  using(var pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)){
   pipe.Connect(3000);
   byte[] bytes=Encoding.Unicode.GetBytes(path);
   using(var writer=new BinaryWriter(pipe)){writer.Write((ushort)bytes.Length);writer.Write(bytes);}
  }
 }
 public void Start(string initial){
  if(initial!=null)requests.Enqueue(initial);
  var user=WindowsIdentity.GetCurrent().User;
  new Thread(delegate(){
   var acl=new PipeSecurity();
   acl.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
   for(;;){
    try{
     using(var pipe=new NamedPipeServerStream(pipeName,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.None,4096,4096,acl)){
      pipe.WaitForConnection();
      using(var reader=new BinaryReader(pipe)){
       int length=reader.ReadUInt16();
       byte[] bytes=reader.ReadBytes(length);
       if(length!=bytes.Length || length%2!=0)continue;
       string path=Encoding.Unicode.GetString(bytes);
       if(PackShell.LocalPath(path))requests.Enqueue(path);
      }
     }
    }catch(IOException){Thread.Sleep(100);}
     catch(UnauthorizedAccessException){return;}
   }
  }){Name="Sound pack requests",IsBackground=true}.Start();
 }
 public bool Next(out string path){return requests.TryDequeue(out path);}
}

partial class Studio {
 void PackMenu(ContextMenuStrip menu){
  MenuAction(menu,"Import pack…",()=>{
   using(var d=new OpenFileDialog{Filter="ROG sound packs|*.rogpack"})if(d.ShowDialog(this)==DialogResult.OK)OpenPack(d.FileName);
  });
  MenuAction(menu,"Export trimmed clips only…",()=>SavePack(true));
  MenuAction(menu,"Export full recordings…",()=>SavePack(false));
  menu.Items.Add(new ToolStripSeparator());
  MenuAction(menu,"Enable double-click opening",()=>{PackShell.Register();note.Text="Studio can now open .rogpack files from Explorer.";});
 }
 void PollPackRequests(){
  string path;
  if(Enabled && !exiting && PackShell.Inbox.Next(out path)){Open();Safe(()=>OpenPack(path));}
 }
 void SavePack(bool trimmedOnly){
  var bank=s.Bank.Copy(s.Bank.Name);
  string label=new string(bank.Name.Select(ch=>Path.GetInvalidFileNameChars().Contains(ch)?'_':ch).ToArray());
  using(var d=new SaveFileDialog{Title=trimmedOnly?"Export just the audio inside each trim":"Export set with full audio, including trimmed sections",Filter="ROG sound packs|*.rogpack",DefaultExt="rogpack",AddExtension=true,FileName=label+".rogpack",OverwritePrompt=true}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   string path=d.FileName;
   RunPack("Exporting sound pack…",()=>{SoundPack.Export(bank,path,trimmedOnly);return null;});
  }
 }
 void OpenPack(string path){
  if(!SoundPack.IsPack(path))throw new Exception("Choose a .rogpack file.");
  RunPack("Importing sound pack…",()=>SoundPack.Import(path));
 }
 void AcceptPack(PadSet bank){
  Catalog.AppendSet(s,bank);
  Catalog.Remember(s,bank.Pads.SelectMany(p=>p.Voices));
  index=3;libraryOpen=false;padIndex=7;voiceIndex=Slot.SingleIndex;
  Change();Draw();note.Text="Imported as a new set. Click Apply to save it.";
 }
 void RunPack(string message,Func<PadSet> work){
  RunFileJob(message,"Sound pack",work,bank=>{
   if(bank!=null)AcceptPack(bank);
   else note.Text="Sound pack exported."+(dirty?"   ·   Unapplied changes":"");
  });
 }
}
