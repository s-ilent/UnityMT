using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
static class EffectParameterChecks {
 static void Eq(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void Floats(float[] actual,JsonElement expected,string message){Eq(actual!=null&&actual.Length==expected.GetArrayLength(),message);for(int i=0;i<actual.Length;i++)Eq(actual[i]==expected[i].GetSingle(),message);}
 internal static int Run(string expectedPath,string root){
  using var manifest=JsonDocument.Parse(File.ReadAllText(expectedPath));var all=new Dictionary<string,byte[]>();
  foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){
   using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var s=entry.Open())s.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){string path=resource.Path.Replace('/','\\');if(!path.StartsWith("effect\\efl\\",StringComparison.OrdinalIgnoreCase))continue;var bytes=arc.Read(resource);if(bytes.Length>=4&&new Bin(bytes).Text(0,4)=="EFL")all[path]=bytes;}}
  }
  int fixtures=0,indices=0,generators=0,joints=0,particles=0,life=0,movement=0;
  foreach(var e in manifest.RootElement.EnumerateArray()){
   string path=e.GetProperty("path").GetString();var bytes=all[path];Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==e.GetProperty("sha256").GetString(),"EFL source hash "+path);var tree=OtherResources.Build(bytes);var nodes=tree.Nodes;
   for(int i=0;i<nodes.Count;i++){var n=nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Node range "+path);}
   SourceNode[] Schemas(string name)=>nodes.Where(n=>n.kind=="effect schema"&&n.name==name).OrderBy(n=>n.offset).ToArray();
   SourceNode Field(SourceNode n,string name)=>nodes.Single(x=>x.parent==nodes.IndexOf(n)&&x.name==name);
   Eq(nodes.Count(n=>n.kind=="effect usage")==4*e.GetProperty("indices").GetArrayLength()+e.GetProperty("joints").GetArrayLength(),"Incoming reference count");
   var expectedUses=new List<(int source,int type,long target)>();int entryIndex=0;
   foreach(var entry in e.GetProperty("indices").EnumerateArray()){
    int at=48+16*entryIndex++;expectedUses.Add((at+8,entry[4].GetInt32(),entry[1].GetInt32()));expectedUses.Add((at+4,entry[2].GetInt32(),entry[3].GetInt32()));expectedUses.Add((at+8,entry[5].GetInt32(),entry[6].GetInt32()));expectedUses.Add((at+12,entry[7].GetInt32(),entry[9].GetInt32()));
   }
   foreach(var joint in e.GetProperty("joints").EnumerateArray())expectedUses.Add((48+16*entryIndex+4*joint.GetProperty("index").GetInt32(),-1,joint.GetProperty("offset").GetInt32()-48));
   foreach(var use in nodes.Where(n=>n.kind=="effect usage")){
    var source=nodes.Single(n=>n.parent==nodes.IndexOf(use)&&n.kind=="effect offset source");
    uint word=new Bin(bytes).U32(source.offset);
    Eq(source.length==4&&source.integer==use.integer&&(use.typeCode<0?word:word>>8)==use.integer,"Target offset source word");
    int expectedSource=use.name.Contains(": generator type ")?use.offset-8:use.offset;
    Eq(source.offset==expectedSource,"Target offset source location");
   }
   var actualUses=nodes.Where(n=>n.kind=="effect usage").Select(n=>(n.offset,n.typeCode,n.integer)).ToList();
   Eq(nodes.Where(n=>n.kind=="effect usage").All(n=>n.length==4),"Usage source word width");
   Eq(actualUses.OrderBy(x=>x.Item1).ThenBy(x=>x.Item2).ThenBy(x=>x.Item3).SequenceEqual(expectedUses.OrderBy(x=>x.source).ThenBy(x=>x.type).ThenBy(x=>x.target)),"Typed incoming references");
   var ix=Schemas("EFL_INDEX");var ii=e.GetProperty("indices");Eq(ix.Length==ii.GetArrayLength(),"Index count "+path);
   string[] names={"JointIndex","GeneratorParamOffset","ParticleType","ParticleParamOffset","GeneratorType","LifeType","LifeParamOffset","MoveType","ParticleAlternativeFlag","MoveParamOffset"};
   for(int i=0;i<ix.Length;i++){for(int j=0;j<names.Length;j++)Eq(Field(ix[i],names[j]).integer==ii[i][j].GetInt32(),"Index field "+names[j]);Eq(Field(ix[i],"Referenced joint "+ii[i][0].GetInt32()).integer==ii[i][0].GetInt32(),"Joint reference");}indices+=ix.Length;
   var gs=Schemas("EFL_GENERATOR");var ge=e.GetProperty("generators");Eq(gs.Length==ge.GetArrayLength(),"Generator count");for(int i=0;i<gs.Length;i++){var g=ge[i];Eq(gs[i].offset==g.GetProperty("offset").GetInt32(),"Generator offset");Eq(Field(gs[i],"ParticleNum").integer==g.GetProperty("particle_num").GetInt32(),"ParticleNum");Eq(Field(gs[i],"RandomNoNum").integer==g.GetProperty("random_count").GetInt32(),"Random count");Floats(Field(gs[i],"ParticleScale").floats,g.GetProperty("particle_scale"),"ParticleScale");Floats(Field(gs[i],"SetNum").floats,g.GetProperty("set_num"),"SetNum");}generators+=gs.Length;
   var js=Schemas("EFL_JOINT");var je=e.GetProperty("joints");Eq(js.Length==je.GetArrayLength(),"Joint count");for(int i=0;i<js.Length;i++){var j=je[i];Eq(js[i].offset==j.GetProperty("offset").GetInt32()&&Field(js[i],"JointIndex").integer==j.GetProperty("index").GetInt32(),"Joint index");Floats(Field(js[i],"Quat").floats,j.GetProperty("quat"),"Quat");Floats(Field(js[i],"SubQuat").floats,j.GetProperty("subquat"),"SubQuat");}joints+=js.Length;
   int Offsets(string name,string key){var found=Schemas(name);Eq(found.Select(n=>n.offset).SequenceEqual(e.GetProperty(key).EnumerateArray().Select(x=>x.GetInt32())),"Offsets "+key);return found.Length;}
   particles+=Offsets("EFL_PARTICLE_COMMON (candidate prefix)","particles");life+=Offsets("EFL_LIFE_FRAME (candidate)","life");movement+=Offsets("EFL_MOVE_COMMON (candidate prefix)","movement");fixtures++;
  }
  Console.WriteLine($"PASS effect parameters: {fixtures} files; {indices} entries, {generators} generators, {joints} joints, {particles} particle prefixes, {life} life blocks, {movement} movement prefixes");return 0;
 }
}
