using System;
using System.Linq;
using System.Collections.Generic;
class Tests {
 static void Main(){
  var s=Settings.Load();
  var c=s.Keys[0].Single;
  if(!s.Enabled || s.Keys[0].Mode!=1 || c.FileName!="fah.wav" || s.Keys[1].Mode!=0 || s.Keys[2].Mode!=0)throw new Exception("Incorrect first-run configuration");
  var wave=new Wave(c);
  if(!wave.Render(c,100).Skip(44).SequenceEqual(wave.data))throw new Exception("Default sound changed");
  var log=new List<int>();
  var g=new Gesture{Test=log.Add};
  g.Input(true,0);g.Input(false,50);
  s.Keys[1].Mode=s.Keys[2].Mode=1;s.Save();
  g.Input(true,100);g.Input(false,150);g.Tick(451);
  g.Input(true,500);g.Input(false,540);g.Input(true,700);g.Input(false,750);
  g.Input(true,1000);g.Tick(1600);g.Input(false,1700);
  s.Enabled=false;s.Save();g.Input(true,2000);g.Input(false,2010);g.Tick(2400);
  if(!log.SequenceEqual(new[]{0,0,1,2}))throw new Exception("Gesture test failed");
  Console.WriteLine("Audio and gesture checks passed");
 }
}
