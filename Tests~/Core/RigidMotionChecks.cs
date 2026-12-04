using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class RigidMotionChecks {
 static void Require(bool value,string label){if(!value)throw new InvalidDataException(label);}
 // Synthetic local translation added to an otherwise original compatible clip.
 // Does not claim that the sampled prop originally translates.
 static void TestTranslation(byte[] original,RigidModel model,int target,int frameCount,int enc){
  var b=new Bin(original);int slot=Enumerable.Range(1,b.U16(6)-1).First(i=>b.I(b.I(8+4*i)+8)==frameCount);int off=b.I(8+4*slot),table=b.I(off),count=b.I(off+4);
  int p=Enumerable.Range(0,count).Select(i=>table+36*i).Single(q=>b.B(q+1)==1&&b.B(q+3)==target);Require(b.I(p+8)==0,"Expected constant translation fixture");
  int stride=enc==4?8:4,aux=original.Length,data=aux+32;var bytes=new byte[data+2*stride];Array.Copy(original,bytes,original.Length);
  void W(int at,int v){for(int i=0;i<4;i++)bytes[at+i]=(byte)(v>>(8*i));}
  void F(int at,float v)=>W(at,BitConverter.SingleToInt32Bits(v));
  void Key(int at,int x,int y,int z,int dt){int[] v={x,y,z,dt};for(int i=0;i<4;i++){if(enc==4){bytes[at+2*i]=(byte)v[i];bytes[at+2*i+1]=(byte)(v[i]>>8);}else bytes[at+i]=(byte)v[i];}}
  bytes[p]=(byte)enc;W(p+8,2*stride);W(p+12,data);W(p+32,aux);
  for(int i=0;i<3;i++){F(aux+4*i,10);F(aux+16+4*i,b.F(p+16+4*i));}
  Key(data,8,8,8,frameCount-1);Key(data+stride,enc==4?65528:248,8,8,0);
  var track=new RigidMotion(bytes,model).Motions.Single(m=>m.Slot==slot).Tracks.Single(t=>t.BoneId==target&&t.Channel==1);
  Require(track.Frames.SequenceEqual(new[]{0,frameCount-1})&&Math.Abs(track.Values[1][0]-track.Values[0][0]-10)<0.0001,"Keyed translation endpoints");
  F(p+16,b.F(p+16)+1000);try{new RigidMotion(bytes,model);}catch(InvalidDataException){return;}throw new InvalidDataException("Mismatched translation reference accepted");
 }
 internal static int Run(string root){
  var all=new Dictionary<(string,string),byte[]>();
  foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){
   using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=entry.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path.Replace('/','\\'),new Bin(bytes).Text(0,4))]=bytes;}}
  }
  int clips=0,keyed=0,keys=0,rejected=0;
  foreach(var pair in new[]{("om510280","om510280",7,1,61),("om522120","om522121",4,2,31)}){
   var (name,modelName,expected,target,frameCount)=pair;string prefix="obj\\om\\"+name;
   var model=new RigidModel(all[(prefix+"\\model\\"+modelName,"MOD")]);var bytes=all[(prefix+"\\motion\\"+name,"LMT")];var motions=new RigidMotion(bytes,model).Motions;
   var opts=new JsonSerializerOptions{IncludeFields=true};var source=OtherResources.Build(bytes).Nodes.ToArray();var graph=MotionSourceGraph.Build(source);
   var savedNodes=JsonSerializer.Deserialize<SourceNode[]>(JsonSerializer.Serialize(source,opts),opts);var savedGraph=JsonSerializer.Deserialize<MotionSourceGraph>(JsonSerializer.Serialize(graph,opts),opts);
   var roundtrip=new RigidMotion(savedNodes,savedGraph,model).Motions;Require(roundtrip.Count==motions.Count,"Graph-only clip count");for(int i=0;i<motions.Count;i++){Require(roundtrip[i].Slot==motions[i].Slot&&roundtrip[i].FrameCount==motions[i].FrameCount&&roundtrip[i].Tracks.Count==motions[i].Tracks.Count,"Graph-only clip identity");for(int j=0;j<motions[i].Tracks.Count;j++){var a=motions[i].Tracks[j];var btrack=roundtrip[i].Tracks[j];Require(a.BoneId==btrack.BoneId&&a.Channel==btrack.Channel&&a.Frames.SequenceEqual(btrack.Frames)&&a.Values.SelectMany(v=>v).SequenceEqual(btrack.Values.SelectMany(v=>v)),"Graph-only curve equivalence");}}

   string motionPath=prefix+"\\motion\\"+name;
   var ompp=new ObjectParameters(all[("obj\\om\\ompp\\omp"+modelName.Substring(2),"OMPP")]);
   Require(ompp.Motion.Matches(motionPath,0x76820d81u)&&!ompp.Motion.Matches(motionPath,0)&&!ompp.Motion.Matches(motionPath+"_other",0x76820d81u),"Authored OMPP motion hash/type");
   var candidates=new[]{new KeyValuePair<string,byte[]>(motionPath,bytes),new KeyValuePair<string,byte[]>("invalid",new byte[8])};
   Require(RigidMotion.SelectUnique(model,candidates,out int compatible)==motionPath&&compatible==1,"Unique compatible LMT");
   Require(RigidMotion.SelectUnique(model,candidates.Concat(new[]{new KeyValuePair<string,byte[]>("other",bytes)}),out compatible)==null&&compatible==2,"Ambiguous compatible LMT");
   Require(RigidMotion.SelectUnique(model,candidates.Skip(1),out compatible)==null&&compatible==0,"No compatible LMT");
   Require(motions.Count==expected,"Motion count");clips+=motions.Count;
   foreach(var m in motions){Require(m.Tracks.Count==6,"Local TRS channels");foreach(var t in m.Tracks.Where(t=>t.Frames.Length>1)){Require(t.BoneId==target&&t.Channel==0&&m.FrameCount==frameCount&&t.Frames.Last()==frameCount-1,"Animated bone and timing");keyed++;keys+=t.Frames.Length;}}
   foreach(int enc in new[]{4,5})TestTranslation(bytes,model,target,frameCount,enc);
   var b=new Bin(bytes);int table=b.I(b.I(8));foreach(var edit in new[]{(table+2,(byte)1),(table+3,(byte)254),(table+4,(byte)255)}){var bad=(byte[])bytes.Clone();bad[edit.Item1]=edit.Item2;try{new RigidMotion(bad,model);}catch(InvalidDataException){rejected++;continue;}throw new InvalidDataException("Malformed motion accepted");}
  }
  Require(clips==11&&keyed==6&&keys==275&&rejected==6,"Rigid motion totals");Console.WriteLine($"PASS {clips} clips, {keyed} keyed tracks, {keys} keys, {rejected} rejected mutations; four synthetic translation cases and four mismatched references");return 0;
 }
}
