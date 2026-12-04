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
  int fixtures=0,indices=0,generators=0,joints=0,particles=0,life=0,movement=0,curves=0,internalRefs=0,scalarKeys=0,vectorKeys=0,scalarCurves=0,vectorCurves=0;var moveCounts=new Dictionary<string,int>();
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
   // DD71: independent byte checks and aggregate counts from check_effect_movement.py.
   var bin=new Bin(bytes);
   void RawFloats(SourceNode field,int offset,int count){Eq(field.offset==offset&&field.length==4*count&&field.floats!=null&&field.floats.Length==count,"DD71 field bounds "+field.name);for(int j=0;j<count;j++)Eq(field.floats[j]==bin.F(offset+4*j),"DD71 field value "+field.name);}
   foreach(var curve in Schemas("EFL_LIFE_CURVEFRAME (candidate)")){
    Eq(curve.length==48,"DD71 curve size");RawFloats(Field(curve,"LifeRateCurve.mX"),curve.offset,3);RawFloats(Field(curve,"LifeRateCurve.mY"),curve.offset+16,4);Eq(Field(curve,"LifeRateCurve.mLoopFlag").integer==bin.U32(curve.offset+12),"DD71 loop flag");curves++;
   }
   foreach(var move in nodes.Where(n=>n.kind=="effect movement layout")){
    moveCounts.TryGetValue(move.name,out int count);moveCounts[move.name]=count+1;
    var parent=Field(move,"EFL_MOVE_BASE extension");RawFloats(Field(parent,"Speed"),move.offset+40,2);RawFloats(Field(parent,"Gravity"),move.offset+48,2);
    if(move.name=="EFL_MOVE_ADD (candidate)")RawFloats(Field(Field(move,"EFL_MOVE_ADD extension"),"Acceleration"),move.offset+64,2);
    if(move.name=="EFL_MOVE_MUL (candidate)"||move.name=="EFL_MOVE_SPIN (candidate)")RawFloats(Field(Field(move,"EFL_MOVE_MUL extension"),"SpeedCoef"),move.offset+64,2);
    if(move.name=="EFL_MOVE_SPIN (candidate)")RawFloats(Field(Field(move,"EFL_MOVE_SPIN extension"),"CircleRadius"),move.offset+144,2);
    if(move.name=="EFL_MOVE_PATH_STRIP (candidate)"){var pathNode=Field(move,"PathStripPath");Eq(pathNode.offset==move.offset+128&&pathNode.length==64&&pathNode.resourcePath.StartsWith("effect/efs/"),"DD71 strip path");}
    foreach(var reference in nodes.Where(n=>n.parent==nodes.IndexOf(move)&&n.kind=="effect internal offset")){
     Eq(reference.length==2&&reference.integer==bin.U16(reference.offset),"DD71 offset source");var target=Field(reference,"Referenced byte (candidate)");Eq(target.offset==move.offset+reference.integer&&target.offset>=move.offset+move.length&&target.offset<nodes[move.parent].offset+nodes[move.parent].length,"DD71 bounded target");internalRefs++;
    }
   }
   foreach(var stream in nodes.Where(n=>n.kind=="effect movement keyframes")){
    int components=stream.name=="KEYFRAME_F32 (candidate)"?1:3,stride=4+8*components;
    uint word=bin.U32(stream.offset);int count=(int)(word&255);Eq(stream.length==4+count*stride,"DD72 bounded stream");
    var index=Field(stream,"KEYFRAME_INDEX");Eq(Field(index,"KeyframeNum").integer==count,"DD72 count");Eq(Field(index,"LoopFlag").integer==(word>>30&1),"DD72 loop");
    Eq(Field(index,"SingleParamFlag").integer==(word>>9&1),"DD72 single");
    int[] frames=components==1?new[]{0,15,36,50,77}:new[]{0,5,10};Eq(count==frames.Length,"DD72 sample count");
    for(int j=0;j<count;j++){var key=Field(stream,"Key "+j);int at=stream.offset+4+j*stride;Eq(key.offset==at&&key.length==stride&&Field(key,"Frame").integer==frames[j],"DD72 frame");
     if(components==1)RawFloats(Field(key,"Value base/range"),at+4,2);else{RawFloats(Field(key,"X base/range"),at+4,2);RawFloats(Field(key,"Y base/range"),at+12,2);RawFloats(Field(key,"Z base/range"),at+20,2);}}
    if(components==1){scalarCurves++;scalarKeys+=count;}else{vectorCurves++;vectorKeys+=count;var tail=Field(nodes[stream.parent],"Unresolved bytes after keyframes");Eq(tail.offset==stream.offset+stream.length&&tail.length==8,"DD72 opaque tail");}
   }
   particles+=Offsets("EFL_PARTICLE_COMMON (candidate prefix)","particles");life+=Offsets("EFL_LIFE_FRAME (candidate)","life");movement+=Offsets("EFL_MOVE_COMMON (candidate prefix)","movement");fixtures++;
  }
  Eq(scalarCurves==6&&vectorCurves==3&&scalarKeys==30&&vectorKeys==9,"DD72 corpus curve/key counts");
  // Direct decoder rejection tests, independent of archive loading.
  var synthetic=new byte[28];void Put(int offset,uint word){for(int i=0;i<4;i++)synthetic[offset+i]=(byte)(word>>(8*i));}
  Put(0,0x202);Put(16,1);
  int Decode(int length){var tree=new SourceTree(synthetic,"test");EffectParameterTrees.MovementKeys(tree,0,0,length,1);return tree.Nodes.Count(n=>n.kind=="effect movement keyframes");}
  Eq(Decode(28)==1&&Decode(27)==0,"DD72 synthetic bounds");Put(0,0x302);Eq(Decode(28)==0,"DD72 unsupported flags");Put(0,0x202);Put(16,0);Eq(Decode(28)==0,"DD72 duplicate frame");Put(16,1);Put(8,0x7fc00000);Eq(Decode(28)==0,"DD72 nonfinite");
  // DD86 synthetic payloads: the same bounded source decoder used by the importer.
  var auxiliary=new byte[512];
  void AuxPut(int offset,uint word,int width=4){for(int i=0;i<width;i++)auxiliary[offset+i]=(byte)(word>>(8*i));}
  AuxPut(60,368,2);AuxPut(62,400,2);AuxPut(66,448,2);AuxPut(448,0x40000202);AuxPut(452,0);AuxPut(456,0xff102030);AuxPut(460,0x80405060);AuxPut(464,1);AuxPut(472,0xffffffff);
  SourceTree AuxTree(){var t=new SourceTree(auxiliary,"test");EffectParameterTrees.ParticleAuxiliary(t,0,0,auxiliary.Length);return t;}
  var auxTree=AuxTree();Eq(auxTree.Nodes.Any(n=>n.name=="EFL_PARAM_LEVEL_CORRECTION"&&n.offset==368&&n.length==32),"DD86 correction");Eq(auxTree.Nodes.Any(n=>n.name=="EFL_PARAM_CULLING"&&n.offset==400&&n.length==48),"DD86 culling");Eq(auxTree.Nodes.Any(n=>n.kind=="effect particle colour keyframes"&&n.offset==448&&n.length==28),"DD86 colour framing");Eq(auxTree.Nodes.Any(n=>n.offset==456&&n.integer==0xff102030u),"DD86 packed word");
  AuxPut(396,4);Eq(!AuxTree().Nodes.Any(n=>n.name=="EFL_PARAM_LEVEL_CORRECTION"),"DD86 nested offset unsupported");AuxPut(396,0);AuxPut(404,0x7f800000);Eq(!AuxTree().Nodes.Any(n=>n.name=="EFL_PARAM_CULLING"),"DD86 nonfinite culling");AuxPut(404,0);AuxPut(464,0);Eq(!AuxTree().Nodes.Any(n=>n.kind=="effect particle colour keyframes"),"DD86 duplicate frames");AuxPut(464,1);AuxPut(68,448,2);Eq(!AuxTree().Nodes.Any(n=>n.kind=="effect particle colour keyframes"),"DD86 shared offset");
  Console.WriteLine($"PASS DD72: {scalarCurves+vectorCurves} movement curves, {scalarKeys+vectorKeys} keys and malformed stream rejection");
  Eq(curves==25&&internalRefs==12&&moveCounts.Count==4,"DD71 curve/reference counts");
  foreach(var pair in new Dictionary<string,int>{{"EFL_MOVE_ADD (candidate)",59},{"EFL_MOVE_MUL (candidate)",47},{"EFL_MOVE_PATH_STRIP (candidate)",8},{"EFL_MOVE_SPIN (candidate)",2}})Eq(moveCounts.TryGetValue(pair.Key,out int found)&&found==pair.Value,"DD71 movement count "+pair.Key);
  Console.WriteLine($"PASS DD71: {curves} lifetime curves; {moveCounts.Values.Sum()} movement layouts; {internalRefs} bounded internal offset candidates");
  Console.WriteLine($"PASS effect parameters: {fixtures} files; {indices} entries, {generators} generators, {joints} joints, {particles} particle prefixes, {life} life blocks, {movement} movement prefixes");return 0;
 }
}
