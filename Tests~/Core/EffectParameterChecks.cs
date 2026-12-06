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
  int fixtures=0,indices=0,generators=0,joints=0,particles=0,life=0,movement=0,curves=0,internalRefs=0,scalarKeys=0,vectorKeys=0,scalarCurves=0,vectorCurves=0;var moveCounts=new Dictionary<string,int>();int sizeStreams=0,intensityStreams=0,subclasses=0,subRefs=0,flareRecords=0,placeColorKeys=0,scrollRecords=0,fixEnds=0,lengths=0,lineRotKeys=0,lineLengthKeys=0;
  foreach(var e in manifest.RootElement.EnumerateArray()){
   string path=e.GetProperty("path").GetString();var bytes=all[path];Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==e.GetProperty("sha256").GetString(),"EFL source hash "+path);var tree=OtherResources.Build(bytes);var nodes=tree.Nodes;
   for(int i=0;i<nodes.Count;i++){var n=nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Node range "+path);}
   foreach(var reference in nodes.Where(n=>n.kind=="parameter span reference")){
    Eq(reference.targetNode>0&&reference.targetNode<=nodes.Count,"DD94 resolved span");var target=nodes[reference.targetNode-1];
    Eq(target.kind=="parameter block"&&target.offset==reference.offset&&target.length==reference.length,"DD94 canonical span identity");
   }
   // DD95: all source entries survive independently of preview support.
   var graph=EffectSourceGraph.Build(nodes.ToArray());var bin=new Bin(bytes);
   var typedRecords=EffectRecordGraph.Build(bytes,nodes.ToArray(),"EFL",graph);
   Eq(typedRecords.sourceTreeFramed&&typedRecords.indices.Length==graph.entries.Length&&typedRecords.blocks.Length==graph.blockNodes.Length,"Typed effect record coverage");
   foreach(var row in typedRecords.indices){
    Eq(row.rawWords.Length==4&&row.offset==48+16*row.index,"Typed original descriptor");
    for(int j=0;j<4;j++)Eq(unchecked((uint)row.rawWords[j])==bin.U32(row.offset+4*j),"Descriptor word parity");
   }
   foreach(var curve in typedRecords.curves){
    Eq(curve.count==curve.keys.Length&&curve.headerWord==unchecked((int)bin.U32(curve.offset)),"Typed curve header and count");
    if(curve.encoding=="Place colour keyframes")Eq(curve.packedColor&&curve.components==0,"Typed place colour is packed, not scalar");
    if(curve.encoding=="Line rotation keyframes"||curve.encoding=="Line length keyframes")Eq(!curve.packedColor&&curve.components==(curve.encoding=="Line rotation keyframes"?3:1),"Typed line stream components");
    foreach(var key in curve.keys){
     Eq(unchecked((uint)key.frameWord)==bin.U32(key.offset),"Typed frame bits");
     for(int j=0;j<key.payloadWords.Length;j++)Eq(unchecked((uint)key.payloadWords[j])==bin.U32(key.offset+4+4*j),"Typed key payload parity");
    }
   }
   Eq(typedRecords.curves.Length==nodes.Count(n=>n.kind=="effect movement keyframes"||n.kind=="effect particle keyframes"||n.kind=="effect particle colour keyframes"||n.kind=="effect subclass keyframes"),"Typed curve coverage");
   Eq(graph.entries.Length==bin.U16(16)&&graph.jointNodes.Length==bin.U16(18),"DD95 complete entry and joint tables");
   Eq(graph.blockNodes.Distinct().Count()==graph.blockNodes.Length,"DD95 canonical blocks unique");
   for(int index=0;index<graph.entries.Length;index++){
    var entry=graph.entries[index];int at=48+16*index;uint a=bin.U32(at),c=bin.U32(at+4),d=bin.U32(at+8),m=bin.U32(at+12);
    Eq(entry.index==index&&nodes[entry.entryNode-1].offset==at&&entry.jointIndex==(a&255)&&entry.generatorType==(d&15)&&entry.particleType==(c&255)&&entry.lifeType==((d>>4)&15)&&entry.moveType==(m&15)&&entry.alternativeFlag==((m>>4)&15),"DD95 original entry discriminators");
    int[] ids={entry.generatorNode,entry.particleNode,entry.lifeNode,entry.moveNode};uint[] words={a,c,d,m};
    for(int slot=0;slot<4;slot++)Eq(graph.blockNodes.Contains(ids[slot])&&nodes[ids[slot]-1].offset==48+(words[slot]>>8),"DD95 shared block identity");
    Eq(entry.jointNode==graph.jointNodes[entry.jointIndex],"DD95 resolved joint");
   }
   // DD107: one original subclass node per canonical particle block, not per entry.
   var fixedSizes=new Dictionary<int,int>{{0,416},{1,432},{2,496},{4,96},{5,320},{6,608},{7,288},{8,224},{10,128},{20,448},{23,544}};
   var expectedSubclasses=graph.entries.GroupBy(x=>x.particleNode).ToArray();
   foreach(var group in expectedSubclasses){var block=nodes[group.Key-1];int typ=group.First().particleType;
    var sub=nodes.Single(x=>x.parent==group.Key-1&&x.kind=="effect subclass layout");
    Eq(sub.typeCode==typ&&sub.offset==block.offset&&sub.length==fixedSizes[typ],"DD107 subclass span/type");
    Eq(EffectParameterTrees.ParticleSubclassFits(bytes,block.offset,block.length,typ),"DD107 original span");
    Eq(!EffectParameterTrees.ParticleSubclassFits(bytes,block.offset,sub.length-1,typ),"DD107 truncated span");
    var mutated=(byte[])bytes.Clone();mutated[block.offset+56]=1;mutated[block.offset+57]=0;
    Eq(!EffectParameterTrees.ParticleSubclassFits(mutated,block.offset,block.length,typ),"DD107 internal offset overlaps prefix");
    if(typ==0){var angle=nodes.Single(x=>x.parent>=0&&nodes[x.parent].parent==nodes.IndexOf(sub)&&x.name=="Angle");Eq(angle.offset==block.offset+368&&angle.length==8&&angle.floats[0]==bin.F(angle.offset)&&angle.floats[1]==bin.F(angle.offset+4),"DD107 billboard range");}
    if(typ==7||typ==8){int at=block.offset+(typ==7?160:96);Eq(nodes.Any(x=>x.offset==at&&x.kind=="effect path field"&&x.resourceClass=="rEffectAnim"),"DD107 atlas dependency class");}
    subclasses++;
   }
   foreach(var reference in nodes.Where(n=>n.kind=="effect subclass reference")){
    Eq(reference.targetNode>0&&reference.targetNode<=nodes.Count,"DD108 resolved subclass target");var target=nodes[reference.targetNode-1];var block=nodes[reference.parent];
    Eq(target.kind=="effect subclass target"&&target.offset==block.offset+reference.integer&&target.offset+target.length<=block.offset+block.length,"DD108 reference bounds");
    Eq(reference.integer==(reference.length==2?bin.U16(reference.offset):bin.U32(reference.offset)),"DD108 source offset word");subRefs++;
    if(reference.name=="TexScroll offset"){
     var scroll=nodes.Single(n=>n.parent==nodes.IndexOf(target)&&n.name=="EFL_PARAM_TEX_SCROLL");Eq(scroll.length==64,"DD108 scroll span");
     var speed=nodes.Single(n=>n.parent==nodes.IndexOf(scroll)&&n.name=="TexScrollSpeedU");Eq(speed.floats[0]==bin.F(scroll.offset+16)&&speed.floats[1]==bin.F(scroll.offset+20),"DD108 source scroll speed");scrollRecords++;
    }else if(reference.name=="KeyframePlaceColor offset"){
     var stream=nodes.Single(n=>n.parent==nodes.IndexOf(target)&&n.kind=="effect subclass keyframes");Eq(stream.length==40,"Place colour stream");
     var keys=nodes.Where(n=>n.parent==nodes.IndexOf(stream)&&n.name.StartsWith("Key ")).ToArray();Eq(keys.Length==3,"DD108 key count");
     Eq(reference.offset==block.offset+424,"Original polyline place colour halfword");
     foreach(var key in keys){var frame=nodes.Single(n=>n.parent==nodes.IndexOf(key)&&n.name=="Frame");var value=nodes.Single(n=>n.parent==nodes.IndexOf(key)&&n.name=="Packed colour words");var words=nodes.Where(n=>n.parent==nodes.IndexOf(value)).ToArray();Eq(frame.integer==bin.U32(key.offset)&&words.Length==2&&words[0].integer==bin.U32(key.offset+4)&&words[1].integer==bin.U32(key.offset+8),"Original packed colour key values");}
     Eq(bin.U32(keys[2].offset+4)==bin.U32(block.offset+376)&&bin.U32(keys[2].offset+8)==bin.U32(block.offset+380),"Final place colour matches authored colour");placeColorKeys+=keys.Length;
    }
   }
   foreach(var array in nodes.Where(n=>n.kind=="effect lens flare array")){
    Eq(array.integer==57&&array.length==57*32,"DD108 lens flare framing");var records=nodes.Where(n=>n.parent==nodes.IndexOf(array)).ToArray();Eq(records.Length==57,"DD108 array count");
    for(int i=0;i<records.Length;i++){var record=records[i];Eq(record.offset==array.offset+32*i&&record.length==32,"DD108 lens record range");var color=nodes.Single(n=>n.parent==nodes.IndexOf(record)&&n.name=="Color");Eq(color.integer==bin.U32(record.offset+4),"DD108 packed color");}flareRecords+=records.Length;
   }
   for(int joint=0;joint<graph.jointNodes.Length;joint++)Eq(nodes[graph.jointNodes[joint]-1].offset==48+bin.U32(48+16*graph.entries.Length+4*joint),"DD95 joint table offset");
   // Round-trip the serializable plain-data graph and source nodes. Conversion
   // must work without the binary buffer or a second decoder.
   var jsonOptions=new JsonSerializerOptions{IncludeFields=true};
   var roundGraph=JsonSerializer.Deserialize<EffectSourceGraph>(JsonSerializer.Serialize(graph,jsonOptions),jsonOptions);
   var roundNodes=JsonSerializer.Deserialize<SourceNode[]>(JsonSerializer.Serialize(nodes.ToArray(),jsonOptions),jsonOptions);
   Eq(roundGraph.entries.Length==graph.entries.Length&&roundGraph.blockNodes.SequenceEqual(graph.blockNodes),"DD95 graph round trip");
   var preview=ParticlePreviewEntry.Read(roundNodes,roundGraph);
   // Compare eligibility to the old byte-based guard, independently of the
   // new field accessor, so a refactor cannot silently drop sampled rows.
   var expectedPreview=new List<int>();foreach(var entry in graph.entries){
    int type=entry.particleType,lifeType=entry.lifeType;var g=nodes[entry.generatorNode-1];var p=nodes[entry.particleNode-1];var l=nodes[entry.lifeNode-1];
    if((type!=0&&type!=1&&type!=5)||g.length!=192||p.length<(type==5?144:368)||l.length!=16||(lifeType!=1&&lifeType!=2))continue;
    int pathAt=p.offset+(type==5?80:112);string cls=type==5?"rModel":"rTexture",prefix=type==5?"effect/mod/":"effect/tex/";
    if(!nodes.Any(x=>x.offset==pathAt&&x.kind=="effect path field"&&x.resourceClass==cls&&x.resourcePath!=null&&x.resourcePath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))continue;
    int limit=bin.U16(g.offset+12),set=bin.U16(g.offset+72);if(limit==0||limit>10000||set==0||set>limit)continue;
    try{if(bin.F(p.offset+40)<=0||bin.F(p.offset+44)<0)continue;bin.F(g.offset+88);bin.F(g.offset+92);}catch(InvalidDataException){continue;}expectedPreview.Add(entry.index);
   }
   Eq(preview.Select(r=>r.Index).SequenceEqual(expectedPreview),"DD95 preview eligibility unchanged");
   foreach(var row in preview){var entry=graph.entries[row.Index];int g=nodes[entry.generatorNode-1].offset,p=nodes[entry.particleNode-1].offset,l=nodes[entry.lifeNode-1].offset;
    Eq(row.ParticleLimit==bin.U16(g+12)&&row.SetCount==bin.U16(g+72)&&row.SetRange==bin.U16(g+74)&&row.LoopCount==bin.U16(g+76)&&row.LoopRange==bin.U16(g+78)&&row.SetFrame==bin.U16(g+80)&&row.SetFrameRange==bin.U16(g+82)&&row.IntervalFrame==bin.U16(g+84)&&row.IntervalFrameRange==bin.U16(g+86)&&row.SetFrameDist==bin.F(g+88)&&row.IntervalFrameDist==bin.F(g+92),"DD95 generator values from imported graph");
    Eq(row.ScaleBase==bin.F(p+40)&&row.ScaleRange==bin.F(p+44)&&row.Appear==bin.U16(l)&&row.AppearRange==bin.U16(l+2)&&row.Keep==bin.U16(l+4)&&row.KeepRange==bin.U16(l+6)&&row.Vanish==bin.U16(l+8)&&row.VanishRange==bin.U16(l+10)&&row.LifeFlags==bin.U32(l+12),"DD95 particle/life values from imported graph");
    if(row.AnimationPath!=null)Eq(row.SequenceMin==bin.B(p+82)&&row.SequenceRange==bin.B(p+83),"DD95 atlas selection from imported graph");
   }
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
   foreach(var line in Schemas("EFL_PARAM_LINE_FIX_END")){
    Eq(line.length==16&&line.offset==nodes[line.parent].offset+432,"Fixed-end inline parameters");RawFloats(Field(line,"ReleaseDist"),line.offset,2);fixEnds++;
   }
   foreach(var line in Schemas("EFL_PARAM_LINE_LENGTH")){
    Eq(line.length==80&&line.offset==nodes[line.parent].offset+432,"Length inline parameters");RawFloats(Field(line,"Length"),line.offset+56,2);lengths++;
    foreach(var reference in nodes.Where(n=>n.parent==nodes.IndexOf(line)&&n.kind=="effect internal offset")){
     bool rotation=reference.name=="Line rotation offset";int slot=rotation?508:482,components=rotation?3:1;
     var block=nodes[line.parent];Eq(reference.offset==block.offset+slot&&reference.integer==(rotation?bin.U32(reference.offset):bin.U16(reference.offset))&&reference.targetNode>0,"Particle-relative line offset");
     var target=nodes[reference.targetNode-1];Eq(target.offset==block.offset+reference.integer&&target.length==(rotation?128:48),"Original bounded line target");
     var stream=nodes.Single(n=>n.parent==nodes.IndexOf(target)&&n.kind=="effect subclass keyframes");
     int count=rotation?4:3,stride=4+8*components;Eq(stream.length==4+count*stride,"Line stream size");
     uint previous=0;for(int i=0;i<count;i++){var key=Field(stream,"Key "+i);uint frame=bin.U32(key.offset);Eq(i==0?frame==0:frame>previous,"Original line frames");previous=frame;Eq(Field(key,"Frame").integer==frame,"Line frame parity");
      if(rotation){RawFloats(Field(key,"X base/range"),key.offset+4,2);RawFloats(Field(key,"Y base/range"),key.offset+12,2);RawFloats(Field(key,"Z base/range"),key.offset+20,2);}else RawFloats(Field(key,"Value base/range"),key.offset+4,2);
     }
     Eq(Field(target,"Unresolved trailing bytes").length==(rotation?12:8),"Line key residual bytes");if(rotation)lineRotKeys+=count;else lineLengthKeys+=count;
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
   foreach(var stream in nodes.Where(n=>n.kind=="effect particle keyframes")){
    var link=nodes[stream.parent];var block=nodes[link.parent];int slot=link.name=="Scale keyframe offset"?58:56;
    var curve=ParticleAppearanceCurve.Read(nodes.ToArray(),block.offset,block.length,slot);
    int saved=link.targetNode;link.targetNode=0;Eq(ParticleAppearanceCurve.Read(nodes.ToArray(),block.offset,block.length,slot)==null,"DD94 unresolved curve link");link.targetNode=saved;
    Eq(curve!=null&&curve.Frames.Length==3,"DD93 source curve selection");
    for(int j=0;j<curve.Frames.Length;j++){int at=stream.offset+4+12*j;Eq(curve.Frames[j]==bin.U32(at)&&curve.Base[j]==bin.F(at+4)&&curve.Range[j]==bin.F(at+8),"DD93 key values");}
    if(slot==58){sizeStreams++;foreach(float coefficient in new[]{0f,.5f,1f}){Eq(curve.TryNormalizedSize(coefficient,1,out var times,out var factors)&&times[0]==0&&times[times.Length-1]==1&&factors[0]==1,"DD93 normalized size");}}
    else intensityStreams++;
   }
   particles+=Offsets("EFL_PARTICLE_COMMON (candidate prefix)","particles");life+=Offsets("EFL_LIFE_FRAME (candidate)","life");movement+=Offsets("EFL_MOVE_COMMON (candidate prefix)","movement");fixtures++;
  }
  Eq(fixEnds==4&&lengths==30&&lineRotKeys==20&&lineLengthKeys==15,"Original line profile totals");
  Eq(subclasses==270,"DD107 unique subclass count");
  Eq(subRefs==2&&flareRecords==57&&placeColorKeys==3&&scrollRecords==1,"DD108 source counts");
  var badSub=new byte[432];badSub[308]=1;var badTree=new SourceTree(badSub,"bad");EffectParameterTrees.ParticleSubclassTargets(badTree,0,0,badSub.Length,5,320);
  Eq(badTree.Nodes.Any(n=>n.kind=="effect subclass reference"&&n.integer==1&&n.targetNode==0)&&!badTree.Nodes.Any(n=>n.kind=="effect subclass target"),"DD108 invalid target retained but unlinked");
  // Independent original DWARF mapping: storage bit offsets 16,0,16,0.
  var polySlots=new byte[512];var expectedSlots=new[]{"KeyframePlaceColor","KeyframeHeadSize","KeyframePlaceSize","TexScroll"};
  for(int i=0;i<4;i++){int target=432+16*i;polySlots[424+2*i]=(byte)target;polySlots[425+2*i]=(byte)(target>>8);}
  var polyTree=new SourceTree(polySlots,"polyline slots");EffectParameterTrees.ParticleSubclassTargets(polyTree,0,0,polySlots.Length,1,432);
  var polyRefs=polyTree.Nodes.Where(n=>n.kind=="effect subclass reference").ToArray();
  Eq(polyRefs.Length==4,"Four polyline references");
  for(int i=0;i<4;i++)Eq(polyRefs[i].name==expectedSlots[i]+" offset"&&polyRefs[i].offset==424+2*i&&polyRefs[i].integer==432+16*i&&polyRefs[i].targetNode>0&&polyTree.Nodes[polyRefs[i].targetNode-1].offset==432+16*i,"Independent polyline halfword mapping");
  // Malformed line-specific offsets must not create a decoded layout or key stream.
  var lineBad=new byte[688];lineBad[368]=4;lineBad[482]=0xff;lineBad[483]=1;lineBad[508]=0;lineBad[509]=2;
  var lineBadTree=new SourceTree(lineBad,"invalid nested line offset");EffectParameterTrees.ParticleSubclassTargets(lineBadTree,0,0,lineBad.Length,1,432);
  Eq(!lineBadTree.Nodes.Any(n=>n.name=="EFL_PARAM_LINE_LENGTH"||n.kind=="effect subclass keyframes"),"Reject nested offset into line prefix");
  lineBad[482]=0;lineBad[483]=2;
  var lineAliasTree=new SourceTree(lineBad,"aliased line offsets");EffectParameterTrees.ParticleSubclassTargets(lineAliasTree,0,0,lineBad.Length,1,432);
  Eq(!lineAliasTree.Nodes.Any(n=>n.name=="EFL_PARAM_LINE_LENGTH"||n.kind=="effect subclass keyframes"),"Reject aliased line targets");
  var aliasSub=new byte[448];aliasSub[308]=128;aliasSub[309]=1;aliasSub[310]=128;aliasSub[311]=1;var aliasTree=new SourceTree(aliasSub,"alias");EffectParameterTrees.ParticleSubclassTargets(aliasTree,0,0,aliasSub.Length,5,320);
  var aliases=aliasTree.Nodes.Where(n=>n.kind=="effect subclass reference").ToArray();Eq(aliases.Length==2&&aliases[0].targetNode>0&&aliases[0].targetNode==aliases[1].targetNode&&!aliasTree.Nodes.Any(n=>n.name=="EFL_PARAM_TEX_SCROLL"),"DD108 ambiguous shared target retained once, not decoded");
  Eq(scalarCurves==6&&vectorCurves==3&&scalarKeys==30&&vectorKeys==9,"DD72 corpus curve/key counts");
  // Direct decoder rejection tests, independent of archive loading.
  var synthetic=new byte[28];void Put(int offset,uint word){for(int i=0;i<4;i++)synthetic[offset+i]=(byte)(word>>(8*i));}
  Put(0,0x202);Put(16,1);
  int Decode(int length){var tree=new SourceTree(synthetic,"test");EffectParameterTrees.MovementKeys(tree,0,0,length,1);return tree.Nodes.Count(n=>n.kind=="effect movement keyframes");}
  Eq(Decode(28)==1&&Decode(27)==0,"DD72 synthetic bounds");Put(0,0x302);Eq(Decode(28)==0,"DD72 unsupported flags");Put(0,0x202);Put(16,0);Eq(Decode(28)==0,"DD72 duplicate frame");Put(16,1);Put(8,0x7fc00000);Eq(Decode(28)==0,"DD72 nonfinite");
  Eq(sizeStreams==10&&intensityStreams==13,"DD93 original scalar streams");
  var appearance=new ParticleAppearanceCurve{Frames=new uint[]{0,5,10},Base=new[]{2f,4f,2f},Range=new[]{1f,2f,1f}};
  Eq(appearance.TryNormalizedSize(.5f,2,out var normalizedTimes,out var normalizedFactors)&&normalizedTimes.SequenceEqual(new[]{0f,.5f,1f})&&normalizedFactors.SequenceEqual(new[]{1f,2f,1f}),"DD93 coefficient and normalization");
  Eq(!appearance.TryNormalizedSize(float.NaN,2,out _,out _)&&!appearance.TryNormalizedSize(1.1f,2,out _,out _)&&!appearance.TryNormalizedSize(0,6000,out _,out _),"DD93 invalid settings");
  appearance.Frames[0]=1;Eq(!appearance.TryNormalizedSize(0,1,out _,out _),"DD93 nonzero initial frame");appearance.Frames[0]=0;
  appearance.Base[0]=0;Eq(!appearance.TryNormalizedSize(0,1,out _,out _),"DD93 zero initial scale");appearance.Base[0]=2;
  appearance.Base[1]=-1;Eq(!appearance.TryNormalizedSize(0,1,out _,out _),"DD93 negative scale");appearance.Base[1]=4;
  appearance.Base[1]=float.PositiveInfinity;Eq(!appearance.TryNormalizedSize(0,1,out _,out _),"DD93 nonfinite scale");appearance.Base[1]=4;
  appearance.Frames[1]=0;Eq(!appearance.TryNormalizedSize(0,1,out _,out _),"DD93 duplicate time");appearance.Frames=new uint[]{0,uint.MaxValue-1,uint.MaxValue};Eq(!appearance.TryNormalizedSize(0,1,out _,out _),"DD93 float time collapse");
  Console.WriteLine("PASS DD93: 10 scale streams, 13 intensity streams and normalized preview guards");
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
