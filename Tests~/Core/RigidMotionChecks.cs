using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityMT;
static class RigidMotionChecks {
 static void Require(bool value,string label){if(!value)throw new InvalidDataException(label);}
 internal static int Run(string root){
  var all=new Dictionary<(string,string),byte[]>();
  foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){
   using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=entry.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path.Replace('/','\\'),new Bin(bytes).Text(0,4))]=bytes;}}
  }
  int clips=0,keyed=0,keys=0,rejected=0;
  foreach(var pair in new[]{("om510280","om510280",7,1,61),("om522120","om522121",4,2,31)}){
   var (name,modelName,expected,target,frameCount)=pair;string prefix="obj\\om\\"+name;
   var model=new RigidModel(all[(prefix+"\\model\\"+modelName,"MOD")]);var bytes=all[(prefix+"\\motion\\"+name,"LMT")];var motions=new RigidMotion(bytes,model).Motions;
   string motionPath=prefix+"\\motion\\"+name;
   var candidates=new[]{new KeyValuePair<string,byte[]>(motionPath,bytes),new KeyValuePair<string,byte[]>("invalid",new byte[8])};
   Require(RigidMotion.SelectUnique(model,candidates,out int compatible)==motionPath&&compatible==1,"Unique compatible LMT");
   Require(RigidMotion.SelectUnique(model,candidates.Concat(new[]{new KeyValuePair<string,byte[]>("other",bytes)}),out compatible)==null&&compatible==2,"Ambiguous compatible LMT");
   Require(RigidMotion.SelectUnique(model,candidates.Skip(1),out compatible)==null&&compatible==0,"No compatible LMT");
   Require(motions.Count==expected,"Motion count");clips+=motions.Count;
   foreach(var m in motions){Require(m.Tracks.Count==6,"Local TRS channels");foreach(var t in m.Tracks.Where(t=>t.Frames.Length>1)){Require(t.BoneId==target&&t.Channel==0&&m.FrameCount==frameCount&&t.Frames.Last()==frameCount-1,"Animated bone and timing");keyed++;keys+=t.Frames.Length;}}
   var b=new Bin(bytes);int table=b.I(b.I(8));foreach(var edit in new[]{(table+2,(byte)1),(table+3,(byte)254),(table+4,(byte)255)}){var bad=(byte[])bytes.Clone();bad[edit.Item1]=edit.Item2;try{new RigidMotion(bad,model);}catch(InvalidDataException){rejected++;continue;}throw new InvalidDataException("Malformed motion accepted");}
  }
  Require(clips==11&&keyed==6&&keys==275&&rejected==6,"Rigid motion totals");Console.WriteLine($"PASS {clips} clips, {keyed} keyed tracks, {keys} keys, {rejected} rejected mutations");return 0;
 }
}
