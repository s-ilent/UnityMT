using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class ShaderPackageChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int RunAnnotationManifest(string path,string manifest){
  byte[] bytes=File.ReadAllBytes(path);using var doc=JsonDocument.Parse(File.ReadAllText(manifest));var root=doc.RootElement;
  Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant()==root.GetProperty("sha256").GetString(),"Original MFX digest");
  var graph=ShaderPackageSourceGraph.Build(bytes);
  Check(graph.records.Count(r=>r.typeCode==2)==root.GetProperty("functions").GetInt32(),"Function identity inventory");
  var rows=graph.records.Where(r=>r.function!=null).SelectMany(r=>r.function.annotations.Select(a=>(r.slot,a))).ToArray();
  var expected=root.GetProperty("annotations");Check(rows.Length==expected.GetArrayLength(),"Annotation count parity");
  for(int i=0;i<rows.Length;i++){
   var (slot,a)=rows[i];var e=expected[i];
   Check(slot==e.GetProperty("owner").GetInt32()&&a.descriptor.name==e.GetProperty("name").GetString()&&a.descriptor.offset==e.GetProperty("descriptor").GetInt32()&&a.valueOffset==e.GetProperty("value").GetInt32()&&unchecked((uint)a.rawWord)==e.GetProperty("raw").GetUInt32(),"Original annotation identity and span");
   if(e.TryGetProperty("string_offset",out var off)){
    Check(a.stringOffset==off.GetInt32()&&a.stringBytes.Length==e.GetProperty("string_length").GetInt32()&&Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(a.stringBytes)).ToLowerInvariant()==e.GetProperty("string_sha256").GetString(),"Original string range and digest");
   }
   if(e.TryGetProperty("target_slot",out var target))Check(a.targetSlot==target.GetInt32(),"Original function-name target");
  }
  Console.WriteLine("PASS "+rows.Length+" original function annotations");return 0;
 }
 internal static int Run(string path){var bytes=File.ReadAllBytes(path);var g=ShaderPackageSourceGraph.Build(bytes);Check(g.records.Length==2904,g.status);
  var functionAnnotations=g.records.Where(r=>r.function!=null).SelectMany(r=>r.function.annotations.Select(a=>(owner:r,annotation:a))).ToArray();
  Check(functionAnnotations.Length==189,"Original function annotation count");
  Check(functionAnnotations.Count(x=>x.annotation.stringOffset>=0)==177&&functionAnnotations.Count(x=>x.annotation.descriptor.name=="ReferenceFunction")==2&&functionAnnotations.Count(x=>x.annotation.descriptor.name=="DefaultFunction")==18,"Original annotation kinds");
  foreach(var x in functionAnnotations){
   var a=x.annotation;var b=new Bin(bytes);Check(b.U32(a.valueOffset)==unchecked((uint)a.rawWord)&&a.descriptor.words[6]==a.valueOffset,"Original annotation value provenance");
   if(a.stringOffset>=0)Check(a.stringBytes.SequenceEqual(bytes.Skip(a.stringOffset).Take(a.stringBytes.Length)),"Original annotation string bytes");
  }
  var functionRefs=functionAnnotations.Where(x=>x.annotation.descriptor.name=="ReferenceFunction").ToArray();
  Check(functionRefs.All(x=>x.annotation.referenceCrcAvailable)&&functionRefs.Single(x=>x.owner.name=="FLocalWind").annotation.referenceCrcCandidate==0x632874a2&&functionRefs.Single(x=>x.owner.name=="FLighting").annotation.referenceCrcCandidate==0x6ee8a897,"Native reference-function CRC candidates");
  Check(functionAnnotations.Count(x=>x.annotation.descriptor.name=="DefaultFunction"&&x.annotation.targetSlot==0)==1,"Unresolved default retained");
  var one=functionRefs[0];var badAnn=(byte[])bytes.Clone();Array.Clear(badAnn,one.annotation.descriptor.offset+24,4);
  var malformedAnn=ShaderPackageSourceGraph.Build(badAnn);var recovered=malformedAnn.records[one.owner.slot-1].function;
  Check(recovered!=null&&recovered.ast!=null&&recovered.annotations.Length==0,"Malformed annotation isolated from AST");
  var textures=g.records.Where(r=>r.typeCode==1).ToArray();Check(textures.Length==196&&textures.All(r=>r.texture!=null),"All texture declarations");
  Check(textures.Sum(r=>r.texture.annotations.Length)==186&&textures.Count(r=>r.texture.typeCode==2)==159&&textures.Count(r=>r.texture.typeCode==6)==19&&textures.Count(r=>r.texture.typeCode==1)==16&&textures.Count(r=>r.texture.typeCode==3)==2,"Texture annotation and type counts");
  var albedoTexture=textures.Single(r=>r.name=="tAlbedoMap");var albedoDesc=albedoTexture.texture.annotations.Single(a=>a.descriptor.name=="SasUiDescription");
  Check(albedoTexture.texture.defaultWords.All(w=>w==0x3f800000)&&albedoDesc.stringBytes.Length>0&&albedoDesc.stringOffset>=g.stringOffset&&albedoDesc.stringBytes.SequenceEqual(bytes.Skip(albedoDesc.stringOffset).Take(albedoDesc.stringBytes.Length)),"Original Japanese annotation bytes");
  var envTexture=textures.Single(r=>r.name=="tEnvMap");Check(envTexture.texture.typeName=="TT_CUBE"&&envTexture.texture.annotations.Single(a=>a.descriptor.name=="SasResourceAddress").stringValue==@"system\texture\DefaultCube_CM.dds","Original cubemap path");
  Check(textures.SelectMany(r=>r.texture.annotations).Count(a=>a.descriptor.name=="NullValue")==168&&textures.All(r=>r.texture.annotations.Where(a=>a.descriptor.name=="NullValue").All(a=>a.valueWords.SequenceEqual(r.texture.defaultWords))),"NullValue bit identity");
  var badTexture=(byte[])bytes.Clone();Array.Clear(badTexture,albedoTexture.offset+20,4);var malformedTexture=ShaderPackageSourceGraph.Build(badTexture);Check(malformedTexture.records.Length==2904&&malformedTexture.Resolve(albedoTexture.handleWord,1).texture==null&&malformedTexture.Resolve(envTexture.handleWord,1).texture!=null,"Malformed texture isolated");
  Check(Arc.Extension(bytes,0x09e6b5f0u)==".mfx"&&Arc.Extension(bytes,0x02358e1au)==".res_02358e1a","ARC MFX exact class and magic");
  var spk=new byte[40];spk[0]=83;spk[1]=80;spk[2]=75;Check(Arc.Extension(spk,0x02358e1au)==".spkg"&&Arc.Extension(spk,0x09e6b5f0u)==".res_09e6b5f0"&&Arc.Extension(spk.Take(39).ToArray(),0x02358e1au)==".res_02358e1a","ARC SPK identity guard (synthetic prefix, not actual SPKG)");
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
  var elements=g.records.SelectMany(x=>x.inputElements).ToArray();Check(elements.Length==791&&elements.All(e=>e.storageWindowValid)&&elements.Sum(e=>e.storedElementCount)==1798&&elements.Sum(e=>e.storedElementCount*e.decodedComponentsPerElement)==1883&&elements.Count(e=>e.destinationStart!=0)==16,"CPU reader descriptor fields");
  Check(elements.Where(e=>e.structureSlot>0).All(e=>string.Equals(e.originalFormat,e.storageFormatName,StringComparison.OrdinalIgnoreCase)&&(e.weightStart<0||e.weightStart==e.destinationStart)),"Original format and Start annotation agreement");
  // Small explicit source windows: raw words are retained even for nonfinite values.
  var cpuGroup=new ModelSourceGroup{vertexCount=1,vertexOffset=0,vertexLength=4,stride=4};
  foreach(int code in Enumerable.Range(1,14)){var e=new ShaderInputElement{name="test",packedWord=(code<<6)|(1<<11)};e.DecodeStorage(4);var v=ModelVertexAttribute.Create(e,4);Check(v!=null&&v.ByteWidth==ShaderInputElement.StorageSizes[code]&&v.ReadFiniteValues(new byte[4],cpuGroup,0).Length==ShaderInputElement.OutputCounts[code],"CPU reader code "+code);}
  var normal=new ShaderInputElement{name="normal",packedWord=(9<<6)|(1<<11)};normal.DecodeStorage(4);var normalView=ModelVertexAttribute.Create(normal,4);Check(normalView.ReadWords(new byte[]{128,0,0,0},cpuGroup,0).Single()==128&&Math.Abs(normalView.ReadFiniteValues(new byte[]{128,0,0,0},cpuGroup,0).Single()-(-128f/127f))<0.000001f,"Signed normalization without clamp");
  var packed=new ShaderInputElement{name="normal",packedWord=(11<<6)|(1<<11)};packed.DecodeStorage(4);var packedView=ModelVertexAttribute.Create(packed,4);Check(packedView.ReadFiniteValues(BitConverter.GetBytes(511u|(511u<<10)|(1022u<<20)),cpuGroup,0).SequenceEqual(new float[]{0,0,1}),"Packed biased 10-bit normal");
  var malformed=new ShaderInputElement{name="invalid",packedWord=(31<<6)|(1<<11)};malformed.DecodeStorage(4);Check(!malformed.storageWindowValid&&ModelVertexAttribute.Create(malformed,4)==null,"Unknown storage remains raw");
  var tooWide=new ShaderInputElement{name="invalid",packedWord=(1<<6)|(2<<11)};tooWide.DecodeStorage(4);Check(!tooWide.storageWindowValid&&ModelVertexAttribute.Create(tooWide,4)==null,"Out of stride shape declined");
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
  Check(g.records.Count(x=>x.typeCode==137&&x.inputElements.Any(e=>e.structureSlot>0))==109&&g.records.Sum(x=>x.inputElements.Count(e=>e.structureSlot>0))==762,"Input structure correspondence coverage");
  Check(layout.inputElements.Single(e=>e.name=="Joint").originalFormat=="S16"&&layout.inputElements.Single(e=>e.name=="Position").originalFormat=="S16N","Original rigid formats");
  Check(viewCopy.groups[0].pcAttributeViews.Single(v=>v.name=="Joint").originalFormat=="S16"&&viewCopy.groups[0].pcAttributeViews.Single(v=>v.name=="Joint").structureSlot>0,"Serialized original format provenance");
  var eight=g.records.Single(x=>x.name=="IASkinTB8wt");Check(eight.inputElements.Where(e=>e.name=="Weight").Select(e=>e.originalFormat).SequenceEqual(new[]{"S16N","U8N","F16"})&&eight.inputElements.Where(e=>e.name=="Weight").Select(e=>e.weightStart).SequenceEqual(new[]{0,1,5}),"Split weight annotations");
  var two=g.records.Single(x=>x.name=="IASkinTBN2wt");Check(two.inputElements.Single(e=>e.name=="Joint").originalFormat=="F16","Two-weight joint storage");
  var badCorrespondence=(byte[])bytes.Clone();int positionDescriptor=layout.inputElements[0].descriptorOffset+4;Array.Copy(BitConverter.GetBytes(layout.inputElements[0].packedWord^(1<<22)),0,badCorrespondence,positionDescriptor,4);var mismatch=ShaderPackageSourceGraph.Build(badCorrespondence).Resolve(layout.handleWord,137);Check(mismatch.inputElements.Length==10&&mismatch.inputElements.All(e=>e.structureSlot==0),"Offset mismatch retains layout but declines all annotations");
  var badInput=(byte[])bytes.Clone();Array.Clear(badInput,layout.offset+24,4);var partial=ShaderPackageSourceGraph.Build(badInput);Check(partial.records.Length==2904&&partial.Resolve(layout.handleWord,137).inputElements.Length==0,"Malformed input record retains framing");
  var c=new MaterialSourceCommand{kind=1,slot=366,thirdWord=unchecked((int)0x7b2c216e),constantSpanIndex=0};var span=new MaterialSourceSpan{offset=100,length=352,words=new int[88]};var r=new MaterialSourceRecord{commands=new[]{c},candidateConstants=new[]{span}};var mrl=new MaterialSourceGraph{records=new[]{r}};
  mrl.BindShaderPackage(g,"test");Check(c.pcShaderObjectName=="$Globals"&&span.pcMembers.Length==36&&span.pcMembers.Single(m=>m.name=="fAlbedoColor").offset==104,"Material binding");
  span.length=348;mrl.BindShaderPackage(g,"test");Check(span.pcMembers.Length==0,"Size mismatch");
  c.slot=light.slot;c.thirdWord=light.handleWord;span.words=new int[light.constantWordCount];span.length=4*light.constantWordCount;mrl.BindShaderPackage(g,"test");Check(span.pcMembers.Length==8&&span.pcMembers.All(m=>m.words.Length==48&&m.finiteFloats==null),"Opaque MRL aggregate retention");
  // Real package records, synthetic material commands; original MRL corpus is
  // independently audited by check_material_shader_closure.py.
  ShaderPackageRecord ByName(string name)=>g.records.Single(x=>x.name==name);
  // PS4 key arithmetic is exact; these explicit PC declaration inputs are hypotheses.
  Check(ShaderKeyResearch.ReducePs4Words(Array.Empty<uint>())==0xffffffff811c9dc5UL&&ShaderKeyResearch.ReducePs4Words(new uint[]{0})==0xdebb20e356fd02c5UL&&ShaderKeyResearch.ReducePs4Words(new uint[]{0x12345678,0x90abcdef})==0xcd96d2aa581bd2f8UL,"PS4 ordered key reduction vectors");
  var keyPass=ByName("TSystem").technique.passes.Single(p=>p.name=="Copy");
  var keyState=new uint[g.records.Length+1];foreach(var rr in g.records)keyState[rr.slot]=unchecked((uint)rr.handleWord);
  var keyInput=new uint[]{0xa7d7d000,0,0,0};
  Check(ShaderKeyResearch.TryTracePs4Candidate(g,keyPass,keyInput,keyState,0,out var keyTrace,out var keyStatus),keyStatus);
  Check(keyTrace.Select(w=>w.value).SequenceEqual(new uint[]{0xa7d7d000,0,0x90bc8000,0xee329000,0x95184000,0x0af34338})&&ShaderKeyResearch.ReducePs4Words(keyTrace.Select(w=>w.value).ToArray())==0x729d91624b74292eUL,"Original declaration candidate word order");
  Check(keyTrace[0].inputIndex==0&&keyTrace[1].kind=="encode_targets"&&keyTrace[2].stageIndex==0&&keyTrace[3].stageIndex==1&&keyTrace[4].dependencySlot==ByName("FSystemCopy").slot&&keyTrace[5].kind=="non-function state","Word provenance");
  Check(ShaderKeyResearch.TryTracePs4Candidate(g,keyPass,keyInput,keyState,0x12345678,out var encodedTrace,out _)&&encodedTrace[1].value==0x12345678&&ShaderKeyResearch.ReducePs4Words(encodedTrace.Select(w=>w.value).ToArray())==0x9ccd1d2734832e3eUL,"Explicit encode_targets preserved");
  keyState[ByName("FSystemCopy").slot]=unchecked((uint)ByName("PS_SystemCopy").handleWord);
  Check(!ShaderKeyResearch.TryTracePs4Candidate(g,keyPass,keyInput,keyState,0,out var badKeyTrace,out _)&&badKeyTrace.Length==0,"Cyclic explicit state rejected atomically");
  keyState[ByName("FSystemCopy").slot]=0;
  Check(ShaderKeyResearch.TryTracePs4Candidate(g,keyPass,keyInput,keyState,0,out var absentKeyTrace,out _)&&absentKeyTrace.Length==4,"Zero function state omitted");
  Check(!ShaderKeyResearch.TryTracePs4Candidate(g,keyPass,keyInput,new uint[1],0,out _,out _),"Incomplete explicit state rejected");

  MaterialSourceCommand Select(string objectName,string selectionName,int index){var obj=ByName(objectName);return new MaterialSourceCommand{kind=0,slot=obj.slot,thirdWord=obj.handleWord,valueWord=ByName(selectionName).handleWord,index=index};}
  var albedo=Select("FAlbedo","FAlbedoMap",0);var uvSelection=Select("FUVAlbedoMap","FUVPrimary",1);
  var selectionMaterial=new MaterialSourceRecord{offset=64,headerWords=new int[15],commands=new[]{albedo,uvSelection}};
  selectionMaterial.headerWords[0]=0x7a116358;selectionMaterial.headerWords[3]=ByName("BSSolid").handleWord;selectionMaterial.headerWords[4]=ByName("DSZTestWrite").handleWord;selectionMaterial.headerWords[5]=ByName("RSMesh").handleWord;
  var selectionMrl=new MaterialSourceGraph{records=new[]{selectionMaterial}};selectionMrl.BindShaderPackage(g,"test");var closure=selectionMaterial.shaderSelectionGraph;
  Check(closure.states.Select(x=>x.name).SequenceEqual(new[]{"BSSolid","DSZTestWrite","RSMesh"})&&closure.states.Select(x=>x.materialHeaderOffset).SequenceEqual(new[]{76,80,84}),"Exact render state handles");
  Check(closure.selections.Length==2&&closure.nodes.Select(x=>x.packageSlot).Distinct().Count()==closure.nodes.Length,"Unique closure nodes");
  var uvEdge=closure.edges.Single(x=>x.ownerSlot==ByName("FAlbedoMap").slot&&x.originalSlot==ByName("FUVAlbedoMap").slot);
  Check(uvEdge.effectiveSlot==ByName("FUVPrimary").slot&&uvEdge.selectionCommandIndex==1&&uvEdge.objectTableOffset>=ByName("FAlbedoMap").offset,"Single replacement per original object reference");
  var techniqueGraph=closure.technique;Check(techniqueGraph.className=="nDraw::DDMrlStdEstScr"&&techniqueGraph.packageSlot==ByName("TDDMaterialStdEstScr").slot,"Constructor technique identity");
  Check(techniqueGraph.passes.Select(x=>x.name).SequenceEqual(new[]{"Default","GBufferPass","GBufferPassMRT","RSM"}),"Declared material passes");
  Check(techniqueGraph.passes.All(x=>x.originalHandles.Length==6&&x.effectiveSlots.Count(v=>v>0)==2&&x.reachableSlots.Length>2&&x.effectiveSlots.Where(v=>v>0).All(v=>x.reachableSlots.Contains(v))),"Original pass roots and reachability");
  Check(techniqueGraph.nodes.Select(x=>x.packageSlot).SequenceEqual(techniqueGraph.passes.SelectMany(x=>x.reachableSlots).Distinct().OrderBy(x=>x)),"Shared pass graph membership");
  Check(techniqueGraph.edges.All(x=>techniqueGraph.nodes.Any(v=>v.packageSlot==x.ownerSlot)&& (x.effectiveSlot==0||techniqueGraph.nodes.Any(v=>v.packageSlot==x.effectiveSlot))),"Shared pass closure edges");
  selectionMaterial.headerWords[0]^=1;Check(MaterialShaderTechniqueGraph.Identify(selectionMaterial,g).passes.Length==0,"Unknown class does not infer a technique");selectionMaterial.headerWords[0]^=1;
  var jsonOptions=new JsonSerializerOptions{IncludeFields=true};var closureRoundTrip=JsonSerializer.Deserialize<MaterialShaderSelectionGraph>(JsonSerializer.Serialize(closure,jsonOptions),jsonOptions);
  Check(closureRoundTrip.edges.Length==closure.edges.Length&&closureRoundTrip.selections[1].selectionSlot==uvEdge.effectiveSlot,"Selection graph serialization");
  Check(closureRoundTrip.technique.passes[0].reachableSlots.SequenceEqual(techniqueGraph.passes[0].reachableSlots)&&closureRoundTrip.technique.edges.Length==techniqueGraph.edges.Length,"Technique graph serialization");
  selectionMaterial.commands=new[]{albedo,uvSelection,Select("FUVAlbedoMap","FUVSecondary",2)};selectionMrl.BindShaderPackage(g,"test");
  Check(selectionMaterial.shaderSelectionGraph.edges.Single(x=>x.ownerSlot==ByName("FAlbedoMap").slot&&x.originalSlot==uvSelection.slot).effectiveSlot==0,"Ambiguous selection stays unresolved");
  selectionMaterial.commands=new[]{albedo,uvSelection};uvSelection.valueWord^=0x1000;selectionMaterial.headerWords[3]^=0x1000;selectionMrl.BindShaderPackage(g,"test");
  Check(selectionMaterial.shaderSelectionGraph.states[0].packageSlot==0&&selectionMaterial.shaderSelectionGraph.edges.Single(x=>x.ownerSlot==ByName("FAlbedoMap").slot&&x.originalSlot==uvSelection.slot).effectiveSlot==0,"Wrong hashes are not accepted");
  var states=g.records.Where(r=>r.renderState!=null).ToArray();Check(states.Length==256,"Render state count");Check(states.Count(r=>r.typeCode==4)==138&&states.Count(r=>r.typeCode==5)==40&&states.Count(r=>r.typeCode==6)==21&&states.Count(r=>r.typeCode==3||r.typeCode==10)==57,"State families");
  var alpha=states.Single(r=>r.name=="BSBlendAlpha").renderState;Check(alpha.blendEnableBitCandidate==1&&alpha.sourceFactorCodeCandidate==4&&alpha.destinationFactorCodeCandidate==5,"Blend candidates");
  Check(states.Single(r=>r.name=="BSAddRGB").renderState.colourWriteMaskCandidates[0]==7,"RGB mask");
  Check(states.Single(r=>r.name=="BSAlphaToCoverage").renderState.alphaToCoverageBitCandidate==1,"Coverage bit");
  Check(states.Single(r=>r.name=="DSZTestWrite").renderState.depthWriteBitCandidate==1&&states.Single(r=>r.name=="DSZTest").renderState.depthWriteBitCandidate==0,"Depth bits");
  Check(states.Single(r=>r.name=="RSMeshBias1").renderState.rasterDepthBiasCandidate==-32,"Signed bias");
  Check(states.Single(r=>r.name=="SSAlbedoMap").renderState.samplerExtraLength==64,"Sampler extension retained");
  Check(states.Sum(r=>r.renderState.fields.Length)==3377,"Named state fields");
  ShaderStateField StateField(string record,string field)=>states.Single(r=>r.name==record).renderState.fields.Single(f=>f.name==field);
  Check(StateField("BSBlendAlpha","blend_src").enumName=="BLEND_SRC_ALPHA"&&StateField("BSBlendAlpha","blend_dest").enumName=="BLEND_INV_SRC_ALPHA"&&StateField("BSBlendAlpha","blend_asrc").enumName=="BLEND_ONE","Separate color and alpha blending");
  Check(states.Count(r=>r.renderState.fields.Any(f=>f.name=="blend_enable"&&f.rawBits==3))==3,"Multi-target blend mask");
  Check(StateField("DSZTestWrite","depth_func").enumName=="CMP_LESS_EQUAL"&&StateField("DSPrimStencilTestNEQ","bface_func").enumName=="CMP_NOT_EQUAL","Depth and stencil compare");
  Check(StateField("RSMesh","cull_mode").enumName=="CULL_BACK"&&StateField("RSMeshCF","cull_mode").enumName=="CULL_FRONT"&&StateField("RSMeshCN","cull_mode").enumName=="CULL_NONE","Rasterizer culling");
  Check(StateField("RSMeshBias1","dbias").rawBits==-32&&StateField("SSShadowDepthComp","cmp_func").enumName=="CMP_GREATER","Signed bias and sampler comparison");
  Check(states.Sum(r=>r.renderState.fields.Count(f=>f.ps4TranslationCode>=0))==468,"Backend translated field count");
  Check(StateField("DSZWriteStencilWrite","fface_op_pass").ps4Translation=="kStencilOpReplaceOp"&&StateField("DSGUIStencilUpdate","fface_op_pass").ps4Translation=="kStencilOpAddWrap","Stencil backend translations");
  Check(StateField("SSBorderPoint","address_u").rawBits==3&&StateField("SSBorderPoint","address_u").ps4TranslationCode==6,"Address translation is not original code");
  Check(StateField("SSShadowDepthComp","filter").ps4TranslationCode==0x05500000&&StateField("SSShadowDepthComp","filter").ps4Translation.Contains("comparison enabled"),"Comparison filter dispatch");
  Check(StateField("SSEnvMapLODBias5","lod_bias").rawBits==0x40a00000,"Original sampler LOD bias bits");
  var samplerRecord=states.Single(r=>r.name=="SSPoint");var badSampler=(byte[])bytes.Clone();badSampler[samplerRecord.offset+24]=255;
  var unknownSampler=ShaderPackageSourceGraph.Build(badSampler).Resolve(samplerRecord.handleWord,samplerRecord.typeCode).renderState.fields.Single(f=>f.name=="filter");Check(unknownSampler.rawBits==255&&unknownSampler.ps4TranslationCode==-1&&unknownSampler.ps4Translation==null,"Unknown filter remains raw");
  var badBlend=(byte[])bytes.Clone();var blendRecord=states.Single(r=>r.name=="BSBlendAlpha");var blendWord=BitConverter.ToUInt32(badBlend,blendRecord.offset+24);Array.Copy(BitConverter.GetBytes((blendWord&~(255u<<9))|(255u<<9)),0,badBlend,blendRecord.offset+24,4);
  var unknownBlend=ShaderPackageSourceGraph.Build(badBlend).Resolve(blendRecord.handleWord,4).renderState.fields.Single(f=>f.name=="blend_src");Check(unknownBlend.rawBits==255&&unknownBlend.enumName==null,"Unknown enum remains raw");
  var maskRecord=states.Single(r=>r.name=="BSAddRGB");var badMask=(byte[])bytes.Clone();badMask[maskRecord.offset+32]=255;var maskGraph=ShaderPackageSourceGraph.Build(badMask);Check(maskGraph.Resolve(maskRecord.handleWord,4).renderState.colourWriteMaskCandidates.Length==0&&maskGraph.Resolve(maskRecord.handleWord,4).renderState.words.Length==4,"Invalid mask retains packed state");
  var functions=g.records.Where(x=>x.typeCode==2).ToArray();Check(functions.Length==1815&&functions.All(x=>x.function!=null)&&functions.Sum(x=>x.function.descriptors.Length)==8931,"Function descriptor prefixes");
  Check(functions.All(x=>x.function.ast!=null),"All function ASTs framed");var asts=functions.Select(x=>x.function.ast).ToArray();
  Check(asts.Sum(a=>a.statements.Length)==22704&&asts.Sum(a=>a.tokens.Length)==77759&&asts.Sum(a=>a.immediateWords.Length)==9195,"AST counts");
  Check(asts.Sum(a=>a.argumentCount)==3735&&asts.Sum(a=>a.objectSlots.Length)==6027&&asts.Sum(a=>a.dependencySlots.Length)==2391,"AST tables");
  Check(asts.Sum(a=>a.statements.Sum(s=>s.length))==488884&&asts.Sum(a=>a.statements.Sum(s=>s.childIndices.Count(i=>i>0)))==20889,"Exact body coverage and edges");
  foreach(var a in asts){Check(a.statements[0].parentIndex==0&&a.statements[0].offset==a.rootOffset,"Root");for(int i=0;i<a.statements.Length;i++){var st=a.statements[i];for(int j=0;j<st.childIndices.Length;j++){int child=st.childIndices[j];if(child==0){Check(st.childOffsets[j]==0,"Absent child");continue;}Check(child>i+1&&child<=a.statements.Length,"Child order");var target=a.statements[child-1];Check(target.offset==st.childOffsets[j]&&target.parentIndex==i+1&&target.parentPointerSlot==j,"Reciprocal child link");}}}
  var tokens=asts.SelectMany(a=>a.tokens).ToArray();Check(tokens.Count(t=>t.subscriptCount>0)==7720&&tokens.Count(t=>t.immediateWordCount>0)==9180&&tokens.Where(t=>t.immediateWordCount>0).Sum(t=>t.immediateWordCount)==9195,"Decoded token shapes");
  Check(tokens.Count(t=>t.typeCode==5&&g.records[t.recordSlot-1].typeCode==2)==2294&&tokens.Count(t=>t.typeCode==9&&g.records[t.recordSlot-1].typeCode==8)==206,"Exact call and cast target kinds");
  Check(tokens.Count(t=>t.methodCode>=0)==1585&&tokens.Count(t=>t.intrinsicCode>=0)==2960&&tokens.Count(t=>t.typeCode==8&&t.classType>=0)==92&&tokens.Count(t=>t.typeCode==10&&t.argumentCount>=0)==2153,"Other packed token fields");
  var ease=functions.Single(x=>x.name=="easeIn");var matrix=ease.function.ast.tokens.Single(t=>t.immediateWordCount==16);Check(matrix.rawWord==0x344144&&matrix.immediateWordIndex==3&&matrix.columnCount==4&&matrix.rowCount==4,"Original matrix immediate");
  var badImmediate=(byte[])bytes.Clone();Array.Copy(BitConverter.GetBytes((matrix.rawWord&0xfffff)|unchecked((int)0xfff00000)),0,badImmediate,matrix.offset,4);Check(ShaderPackageSourceGraph.Build(badImmediate).Resolve(ease.handleWord,2).function.ast==null,"Out of range immediate isolates AST");
  var transparency=functions.Single(x=>x.name=="FTransparencyAlpha");var ast=transparency.function.ast;
  Check(ast.tokens.Select(x=>x.rawWord).SequenceEqual(new[]{1,0x008400fb,0x001020e1,0x002a0002}),"Original transparency token words");
  Check(ast.tokens[0].localIndex==0&&g.records[ast.tokens[1].recordSlot-1].name=="MATERIAL_CONTEXT"&&ast.tokens[1].memberIndex==15&&g.records[ast.tokens[2].recordSlot-1].name=="CBMaterial"&&ast.tokens[2].memberIndex==1&&ast.tokens[3].operatorName=="OP_MUL"&&ast.tokens[3].argumentCount==0,"Original token fields");
  var expressions=asts.SelectMany(a=>a.statements).Where(st=>st.typeCode==3).ToArray();
  Check(expressions.Length==12550&&expressions.All(st=>st.operandStatus=="Candidate postfix graph")&&expressions.Sum(st=>st.expressionRoots.Length)==12556,"Postfix expression roots");
  Check(asts.Sum(a=>a.operandTokenIndices.Length)==65203&&tokens.All(x=>x.operandCount>=0),"Operand link counts");
  foreach(var a in asts)foreach(var st in a.statements.Where(x=>x.typeCode==3)){
   var indices=st.expressionRoots.Concat(Enumerable.Range(st.firstToken,st.tokenCount).SelectMany(i=>a.operandTokenIndices.Skip(a.tokens[i].firstOperand).Take(a.tokens[i].operandCount))).OrderBy(i=>i);
   Check(indices.SequenceEqual(Enumerable.Range(st.firstToken+1,st.tokenCount)),"Each expression token is exactly one root or operand");
   for(int i=st.firstToken;i<st.firstToken+st.tokenCount;i++){var tok=a.tokens[i];Check(a.operandTokenIndices.Skip(tok.firstOperand).Take(tok.operandCount).All(j=>j>st.firstToken&&j<=i),"Strict backward local operand edges");}
  }
  Check(ast.operandTokenIndices.SequenceEqual(new[]{1,2,3})&&ast.statements.Single(x=>x.typeCode==3).expressionRoots.SequenceEqual(new[]{4})&&ast.tokens[3].operandCount==2,"Transparency operand order");
  Check(functions.Where(x=>x.function.ast.statements.Any(st=>st.expressionRoots!=null&&st.expressionRoots.Length>1)).Select(x=>x.name).OrderBy(x=>x).SequenceEqual(new[]{"PS_DDMaterialWaterDepth","PS_WaterMask"}),"Preserved multi-root returns");
  foreach(int corrupt in new[]{0x002a0002,unchecked((int)0xffff0002),0x003a0002}){var badOperands=(byte[])bytes.Clone();int index=corrupt==0x003a0002?3:0;Array.Copy(BitConverter.GetBytes(corrupt),0,badOperands,ast.tokens[index].offset,4);var badGraph=ShaderPackageSourceGraph.Build(badOperands).Resolve(transparency.handleWord,2).function.ast;Check(badGraph!=null&&badGraph.tokens.Length==4&&badGraph.tokens[index].rawWord==corrupt&&badGraph.operandTokenIndices.Length==0&&badGraph.statements.Single(x=>x.typeCode==3).expressionRoots.Length==0&&badGraph.tokens.All(x=>x.operandCount==-1),"Invalid operand graph isolated, AST retained");}
  var badAst=(byte[])bytes.Clone();Array.Copy(BitConverter.GetBytes(ast.rootOffset),0,badAst,ast.rootOffset+4,4);var rejectedAst=ShaderPackageSourceGraph.Build(badAst);Check(rejectedAst.records.Length==2904&&rejectedAst.Resolve(transparency.handleWord,2).function.ast==null&&rejectedAst.Resolve(transparency.handleWord,2).function.descriptors.Length==transparency.function.descriptors.Length,"Cycle isolates AST only");
  badAst=(byte[])bytes.Clone();badAst[ast.tokens[0].offset]&=0xf0;rejectedAst=ShaderPackageSourceGraph.Build(badAst);Check(rejectedAst.Resolve(transparency.handleWord,2).function.ast==null,"Invalid token type isolated");
  var max4=functions.Single(x=>x.name=="max4");Check(max4.function.descriptors.Length==2&&max4.function.sectionOffsets.Length==5,"Function directory");
  Check(tokens.Count(x=>x.intrinsicCode>=0&&x.functionTypeName!=null)==2960&&tokens.Count(x=>x.methodCode>=0&&x.functionTypeName!=null)==1585,"Original named call codes");
  Check(max4.function.ast.tokens.Where(x=>x.intrinsicCode>=0).All(x=>x.functionTypeName=="FT_MAX")&&functions.Single(x=>x.name=="FSystemCopy").function.ast.tokens.Single(x=>x.methodCode>=0).functionTypeName=="FT_SAMPLE","Call site names");
  var structures=g.records.Where(x=>x.typeCode==8).ToArray();Check(structures.Length==247&&structures.All(x=>x.structure!=null)&&structures.Sum(x=>x.structure.members.Length)==1485,"Structure schemas");
  var structureMembers=structures.SelectMany(x=>x.structure.members).ToArray();Check(structureMembers.Count(x=>x.structureSlot>0)==13&&structureMembers.Count(x=>x.semanticName!=null)==1364,"Nested structures and semantic names");
  var annotations=structureMembers.SelectMany(x=>x.annotations).ToArray();Check(annotations.Length==1618&&annotations.Count(x=>x.descriptor.name=="Format"&&x.stringValue!=null)==794&&annotations.Count(x=>x.descriptor.name=="Offset")==794,"Original structure annotations");
  var context=structures.Single(x=>x.name=="MATERIAL_CONTEXT");Check(context.structure.members[15].descriptor.name=="transparency"&&context.structure.members[15].dataType==1,"Transparency member identity");
  Check(tokens.Count(x=>x.typeCode==11&&g.records[x.recordSlot-1].structure!=null&&x.memberIndex<g.records[x.recordSlot-1].structure.members.Length)==5453,"Bounded structure member references");
  var copyStruct=structures.Single(x=>x.name=="IA_SYSTEM_COPY");Check(copyStruct.structure.members[0].annotations.Single(x=>x.descriptor.name=="Format").stringValue=="F32","Original vertex format annotation");
  var badStruct=(byte[])bytes.Clone();Array.Copy(BitConverter.GetBytes(copyStruct.offset+28),0,badStruct,copyStruct.offset+28,4);var malformedStruct=ShaderPackageSourceGraph.Build(badStruct);Check(malformedStruct.records.Length==2904&&malformedStruct.Resolve(copyStruct.handleWord,8).structure==null&&malformedStruct.Resolve(context.handleWord,8).structure!=null,"Malformed structure isolated");
  var badCall=(byte[])bytes.Clone();var call=max4.function.ast.tokens.First(x=>x.intrinsicCode>=0);Array.Copy(BitConverter.GetBytes((call.rawWord&65535)|unchecked((int)0xffff0000)),0,badCall,call.offset,4);var unknownCall=ShaderPackageSourceGraph.Build(badCall).Resolve(max4.handleWord,2).function.ast;Check(unknownCall!=null&&unknownCall.tokens.Any(x=>x.intrinsicCode==65535&&x.functionTypeName==null),"Unknown call code retains token");
  var techniques=g.records.Where(x=>x.typeCode==7).ToArray();Check(techniques.Length==70&&techniques.All(x=>x.technique!=null)&&techniques.Sum(x=>x.technique.passes.Length)==248,"Technique passes");Check(techniques.Sum(x=>x.technique.passes.Sum(y=>y.functionNames.Count(z=>z.Length>0)))==519&&techniques.Sum(x=>x.technique.extraDescriptors.Length)==7,"Function links and extra descriptors");
  var system=techniques.Single(x=>x.name=="TSystem");Check(system.technique.passes[0].name=="Copy"&&system.technique.passes[0].functionNames.Take(2).SequenceEqual(new[]{"VS_System","PS_SystemCopy"}),"Original named Copy pass");
  var allPasses=techniques.SelectMany(x=>x.technique.passes).ToArray();
  Check(allPasses.Sum(x=>x.resolvedStateSlots.Count(v=>v>0))==225&&allPasses.Sum(x=>x.stateSlots.Count(v=>v==0))==519,"Packed pass state slots");
  Check(system.technique.passes[0].stateNames[1]=="RSDefault"&&system.technique.passes[0].stateNames[2]=="DSDefault"&&system.technique.passes[0].stateSlots[0]==0,"Copy pass states; zero unspecified");
  Check(techniqueGraph.passes.All(x=>x.declaredStateSlots.Length==3&&x.declaredStateSlots.All(v=>v==0)),"Material technique preserves zero states separately");
  var wrongState=(byte[])bytes.Clone();int stateOffset=system.technique.passes[0].offset+24;wrongState[stateOffset]=1;wrongState[stateOffset+1]=(byte)(wrongState[stateOffset+1]&0xfc);var wrongStateGraph=ShaderPackageSourceGraph.Build(wrongState);var wrongStatePass=wrongStateGraph.Resolve(system.handleWord,7).technique.passes[0];Check(wrongStatePass.stateSlots[0]==1&&wrongStatePass.resolvedStateSlots[0]==0&&wrongStatePass.functionNames[1]=="PS_SystemCopy","Wrong state kind retained without erasing pass");
  var segmentation=techniques.Single(x=>x.name=="TMaterialStd").technique.extraDescriptors.Single();Check(segmentation.name=="Segmentation"&&segmentation.words[7]==1,"Technique extra value");
  var badFunction=(byte[])bytes.Clone();Array.Clear(badFunction,max4.offset+36,4);var malformedFunction=ShaderPackageSourceGraph.Build(badFunction);Check(malformedFunction.records.Length==2904&&malformedFunction.Resolve(max4.handleWord,2).function==null&&malformedFunction.Resolve(system.handleWord,7).technique!=null,"Malformed function retained; identity still resolved");
  var badTechnique=(byte[])bytes.Clone();badTechnique[system.offset+29]^=0x10;var malformedTechnique=ShaderPackageSourceGraph.Build(badTechnique);Check(malformedTechnique.records.Length==2904&&malformedTechnique.Resolve(system.handleWord,7).technique==null,"Invalid pass hash isolated");
  var declarations=g.records.Where(r=>r.function!=null).SelectMany(r=>new[]{r.function.firstDescriptor}.Concat(r.function.descriptors)).ToArray();
  Check(declarations.Length==10746&&declarations.Count(d=>d.declaredTypeStatus=="Original numeric declaration")==8722&&declarations.Count(d=>d.declaredStructureSlot>0)==2009&&declarations.Count(d=>d.declaredClass==6&&d.declaredData==-1)==15,"Declared function types");
  var skin=g.records.Single(r=>r.name=="FSkinning8Weight");var ret=skin.function.firstDescriptor;
  Check(ret.declaredClass==4&&ret.declaredData==1&&ret.declaredColumns==4&&ret.declaredRows==3&&ret.declaredElements==1,"Original skinning matrix return declaration");
  var arg=skin.function.descriptors[0];Check(arg.declaredStructureSlot>0&&g.records[arg.declaredStructureSlot-1].typeCode==8,"Original skinning argument structure");
  var badDeclaration=(byte[])bytes.Clone();Array.Copy(BitConverter.GetBytes(arg.words[2]&~4095),0,badDeclaration,arg.offset+8,4);var partialType=ShaderPackageSourceGraph.Build(badDeclaration).Resolve(skin.handleWord,2).function;
  Check(partialType.ast!=null&&partialType.descriptors[0].declaredStructureSlot==0&&partialType.descriptors[0].declaredTypeStatus.StartsWith("Unresolved"),"Malformed declared structure retains AST");
  Check(tokens.Count(x=>x.sourceDeclarationKind==1)==24047&&tokens.Count(x=>x.sourceDeclarationKind==2)==3145&&tokens.Count(x=>x.sourceDeclarationKind==3)==5453&&tokens.Count(x=>x.sourceDeclarationKind==4)==2294,"Token declaration provenance counts");
  Check(tokens.Count(x=>x.sourceClass==2)==7654&&tokens.Count(x=>x.sourceClass==3)==18092&&tokens.Count(x=>x.sourceClass==4)==1008&&tokens.Count(x=>x.sourceClass==5)==7937,"Original declaration-backed token shape counts");
  var bufferToken=ast.tokens.Single(x=>x.sourceDeclarationKind==2);Check(bufferToken.sourceClass==2&&bufferToken.sourceData==1&&bufferToken.sourceColumns==1&&bufferToken.sourceRows==1,"Transparency original scalar declaration");
  var badBufferIndex=(byte[])bytes.Clone();Array.Copy(BitConverter.GetBytes((bufferToken.rawWord&0xfffff)|unchecked((int)0xfff00000)),0,badBufferIndex,bufferToken.offset,4);var badBufferAst=ShaderPackageSourceGraph.Build(badBufferIndex).Resolve(transparency.handleWord,2).function.ast;Check(badBufferAst!=null&&badBufferAst.tokens[2].sourceDeclarationKind==0&&badBufferAst.tokens[2].sourceClass==0,"Invalid buffer member retains token without declaration");
  var refs=g.records.Where(x=>x.function!=null).SelectMany(x=>x.function.references).ToArray();Check(refs.Length==6027&&refs.Count(x=>x.objectTableOffset>=0)==6027&&refs.Count(x=>x.dependencyTableOffset>=0)==2391&&refs.Sum(x=>x.callTokenIndices.Length)==2294&&refs.Count(x=>x.callTokenIndices.Length>0)==1839&&refs.Count(x=>x.callTokenIndices.Length>0&&x.dependencyTableOffset<0)==278,"Separate function reference provenance");
  foreach(var f in g.records.Where(x=>x.function?.ast!=null).Select(x=>x.function))foreach(var link in f.references)Check(link.callTokenIndices.All(i=>f.ast.tokens[i-1].typeCode==5&&f.ast.tokens[i-1].recordSlot==link.targetSlot),"Canonical direct call token indices");
  var t=g.Tree(bytes);Check(t.Nodes.Count(n=>n.kind=="shader record")==2904,"Source tree");Check(t.Nodes.Count(n=>n.kind=="shader handle"&&n.targetNode>0&&t.Nodes[n.targetNode-1].typeCode==2)==519,"Source tree function links");
  Check(t.Nodes.Count(n=>n.kind=="shader texture declaration")==196&&t.Nodes.Count(n=>n.kind=="shader texture default")==196&&t.Nodes.Count(n=>n.kind=="shader texture annotation value")==186&&t.Nodes.Count(n=>n.kind=="shader texture annotation string")==18,"Texture Inspector nodes");
  Check(t.Nodes.Count(n=>n.kind=="shader state field")==3377,"Named state Inspector fields");
  Check(t.Nodes.Count(n=>n.kind=="shader pass state"&&n.targetNode>0)==225,"Pass state Inspector links");
  Check(t.Nodes.Count(n=>n.kind=="shader declared type")==10746&&t.Nodes.Count(n=>n.kind=="shader declared type"&&n.targetNode>0&&t.Nodes[n.targetNode-1].typeCode==8)==2009,"Declared type nodes and links");
  Check(t.Nodes.Count(n=>n.kind=="shader statement")==22704&&t.Nodes.Count(n=>n.kind=="shader expression token")==77759,"AST source nodes");
  Check(t.Nodes.Count(n=>n.kind=="shader statement pointer"&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader statement")==20889,"Statement node links");
  Check(t.Nodes.Count(n=>n.kind=="shader reference summary link"&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader record")==6027,"Reference summary links");
  Check(t.Nodes.Count(n=>n.kind=="shader record index"&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader record")==8418,"Package node links");
  Check(t.Nodes.Count(n=>n.kind=="shader expression token"&&n.targetNode>0)==47453,"Variable, struct, call, cast and immediate token node links");
  Check(t.Nodes.Count(n=>n.kind=="input element"&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader structure member")==762,"Input element to original structure member links");
  Check(t.Nodes.Count(n=>n.kind=="shader structure member")==1485&&t.Nodes.Count(n=>n.kind=="shader annotation value")==1618,"Structure source nodes");
  Check(t.Nodes.Count(n=>n.kind=="shader expression token"&&n.typeCode==11&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader structure member")==5453,"Exact member links");
  Check(t.Nodes.Count(n=>n.kind=="shader expression token"&&n.typeCode==1&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="constant descriptor")==3145,"Exact constant member links");
  Check(t.Nodes.Count(n=>n.kind=="shader operand link"&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader expression token")==65203,"Inspector operand links");
  Check(t.Nodes.Count(n=>n.kind=="shader expression root"&&n.targetNode>0&&t.Nodes[n.targetNode-1].kind=="shader expression token")==12556,"Inspector root links");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<ShaderPackageSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.Resolve(0x6c80120e,0).members.Length==7&&copy.Resolve(layout.handleWord,137).inputElements.Length==10,"Round trip");Check(copy.Resolve(maskRecord.handleWord,4).renderState.colourWriteMaskCandidates[0]==7,"State serialization");Check(copy.Resolve(samplerRecord.handleWord,samplerRecord.typeCode).renderState.fields.Single(f=>f.name=="filter").ps4TranslationCode==0x05000000,"Backend translation serialization");Check(copy.Resolve(blendRecord.handleWord,4).renderState.fields.Single(f=>f.name=="blend_src").enumName=="BLEND_SRC_ALPHA","Named state serialization");Check(copy.Resolve(system.handleWord,7).technique.passes[0].stateNames[1]=="RSDefault","Pass state serialization");Check(copy.Resolve(system.handleWord,7).technique.passes[0].functionNames[1]=="PS_SystemCopy"&&copy.Resolve(max4.handleWord,2).function.descriptors.Length==2,"Function and technique serialization");
  Check(copy.Resolve(albedoTexture.handleWord,1).texture.annotations.Single(a=>a.descriptor.name=="SasUiDescription").stringBytes.SequenceEqual(albedoDesc.stringBytes),"Texture annotation byte serialization");
  Check(copy.Resolve(transparency.handleWord,2).function.ast.tokens.Select(x=>x.rawWord).SequenceEqual(ast.tokens.Select(x=>x.rawWord)),"AST token serialization");
  Check(copy.Resolve(ease.handleWord,2).function.ast.tokens.Single(t=>t.immediateWordCount==16).immediateWordIndex==3,"Immediate span serialization");
  Check(copy.Resolve(transparency.handleWord,2).function.ast.statements[0].childIndices.SequenceEqual(ast.statements[0].childIndices),"AST edge serialization");
  Check(copy.Resolve(transparency.handleWord,2).function.ast.operandTokenIndices.SequenceEqual(ast.operandTokenIndices)&&copy.Resolve(transparency.handleWord,2).function.ast.statements.Single(x=>x.typeCode==3).expressionRoots.SequenceEqual(new[]{4}),"Operand graph serialization");
  Check(copy.Resolve(context.handleWord,8).structure.members[15].descriptor.name=="transparency"&&copy.Resolve(copyStruct.handleWord,8).structure.members[0].annotations.Any(x=>x.stringValue=="F32")&&copy.Resolve(max4.handleWord,2).function.ast.tokens.Any(x=>x.functionTypeName=="FT_MAX"),"Structure and call name serialization");
  Check(copy.Resolve(skin.handleWord,2).function.firstDescriptor.declaredRows==3&&copy.Resolve(skin.handleWord,2).function.descriptors[0].declaredStructureSlot==arg.declaredStructureSlot,"Declared type serialization");
  Check(copy.Resolve(transparency.handleWord,2).function.ast.tokens[2].sourceDeclarationOffset==bufferToken.sourceDeclarationOffset&&copy.Resolve(transparency.handleWord,2).function.ast.tokens[2].sourceData==1,"Token declaration serialization");
  Check(copy.Resolve(layout.handleWord,137).inputElements.All(e=>e.storageWindowValid)&&copy.Resolve(transparency.handleWord,2).function.references.Length==2,"Storage and reference summary serialization");
  foreach(int p in new[]{4,12,16,24,24+4*2904,24+4*2904+12}){var bad=(byte[])bytes.Clone();Array.Clear(bad,p,4);Check(ShaderPackageSourceGraph.Build(bad).records.Length==0,"Invalid record table at "+p);}
  Check(ShaderPackageSourceGraph.Build(new byte[4]).records.Length==0,"Truncated envelope");Console.WriteLine("PASS MFX source graph, exact binding, member shape, serialization and malformed inputs");return 0;
 }
}
