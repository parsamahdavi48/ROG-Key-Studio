using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

public partial class Settings {
 public byte[] Snapshot(){
  using(var bytes=new MemoryStream()){xml.Serialize(bytes,this);return bytes.ToArray();}
 }
 public static Settings Restore(byte[] snapshot){
  using(var bytes=new MemoryStream(snapshot)){
   var config=(Settings)xml.Deserialize(bytes);config.InitializePads();return config;
  }
 }
 public void WriteDraft(){
  var temp=Dir+"studio.draft.pending";var path=Dir+"studio.draft";
  File.WriteAllBytes(temp,Snapshot());
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
}

sealed class EditHistory {
 readonly List<byte[]> steps=new List<byte[]>();
 int index;
 string group;
 int when;
 public bool CanUndo {get{return index>0;}}
 public bool CanRedo {get{return index<steps.Count-1;}}
 public void Reset(Settings value){steps.Clear();steps.Add(value.Snapshot());index=0;group=null;}
 public void Remember(Settings value,string edit){
  var snapshot=value.Snapshot();
  if(steps.Count==0){Reset(value);return;}
  if(steps[index].SequenceEqual(snapshot))return;
  if(CanRedo)steps.RemoveRange(index+1,steps.Count-index-1);
  int now=Environment.TickCount;
  if(edit!=null && group==edit && index>0 && unchecked((uint)(now-when))<650)steps[index]=snapshot;
  else{steps.Add(snapshot);index++;}
  when=now;group=edit;
  while(steps.Count>2 && (steps.Count>51 || steps.Sum(x=>(long)x.Length)>32*1024*1024)){steps.RemoveAt(0);index--;}
 }
 public Settings Move(int amount){
  if(index+amount<0 || index+amount>=steps.Count)throw new InvalidOperationException();
  group=null;index+=amount;return Settings.Restore(steps[index]);
 }
}

partial class Studio {
 readonly EditHistory edits=new EditHistory();
 Button undoButton,redoButton;
 readonly Timer draftTimer=new Timer{Interval=400};
 bool recoveryChecked;
 void SetupHistory(){
  undoButton=B(this,"Undo",670,628,78,40,()=>StepEdit(-1));
  redoButton=B(this,"Redo",756,628,78,40,()=>StepEdit(1));
  draftTimer.Tick+=(o,e)=>SaveDraft();
 }
 void ShowHistory(){undoButton.Enabled=edits.CanUndo;redoButton.Enabled=edits.CanRedo;}
 void ResetHistory(){edits.Reset(s);ShowHistory();}
 void SaveDraft(){
  draftTimer.Stop();
  if(!dirty)return;
  try{s.WriteDraft();}
  catch(Exception){note.Text="Draft could not be saved. Check folder permissions.";}
 }
 void ClearDraft(){
  draftTimer.Stop();
  try{File.Delete(Settings.Dir+"studio.draft");}
  catch(Exception){note.Text="Could not remove the previous draft.";}
 }
 void RecoverDraft(){
  if(recoveryChecked)return;
  recoveryChecked=true;
  string path=Settings.Dir+"studio.draft";
  if(!File.Exists(path))return;
  try{
   var config=Settings.Restore(File.ReadAllBytes(path));
   if(MessageBox.Show(this,"Restore your unsaved edits? Choosing No discards the recovery draft. The live set stays unchanged until Apply.",
      "Recover studio edits",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
    s=config;index=3;libraryOpen=false;voiceIndex=Slot.SingleIndex;SyncAudio();RefreshTheme();Change();
   }else ClearDraft();
  }catch(Exception){note.Text="Could not read studio.draft. Saved settings are still active.";}
 }
 void StepEdit(int direction){
  if(!Enabled || (direction<0?!edits.CanUndo:!edits.CanRedo))return;
  s=edits.Move(direction);
  selected=0;voiceIndex=Slot.SingleIndex;dirty=true;
  SyncAudio();RefreshTheme();ShowHistory();SaveDraft();
 }
 void Revert(){
  s=Settings.Load();dirty=false;selected=0;voiceIndex=Slot.SingleIndex;
  SyncAudio();RefreshTheme();ClearDraft();ResetHistory();
 }
 protected override bool ProcessCmdKey(ref Message message,Keys keys){
  if(keys==(Keys.Control|Keys.Z)){StepEdit(-1);return true;}
  if(keys==(Keys.Control|Keys.Y) || keys==(Keys.Control|Keys.Shift|Keys.Z)){StepEdit(1);return true;}
  return base.ProcessCmdKey(ref message,keys);
 }
 void Change(string group=null){
  dirty=true;edits.Remember(s,group);ShowHistory();RefreshLabels();
  draftTimer.Stop();draftTimer.Start();
 }
}
