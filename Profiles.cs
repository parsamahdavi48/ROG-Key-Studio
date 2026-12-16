using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed class AppRule {
 public string Program,Set;
 public override string ToString(){return Program+"    →    "+Set;}
}
public partial class Settings {
 public bool AutoSets;
 public List<AppRule> Profiles=new List<AppRule>();
 public int MatchSet(string program){
  if(!AutoSets || String.IsNullOrWhiteSpace(program))return -1;
  var rule=Profiles.FirstOrDefault(r=>String.Equals(r.Program,program,StringComparison.OrdinalIgnoreCase));
  return rule==null?-1:Array.FindIndex(SoundSets,b=>b.Name==rule.Set);
 }
}

partial class Studio {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
 readonly int ownId=Process.GetCurrentProcess().Id;
 int lastApp,checkedApp;
 Settings liveSettings;
 void PollProfiles(){
  if(!liveSettings.AutoSets || !Enabled || dirty || !active || capture!=null)return;
  int now=Environment.TickCount;
  if(unchecked((uint)(now-checkedApp))<450)return;
  checkedApp=now;
  int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
  if(pid==0 || pid==ownId || pid==lastApp)return;
  lastApp=pid;
  try{
   using(var app=Process.GetProcessById(pid)){
    int match=liveSettings.MatchSet(app.ProcessName+".exe");
    if(match>=0 && match!=liveIndex)SelectLiveSet(match);
   }
  }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   catch(IOException){note.Text="Could not save the automatic set selection.";}
   catch(UnauthorizedAccessException){note.Text="Could not save the automatic set selection.";}
 }
 void EditProfiles(){
  using(var dlg=EditorDialog("Application profiles",554,437)){
   var enabledRules=Option(dlg,"Switch sets when the active app changes",18,13,508);
   enabledRules.Checked=s.AutoSets;
   L(dlg,"Switching never turns Sample Pad on. A manual choice stays until you switch apps. Profiles pause during editing.",20,45,511,52,10,dim);
   var programs=Add(dlg,new ListBox{BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,Font=F(11),IntegralHeight=false,AccessibleName="Profile rules"},20,107,512,151);
   foreach(var rule in s.Profiles)programs.Items.Add(rule);
   var app=Add(dlg,new TextBox{BackColor=tile,ForeColor=white,Font=F(10),AccessibleName="Application executable name"},20,273,181,29);
   B(dlg,"Browse…",208,270,98,32,()=>{
    using(var browse=new OpenFileDialog{Filter="Applications|*.exe"})
     if(browse.ShowDialog(dlg)==DialogResult.OK)app.Text=Path.GetFileName(browse.FileName);
   });
   var sets=Choice(dlg,"Use set",s.SoundSets.Select(t=>t.Name).ToArray(),s.SelectedSet,314,272,218);
   programs.SelectedIndexChanged+=(o,e)=>{
    var rule=programs.SelectedItem as AppRule;if(rule==null)return;
    app.Text=rule.Program;sets.SelectedItem=rule.Set;
   };
   B(dlg,"Add or update",20,318,158,36,()=>{
    string name=app.Text.Trim();
    if(!name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name+=".exe";
    if(name.Length<=4 || name.IndexOfAny(Path.GetInvalidFileNameChars())!=-1)throw new Exception("Enter a program name such as Discord.exe.");
    var old=programs.Items.Cast<AppRule>().FirstOrDefault(r=>String.Equals(name,r.Program,StringComparison.OrdinalIgnoreCase));
    if(old!=null)programs.Items.Remove(old);
    programs.SelectedIndex=programs.Items.Add(new AppRule{Program=name,Set=(string)sets.SelectedItem});
    enabledRules.Checked=true;
   });
   B(dlg,"Remove",187,318,112,36,()=>{if(programs.SelectedIndex>=0)programs.Items.RemoveAt(programs.SelectedIndex);});
   ConfirmButtons(dlg);
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   s.AutoSets=enabledRules.Checked;s.Profiles=programs.Items.Cast<AppRule>().ToList();Change();
  }
 }
}
