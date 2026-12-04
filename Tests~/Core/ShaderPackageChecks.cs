using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class ShaderPackageChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(string path){var bytes=File.ReadAllBytes(path);var g=ShaderPackageSourceGraph.Build(bytes);Check(g.records.Length==2904,g.status);
  var local=g.Resolve(unchecked((int)0x7b2c216e),0);var material=g.Resolve(0x6c80120e,0);
  Check(local!=null&&local.name=="$Globals"&&local.members.Length==36&&local.constantWordCount==88,"Globals descriptor");
  Check(material!=null&&material.members.Length==7&&material.members.Single(m=>m.name=="fTransparency").wordOffset==3,"Material transparency descriptor");
  Check(local.members.Sum(m=>m.wordCount)==82&&material.members.Sum(m=>m.wordCount)==32,"Member shapes");
  var buffers=g.records.Where(r=>r.typeCode==0).ToArray();Check(buffers.Length==202&&buffers.All(r=>r.members.Length>0)&&buffers.Sum(r=>r.members.Length)==838,"All constant-buffer schemas");
  Check(buffers.Sum(r=>r.constantWordCount)==6948&&buffers.Sum(r=>r.members.Count(m=>m.shapeCandidate))==816&&buffers.Sum(r=>r.members.Sum(m=>m.wordCount))==5175,"Buffer coverage");
  var jointBuffer=buffers.Single(r=>r.name=="CBJointMatrixEx");Check(jointBuffer.members.Single().wordCount==1020,"Joint matrix array shape");
  var light=buffers.Single(r=>r.name=="CBDynamicLighting");Check(light.members.Length==8&&light.members.All(m=>!m.shapeCandidate&&m.wordCount==0&&m.boundedWordCount==48),"Opaque aggregate windows");
  var badBuffer=(byte[])bytes.Clone();Array.Clear(badBuffer,light.offset+36,4);var retained=ShaderPackageSourceGraph.Build(badBuffer);Check(retained.records.Length==2904&&retained.Resolve(light.handleWord,0).members.Length==0&&retained.Resolve(material.handleWord,0).members.Length==7,"Malformed buffer isolated");

  Check(g.Resolve(unchecked((int)0x912725a5),2)!=null&&g.Resolve(0x6c80120e,1)==null&&g.Resolve(0x6c81120e,0)==null,"Exact handle and kind");
  Check(g.records.Count(r=>r.inputElements.Length>0)==118&&g.records.Sum(r=>r.inputElements.Length)==791,"Input layouts and attributes");
  var layout=g.Resolve(unchecked((int)0xa8fab018),137);Check(layout!=null&&layout.name=="IASkinTB1wt"&&layout.inputStride==20&&layout.inputElements.Single(e=>e.name=="Joint").byteOffsetCandidate==6,"Rigid layout");
  var bca=g.Resolve(unchecked((int)0xa14e003c),137);Check(bca.inputElements.Single(e=>e.name=="UV_Primary").byteOffsetCandidate==16&&bca.inputElements.Single(e=>e.name=="UV_Extend").byteOffsetCandidate==20,"Primary and extended UV distinction");
  Check(g.records.Sum(r=>r.inputElements.Count(e=>e.alternateStreamCandidate))==3,"Separate high-bit flag");
  var group=new ModelSourceGroup{layoutHash=0xa8fab018,stride=20};var model=new ModelSourceGraph{groups=new[]{group}};model.BindShaderPackage(g,"test");Check(group.pcInputElements.Length==10&&group.pcInputLayoutName=="IASkinTB1wt","Exact model binding");Check(group.pcAttributeViews.Length==10,"Named strided views");group.vertexCount=2;group.vertexOffset=4;group.vertexLength=40;var vertexBytes=new byte[44];vertexBytes[4+20+6]=7;vertexBytes[4+20+16]=0;vertexBytes[4+20+17]=0x3c;vertexBytes[4+20+18]=0;vertexBytes[4+20+19]=0x7c;
  var joint=group.pcAttributeViews.Single(v=>v.name=="Joint");var uv=group.pcAttributeViews.Single(v=>v.name=="UV_Primary");Check(joint.ReadWords(vertexBytes,group,1).Single()==7,"Strided joint word");Check(uv.ReadWords(vertexBytes,group,1).SequenceEqual(new uint[]{0x3c00,0x7c00})&&uv.ReadFiniteValues(vertexBytes,group,1)==null,"Nonfinite UV retained");vertexBytes[43]=0x40;Check(uv.ReadFiniteValues(vertexBytes,group,1).SequenceEqual(new float[]{1,2}),"Finite half views");
  var uvAlias=group.pcAttributeViews.Single(v=>v.name=="UV_Extend");Check(uvAlias.ReadWords(vertexBytes,group,1).SequenceEqual(uv.ReadWords(vertexBytes,group,1)),"Alias shares source bytes");
  bool rejected=false;try{uv.ReadWords(vertexBytes,group,2);}catch(InvalidDataException){rejected=true;}Check(rejected,"Out-of-range vertex rejected");
  group.vertexLength=39;rejected=false;try{uv.ReadWords(vertexBytes,group,1);}catch(InvalidDataException){rejected=true;}Check(rejected,"Truncated window rejected");group.vertexLength=40;
  var viewCopy=JsonSerializer.Deserialize<ModelSourceGraph>(JsonSerializer.Serialize(model,new JsonSerializerOptions{IncludeFields=true}),new JsonSerializerOptions{IncludeFields=true});Check(viewCopy.groups[0].pcAttributeViews.Single(v=>v.name=="Joint").ReadWords(vertexBytes,viewCopy.groups[0],1).Single()==7,"Serialized strided view");
  foreach(string label in new[]{"IASkinTBN2wt","IASkinTBC4wt","IASkinTB8wt"}){var record=g.records.Single(r=>r.name==label);var multi=new ModelSourceGroup{layoutHash=unchecked((uint)record.handleWord),stride=record.inputStride};var multiModel=new ModelSourceGraph{groups=new[]{multi}};multiModel.BindShaderPackage(g,"test");Check(multi.pcAttributeViews.Count(v=>v.name=="Joint")==1&&multi.pcAttributeViews.Count(v=>v.name=="Weight")==record.inputElements.Count(v=>v.name=="Weight"),"Split weight views "+label);}
  group.stride=24;model.BindShaderPackage(g,"test");Check(group.pcInputElements.Length==0&&group.pcAttributeViews.Length==0,"Stride mismatch");group.layoutHash=0xa8fac018;model.BindShaderPackage(g,"test");Check(group.pcInputLayoutName==null,"Hash mismatch");
  var badInput=(byte[])bytes.Clone();Array.Clear(badInput,layout.offset+24,4);var partial=ShaderPackageSourceGraph.Build(badInput);Check(partial.records.Length==2904&&partial.Resolve(layout.handleWord,137).inputElements.Length==0,"Malformed input record retains framing");
  var c=new MaterialSourceCommand{kind=1,slot=366,thirdWord=unchecked((int)0x7b2c216e),constantSpanIndex=0};var span=new MaterialSourceSpan{offset=100,length=352,words=new int[88]};var r=new MaterialSourceRecord{commands=new[]{c},candidateConstants=new[]{span}};var mrl=new MaterialSourceGraph{records=new[]{r}};
  mrl.BindShaderPackage(g,"test");Check(c.pcShaderObjectName=="$Globals"&&span.pcMembers.Length==36&&span.pcMembers.Single(m=>m.name=="fAlbedoColor").offset==104,"Material binding");
  span.length=348;mrl.BindShaderPackage(g,"test");Check(span.pcMembers.Length==0,"Size mismatch");
  c.slot=light.slot;c.thirdWord=light.handleWord;span.words=new int[light.constantWordCount];span.length=4*light.constantWordCount;mrl.BindShaderPackage(g,"test");Check(span.pcMembers.Length==8&&span.pcMembers.All(m=>m.words.Length==48&&m.finiteFloats==null),"Opaque MRL aggregate retention");
  var states=g.records.Where(r=>r.renderState!=null).ToArray();Check(states.Length==256,"Render state count");Check(states.Count(r=>r.typeCode==4)==138&&states.Count(r=>r.typeCode==5)==40&&states.Count(r=>r.typeCode==6)==21&&states.Count(r=>r.typeCode==3||r.typeCode==10)==57,"State families");
  var alpha=states.Single(r=>r.name=="BSBlendAlpha").renderState;Check(alpha.blendEnableBitCandidate==1&&alpha.sourceFactorCodeCandidate==4&&alpha.destinationFactorCodeCandidate==5,"Blend candidates");
  Check(states.Single(r=>r.name=="BSAddRGB").renderState.colourWriteMaskCandidates[0]==7,"RGB mask");
  Check(states.Single(r=>r.name=="BSAlphaToCoverage").renderState.alphaToCoverageBitCandidate==1,"Coverage bit");
  Check(states.Single(r=>r.name=="DSZTestWrite").renderState.depthWriteBitCandidate==1&&states.Single(r=>r.name=="DSZTest").renderState.depthWriteBitCandidate==0,"Depth bits");
  Check(states.Single(r=>r.name=="RSMeshBias1").renderState.rasterDepthBiasCandidate==-32,"Signed bias");
  Check(states.Single(r=>r.name=="SSAlbedoMap").renderState.samplerExtraLength==64,"Sampler extension retained");
  var maskRecord=states.Single(r=>r.name=="BSAddRGB");var badMask=(byte[])bytes.Clone();badMask[maskRecord.offset+32]=255;var maskGraph=ShaderPackageSourceGraph.Build(badMask);Check(maskGraph.Resolve(maskRecord.handleWord,4).renderState.colourWriteMaskCandidates.Length==0&&maskGraph.Resolve(maskRecord.handleWord,4).renderState.words.Length==4,"Invalid mask retains packed state");
  var functions=g.records.Where(x=>x.typeCode==2).ToArray();Check(functions.Length==1815&&functions.All(x=>x.function!=null)&&functions.Sum(x=>x.function.descriptors.Length)==8931,"Function descriptor prefixes");
  var max4=functions.Single(x=>x.name=="max4");Check(max4.function.descriptors.Length==2&&max4.function.sectionOffsets.Length==5,"Function directory");
  var techniques=g.records.Where(x=>x.typeCode==7).ToArray();Check(techniques.Length==70&&techniques.All(x=>x.technique!=null)&&techniques.Sum(x=>x.technique.passes.Length)==248,"Technique passes");Check(techniques.Sum(x=>x.technique.passes.Sum(y=>y.functionNames.Count(z=>z.Length>0)))==519&&techniques.Sum(x=>x.technique.extraDescriptors.Length)==7,"Function links and extra descriptors");
  var system=techniques.Single(x=>x.name=="TSystem");Check(system.technique.passes[0].name=="Copy"&&system.technique.passes[0].functionNames.Take(2).SequenceEqual(new[]{"VS_System","PS_SystemCopy"}),"Original named Copy pass");
  var segmentation=techniques.Single(x=>x.name=="TMaterialStd").technique.extraDescriptors.Single();Check(segmentation.name=="Segmentation"&&segmentation.words[7]==1,"Technique extra value");
  var badFunction=(byte[])bytes.Clone();Array.Clear(badFunction,max4.offset+36,4);var malformedFunction=ShaderPackageSourceGraph.Build(badFunction);Check(malformedFunction.records.Length==2904&&malformedFunction.Resolve(max4.handleWord,2).function==null&&malformedFunction.Resolve(system.handleWord,7).technique!=null,"Malformed function retained; identity still resolved");
  var badTechnique=(byte[])bytes.Clone();badTechnique[system.offset+29]^=0x10;var malformedTechnique=ShaderPackageSourceGraph.Build(badTechnique);Check(malformedTechnique.records.Length==2904&&malformedTechnique.Resolve(system.handleWord,7).technique==null,"Invalid pass hash isolated");
  var t=g.Tree(bytes);Check(t.Nodes.Count(n=>n.kind=="shader record")==2904,"Source tree");Check(t.Nodes.Count(n=>n.kind=="shader handle"&&n.targetNode>0&&t.Nodes[n.targetNode-1].typeCode==2)==519,"Source tree function links");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<ShaderPackageSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.Resolve(0x6c80120e,0).members.Length==7&&copy.Resolve(layout.handleWord,137).inputElements.Length==10,"Round trip");Check(copy.Resolve(maskRecord.handleWord,4).renderState.colourWriteMaskCandidates[0]==7,"State serialization");Check(copy.Resolve(system.handleWord,7).technique.passes[0].functionNames[1]=="PS_SystemCopy"&&copy.Resolve(max4.handleWord,2).function.descriptors.Length==2,"Function and technique serialization");
  foreach(int p in new[]{4,12,16,24,24+4*2904,24+4*2904+12}){var bad=(byte[])bytes.Clone();Array.Clear(bad,p,4);Check(ShaderPackageSourceGraph.Build(bad).records.Length==0,"Invalid record table at "+p);}
  Check(ShaderPackageSourceGraph.Build(new byte[4]).records.Length==0,"Truncated envelope");Console.WriteLine("PASS MFX source graph, exact binding, member shape, serialization and malformed inputs");return 0;
 }
}
