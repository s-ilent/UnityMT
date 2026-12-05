using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class CompiledShaderPackageChecks {
 static void Check(bool b,string message){if(!b)throw new InvalidDataException(message);}
 static void SyntheticBindings(){
  // A short synthetic slice with one pair, one ordinary constant and
  // one generated constant. A fourth stored word is deliberately unused.
  var m=new CompiledShaderMetadata{parameterWords=new[]{unchecked((int)((2u<<22)|(1u<<12)|5u)),0x02080201,0x01090306,unchecked((int)0xffffffff)},resourceSlots=new[]{7,8,9,10}};
  var v=new CompiledShaderVariant{parameterWordIndex=0,parameterCandidateCount=4,resourceIndex=0,resourceCount=4};
  var program=new CompiledShaderProgram{reflection=new[]{new CompiledShaderReflection{complete=true,constants=new[]{
   new CompiledShaderConstant{name="SS__t",registerSet=3,registerIndex=5,registerCount=1,offset=100},
   new CompiledShaderConstant{name="fUV",registerSet=2,registerIndex=8,registerCount=2,offset=120},
   new CompiledShaderConstant{name="__tMatrix__invsize",registerSet=2,registerIndex=9,registerCount=1,offset=140}}}}};
  var stage=PcShaderStageBindings.Counts(0x10001103,0,0);stage.Frame(m,v,program);
  Check(stage.framed&&stage.bindings.Length==3&&stage.bindings[0].resourceSlot==8&&stage.bindings[0].textureSlot==9,"Synthetic paired resources and short window");
  Check(stage.bindings[1].sourceRegister==2&&stage.bindings[1].unknownLowBit==1&&stage.bindings[2].specialCode==3&&stage.bindings[2].sourceRegister==-1,"Synthetic constant distinctions");
  v.resourceCount=3;stage.Frame(m,v,program);Check(!stage.framed&&stage.bindings.Length==0,"Invalid list index clears stage");
  v.resourceCount=4;v.parameterCandidateCount=2;stage.Frame(m,v,program);Check(!stage.framed,"Truncated declared stage");
 }
 internal static int Run(string path,string mfxPath=null){SyntheticBindings();var bytes=File.ReadAllBytes(path);if(new Bin(bytes).Text(0,4)=="ARCC"){var arc=new Arc(bytes);var entry=arc.Entries.Single(e=>e.Type==0x02358e1au);bytes=arc.Read(entry);}
  Check(Arc.Extension(bytes,0x02358e1au)==".spkg","Original SPK dispatch");var g=CompiledShaderPackage.Build(bytes);
  Check(g.complete&&g.programs.Length==2899&&g.vertexCount==1502&&g.pixelCount==1397,g.status);Check(g.packageIdentity==0x4363cdf4&&g.codeOffset==460312&&g.codeLength==6797036,"Original header and package identity");
  Check(g.programs.Sum(p=>p.instructionCount)==305652&&g.programs.All(p=>p.commentCount==1&&p.ctabOffsets.Length==1&&p.ctabLengths.Length==1),"Original instruction and CTAB spans");
  int cursor=g.codeOffset;foreach(var p in g.programs){Check(p.offset==cursor&&p.tokenOffsets.Length==p.instructionCount+2&&p.tokenOffsets[p.tokenOffsets.Length-1]==p.offset+p.length-4,"Program boundaries and token offsets");cursor+=p.length;}Check(cursor==bytes.Length,"Full code byte coverage");
  var m=g.metadata;Check(m!=null&&m.complete,m?.status??"Missing variant metadata");
  Check(m.variants.Length==4876&&m.keys.Length==5569&&m.buckets.Length==4096&&m.inputs.Length==76&&m.resourceSlots.Length==11419&&m.parameterWords.Length==24234,"Original metadata table counts");
  var stages=m.variants.SelectMany(v=>new[]{v.vertexBindings,v.pixelBindings}).ToArray();
  Check(stages.Length==9752&&stages.All(s=>s!=null&&s.framed),"All original PC stage slices corroborated by CTAB");
  var bindings=stages.SelectMany(s=>s.bindings).ToArray();
  Check(bindings.Length==110000&&bindings.Count(b=>b.kind=="sampler-texture")==19869&&bindings.Count(b=>b.kind=="constant")==88988&&bindings.Count(b=>b.kind=="generated-constant")==1143,"Original binding inventory");
  Check(bindings.Select(b=>b.wordIndex).Distinct().Count()==24234&&bindings.All(b=>b.rawWord==m.parameterWords[b.wordIndex]),"Original parameter word coverage");
  Check(m.variants.Count(v=>v.vertexBindings.total+v.pixelBindings.total<v.parameterCandidateCount)==21,"Short shared windows");
  Check(bindings.Count(b=>b.kind=="constant"&&b.unknownLowBit==1)==8,"Original unknown flag retention");
  foreach(var stage in stages)foreach(var b in stage.bindings){var ct=g.programs[stage.programIndex].reflection[0].constants.Single(x=>x.offset==b.reflectionOffset);Check(ct.registerSet==b.registerSet&&ct.registerIndex==b.registerIndex&&ct.registerCount==b.registerCount&&ct.name==b.reflectionName,"CTAB identity");}
  var firstVariant=m.variants[0];var invalid=PcShaderStageBindings.Counts(firstVariant.words[2]^0x00100000,firstVariant.parameterWordIndex,firstVariant.vertexProgramIndex);
  invalid.Frame(m,firstVariant,g.programs[firstVariant.vertexProgramIndex]);Check(!invalid.framed&&invalid.bindings.Length==0,"Unknown count lane not promoted");
  Check(m.variants.Select(v=>v.vertexProgramIndex).Distinct().Count()==1502&&m.variants.Select(v=>v.pixelProgramIndex).Distinct().Count()==1397&&m.variants.Select(v=>(v.vertexProgramIndex,v.pixelProgramIndex)).Distinct().Count()==4487,"Variant program pair coverage");
  Check(m.keys.Skip(1).Select(k=>k.variantIndex).Distinct().Count()==4876&&m.keys[0].nextIndex==1745,"Original key coverage and sentinel chain");
  foreach(var k in m.keys.Skip(1)){ulong key=((ulong)unchecked((uint)k.keyHigh)<<32)|unchecked((uint)k.keyLow);Check(m.TryResolveKey(key,out int variant)&&variant==k.variantIndex,"Original key lookup");}Check(!m.TryResolveKey(0,out _),"Zero key not a shader");
  var reflections=g.programs.SelectMany(p=>p.reflection).ToArray();Check(reflections.Length==2899&&reflections.All(r=>r.complete),"All original CTAB reflections framed");
  Check(reflections.Sum(r=>r.constants.Length)==33588&&reflections.Sum(r=>r.types.Length)==20281&&reflections.Sum(r=>r.types.Sum(t=>t.members.Length))==4652&&reflections.Count(r=>r.constants.Length==0)==5,"Original reflection declaration and type counts");
  if(mfxPath!=null){var mg=ShaderPackageSourceGraph.Build(File.ReadAllBytes(mfxPath));m.Bind(mg,g.packageIdentity,"test provenance");Check(m.resourceNames.All(n=>n!=null)&&m.inputs.Sum(i=>i.layoutSlots.Count(s=>s>0))==112,"Original MFX resource and input binding");Check(stages.All(s=>s.namesVerified)&&bindings.Count(b=>b.memberDescriptorOffset>=0)==44902,"Original CTAB name and member binding");m.Bind(mg,g.packageIdentity^1,"wrong identity");Check(m.resourceNames.All(n=>n==null)&&m.inputs.All(i=>i.layoutSlots.All(s=>s==0))&&stages.All(s=>!s.namesVerified)&&bindings.All(b=>b.resourceName==null&&b.memberDescriptorOffset==-1),"Wrong identity clears binding");m.Bind(mg,g.packageIdentity,"test provenance");
   // DD136: explicitly hypothetical state policy, but seven exact original PC keys.
   var state=new uint[mg.records.Length+1];
   foreach(var rec in mg.records){uint handle=unchecked((uint)rec.handleWord);state[rec.slot]=rec.typeCode==2?handle:handle&0xfffff000u;}
   var known=new (string technique,string pass,int input,ulong key,int variant)[]{
    ("TSky","StarrySkyColor",47,0x3294302464ec52beUL,1091),
    ("TSoftBody","InitPosition",65,0x316128481f4d2a91UL,1068),
    ("TSoftBody","SolveEdgeConst2",65,0xce46faa098f90637UL,4021),
    ("TSoftBody","ToLocalSpace",65,0xf03edd0dc339ec64UL,4600),
    ("TSystem","Clear",73,0xc52789ac77752161UL,3865),
    ("TSystem","ClearMRT2",73,0xab80c8eeabaf0102UL,3385),
    ("TSystem","ClearStencilRouting",47,0x0afea2039626e522UL,256),
   };
   foreach(var k in known){
    var pass=mg.records.Single(r=>r.name==k.technique).technique.passes.Single(x=>x.name==k.pass);
    var input=m.inputs[k.input].words.Take(4).Select(w=>unchecked((uint)w)).ToArray();
    Check(ShaderKeyResearch.TryTracePs4Candidate(mg,pass,input,state,0,out var trace,out var status),status);
    ulong key=ShaderKeyResearch.ReducePs4Words(trace.Select(w=>w.value).ToArray());
    Check(key==k.key&&m.TryResolveKey(key,out int variant)&&variant==k.variant&&m.variants[variant].inputIndex==k.input,"Exact PC key and input: "+k.technique+"/"+k.pass);
   }
  }
  var tree=g.Tree(bytes);Check(tree.Nodes.Count(n=>n.kind=="SPK program")==2899&&tree.Nodes.Count(n=>n.kind=="SPK CTAB")==2899,"Inspector program/CTAB windows");
  Check(tree.Nodes.Count(n=>n.kind=="SPK stage bindings")==9752,"Stage source tree coverage");
  Check(tree.Nodes.Count(n=>n.kind=="SPK variant")==4876&&tree.Nodes.Count(n=>n.kind=="SPK key")==5569&&tree.Nodes.Count(n=>n.kind=="CTAB constant")==33588&&tree.Nodes.Count(n=>n.kind=="CTAB member")==4652,"Metadata and reflection tree views");
  Check(tree.Nodes.Where(n=>n.kind=="SPK program reference").All(n=>n.targetNode>0&&tree.Nodes[n.targetNode-1].kind=="SPK program"),"Program links");
  var corrupt=(byte[])bytes.Clone();var firstKey=m.keys[1];Buffer.BlockCopy(BitConverter.GetBytes(1),0,corrupt,firstKey.offset+8,4);Check(!CompiledShaderMetadata.Read(new Bin(corrupt),g).complete,"Cyclic key rejected");
  corrupt=(byte[])bytes.Clone();Buffer.BlockCopy(BitConverter.GetBytes(g.vertexCount),0,corrupt,m.variantOffset+16,4);Check(!CompiledShaderMetadata.Read(new Bin(corrupt),g).complete,"Invalid program index rejected");
  var first=g.programs[0];corrupt=(byte[])bytes.Clone();Buffer.BlockCopy(BitConverter.GetBytes(int.MaxValue),0,corrupt,first.reflection[0].constantTableOffset+12,4);Check(!CompiledShaderReflection.Read(new Bin(corrupt),first.ctabOffsets[0],first.ctabLengths[0],first.versionWord).complete,"Invalid CTAB type pointer rejected");
  var bad=(byte[])bytes.Clone();Array.Clear(bad,g.codeOffset,4);var unresolved=CompiledShaderPackage.Build(bad);Check(!unresolved.complete&&unresolved.programs.Length==0&&unresolved.Tree(bad).Nodes.Any(n=>n.name=="Unresolved code tail"),"Bad stage version retains code tail");
  var shortData=bytes.Take(bytes.Length-4).ToArray();Check(!CompiledShaderPackage.Build(shortData).complete,"Truncated envelope declined");
  var options=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<CompiledShaderPackage>(JsonSerializer.Serialize(g,options),options);Check(copy.programs.Length==g.programs.Length&&copy.programs[0].tokenOffsets.SequenceEqual(g.programs[0].tokenOffsets),"Token offset serialization");Check(copy.metadata.complete&&copy.metadata.variants.Length==4876&&copy.metadata.variants.Sum(v=>v.vertexBindings.bindings.Length+v.pixelBindings.bindings.Length)==110000&&copy.programs.Sum(p=>p.reflection.Sum(r=>r.constants.Length))==33588,"Metadata and reflection serialization");
  Console.WriteLine("PASS SPK program, metadata, CTAB reflection, source links and corruption isolation");return 0;
 }
}
