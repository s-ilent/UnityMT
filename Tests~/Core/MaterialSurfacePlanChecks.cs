using System;
using System.IO;
using System.Linq;
using UnityMT;

internal static class MaterialSurfacePlanChecks {
 static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 static void Reject(Action f,string why){try{f();}catch(InvalidDataException){return;}throw new InvalidDataException(why);}
 internal static void Run(){
  const string sha="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
  var expression=new MaterialOperationExpression{commandIndex=4,expressionKey=new string('1',64),root=2,requiresContext=true,operations=new[]{
   new MaterialOperation{kind="ContextInput",components=3,contextStructureHandle=0x100008,contextParameterIndex=0,memberIndex=5,memberName="color"},
   new MaterialOperation{kind="Property",components=3,bufferHandle=0x100001,memberIndex=2,words=new[]{0x3f800000,0x3f000000,0x3f800000}},
   new MaterialOperation{kind="Multiply",components=3,inputs=new[]{0,1}}}};
  var graph=new MaterialOperationGraph{packageSha256=sha,expressions=new[]{expression}};
  var site=new MaterialSamplingSite{functionHandle=0x100002,tokenIndex=6,textureHandle=0x100003,textureIndex=0,textureCommandIndex=1,textureType=2,texturePath="synthetic/a",samplerHandle=0x100004,samplerCommandIndex=2,methodCode=96};
  var recipe=new MaterialSurfaceRecipe{surfaceMode="Cutout",producers=new[]{
   new MaterialSurfaceProducer{id=0,kind="UV",uvChannel=0},
   new MaterialSurfaceProducer{id=1,kind="Sample2D",samplingFunctionHandle=site.functionHandle,samplingTokenIndex=6,uvProducer=0,samplePort=3,samplerPolicy="TextureAssociatedApproximation"},
   new MaterialSurfaceProducer{id=2,kind="Swizzle",inputProducer=1,swizzle="xyz"},
   new MaterialSurfaceProducer{id=3,kind="Expression",commandIndex=4},
   new MaterialSurfaceProducer{id=4,kind="Swizzle",inputProducer=1,swizzle="w"},
   new MaterialSurfaceProducer{id=5,kind="Constant",words=new[]{0x3f000000}}},
   contextBindings=new[]{new MaterialContextBinding{consumer=3,structureHandle=0x100008,parameterIndex=0,memberIndex=5,producer=2}},
   outputs=new[]{new MaterialSurfaceOutput{port=3,producer=3},new MaterialSurfaceOutput{port=4,producer=4},new MaterialSurfaceOutput{port=5,producer=5},new MaterialSurfaceOutput{port=9,producer=3}}};
  MaterialSurfacePlan Build()=>MaterialSurfacePlan.Compose(graph,new[]{site},recipe);
  var a=Build();Check(a.operations.Length==8&&a.outputs.Length==4&&a.operations.Count(o=>o.kind=="Sample2D")==1&&a.outputs[0].operation==a.outputs[3].operation,"Multi-output plan reuses producer and sample");
  Check(a.operations.Single(o=>o.kind=="ContextBinding").inputs.Single()==2&&a.origins.Length==a.operations.Length&&a.key.Length==64,"Context binding provenance");
  Check(expression.operations[0].kind=="ContextInput"&&expression.operations[0].inputs.Length==0,"Composition must not mutate source");
  expression.operations[1].words[0]=0x40000000;site.textureIndex=1;site.texturePath="synthetic/b";
  var b=Build();Check(a.key==b.key&&a.operations.Single(o=>o.kind=="Property").words[0]!=b.operations.Single(o=>o.kind=="Property").words[0]&&a.operations.Single(o=>o.kind=="Sample2D").texturePath!=b.operations.Single(o=>o.kind=="Sample2D").texturePath,"Authored values and texture assignments excluded from sharing key");
  Array.Reverse(recipe.producers);Array.Reverse(recipe.outputs);Check(Build().key==b.key,"Recipe array ordering canonical");
  var sample=recipe.producers.Single(p=>p.id==1);var uv=recipe.producers.Single(p=>p.id==0);var binding=recipe.contextBindings[0];var swizzle=recipe.producers.Single(p=>p.id==2);
  uv.uvChannel=1;Check(Build().key!=b.key,"UV channel participates in key");uv.uvChannel=0;
  uv.uvPair="xy";Check(Build().key==b.key,"Explicit xy preserves old key");
  uv.uvPair="zw";var packed=Build();Check(packed.key!=b.key&&packed.operations.Any(o=>o.kind=="UVPackedZW"),"Packed UV binding identity");
  uv.uvPair="xz";Reject(()=>Build(),"Unsupported UV component pair");uv.uvPair=null;
  var dims=new[]{2,2,4,4,4,2,2,0};var formats=Enumerable.Repeat(true,8).ToArray();
  var layout=BakeUVLayout.Plan(dims,formats);Check(layout.mode=="PackUV1"&&layout.sourceUV1Channel==0&&layout.sourceUV1Pair=="zw","Pack secondary with primary");
  Check(BakeUVLayout.Plan(dims,formats,BakeUVLayout.PairMask(0,"xy")).sourceUV1Channel==0,"Primary-only material permits packing");
  Check(!BakeUVLayout.Plan(dims,formats,BakeUVLayout.PairMask(1,"xy")).CanUnwrap,"Source UV1 material rejects lightmap replacement");
  Check(!BakeUVLayout.Plan(dims,formats,-1).CanUnwrap,"Unknown material rejects unwrap");
  Check(!BakeUVLayout.Plan(dims,formats,BakeUVLayout.PairMask(0,"zw")).CanUnwrap,"Do not populate material-read zw");
  var logical=BakeUVLayout.Plan(dims,formats,BakeUVLayout.LogicalSecondary|BakeUVLayout.PairMask(0,"xy"));
  Check(logical.CanUnwrap&&logical.SecondarySelector()==1,"Rebindable secondary permits UV0.zw");
  Check(!BakeUVLayout.Plan(dims,formats,BakeUVLayout.LogicalSecondary|BakeUVLayout.PairMask(1,"xy")).CanUnwrap,"Physical UV1 remains protected with logical secondary");
  uv.kind="SourceUV1";uv.uvChannel=-1;var logicalPlan=Build();
  Check(logicalPlan.key!=b.key&&logicalPlan.operations.Any(o=>o.kind=="SourceUV1"),"Logical UV has independent graph identity");
  uv.uvChannel=1;Reject(()=>Build(),"Logical UV must not specify physical channel");uv.uvChannel=-1;
  uv.kind="UVSecondaryRole";var secondaryRole=Build();uv.kind="UVExtendRole";var extendRole=Build();
  Check(new[]{logicalPlan.key,secondaryRole.key,extendRole.key}.Distinct().Count()==3,"Raw source pair and semantic role identities differ");
  uv.kind="UV";uv.uvChannel=0;
  int S=BakeUVLayout.RoleSecondary,E=BakeUVLayout.RoleExtend;
  Check(BakeUVLayout.RoleSelector(0x49b4f029,28,20,-1,S)==4&&BakeUVLayout.RoleSelector(0x49b4f029,28,20,-1,E)==4,"TBC aliases all roles to primary");
  Check(BakeUVLayout.RoleSelector(0x926fd02e,32,20,24,S)==0&&BakeUVLayout.RoleSelector(0x926fd02e,32,20,24,E)==4,"TBNC secondary uses second pair");
  Check(BakeUVLayout.RoleSelector(0x9399c033,32,20,24,S)==4&&BakeUVLayout.RoleSelector(0x9399c033,32,20,24,E)==0,"TBCA extend uses second pair");
  Check(BakeUVLayout.RoleSelector(0x9399c033,32,16,24,E)==-1&&BakeUVLayout.RoleSelector(0xdeadbeef,32,20,24,S)==-1,"Reject unsupported layout or projection");
  Check(BakeUVLayout.ResolveRoleReads(S|E,4,4)==BakeUVLayout.PairMask(0,"xy"),"Aliases do not reserve nonexistent source UV1");
  Check(BakeUVLayout.ResolveRoleReads(S|E,4,0)==(BakeUVLayout.PairMask(0,"xy")|BakeUVLayout.LogicalSecondary),"Distinct extend retains relocation dependency");
  Check(BakeUVLayout.ResolveRoleReads(S,-1,4)==-1,"Unknown role layout rejects unwrap");
  dims[0]=4;Check(!BakeUVLayout.Plan(dims,formats).CanUnwrap,"Never overwrite occupied zw or use UV2");
  dims[3]=2;layout=BakeUVLayout.Plan(dims,formats);Check(layout.mode=="PackUV1"&&layout.sourceUV1Channel==3&&layout.SecondarySelector()==2,"Alternate packed UV3");
  dims[3]=0;Check(!BakeUVLayout.Plan(dims,formats,BakeUVLayout.PairMask(3,"xy")).CanUnwrap,"Do not populate material-read vacant UV3");layout=BakeUVLayout.Plan(dims,formats);Check(layout.mode=="MoveUV1"&&layout.sourceUV1Channel==3&&layout.sourceUV1Pair=="xy"&&layout.SecondarySelector()==3,"Vacant UV3");
  formats[1]=false;Check(!BakeUVLayout.Plan(dims,formats).CanUnwrap,"Reject non-float32 source");
  dims[1]=0;Check(BakeUVLayout.Plan(dims,formats).mode=="FreeUV1","Free UV1 needs no relocation");
  Check(!BakeUVLayout.Plan(dims,formats,BakeUVLayout.LogicalSecondary).CanUnwrap,"Absent source secondary must not become a lightmap input");
  binding.producer=3;Reject(()=>Build(),"Context cycle accepted");binding.producer=4;Reject(()=>Build(),"Wrong context width accepted");binding.producer=2;
  binding.memberIndex=6;Reject(()=>Build(),"Missing context binding accepted");binding.memberIndex=5;
  swizzle.swizzle="xyzwx";Reject(()=>Build(),"Invalid swizzle accepted");swizzle.swizzle="xyz";
  sample.samplerPolicy=null;Reject(()=>Build(),"Implicit sampler policy accepted");sample.samplerPolicy="TextureAssociatedApproximation";
  site.samplerCommandIndex=-1;site.status="Sampler binding ambiguous or inconsistent";Reject(()=>Build(),"Ambiguous sampler accepted");site.samplerCommandIndex=2;
  site.methodCode=100;Reject(()=>Build(),"Gradient sampling silently approximated");site.methodCode=96;
  recipe.surfaceMode="Opaque";Reject(()=>Build(),"Opaque alpha/cutoff accepted");recipe.surfaceMode="Cutout";
  var outputs=recipe.outputs;recipe.outputs=outputs.Concat(new[]{outputs[0]}).ToArray();Reject(()=>Build(),"Duplicate surface port accepted");recipe.outputs=outputs;
  // Automatic policy uses exact candidate pixel-call and UV selection evidence.
  var albedo=new MaterialSamplingSite{functionHandle=0x100002,tokenIndex=1,textureHandle=0x100003,textureName="tAlbedoMap",textureIndex=0,textureCommandIndex=1,textureType=2,texturePath="synthetic/color",samplerHandle=0x100004,samplerCommandIndex=2,methodCode=96};
  var normal=new MaterialSamplingSite{functionHandle=0x100005,tokenIndex=1,textureHandle=0x100006,textureName="tNormalMap",textureIndex=1,textureCommandIndex=3,textureType=2,texturePath="synthetic/normal_NM",samplerHandle=0x100007,samplerCommandIndex=4,methodCode=96};
  var uvSel=new MaterialShaderSelection{objectName="FUVAlbedoMap",selectionName="FUVPrimary",status="Exact object and selection handles",objectSlot=10,selectionSlot=11,commandIndex=5};
  var normalSel=new MaterialShaderSelection{objectName="FUVNormalMap",selectionName="FUVPrimary",status="Exact object and selection handles",objectSlot=12,selectionSlot=11,commandIndex=6};
  var uvEdge=new MaterialShaderClosureEdge{ownerSlot=2,originalSlot=10,effectiveSlot=11,originalName=uvSel.objectName,selectionCommandIndex=5};
  var normalEdge=new MaterialShaderClosureEdge{ownerSlot=5,originalSlot=12,effectiveSlot=11,originalName=normalSel.objectName,selectionCommandIndex=6};
  var r=new MaterialSourceRecord{drawFields=new MaterialDrawFields{drawPass=13,alphaTest=true,alphaTestFunc=4,alphaTestRef=128},commands=new[]{new MaterialSourceCommand{kind=3,pcShaderObjectName="tNormalMap"}},shaderSelectionGraph=new MaterialShaderSelectionGraph{selections=new[]{uvSel,normalSel},edges=new[]{uvEdge,normalEdge}}};
  var pass=new MaterialSurfacePass{pixelEffectiveHandle=0x10000f,calls=new[]{new MaterialSurfaceCall{originalName="FAlbedoMap",effectiveHandle=albedo.functionHandle,status="Resolved syntactic call; execution unknown"},new MaterialSurfaceCall{originalName="FBumpNormalMap",effectiveHandle=normal.functionHandle,status="Resolved syntactic call; execution unknown"}}};
  bool Auto(out MaterialSurfaceRecipe auto)=>MaterialSurfaceAutoPreview.TryBuild(r,graph,new[]{albedo,normal},new[]{pass},0,out auto,out _);
  Check(Auto(out var autoRecipe)&&autoRecipe.surfaceMode=="Cutout"&&autoRecipe.outputs.Select(x=>x.port).OrderBy(x=>x).SequenceEqual(new[]{3,4,5,10}),"Automatic preview candidate outputs");
  var autoPlan=MaterialSurfacePlan.Compose(graph,new[]{albedo,normal},autoRecipe);Check(autoPlan.operations.Count(x=>x.kind=="Sample2D")==2&&autoPlan.operations.Count(x=>x.kind=="NormalAG")==1,"Automatic preview composition");
  uvEdge.effectiveSlot=13;Check(!Auto(out _),"Conflicting UV closure rejected");uvEdge.effectiveSlot=11;
  normal.methodCode=100;Check(!Auto(out _),"Unsupported bound normal must not disappear");normal.methodCode=96;
  r.drawFields.alphaTestFunc=1;Check(!Auto(out _),"Unsupported comparison not approximated silently");r.drawFields.alphaTestFunc=4;
  pass.pixelEffectiveHandle=0;Check(!Auto(out _),"Absent pixel entry rejected");pass.pixelEffectiveHandle=0x10000f;
  var audited=new ShaderPackageSourceGraph{records=new ShaderPackageRecord[1393]};
  var tintBuffer=new ShaderPackageRecord{name="$Globals",slot=0x16e,handleWord=unchecked((int)0x7b2c216e),typeCode=0,members=new[]{new ShaderPackageMember{name="fAlbedoColor",wordOffset=1,descriptorOffset=25}}};
  var auditedAlbedo=new ShaderPackageRecord{name="FAlbedoMap",slot=1393,handleWord=unchecked((int)0xa826a571),typeCode=2,offset=378932,function=new ShaderFunctionRecord{ast=new ShaderAstSourceGraph{tokens=new[]{new ShaderAstToken{typeCode=1,recordSlot=tintBuffer.slot,memberIndex=0}}}}};
  audited.records[tintBuffer.slot-1]=tintBuffer;audited.records[auditedAlbedo.slot-1]=auditedAlbedo;
  albedo.functionHandle=auditedAlbedo.handleWord;pass.calls[0].effectiveHandle=albedo.functionHandle;uvEdge.ownerSlot=1393;
  graph.boundProperties=new[]{new MaterialOperation{kind="Property",components=3,bufferHandle=tintBuffer.handleWord,bufferName=tintBuffer.name,memberName="fAlbedoColor",memberIndex=0,memberDescriptorOffset=25,words=new[]{0x3f800000,0x3f000000,0x3f800000}}};
  bool Mod(out MaterialSurfaceRecipe mod)=>MaterialSurfaceAutoPreview.TryBuild(r,graph,new[]{albedo,normal},new[]{pass},0,out mod,out _,MaterialSurfaceAutoPreview.ModulatedPolicy,audited);
  Check(!Mod(out _),"Unaudited package rejected");graph.packageSha256=MaterialSurfaceAutoPreview.AuditedPackage;
  Check(Mod(out var modRecipe),"Audited albedo recipe policy");
  var tinted=MaterialSurfacePlan.Compose(graph,new[]{albedo,normal},modRecipe);
  Check(tinted.operations[tinted.outputs.Single(o=>o.port==3).operation].kind=="Multiply"&&tinted.operations.Count(o=>o.kind=="Property")==1,"Authored tint connected to base color");
  auditedAlbedo.function.ast.tokens[0].memberIndex=1;Check(!Mod(out _),"Missing original constant reference rejected");auditedAlbedo.function.ast.tokens[0].memberIndex=0;
  tintBuffer.members[0].wordOffset=2;Check(!Mod(out _),"Wrong albedo field offset rejected");tintBuffer.members[0].wordOffset=1;
  graph.packageSha256=sha;
  // The automatic legacy path rejects an uncorroborated lighting selection.
  Check(!MaterialSurfaceAutoPreview.TryBuild(r,graph,new[]{albedo,normal},new[]{pass},0,out _,out _,MaterialSurfaceAutoPreview.LegacyDiffusePolicy,audited),"Legacy preview cannot infer lighting from material names");
  var disable=new ShaderPackageRecord{handleWord=123,function=new ShaderFunctionRecord{ast=new ShaderAstSourceGraph{tokens=new[]{new ShaderAstToken{typeCode=4,dataType=1,immediateWordIndex=0,immediateWordCount=3}},immediateWords=new int[3]}}};
  var disablePass=new MaterialSurfacePass{contextAccesses=new[]{new MaterialContextAccess{ownerHandle=123,memberName="specular",access="Write",producerTokenKind=4,producerTokenIndex=1}}};
  Check(MaterialSurfaceAutoPreview.HasZeroSpecularWrite(disable,new[]{disablePass}),"Disabled specular literal");
  disable.function.ast.immediateWords[1]=0x3f800000;Check(!MaterialSurfaceAutoPreview.HasZeroSpecularWrite(disable,new[]{disablePass}),"Nonzero specular not silently disabled");
  disable.function.ast.immediateWords[1]=0;disablePass.contextAccesses[0].access="Unclassified";Check(!MaterialSurfaceAutoPreview.HasZeroSpecularWrite(disable,new[]{disablePass}),"Unclassified write not proof");
  // Complete synthetic eligible policy, using real audited identities where
  // required but fabricated source records. This is not a retail fixture.
  Array.Resize(ref audited.records,1483);
  ShaderPackageRecord Fn(string name,int slot,int offset=0)=>new ShaderPackageRecord{name=name,slot=slot,offset=offset,handleWord=0x100000|slot,typeCode=2,function=new ShaderFunctionRecord{ast=new ShaderAstSourceGraph{tokens=Array.Empty<ShaderAstToken>()}}};
  var brdf=Fn("FBRDF",1370,355588);var diffuse=Fn("FDiffuse",1433,393536);var ambient=Fn("FAmbient",1428);var spec=Fn("FSpecular",1473);
  disable.name="FSpecularDisable";disable.slot=1476;disable.typeCode=2;disable.handleWord=0x100000|1476;
  var emit=Fn("FEmission",1483);
  foreach(var f in new[]{brdf,diffuse,ambient,spec,disable,emit})audited.records[f.slot-1]=f;
  tintBuffer.members=tintBuffer.members.Concat(new[]{new ShaderPackageMember{name="fDiffuseColor",wordOffset=10,descriptorOffset=35},new ShaderPackageMember{name="fEmissionColor",wordOffset=20,descriptorOffset=45}}).ToArray();
  diffuse.function.ast.tokens=new[]{new ShaderAstToken{typeCode=1,recordSlot=tintBuffer.slot,memberIndex=1}};
  MaterialOperation Bound(string name,int member,int offset)=>new MaterialOperation{kind="Property",components=3,bufferHandle=tintBuffer.handleWord,bufferName=tintBuffer.name,memberName=name,memberIndex=member,memberDescriptorOffset=offset,words=new[]{0x3f800000,0x3f800000,0x3f800000}};
  graph.boundProperties=graph.boundProperties.Concat(new[]{Bound("fDiffuseColor",1,35),Bound("fEmissionColor",2,45)}).ToArray();
  void Select(ShaderPackageRecord original,ShaderPackageRecord selected){
   int index=r.commands.Length;
   r.commands=r.commands.Concat(new[]{new MaterialSourceCommand{index=index,kind=0,slot=original.slot,thirdWord=original.handleWord,valueWord=selected.handleWord,pcShaderObjectName=original.name,pcFunctionSelectionName=selected.name}}).ToArray();
   r.shaderSelectionGraph.selections=r.shaderSelectionGraph.selections.Concat(new[]{new MaterialShaderSelection{commandIndex=index,objectName=original.name,selectionName=selected.name,objectHandle=original.handleWord,selectionHandle=selected.handleWord,objectSlot=original.slot,selectionSlot=selected.slot,status="Exact object and selection handles"}}).ToArray();
  }
  Select(brdf,brdf);Select(diffuse,diffuse);Select(ambient,ambient);Select(spec,disable);Select(emit,emit);
  graph.expressions=graph.expressions.Concat(new[]{new MaterialOperationExpression{objectName="FEmission",selectionName="FEmission",objectHandle=emit.handleWord,selectionHandle=emit.handleWord,commandIndex=r.commands.Length-1,expressionKey=new string('b',64),root=0,operations=new[]{graph.boundProperties[2]}}}).ToArray();
  MaterialSurfaceCall Call(ShaderPackageRecord original,ShaderPackageRecord effective)=>new MaterialSurfaceCall{originalName=original.name,effectiveName=effective.name,originalHandle=original.handleWord,effectiveHandle=effective.handleWord,status="Resolved syntactic call; execution unknown"};
  pass.calls=pass.calls.Concat(new[]{Call(diffuse,diffuse),Call(spec,disable),Call(emit,emit)}).ToArray();
  pass.contextAccesses=new[]{new MaterialContextAccess{ownerHandle=disable.handleWord,memberName="specular",access="Write",producerTokenKind=4,producerTokenIndex=1}};
  graph.packageSha256=MaterialSurfaceAutoPreview.AuditedPackage;
  bool LegacyAuto(out MaterialSurfaceRecipe value)=>MaterialSurfaceAutoPreview.TryBuild(r,graph,new[]{albedo,normal},new[]{pass},0,out value,out _,MaterialSurfaceAutoPreview.LegacyDiffusePolicy,audited);
  Check(LegacyAuto(out var legacyAuto),"Complete synthetic legacy diffuse recipe");
  var scenePlan=MaterialSurfacePlan.Compose(graph,new[]{albedo,normal},legacyAuto);
  Check(scenePlan.lightingModel=="LegacyForwardPreview"&&scenePlan.operations.Count(o=>o.kind=="UnitySH")==1&&scenePlan.outputs.Length==13&&scenePlan.operations.Any(o=>o.kind=="Property"&&o.memberName=="fDiffuseColor"),"Legacy scene composition");
  r.drawFields.halfLambert=true;Check(!LegacyAuto(out _),"Half-Lambert flag not silently ignored");r.drawFields.halfLambert=false;
  r.commands[1].valueWord^=0x1000;Check(!LegacyAuto(out _),"Contradictory lighting command rejected");r.commands[1].valueWord^=0x1000;
  pass.contextAccesses[0].access="Unclassified";Check(!LegacyAuto(out _),"Unproven specular rejection");
  graph.packageSha256=sha;
  // Explicit authored material modulation and layering compose without a
  // new parser or hard-coded value. Property values remain outside the key.
  graph.boundProperties=new[]{new MaterialOperation{kind="Property",components=3,bufferHandle=0x101001,memberIndex=2,commandIndex=7,words=new[]{0x3f800000,0x3f000000,0x3f800000}}};
  var modulation=new MaterialSurfaceRecipe{surfaceMode="Opaque",producers=new[]{
   new MaterialSurfaceProducer{id=0,kind="Constant",words=new[]{0x3f000000,0x3f000000,0x3f000000}},
   new MaterialSurfaceProducer{id=1,kind="Property",bufferHandle=0x101001,memberIndex=2},
   new MaterialSurfaceProducer{id=2,kind="Combine",operation="Multiply",operands=new[]{0,1}},
   new MaterialSurfaceProducer{id=3,kind="Constant",words=new[]{0x3f000000,0x3f000000,0x3f000000}},
   new MaterialSurfaceProducer{id=4,kind="Combine",operation="Lerp",intrinsicCode=40,operands=new[]{0,2,3}}},
   outputs=new[]{new MaterialSurfaceOutput{port=3,producer=4}}};
  var modPlan=MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),modulation);
  Check(modPlan.operations.Length==5&&modPlan.operations[1].kind=="Property"&&modPlan.operations[1].commandIndex==7&&modPlan.operations[4].intrinsicCode==40,"Explicit authored property composition");
  graph.boundProperties[0].words[0]=0x40000000;
  Check(MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),modulation).key==modPlan.key,"Authored property sharing");
  modulation.producers[1].bufferHandle=0x201001;Reject(()=>MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),modulation),"Wrong full buffer handle accepted");modulation.producers[1].bufferHandle=0x101001;
  modulation.producers[4].intrinsicCode=45;Reject(()=>MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),modulation),"Mismatched intrinsic accepted");
  // Explicit layer producer preserves weight order and shared vertex color.
  var layers=new MaterialSurfaceRecipe{surfaceMode="Opaque",producers=new[]{
   new MaterialSurfaceProducer{id=0,kind="VertexColor"},
   new MaterialSurfaceProducer{id=1,kind="Swizzle",inputProducer=0,swizzle="xyz"},
   new MaterialSurfaceProducer{id=2,kind="Swizzle",inputProducer=0,swizzle="w"},
   new MaterialSurfaceProducer{id=3,kind="Constant",words=new[]{0x3f800000,0,0}},
   new MaterialSurfaceProducer{id=4,kind="LayerBlend",operands=new[]{3,1,2}}},
   outputs=new[]{new MaterialSurfaceOutput{port=3,producer=4}}};
  var layerPlan=MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),layers);
  var layer=layerPlan.operations.Last();var weight=layerPlan.operations[layer.inputs[2]];
  Check(layer.kind=="Lerp"&&layer.intrinsicCode==40&&weight.kind=="Construct"&&weight.inputs.Length==3&&weight.inputs.Distinct().Count()==1&&layerPlan.operations.Count(o=>o.kind=="VertexColor")==1,"Scalar layer blend and shared vertex input");
  layers.producers[4].operands=new[]{1,3,2};Check(MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),layers).key!=layerPlan.key,"Layer order participates in key");
  layers.producers[4].operands=new[]{3,1,1};Reject(()=>MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),layers),"Vector blend weight not accepted by scalar layer policy");
  // Test the material equation expansion against independent hand-calculated
  // RGBA cases. Evaluate only the small arithmetic subset produced by this macro.
  MaterialSurfacePlan AuditedLayer(string mode,int[] operandIds){
   var input=new[]{
    new MaterialSurfaceProducer{id=0,kind="Constant",words=new[]{0x3f800000,0,0,0x3e800000}},
    new MaterialSurfaceProducer{id=1,kind="Constant",words=new[]{0,0,0x3f800000,0x3f400000}},
    new MaterialSurfaceProducer{id=2,kind="Constant",words=new[]{0x3f000000}},
    new MaterialSurfaceProducer{id=3,kind="Constant",words=new[]{0x3f000000}},
    new MaterialSurfaceProducer{id=4,kind="Constant",words=new[]{0x3f000000}}};
   return MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),new MaterialSurfaceRecipe{surfaceMode="TransparentAlpha",
    producers=input.Where(p=>operandIds.Contains(p.id)).Concat(new[]{
     new MaterialSurfaceProducer{id=5,kind="AlbedoLayer",operation=mode,operands=operandIds},
     new MaterialSurfaceProducer{id=6,kind="Swizzle",inputProducer=5,swizzle="xyz"},
     new MaterialSurfaceProducer{id=7,kind="Swizzle",inputProducer=5,swizzle="w"}}).ToArray(),
    outputs=new[]{new MaterialSurfaceOutput{port=3,producer=6},new MaterialSurfaceOutput{port=4,producer=7}}});
  }
  float[] EvalLayer(MaterialSurfacePlan plan){
   var values=new float[plan.operations.Length][];
   for(int i=0;i<values.Length;i++){
    var op=plan.operations[i];var args=op.inputs.Select(x=>values[x]).ToArray();
    switch(op.kind){
     case "Literal":values[i]=op.words.Select(BitConverter.Int32BitsToSingle).ToArray();break;
     case "Swizzle":values[i]=op.swizzle.Select(c=>args[0]["xyzw".IndexOf(c)]).ToArray();break;
     case "Construct":values[i]=args.SelectMany(x=>x).ToArray();break;
     case "Multiply":values[i]=new[]{args[0][0]*args[1][0]};break;
     case "Max":values[i]=new[]{Math.Max(args[0][0],args[1][0])};break;
     case "Lerp":values[i]=args[0].Select((v,j)=>v+(args[1][j]-v)*args[2][j]).ToArray();break;
     default:throw new InvalidDataException("Unexpected layer macro operation "+op.kind);
    }
   }
   return plan.outputs.SelectMany(o=>values[o.operation]).ToArray();
  }
  var vertexBlend=AuditedLayer("FAlbedoMapBlendVertexAlpha",new[]{0,1,2});
  var transparencyBlend=AuditedLayer("FAlbedoMapBlendTransparencyMap",new[]{0,1,2,3,4});
  var maxBlend=AuditedLayer("FAlbedoMapBlendMaxAlpha",new[]{0,1,2,3});
  Check(EvalLayer(vertexBlend).SequenceEqual(new[]{.5f,0,.5f,.25f}),"Vertex-alpha layer uses blended alpha");
  Check(EvalLayer(transparencyBlend).SequenceEqual(new[]{.75f,0,.25f,.125f}),"Transparency-map layer uses base alpha");
  Check(EvalLayer(maxBlend).SequenceEqual(new[]{.625f,0,.375f,.375f}),"Max-alpha layer uses maximum alpha");
  Check(new[]{vertexBlend.key,transparencyBlend.key,maxBlend.key}.Distinct().Count()==3,"Different layer equations have distinct graph identity");
  Reject(()=>AuditedLayer("FAlbedoMapBlendVertexAlpha",new[]{0,1,3,4}),"Incorrect blend arity");
  Reject(()=>AuditedLayer("FAlbedoMapBlendVertexAlpha",new[]{0,1,0}),"Vector context transparency");
  Reject(()=>AuditedLayer("FAlbedoMapBlend",new[]{0,1,2}),"Unaudited constant-blend transparency");
  // PC normal options are explicit and separately keyed, never silently
  // selected for a normal texture solely from its name or compressed format.
  var normalDecoder=new MaterialSurfaceProducer{id=2,kind="NormalAGPC",inputProducer=1};
  var normalInput=new MaterialSurfaceProducer{id=1,kind="Sample2D",samplingFunctionHandle=site.functionHandle,samplingTokenIndex=site.tokenIndex,uvProducer=0,samplePort=3,samplerPolicy="TextureAssociatedApproximation"};
  var normalTestRecipe=new MaterialSurfaceRecipe{surfaceMode="Opaque",producers=new[]{new MaterialSurfaceProducer{id=0,kind="UV",uvChannel=0},normalInput,normalDecoder},outputs=new[]{new MaterialSurfaceOutput{port=10,producer=2}}};
  var pcNormalGraph=new MaterialOperationGraph{packageSha256=MaterialSurfaceAutoPreview.AuditedPackage};
  var pcNormalSite=new MaterialSamplingSite{functionHandle=site.functionHandle,tokenIndex=site.tokenIndex,textureHandle=site.textureHandle,textureIndex=0,textureCommandIndex=1,textureType=2,texturePath="synthetic/normal",textureName="tNormalMap",samplerHandle=site.samplerHandle,samplerCommandIndex=2,methodCode=96};
  MaterialSurfacePlan NormalTest()=>MaterialSurfacePlan.Compose(pcNormalGraph,new[]{pcNormalSite},normalTestRecipe);
  var pcNormal=NormalTest();Check(pcNormal.operations.Last().kind=="NormalAGPC","Explicit PC bias mode");
  normalDecoder.kind="NormalAGPCFloor";var pcFloor=NormalTest();Check(pcFloor.key!=pcNormal.key,"PC floor has separate identity");
  pcNormalSite.textureName="tAlbedoMap";Reject(()=>NormalTest(),"PC decoder rejects non-normal role");
  pcNormalSite.textureName="tNormalMap";pcNormalGraph.packageSha256=sha;Reject(()=>NormalTest(),"PC decoder rejects unaudited package");
  normalDecoder.kind="NormalAG";Check(NormalTest().key!=pcNormal.key,"Conventional mode retained independently");
  // Recovered scalar equations: controlled analytical cases, not retail rendering.
  void Near(double actual,double expected,string label)=>Check(Math.Abs(actual-expected)<1e-10,label);
  Near(LegacyLightingEquations.Attenuation(5,0,.1,false),.5,"Linear falloff");
  Near(LegacyLightingEquations.Attenuation(5,0,.1,true),.25,"Squared ramp, not inverse-square");
  Near(LegacyLightingEquations.Attenuation(2,3,.5,false),1,"Attenuation before start");
  Near(LegacyLightingEquations.Attenuation(10,3,.5,false),0,"Attenuation after end");
  Near(LegacyLightingEquations.Angular(.75,.5,2,2),.25,"Angular falloff");
  Near(LegacyLightingEquations.Diffuse(-.5,0),0,"Lambert back-facing");
  Near(LegacyLightingEquations.Diffuse(0,1),Math.Pow(.5,2.7),"Half-Lambert grazing");
  Near(LegacyLightingEquations.Diffuse(.5,.25),.5*.75+Math.Pow(.75,2.7)*.25,"Half-Lambert blend");
  Near(LegacyLightingEquations.Diffuse(1,1),1,"Facing light");
  Near(LegacyLightingEquations.Specular(.5,4),.0625,"Exponent specular");
  Near(LegacyLightingEquations.Specular(-1,1),1e-5,"Original specular floor");
  Near(LegacyLightingEquations.Fog(0,5,3,.25,.8),.4,"Linear fog");
  Near(LegacyLightingEquations.Fog(1,4,3,.25,1),1-Math.Exp(-1),"Exponential fog ignores start");
  Near(LegacyLightingEquations.Fog(2,4,3,.5,1),1-Math.Exp(-4),"Squared exponential fog");
  Near(LegacyLightingEquations.Fog(3,4,3,.5,1),Math.Exp(-.5),"Reverse exponential fog");
  Near(LegacyLightingEquations.Fog(4,4,3,.5,1),Math.Exp(-.25),"Reverse squared fog");
  Near(LegacyLightingEquations.Tone(0,2,.5),2,"Identity tone ignores encode");
  Near(LegacyLightingEquations.Tone(1,2,.5),1,"Linear tone");
  Near(LegacyLightingEquations.Tone(2,2,.5),1-Math.Exp(-1),"Exposure tone");
  Near(LegacyLightingEquations.Tone(3,2,.5),Math.Pow(1-Math.Exp(-2),1.5),"Extended exposure");
  Near(LegacyLightingEquations.Tone(4,2,.5),.5,"Reinhard");
  Near(LegacyLightingEquations.EncodeLogLight(2,1),.25,"Log encode");
  Near(LegacyLightingEquations.DecodeLogLight(.25,1),2,"Log decode");
  Near(LegacyLightingEquations.DecodeLogLight(1.0/1024,1),8,"Log decode cap");
  Near(LegacyLightingEquations.Fresnel(1,.04),.04,"Fresnel normal incidence");
  Near(LegacyLightingEquations.Fresnel(0,.04),1,"Fresnel grazing");
  Near(LegacyLightingEquations.DiffuseChannel(.5,.25,.8,.5),.3,"Diffuse combiner");
  Near(LegacyLightingEquations.SpecularChannel(.5,.8,.1,.5),.25,"Specular combiner");
  Near(LegacyLightingEquations.FinalChannel(.5,.3,.25,.2),.2,"Final combiner");
  var sh=new double[28];sh[3]=1;sh[7]=2;sh[11]=3;sh[12]=4;sh[18]=5;sh[24]=6;
  var shResult=LegacyLightingEquations.EvaluatePackedSH(1,0,0,sh);Near(shResult[0],7,"SH final quadratic term");Near(shResult[1],2,"SH green constant");Near(shResult[2],3,"SH blue constant");
  shResult=LegacyLightingEquations.EvaluatePackedSH(0,0,1,sh);Near(shResult[1],7,"SH z squared term");
  var legacy=new MaterialSurfaceRecipe{lightingModel="LegacyDirectPreview",surfaceMode="Opaque",
   producers=new[]{new MaterialSurfaceProducer{id=0,kind="Constant",words=new[]{0,0,0}},new MaterialSurfaceProducer{id=1,kind="Constant",words=new[]{0,0,0x3f800000}},new MaterialSurfaceProducer{id=2,kind="Constant",words=new[]{0x41000000}},new MaterialSurfaceProducer{id=3,kind="Constant",words=new[]{0x3f000000}}},
   outputs=new[]{new MaterialSurfaceOutput{port=3,producer=0},new MaterialSurfaceOutput{port=9,producer=0},new MaterialSurfaceOutput{port=10,producer=1},new MaterialSurfaceOutput{port=14,producer=0},new MaterialSurfaceOutput{port=100,producer=2},new MaterialSurfaceOutput{port=101,producer=3},new MaterialSurfaceOutput{port=102,producer=0},new MaterialSurfaceOutput{port=103,producer=1},new MaterialSurfaceOutput{port=104,producer=1}}};
  var legacyPlan=MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),legacy);
  Check(legacyPlan.lightingModel=="LegacyDirectPreview"&&legacyPlan.operations.Length==4&&legacyPlan.outputs.Length==9,"Legacy preview complete explicit inputs");
  var legacyOutputs=legacy.outputs;legacy.outputs=legacyOutputs.Where(x=>x.port!=100).ToArray();Reject(()=>MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),legacy),"Missing shininess accepted");
  legacy.outputs=legacyOutputs;legacy.lightingModel="ModernLit";Reject(()=>MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),legacy),"Legacy ports accepted in modern target");
  legacy.lightingModel="LegacyForwardPreview";Reject(()=>MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),legacy),"Controlled inputs accepted as forward inputs");
  legacy.outputs=legacyOutputs.Where(x=>x.port!=103&&x.port!=104).Concat(new[]{new MaterialSurfaceOutput{port=105,producer=3},new MaterialSurfaceOutput{port=106,producer=3},new MaterialSurfaceOutput{port=107,producer=1},new MaterialSurfaceOutput{port=108,producer=0}}).ToArray();
  var forwardPlan=MaterialSurfacePlan.Compose(graph,Array.Empty<MaterialSamplingSite>(),legacy);
  Reject(()=>NativeLightingOptions.Validate(forwardPlan,new NativeLightingOptions{vrcLightVolumes=true}),"Native Lit feature on legacy forward target");
  NativeLightingOptions.Validate(modPlan,new NativeLightingOptions{vrcLightVolumes=true});
  Reject(()=>NativeLightingOptions.Validate(modPlan,new NativeLightingOptions{bakedEmission=true}),"Baked emission without an emission output");
  Check(forwardPlan.outputs.Length==11&&forwardPlan.key!=legacyPlan.key,"Forward preview inputs and distinct target identity");
  Console.WriteLine("PASS explicit composed surface plans, context binding, texture reuse, assignment-independent keys, legacy lighting equations and rejection guards (synthetic)");
 }
}
