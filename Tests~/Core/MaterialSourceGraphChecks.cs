using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class MaterialSourceGraphChecks {
 static void Check(bool b,string m){if(!b)throw new InvalidDataException(m);}
 internal static int Run(){
  // Two duplicate hashes, invalid texture index, shared candidate constant offset,
  // nonfinite constant bits and a second material with an invalid command window.
  const int tex=28,mat=104,cmd=224,size=80;var b=new byte[cmd+size];
  void W(int p,uint x){for(int i=0;i<4;i++)b[p+i]=(byte)(x>>(8*i));}
  W(0,0x004c524d);W(4,34);W(8,2);W(12,1);W(20,tex);W(24,mat);
  W(tex,0x241f5deb);b[tex+12]=(byte)'t';W(mat+4,42);W(mat+8,size);W(mat+24,4);W(mat+52,cmd);
  W(mat+60+4,42);W(mat+60+24,1);W(mat+60+52,uint.MaxValue);
  W(cmd,0x36d00003);W(cmd+4,2);W(cmd+12,0x16e00001);W(cmd+16,48);W(cmd+24,0x20e00001);W(cmd+28,48);W(cmd+36,0x37000003);W(cmd+40,1);W(cmd+20,0x7b2c216e);W(cmd+32,0x6c80120e);W(cmd+44,0x22660370);W(cmd+48,0x7fc00000);
  var g=MaterialSourceGraph.Build(b);var r=g.records[0];Check(g.records.Length==2&&g.records[1].hashWord==42&&g.records[1].commands.Length==0,"Independent descriptor retention");
  Check(r.drawFields!=null&&r.drawFields.offset==mat+24&&r.drawFields.stateCount==4,"Authored material fields without MFX");
  var draw=MaterialDrawFields.Decode(24,unchecked((int)0xe0000000u)|(100<<13)|53,unchecked((int)0x80000000u)|(13<<24)|(4<<21)|(1<<20)|(7<<16)|(128<<8)|3);
  Check(draw.stateCount==53&&draw.id==100&&draw.fog&&draw.tangent&&draw.halfLambert&&draw.stencilRef==3&&draw.alphaTestRef==128&&draw.polygonOffset==7&&draw.alphaTest&&draw.alphaTestFuncName=="CMP_GREATER"&&draw.drawPassName=="PASS_ALPHA_MASK"&&draw.deferredLighting,"Original material bit fields");
  Check(MaterialDrawFields.Decode(24,-1,-1).drawPassName==null,"Unknown draw pass retains numeric field");
  Check(r.commands.Length==4&&r.commands[0].textureIndex==-1&&r.commands[0].valueWord==2&&r.commands[3].textureIndex==0,"Original texture indices");
  Check(r.commands[0].textureBindingCandidate=="Unresolved table index"&&r.commands[3].textureBindingCandidate=="External resource (native candidate)","Original binding distinctions");
  var candidate=(byte[])b.Clone();Array.Clear(candidate,tex,4);Array.Clear(candidate,cmd+4,4);
  candidate[tex+12]=5;candidate[tex+16]=14;candidate[tex+44]=0xff;candidate[tex+45]=0xff;
  var cg=MaterialSourceGraph.Build(candidate);Check(cg.textures[0].lutCandidate.modeWord==5&&cg.textures[0].lutCandidate.formatWord==14&&cg.textures[0].lutCandidate.hermiteX[0]==65535&&cg.textures[0].path==null,"Original LUT union and sentinel");
  Check(cg.records[0].commands[0].textureBindingCandidate=="Shader default (native candidate)"&&cg.records[0].commands[3].textureBindingCandidate=="Generated LUT (native candidate)","Default versus generated");
  bool lutRejected=false;try{new MaterialData(candidate);}catch(InvalidDataException){lutRejected=true;}Check(lutRejected,"Generated LUT is source-only");
  var ct=new MaterialSourceCommand{kind=0,slot=1,tagWord=0x001dcdc0,thirdWord=0x12345001,valueWord=0x12346002,pcShaderObjectName="F",pcFunctionSelectionName="G"};
  MaterialSourceGraph.AnnotateCommand(ct,g.textures);MaterialSourceGraph.AnnotateBoundCommand(ct);
  Check(ct.groupCandidate==0xdcdc&&ct.stateCrcAvailable&&ct.stateCrcCandidate==0x00003002,"Native state CRC and group");
  Check(ShaderBindingEvidence.FunctionCrc(0x12345001,0x12345001)==1&&ShaderBindingEvidence.InitializedTextureCrc(0x00abc000)==0xbc&&ShaderBindingEvidence.DecodeMode(0x00abc000)==60&&ShaderBindingEvidence.EncodeMode(0x00abc000)==10,"Native state arithmetic");
  var pp=ShaderParameterWordCandidate.Read(20,unchecked((int)0xfedcba98));Check(pp.slot==24&&pp.index==746&&pp.sizeOrReserved==0xfedc,"Native packed parameter candidate");
  var pc=ShaderParameterInfoCandidate.Read(0x44332211);Check(pc.parameterCount==0x11&&pc.samplerCount==0x22&&pc.textureCount==0x33&&pc.constantBufferCount==0x44,"Native count lanes");
  ct.pcShaderObjectName="F";ct.pcFunctionSelectionName="G";ct.stateCrcAvailable=true;
  r.commands[0].pcShaderObjectName="stale";r.commands[0].stateCrcAvailable=true;
  g.BindShaderPackage(new ShaderPackageSourceGraph{headerWords=new[]{0,0,1},records=Array.Empty<ShaderPackageRecord>()},"unmatched");
  Check(g.shaderPackageSha256==null&&r.commands[0].pcShaderObjectName==null&&!r.commands[0].stateCrcAvailable,"Wrong package identity clears stale candidates");
  Check(r.candidateConstants.Length==1&&r.commands[1].constantSpanIndex==0&&r.commands[2].constantSpanIndex==0,"Shared constant span");
  Check(r.candidateConstants[0].words[0]==0x7fc00000&&r.candidateConstants[0].finiteFloatWords==null,"Nonfinite bits retained");
  Check(r.commands[1].shaderObjectName=="CBLocal"&&r.commands[2].shaderObjectName=="CBMaterial"&&r.commands[3].shaderObjectName=="tNormalMap","Exact original shader handles");
  Check(r.candidateConstants[0].shaderObjectNames.SequenceEqual(new[]{"CBLocal","CBMaterial"}),"Aliased constant span retains all names");
  var wrongSlot=new MaterialSourceCommand{kind=3,slot=0x36d,thirdWord=unchecked((int)0x22660370u)};MaterialSourceGraph.IdentifyShaderObject(wrongSlot);Check(wrongSlot.shaderObjectName==null,"Slot mismatch remains unresolved");
  var wrongKind=new MaterialSourceCommand{kind=1,slot=0x370,thirdWord=unchecked((int)0x22660370u)};MaterialSourceGraph.IdentifyShaderObject(wrongKind);Check(wrongKind.shaderObjectName==null,"Kind mismatch remains unresolved");
  var wrongHash=new MaterialSourceCommand{kind=3,slot=0x370,thirdWord=unchecked((int)0x22661370u)};MaterialSourceGraph.IdentifyShaderObject(wrongHash);Check(wrongHash.shaderObjectName==null,"Unknown handle remains unresolved");
  var t=MaterialSourceTree.Build(b,g);Check(t.Nodes.Count(n=>n.kind=="command"&&n.targetNode>0)==3,"Source links");
  var options=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<MaterialSourceGraph>(JsonSerializer.Serialize(g,options),options);Check(copy.records[0].drawFields.stateCount==4&&copy.records[0].drawFields.flagsWord==4,"Authored fields serialize");Check(copy.records[0].commands[2].shaderObjectName=="CBMaterial"&&copy.records[0].commands[2].constantSpanIndex==0&&copy.records[0].candidateConstants[0].words[0]==0x7fc00000,"Graph serialization");
  bool rejected=false;try{new MaterialData(b);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){rejected=true;}Check(rejected,"Strict projection remains rejected");
  W(mat+8,47);g=MaterialSourceGraph.Build(b);Check(g.records[0].commands.Length==4&&g.records[0].candidateConstants.Length==0,"Invalid payload does not erase commands");
  var local=new MaterialSourceCommand{kind=1,slot=0x16e,thirdWord=unchecked((int)0x7b2c216eu),constantSpanIndex=0};MaterialSourceGraph.IdentifyShaderObject(local);
  var span=new MaterialSourceSpan{offset=512,length=352,words=new int[88]};span.words[1]=0x3f800000;span.words[43]=0x7fc00000;
  var record=new MaterialSourceRecord{commands=new[]{local},candidateConstants=new[]{span}};MaterialSourceGraph.IdentifyMembers(record);
  Check(span.members.Length==6&&span.members[0].offset==516&&span.members[0].finiteFloats[0]==1f&&span.members[4].relativeOffset==172&&span.members[4].finiteFloats==null&&span.members[1].relativeOffset==16&&span.members[1].componentCount==4,"CBLocal exact member offsets and raw nonfinite bits");
  record.commands=new[]{local,new MaterialSourceCommand{kind=1,constantSpanIndex=0,thirdWord=123}};MaterialSourceGraph.IdentifyMembers(record);Check(span.members.Length==0,"Conflicting alias cannot acquire members");
  record.commands=new[]{local};span.length=348;MaterialSourceGraph.IdentifyMembers(record);Check(span.members.Length==0,"Unexpected span size is not decoded");
  var material=new MaterialSourceCommand{kind=1,slot=0x20e,thirdWord=unchecked((int)0x6c80120eu),constantSpanIndex=0};MaterialSourceGraph.IdentifyShaderObject(material);record.commands=new[]{material};span.length=128;span.words=new int[32];MaterialSourceGraph.IdentifyMembers(record);Check(span.members.Length==3&&span.members[0].componentCount==4&&span.members[0].relativeOffset==0&&span.members[1].name=="fDiffuseColor"&&span.members[1].componentCount==3&&span.members[1].relativeOffset==0&&span.members[2].relativeOffset==16&&span.members[2].componentCount==3,"CBMaterial base colour accessor candidate");
  var round=JsonSerializer.Deserialize<MaterialSourceRecord>(JsonSerializer.Serialize(record,options),options);Check(round.candidateConstants[0].members[0].name=="BaseColor (accessor)","Member round trip");
  var function=new MaterialSourceCommand{kind=0,slot=0x599,thirdWord=unchecked((int)0xfdb6f599u),valueWord=unchecked((int)0xfe58e59au)};
  MaterialSourceGraph.IdentifyShaderObject(function);MaterialSourceGraph.IdentifyFunctionSelection(function);
  Check(function.functionSelectionName=="FDiffuseConstant"&&function.functionSelectionSlot==0x59a&&function.functionSelectionHash20==0xfe58e&&!function.functionSelectionMatchesObject,"Named alternate selection");
  var functionCopy=JsonSerializer.Deserialize<MaterialSourceCommand>(JsonSerializer.Serialize(function,options),options);
  Check(functionCopy.functionSelectionDwarfOffset==0xd496f61&&functionCopy.valueWord==function.valueWord,"Selection provenance round trip");
  function.valueWord=function.thirdWord;MaterialSourceGraph.IdentifyFunctionSelection(function);Check(function.functionSelectionMatchesObject&&function.functionSelectionName=="FDiffuse","Equal handles are not inferred no-ops");
  function.valueWord=unchecked((int)0x912725a5u);MaterialSourceGraph.IdentifyFunctionSelection(function);Check(function.functionSelectionName==null&&function.functionSelectionSlot==0x5a5,"Unknown selection retained");
  function.slot=0;MaterialSourceGraph.IdentifyFunctionSelection(function);Check(function.functionSelectionSlot==-1&&function.functionSelectionName==null,"Invalid slot guard");
  function.slot=0x599;function.kind=1;MaterialSourceGraph.IdentifyFunctionSelection(function);Check(function.functionSelectionSlot==-1,"Nonfunction not interpreted");
  CheckPreviewPolicy();CheckDirectRgb();CheckOperationGraph();CheckSamplingBindings();CheckSurfaceAudit();CheckLayerGeometryJoin();MaterialSurfacePlanChecks.Run();
  Console.WriteLine("PASS MRL source graph, invalid indices, duplicate hash, shared span, raw bits, graph links, round trip and preview policy guards");return 0;
 }
 static void CheckDirectRgb(){
  // Synthetic PC graph, not a claim that a retail function has this body.
  var buffer=new ShaderPackageRecord{name="CBLocal",slot=1,handleWord=0x101001,typeCode=0,constantWordCount=3,members=new[]{new ShaderPackageMember{name="fEmissionColor",shapeCandidate=true,wordCount=3,wordOffset=0,typeWord=0x131}}};
  var obj=new ShaderPackageRecord{name="FEmission",slot=2,handleWord=0x102002,typeCode=2};
  var ast=new ShaderAstSourceGraph{statements=new[]{new ShaderAstStatement{typeCode=1,childIndices=new[]{2}},new ShaderAstStatement{typeCode=11,parentIndex=1,childIndices=new[]{3}},new ShaderAstStatement{typeCode=3,parentIndex=2,firstToken=0,tokenCount=1,expressionRoots=new[]{1}}},tokens=new[]{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0}}};
  var fn=new ShaderPackageRecord{name="SyntheticDirectEmission",slot=3,handleWord=0x103003,typeCode=2,function=new ShaderFunctionRecord{ast=ast}};
  var package=new ShaderPackageSourceGraph{records=new[]{buffer,obj,fn}};
  var selection=new MaterialShaderSelection{objectName=obj.name,selectionName=fn.name,objectHandle=obj.handleWord,selectionHandle=fn.handleWord,objectSlot=2,selectionSlot=3,commandIndex=0,status="Exact object and selection handles"};
  var command=new MaterialSourceCommand{kind=0,thirdWord=obj.handleWord,valueWord=fn.handleWord};
  var binding=new MaterialSourceCommand{kind=1,thirdWord=buffer.handleWord,pcShaderObjectName=buffer.name,constantSpanIndex=0};
  var words=new[]{0x3f800000,0x40000000,0};var value=new MaterialSourceMember{name="fEmissionColor",componentCount=3,words=(int[])words.Clone(),finiteFloats=new[]{1f,2f,0f}};
  var span=new MaterialSourceSpan{length=12,words=words,pcMembers=new[]{value}};
  var r=new MaterialSourceRecord{commands=new[]{command,binding},candidateConstants=new[]{span},shaderSelectionGraph=new MaterialShaderSelectionGraph{selections=new[]{selection}}};
  bool Try()=>MaterialPreviewPolicy.TryDirectRgb(r,package,"FEmission","fEmissionColor",out _,out _);
  Check(MaterialPreviewPolicy.TryDirectRgb(r,package,"FEmission","fEmissionColor",out var rgb,out _)&&rgb.SequenceEqual(new[]{1f,2f,0f}),"Direct authored RGB");
  ast.tokens[0].memberIndex=1;Check(!Try(),"Wrong member rejected");ast.tokens[0].memberIndex=0;
  ast.statements[1].typeCode=4;Check(!Try(),"Non-return body rejected");ast.statements[1].typeCode=11;
  value.finiteFloats[0]=0;Check(!Try(),"Inconsistent raw value rejected");value.finiteFloats[0]=1;
  r.commands=new[]{command,binding,new MaterialSourceCommand{kind=1,constantSpanIndex=0}};Check(!Try(),"Aliased binding rejected");r.commands=new[]{command,binding};
  selection.status="Unresolved selection handle";Check(!Try(),"Unresolved selection rejected");selection.status="Exact object and selection handles";
  r.shaderSelectionGraph.selections=new[]{selection,selection};Check(!Try(),"Duplicate selection rejected");
 }
 static void CheckOperationGraph(){
  const string sha="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
  var shape=new ShaderNamedDescriptor{declaredClass=3,declaredData=1,declaredColumns=3,declaredRows=1,declaredElements=1};
  var buffer=new ShaderPackageRecord{name="CBLocal",slot=1,handleWord=0x101001,typeCode=0,constantWordCount=3,members=new[]{new ShaderPackageMember{name="fEmissionColor",shapeCandidate=true,wordCount=3,typeWord=0x100131}}};
  var obj=new ShaderPackageRecord{name="FEmission",slot=2,handleWord=0x102002,typeCode=2,function=new ShaderFunctionRecord{firstDescriptor=shape}};
  var ast=new ShaderAstSourceGraph{statements=new[]{new ShaderAstStatement{typeCode=1,childIndices=new[]{2}},new ShaderAstStatement{typeCode=11,parentIndex=1,childIndices=new[]{3}},new ShaderAstStatement{typeCode=3,parentIndex=2,firstToken=0,tokenCount=3,expressionRoots=new[]{3}}},tokens=new[]{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0,operandCount=0},new ShaderAstToken{typeCode=4,classType=3,dataType=1,columnCount=3,rowCount=1,immediateWordIndex=0,immediateWordCount=3,operandCount=0},new ShaderAstToken{typeCode=2,operatorCode=42,argumentCount=0,operandCount=2,firstOperand=0}},immediateWords=new[]{0x3f800000,0x3f000000,0x40000000},operandTokenIndices=new[]{1,2}};
  var fn=new ShaderPackageRecord{name="SyntheticExpression",slot=3,handleWord=0x103003,typeCode=2,function=new ShaderFunctionRecord{ast=ast,firstDescriptor=shape}};
  var package=new ShaderPackageSourceGraph{records=new[]{buffer,obj,fn}};
  var c=new MaterialSourceCommand{index=0,kind=0,slot=2,thirdWord=obj.handleWord,valueWord=fn.handleWord,pcShaderObjectName=obj.name,pcFunctionSelectionName=fn.name};
  var b=new MaterialSourceCommand{index=1,kind=1,slot=1,thirdWord=buffer.handleWord,pcShaderObjectName=buffer.name,constantSpanIndex=0};
  var sel=new MaterialShaderSelection{commandIndex=0,objectName=obj.name,selectionName=fn.name,objectHandle=obj.handleWord,selectionHandle=fn.handleWord,objectSlot=2,selectionSlot=3,status="Exact object and selection handles"};
  var words=new[]{0x3f800000,0x40000000,0};var value=new MaterialSourceMember{name="fEmissionColor",componentCount=3,words=(int[])words.Clone(),finiteFloats=new[]{1f,2f,0f}};
  var span=new MaterialSourceSpan{length=12,words=words,pcMembers=new[]{value}};
  var rec=new MaterialSourceRecord{index=0,commands=new[]{c,b},declaredCommandCount=2,candidateConstants=new[]{span},shaderSelectionGraph=new MaterialShaderSelectionGraph{selections=new[]{sel}}};
  var source=new MaterialSourceGraph{shaderPackageSha256=sha,records=new[]{rec}};
  MaterialOperationExpression Build()=>MaterialOperationGraph.Build(source,rec,package,sha).expressions.Single();
  var authored=MaterialOperationGraph.Build(source,rec,package,sha,true).boundProperties;
  Check(authored.Length==1&&authored[0].bufferHandle==buffer.handleWord&&authored[0].memberIndex==0&&authored[0].words.SequenceEqual(words),"Exact authored property producer inventory");
  var e=Build();Check(e.root==2&&e.operations.Length==3&&e.operations[0].kind=="Property"&&e.operations[1].kind=="Literal"&&e.operations[2].kind=="Multiply"&&e.operations[2].inputs.SequenceEqual(new[]{0,1})&&e.expressionKey.Length==64,"Typed expression");
  var key=e.expressionKey;words[0]=value.words[0]=0x40400000;value.finiteFloats[0]=3;Check(Build().expressionKey==key,"Property changes do not change expression topology");
  ast.immediateWords[0]=0x40000000;Check(Build().expressionKey!=key,"Literal changes expression key");
  ast.operandTokenIndices[0]=2;Check(Build().root==-1,"Operand order guard");ast.operandTokenIndices[0]=1;
  ast.tokens[2].operatorCode=61;Check(Build().root==-1,"Assignment rejected");ast.tokens[2].operatorCode=42;
  value.words[0]=0;Check(Build().root==-1,"Original property bits guard");value.words[0]=words[0];
  ast.tokens[1].columnCount=2;Check(Build().root==-1,"Unsupported shape rejected");ast.tokens[1].columnCount=3;
  sel.status="Unresolved";Check(Build().root==-1,"Unresolved selection rejected");sel.status="Exact object and selection handles";
  Check(MaterialOperationGraph.Build(source,rec,package,new string('0',64)).expressions.Length==0,"Package identity guard");
  // Replace the expression with scalar / (property + float3(a,b,c)).
  ast.tokens=new[]{new ShaderAstToken{typeCode=4,classType=2,dataType=1,columnCount=1,rowCount=1,immediateWordIndex=0,immediateWordCount=1},new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0},
   new ShaderAstToken{typeCode=4,classType=2,dataType=1,columnCount=1,rowCount=1,immediateWordIndex=1,immediateWordCount=1},new ShaderAstToken{typeCode=4,classType=2,dataType=1,columnCount=1,rowCount=1,immediateWordIndex=2,immediateWordCount=1},new ShaderAstToken{typeCode=4,classType=2,dataType=1,columnCount=1,rowCount=1,immediateWordIndex=3,immediateWordCount=1},
   new ShaderAstToken{typeCode=10,classType=3,dataType=1,columnCount=3,rowCount=1,argumentCount=3,operandCount=3,firstOperand=0},new ShaderAstToken{typeCode=2,operatorCode=43,operandCount=2,firstOperand=3},new ShaderAstToken{typeCode=2,operatorCode=47,operandCount=2,firstOperand=5}};
  ast.immediateWords=new[]{0x40000000,0x3e000000,0x3f000000,0x3f400000};ast.operandTokenIndices=new[]{3,4,5,2,6,1,7};ast.statements[2].tokenCount=8;ast.statements[2].expressionRoots=new[]{8};
  e=Build();Check(e.root==7&&e.operations[5].kind=="Construct"&&e.operations[5].inputs.SequenceEqual(new[]{2,3,4})&&e.operations[7].components==3&&e.operations[7].inputs.SequenceEqual(new[]{0,6}),"Scalar broadcast and constructor operand order");
  ast.operandTokenIndices[0]=4;Check(Build().root==-1,"Constructor operand order guard");ast.operandTokenIndices[0]=3;
  ast.tokens[5].dataType=4;Check(Build().root==-1,"Nonfloat constructor rejected");ast.tokens[5].dataType=1;
  ast.tokens[5].columnCount=4;Check(Build().root==-1,"Constructor width mismatch rejected");ast.tokens[5].columnCount=3;
  ast.tokens[0].classType=3;ast.tokens[0].columnCount=2;ast.tokens[0].immediateWordCount=2;Check(Build().root==-1,"Unequal non-scalar vector widths rejected");
  // Exact component concatenation, not inferred packed subscript indices.
  ast.tokens=new[]{new ShaderAstToken{typeCode=4,classType=3,dataType=1,columnCount=2,rowCount=1,immediateWordIndex=0,immediateWordCount=2},new ShaderAstToken{typeCode=4,classType=2,dataType=1,columnCount=1,rowCount=1,immediateWordIndex=2,immediateWordCount=1},new ShaderAstToken{typeCode=10,classType=3,dataType=1,columnCount=3,rowCount=1,argumentCount=2,operandCount=2}};
  ast.immediateWords=new[]{0x3f800000,0x40000000,0x40400000};ast.operandTokenIndices=new[]{1,2};ast.statements[2].tokenCount=3;ast.statements[2].expressionRoots=new[]{3};
  e=Build();Check(e.root==2&&e.operations[2].kind=="Construct"&&e.operations[2].components==3&&e.operations[2].inputs.SequenceEqual(new[]{0,1}),"Vector/scalar concatenation");
  ast.tokens[2].columnCount=4;Check(Build().root==-1,"Implicit constructor padding rejected");
  // Exact intrinsic identities and conservative float overloads.
  foreach(var code in new[]{2,12,15,28,30,50,57,59,63})Check(MaterialOperationGraph.Intrinsic(code,new[]{3},out _,out int w)&&w==3,"Unary vector intrinsic "+code);
  foreach(var code in new[]{45,46,51})Check(MaterialOperationGraph.Intrinsic(code,new[]{3,3},out _,out int w)&&w==3,"Binary vector intrinsic "+code);
  foreach(var code in new[]{13,40})Check(MaterialOperationGraph.Intrinsic(code,new[]{3,3,3},out _,out int w)&&w==3,"Ternary vector intrinsic "+code);
  Check(MaterialOperationGraph.Intrinsic(24,new[]{3,3},out var dotKind,out int dotWidth)&&dotKind=="Dot"&&dotWidth==1,"Dot scalar output");
  foreach(int code in new[]{3,7,10,55,65})Check(MaterialOperationGraph.Intrinsic(code,new[]{3},out _,out int w)&&w==3,"Additional unary intrinsic");
  foreach(int code in new[]{11,29,64})Check(MaterialOperationGraph.Intrinsic(code,new[]{3,3},out _,out int w)&&w==3,"Additional binary intrinsic");
  Check(MaterialOperationGraph.Intrinsic(17,new[]{3,3},out var cross,out int crossWidth)&&cross=="Cross"&&crossWidth==3&&!MaterialOperationGraph.Intrinsic(17,new[]{4,4},out _,out _),"Cross exact width");
  Check(MaterialOperationGraph.Intrinsic(23,new[]{3,3},out var distance,out int distanceWidth)&&distance=="Distance"&&distanceWidth==1,"Distance scalar output");
  Check(MaterialOperationGraph.Intrinsic(62,new[]{3,3,3},out var smooth,out int smoothWidth)&&smooth=="Smoothstep"&&smoothWidth==3,"Smoothstep");
  Check(!MaterialOperationGraph.Intrinsic(39,new[]{3},out _,out _)&&!MaterialOperationGraph.Intrinsic(50,new[]{1},out _,out _)&&!MaterialOperationGraph.Intrinsic(45,new[]{3,1},out _,out _)&&!MaterialOperationGraph.Intrinsic(13,new[]{3,3},out _,out _),"Unsupported intrinsic and overload guards");
  ast.tokens=new[]{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0},new ShaderAstToken{typeCode=7,intrinsicCode=57,argumentCount=1,operandCount=1}};
  ast.operandTokenIndices=new[]{1};ast.statements[2].tokenCount=2;ast.statements[2].expressionRoots=new[]{2};
  e=Build();Check(e.root==1&&e.operations[1].kind=="Saturate"&&e.operations[1].intrinsicCode==57&&e.operations[1].inputs.SequenceEqual(new[]{0}),"Original intrinsic dispatch");
  ast.tokens[1].intrinsicCode=39;Check(Build().root==-1,"Unsupported intrinsic rejected");ast.tokens[1].intrinsicCode=57;
  ast.operandTokenIndices[0]=2;Check(Build().root==-1,"Intrinsic operand order rejected");
  // Nested zero-argument helper with explicit MRL replacement. Its body is
  // a two-token-operand expression, so caller token indices differ from IR indices.
  ShaderAstSourceGraph Body(ShaderAstToken[] ts,int[] operands,int[] objects,int[] im)=>new ShaderAstSourceGraph{statements=new[]{new ShaderAstStatement{typeCode=1,childIndices=new[]{2}},new ShaderAstStatement{typeCode=11,parentIndex=1,childIndices=new[]{3}},new ShaderAstStatement{typeCode=3,parentIndex=2,tokenCount=ts.Length,expressionRoots=new[]{ts.Length}}},tokens=ts,operandTokenIndices=operands,objectSlots=objects,immediateWords=im};
  ShaderAstToken Literal()=>new ShaderAstToken{typeCode=4,classType=3,dataType=1,columnCount=3,rowCount=1,immediateWordIndex=0,immediateWordCount=3};
  ShaderFunctionRecord Helper(ShaderAstSourceGraph body)=>new ShaderFunctionRecord{firstDescriptor=shape,directoryWords=new int[8],ast=body};
  var defaultFn=new ShaderPackageRecord{name="HelperDefault",slot=4,handleWord=0x104004,typeCode=2,function=Helper(Body(new[]{Literal()},Array.Empty<int>(),Array.Empty<int>(),new[]{0x3f800000,0x3f800000,0x3f800000}))};
  var alternate=new ShaderPackageRecord{name="HelperAlternate",slot=5,handleWord=0x105005,typeCode=2,function=Helper(Body(new[]{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0},Literal(),new ShaderAstToken{typeCode=2,operatorCode=42,operandCount=2}},new[]{1,2},new[]{1},new[]{0x40000000,0x3f800000,0x3f800000}))};
  package.records=new[]{buffer,obj,fn,defaultFn,alternate};
  fn.function.ast=Body(new[]{new ShaderAstToken{typeCode=5,recordSlot=4},Literal(),new ShaderAstToken{typeCode=2,operatorCode=45,operandCount=2}},new[]{1,2},new[]{4},new[]{0x3f800000,0x3f800000,0x3f800000});
  rec.shaderSelectionGraph.edges=new[]{new MaterialShaderClosureEdge{ownerSlot=3,originalSlot=4,effectiveSlot=4,selectionCommandIndex=-1}};
  MaterialOperationExpression First()=>MaterialOperationGraph.Build(source,rec,package,sha).expressions.First();
  e=First();Check(e.root==2&&e.calls.Length==1&&e.calls[0].effectiveHandle==defaultFn.handleWord,"Default nested call");
  var defaultKey=e.expressionKey;
  var replace=new MaterialSourceCommand{index=2,kind=0,slot=4,thirdWord=defaultFn.handleWord,valueWord=alternate.handleWord,pcShaderObjectName=defaultFn.name,pcFunctionSelectionName=alternate.name};
  var replaceSel=new MaterialShaderSelection{commandIndex=2,objectHandle=replace.thirdWord,selectionHandle=replace.valueWord,objectSlot=4,selectionSlot=5,objectName=defaultFn.name,selectionName=alternate.name,status="Exact object and selection handles"};
  rec.commands=new[]{c,b,replace};rec.declaredCommandCount=3;rec.shaderSelectionGraph.selections=new[]{sel,replaceSel};
  var edge=rec.shaderSelectionGraph.edges[0];edge.effectiveSlot=5;edge.selectionCommandIndex=2;
  e=First();Check(e.root==4&&e.operations.Length==5&&e.operations[4].inputs.SequenceEqual(new[]{2,3})&&e.operations[0].functionHandle==alternate.handleWord&&e.calls[0].operationCount==3&&e.calls[0].selectionCommandIndex==2&&e.expressionKey!=defaultKey,"Replacement inlining and operand remapping");
  edge.effectiveSlot=4;Check(First().root==-1,"Contradictory closure rejected");edge.effectiveSlot=5;
  replaceSel.status="Unresolved";Check(First().root==-1,"Unresolved substitution rejected");replaceSel.status="Exact object and selection handles";
  fn.function.ast.tokens[0].argumentCount=1;Check(First().root==-1,"Argument call rejected");fn.function.ast.tokens[0].argumentCount=0;
  alternate.function.ast=Body(new[]{new ShaderAstToken{typeCode=5,recordSlot=4}},Array.Empty<int>(),new[]{4},Array.Empty<int>());
  rec.shaderSelectionGraph.edges=new[]{edge,new MaterialShaderClosureEdge{ownerSlot=5,originalSlot=4,effectiveSlot=5,selectionCommandIndex=2}};
  Check(First().root==-1&&First().status.Contains("Recursive"),"Recursive replacement rejected");
  // A helper cannot spend more than the remaining shared token budget.
  alternate.function.ast=Body(Enumerable.Repeat(Literal(),254).ToArray(),Array.Empty<int>(),Array.Empty<int>(),new[]{0x3f800000,0x3f800000,0x3f800000});
  Check(First().root==-1&&First().status.Contains("token budget"),"Expanded token budget rejected");
  // Build a chain of nine zero-argument helpers; the deepest call must be rejected.
  var chain=Enumerable.Range(6,9).Select(slot=>new ShaderPackageRecord{name="Chain"+slot,slot=slot,handleWord=0x200000+slot,typeCode=2,function=Helper(Body(slot==14?new[]{Literal()}:new[]{new ShaderAstToken{typeCode=5,recordSlot=slot+1}},Array.Empty<int>(),slot==14?Array.Empty<int>():new[]{slot+1},new[]{0x3f800000,0x3f800000,0x3f800000}))}).ToArray();
  package.records=package.records.Concat(chain).ToArray();
  alternate.function.ast=Body(new[]{new ShaderAstToken{typeCode=5,recordSlot=6}},Array.Empty<int>(),new[]{6},Array.Empty<int>());
  rec.shaderSelectionGraph.edges=new[]{edge,new MaterialShaderClosureEdge{ownerSlot=5,originalSlot=6,effectiveSlot=6}}.Concat(Enumerable.Range(6,8).Select(slot=>new MaterialShaderClosureEdge{ownerSlot=slot,originalSlot=slot+1,effectiveSlot=slot+1})).ToArray();
  Check(First().root==-1&&First().status.Contains("depth budget"),"Call depth budget rejected");
  // Pure helper with two unflagged vector parameters, used in reverse order.
  var parameter=new ShaderNamedDescriptor{declaredClass=3,declaredData=1,declaredColumns=3,declaredRows=1,declaredElements=1,declaredAttributeBits=0};
  var secondParameter=new ShaderNamedDescriptor{declaredClass=3,declaredData=1,declaredColumns=3,declaredRows=1,declaredElements=1,declaredAttributeBits=0};
  foreach(var f in new[]{defaultFn,alternate}){f.function.directoryWords[0]=2;f.function.descriptors=new[]{parameter,secondParameter};}
  alternate.function.ast=Body(new[]{new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=1},new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=0},new ShaderAstToken{typeCode=2,operatorCode=45,operandCount=2}},new[]{1,2},Array.Empty<int>(),Array.Empty<int>());
  alternate.function.ast.argumentCount=2;defaultFn.function.ast.argumentCount=2;
  fn.function.ast=Body(new[]{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0},Literal(),new ShaderAstToken{typeCode=5,recordSlot=4,argumentCount=2,operandCount=2}},new[]{1,2},new[]{4},new[]{0x3f800000,0x40000000,0x40400000});
  rec.shaderSelectionGraph.edges=new[]{edge};
  e=First();Check(e.root==4&&e.calls[0].arguments.SequenceEqual(new[]{0,1})&&e.operations[2].kind=="Parameter"&&e.operations[2].inputs.SequenceEqual(new[]{1})&&e.operations[3].inputs.SequenceEqual(new[]{0})&&e.operations[4].inputs.SequenceEqual(new[]{2,3}),"Ordered argument binding and reversed subtraction");
  parameter.declaredAttributeBits=1;Check(First().root==-1,"Flagged parameter rejected");parameter.declaredAttributeBits=0;
  secondParameter.declaredColumns=2;Check(First().root==-1,"Argument shape mismatch");secondParameter.declaredColumns=3;
  fn.function.ast.operandTokenIndices[0]=2;Check(First().root==-1,"Call argument order rejected");fn.function.ast.operandTokenIndices[0]=1;
  alternate.function.ast.tokens[0].localIndex=2;Check(First().root==-1,"Unbound local rejected");alternate.function.ast.tokens[0].localIndex=1;
  alternate.function.ast=Body(new[]{new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=0}},Array.Empty<int>(),Array.Empty<int>(),Array.Empty<int>());alternate.function.ast.argumentCount=2;
  Check(First().root==-1&&First().status.Contains("Unused"),"Unused argument rejected");
  // A symbolic root context field plus a bound MRL value, with no invented default.
  var context=new ShaderPackageRecord{name="MATERIAL_CONTEXT",slot=15,handleWord=0x30000f,typeCode=8,structure=new ShaderStructureRecord{members=new[]{
   new ShaderStructureMember{descriptor=new ShaderNamedDescriptor{name="syntheticColor",offset=800},classType=3,dataType=1,columnCount=3,rowCount=1,elementCount=1},
   new ShaderStructureMember{descriptor=new ShaderNamedDescriptor{name="syntheticOther",offset=828},classType=3,dataType=1,columnCount=3,rowCount=1,elementCount=1}}}};
  package.records=package.records.Concat(new[]{context}).ToArray();
  var ctxParam=new ShaderNamedDescriptor{declaredClass=5,declaredStructureSlot=15,declaredAttributeBits=0,offset=600};
  foreach(var f in new[]{obj,fn}){f.function.directoryWords=new[]{1,0,0,0,0,0,0,0};f.function.descriptors=new[]{ctxParam};}
  fn.function.ast=Body(new[]{new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=0,sourceDeclarationKind=1,sourceDeclarationOffset=600,sourceClass=5,sourceStructureSlot=15},
   new ShaderAstToken{typeCode=11,recordSlot=15,memberIndex=0,operandCount=1,firstOperand=0,sourceDeclarationKind=3,sourceDeclarationOffset=800,sourceClass=3,sourceData=1,sourceColumns=3,sourceRows=1,sourceElements=1},
   new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0},new ShaderAstToken{typeCode=2,operatorCode=42,operandCount=2,firstOperand=1}},new[]{1,2,3},new[]{1,15},Array.Empty<int>());
  fn.function.ast.argumentCount=1;rec.commands=new[]{c,b};rec.declaredCommandCount=2;rec.shaderSelectionGraph.selections=new[]{sel};
  e=Build();Check(e.root==2&&e.requiresContext&&e.operations[0].kind=="ContextInput"&&e.operations[0].words==null&&e.operations[0].contextStructureHandle==context.handleWord&&e.operations[0].memberIndex==0&&e.operations[2].inputs.SequenceEqual(new[]{0,1}),"Symbolic context read");
  var contextKey=e.expressionKey;
  fn.function.ast.tokens[1].memberIndex=1;fn.function.ast.tokens[1].sourceDeclarationOffset=828;
  Check(Build().requiresContext&&Build().expressionKey!=contextKey,"Distinct context field key");
  fn.function.ast.tokens[1].memberIndex=0;fn.function.ast.tokens[1].sourceDeclarationOffset=800;
  ctxParam.declaredAttributeBits=1;Check(Build().root==-1,"Flagged context rejected");ctxParam.declaredAttributeBits=0;
  fn.function.ast.tokens[0].sourceDeclarationOffset=601;Check(Build().root==-1,"Wrong context receiver declaration");fn.function.ast.tokens[0].sourceDeclarationOffset=600;
  fn.function.ast.tokens[1].sourceDeclarationOffset=801;Check(Build().root==-1,"Wrong member declaration");fn.function.ast.tokens[1].sourceDeclarationOffset=800;
  fn.function.ast.operandTokenIndices[0]=2;Check(Build().root==-1,"Wrong context operand");fn.function.ast.operandTokenIndices[0]=1;
  context.structure.members[0].elementCount=2;Check(Build().root==-1,"Context array rejected");context.structure.members[0].elementCount=1;
  fn.function.ast.tokens[3].operatorCode=61;Check(Build().root==-1,"Context mutation rejected");fn.function.ast.tokens[3].operatorCode=42;
  // Straight-line local declaration, compound update and return.
  var local=new ShaderNamedDescriptor{declaredClass=3,declaredData=1,declaredColumns=3,declaredRows=1,declaredElements=1,declaredAttributeBits=0,offset=1000};
  fn.function.descriptors=new[]{local};fn.function.directoryWords=new[]{0,0,0,0,0,0,0,0};
  obj.function.descriptors=Array.Empty<ShaderNamedDescriptor>();obj.function.directoryWords=new int[8];
  ShaderAstToken LocalToken()=>new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=0,sourceDeclarationKind=1,sourceDeclarationOffset=1000,sourceClass=3,sourceData=1,sourceColumns=3,sourceRows=1,sourceElements=1};
  var straight=new ShaderAstSourceGraph{statements=new[]{
   new ShaderAstStatement{typeCode=1,childIndices=new[]{2,4,5}},
   new ShaderAstStatement{typeCode=2,parentIndex=1,variableIndex=0,childIndices=new[]{3}},
   new ShaderAstStatement{typeCode=3,parentIndex=2,firstToken=0,tokenCount=1,expressionRoots=new[]{1}},
   new ShaderAstStatement{typeCode=3,parentIndex=1,firstToken=1,tokenCount=3,expressionRoots=new[]{4}},
   new ShaderAstStatement{typeCode=11,parentIndex=1,childIndices=new[]{6}},
   new ShaderAstStatement{typeCode=3,parentIndex=5,firstToken=4,tokenCount=1,expressionRoots=new[]{5}}},
   tokens=new[]{Literal(),LocalToken(),Literal(),new ShaderAstToken{typeCode=2,operatorCode=129,operandCount=2,firstOperand=0},LocalToken()},
   immediateWords=new[]{0x3f800000,0x40000000,0x40400000},operandTokenIndices=new[]{2,3}};
  fn.function.ast=straight;
  e=Build();Check(e.root==5&&e.operations[1].kind=="LocalWrite"&&e.operations[3].kind=="Multiply"&&e.operations[3].inputs.SequenceEqual(new[]{1,2})&&e.operations[4].kind=="LocalWrite"&&e.operations[5].kind=="LocalRead"&&e.operations[5].inputs.SequenceEqual(new[]{4}),"Straight-line local versions and compound update");
  straight.tokens[3].operatorCode=61;Check(Build().root==-1&&Build().status.Contains("disconnected"),"Dead overwritten initializer remains rejected");straight.tokens[3].operatorCode=129;
  straight.tokens[4].sourceDeclarationOffset=1001;Check(Build().root==-1,"Wrong local declaration rejected");straight.tokens[4].sourceDeclarationOffset=1000;
  straight.statements[3].typeCode=4;Check(Build().root==-1,"Control flow not silently linearized");straight.statements[3].typeCode=3;
  straight.operandTokenIndices[0]=3;Check(Build().root==-1,"Assignment operand order checked");
  // Declaration without an initializer is allowed only when assigned before use.
  var uninitialized=new ShaderAstSourceGraph{statements=new[]{
   new ShaderAstStatement{typeCode=1,childIndices=new[]{2,3,4}},
   new ShaderAstStatement{typeCode=2,parentIndex=1,variableIndex=0,childIndices=new[]{0}},
   new ShaderAstStatement{typeCode=3,parentIndex=1,firstToken=0,tokenCount=3,expressionRoots=new[]{3}},
   new ShaderAstStatement{typeCode=11,parentIndex=1,childIndices=new[]{5}},
   new ShaderAstStatement{typeCode=3,parentIndex=4,firstToken=3,tokenCount=1,expressionRoots=new[]{4}}},
   tokens=new[]{LocalToken(),Literal(),new ShaderAstToken{typeCode=2,operatorCode=61,operandCount=2},LocalToken()},immediateWords=new[]{0x3f800000,0x40000000,0x40400000},operandTokenIndices=new[]{1,2}};
  fn.function.ast=uninitialized;Check(Build().root==2,"Uninitialized declaration followed by direct assignment");
  uninitialized.tokens[2].operatorCode=129;Check(Build().root==-1,"Uninitialized compound assignment rejected");
  // An exact numeric root argument can be a symbolic producer input.
  var numeric=new ShaderNamedDescriptor{declaredClass=3,declaredData=1,declaredColumns=3,declaredRows=1,declaredElements=1,declaredAttributeBits=0,offset=1000};
  foreach(var f in new[]{obj,fn}){f.function.descriptors=new[]{numeric};f.function.directoryWords=new[]{1,0,0,0,0,0,0,0};}
  fn.function.ast=Body(new[]{LocalToken(),Literal(),new ShaderAstToken{typeCode=2,operatorCode=43,operandCount=2}},new[]{1,2},Array.Empty<int>(),new[]{0x3f800000,0x40000000,0x40400000});fn.function.ast.argumentCount=1;
  e=Build();Check(e.root==2&&e.requiresArguments&&!e.requiresContext&&e.operations[0].kind=="ArgumentInput"&&e.operations[0].parameterIndex==0,"Symbolic numeric root parameter");
  var plan=MaterialSurfacePlan.Compose(MaterialOperationGraph.Build(source,rec,package,sha),Array.Empty<MaterialSamplingSite>(),new MaterialSurfaceRecipe{surfaceMode="Opaque",
   producers=new[]{new MaterialSurfaceProducer{id=0,kind="Constant",words=new[]{0x3f800000,0x3f800000,0x3f800000}},new MaterialSurfaceProducer{id=1,kind="Expression",commandIndex=0}},
   argumentBindings=new[]{new MaterialArgumentBinding{consumer=1,parameterIndex=0,producer=0}},outputs=new[]{new MaterialSurfaceOutput{port=3,producer=1}}});
  Check(plan.operations.Length==4&&plan.operations[1].kind=="ArgumentBinding"&&plan.operations[1].inputs.SequenceEqual(new[]{0}),"Numeric argument composition");
  numeric.declaredAttributeBits=1;Check(Build().root==-1,"Flagged numeric root parameter rejected");numeric.declaredAttributeBits=0;
  Console.WriteLine("PASS material operation expression, sharing key and rejection guards (synthetic)");
 }

 static void CheckLayerGeometryJoin(){
  string mrl=Path.Combine("synthetic","layer.mrl");
  string imported=Path.ChangeExtension(mrl,Arc.ModelExtension),raw=Path.ChangeExtension(mrl,".mod");
  Check(MaterialOperationCoverage.SiblingModelPath(mrl,p=>p==imported,out _)==imported,"Survey finds UnityMT extracted .mtmod sibling");
  Check(MaterialOperationCoverage.SiblingModelPath(mrl,p=>p==raw,out _)==raw,"Survey accepts raw .mod sibling");
  Check(MaterialOperationCoverage.SiblingModelPath(mrl,p=>false,out string absent)==null&&absent=="Sibling MOD absent","Absent sibling reported");
  Check(MaterialOperationCoverage.SiblingModelPath(mrl,p=>p==imported||p==raw,out string ambiguous)==null&&ambiguous=="Ambiguous sibling MOD extensions","Dual-extension sibling ambiguity rejected");
  // Exact importer-style name hash, not ordinal or cross-library identity.
  var record=new MaterialSourceRecord{index=0,hashWord=unchecked((int)Bin.NameHash("synthetic_layer"))};
  var source=new MaterialSourceGraph{materialCount=1,records=new[]{record}};
  var mesh=new ModelSourceGroup{index=0,materialIndex=1,uv0Offset=20,uv1Offset=24,pcAttributeViews=new[]{
   new ModelVertexAttribute{name="UV_Primary",offset=20,storageFormatCode=2,componentBytes=2,componentCount=2,decodedComponentsPerElement=1},
   new ModelVertexAttribute{name="UV_Extend",offset=24,storageFormatCode=2,componentBytes=2,componentCount=2,decodedComponentsPerElement=1}}};
  var model=new ModelSourceGraph{materialCount=2,groupCount=2,materialNames=new[]{"unrelated","synthetic_layer"},groups=new[]{mesh,new ModelSourceGroup{index=1,materialIndex=0}}};
  Check(MaterialOperationCoverage.MatchingGroups(model,source,record,out _).SequenceEqual(new[]{mesh}),"Layer geometry joins by exact material name hash, not MRL ordinal");
  Check(MaterialOperationCoverage.NamedPair(mesh,"UV_Primary",mesh.uv0Offset)=="Exact source byte-pair correspondence"&&MaterialOperationCoverage.NamedPair(mesh,"UV_Extend",mesh.uv1Offset)=="Exact source byte-pair correspondence","Exact named source windows");
  Check(MaterialOperationCoverage.NamedPair(mesh,"UV_Extend",mesh.uv0Offset)=="Different source byte pair","Wrong projected offset not certified");
  mesh.pcAttributeViews[1].storageFormatCode=1;Check(MaterialOperationCoverage.NamedPair(mesh,"UV_Extend",mesh.uv1Offset)=="Unsupported named view shape","Wrong storage not certified");
  source.records=new[]{record,new MaterialSourceRecord{index=1,hashWord=record.hashWord}};source.materialCount=2;
  Check(MaterialOperationCoverage.MatchingGroups(model,source,record,out string status).Length==0&&status=="Ambiguous MRL hash","Duplicate MRL hash rejected");
 }
 static void CheckSurfaceAudit(){
  const string sha="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
  var ctx=new ShaderPackageRecord{name="MATERIAL_CONTEXT",slot=1,handleWord=0x101001,typeCode=8,structure=new ShaderStructureRecord{members=new[]{new ShaderStructureMember{descriptor=new ShaderNamedDescriptor{name="syntheticEmission"}}}}};
  var emission=new ShaderPackageRecord{name="FEmission",slot=2,handleWord=0x102002,typeCode=2,function=new ShaderFunctionRecord{ast=new ShaderAstSourceGraph{tokens=Array.Empty<ShaderAstToken>(),statements=Array.Empty<ShaderAstStatement>()}}};
  var ast=new ShaderAstSourceGraph{objectSlots=new[]{1,2},tokens=new[]{new ShaderAstToken{typeCode=1},new ShaderAstToken{typeCode=11,recordSlot=1,memberIndex=0,operandCount=1,firstOperand=0},new ShaderAstToken{typeCode=5,recordSlot=2,argumentCount=0},new ShaderAstToken{typeCode=2,operatorCode=61,operandCount=2,firstOperand=1}},operandTokenIndices=new[]{1,2,3},statements=new[]{new ShaderAstStatement{typeCode=3,firstToken=0,tokenCount=4,expressionRoots=new[]{4}}}};
  var ctxLocal=new ShaderNamedDescriptor{name="ctx",offset=200,declaredClass=5,declaredStructureSlot=1};
  ast.tokens[0]=new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=0,sourceDeclarationKind=1,sourceDeclarationOffset=200,sourceStructureSlot=1};
  var pixel=new ShaderPackageRecord{name="SyntheticPS",slot=3,handleWord=0x103003,typeCode=2,function=new ShaderFunctionRecord{ast=ast,descriptors=new[]{ctxLocal}}};
  var package=new ShaderPackageSourceGraph{records=new[]{ctx,emission,pixel}};
  var edge=new MaterialShaderClosureEdge{ownerSlot=3,originalSlot=2,effectiveSlot=2};
  var pass=new MaterialShaderPassReference{name="Synthetic",originalHandles=new[]{0,pixel.handleWord,0,0,0,0},effectiveSlots=new[]{0,3,0,0,0,0},reachableSlots=new[]{1,2,3}};
  var r=new MaterialSourceRecord{index=0,commands=Array.Empty<MaterialSourceCommand>(),shaderSelectionGraph=new MaterialShaderSelectionGraph{technique=new MaterialShaderTechniqueGraph{passes=new[]{pass},edges=new[]{edge}}}};
  var source=new MaterialSourceGraph{records=new[]{r},shaderPackageSha256=sha};
  MaterialSurfacePass Scan()=>MaterialSurfaceAudit.Build(source,r,package,sha).Single();
  var s=Scan();var c=s.calls.Single();Check(s.visitedFunctions==2&&c.roleCandidate=="Emission candidate"&&c.effectiveHandle==emission.handleWord&&c.destinationStructure=="MATERIAL_CONTEXT"&&c.destinationMember=="syntheticEmission"&&c.consumerOperand==1,"Pixel call and immediate assignment provenance");
  var write=s.contextAccesses.Single();Check(write.access=="Write"&&write.receiverLocalIndex==0&&write.receiverDeclarationOffset==200&&write.producerTokenIndex==3&&write.producerEffectiveHandle==emission.handleWord,"Context write and exact producer");
  ctxLocal.declaredStructureSlot=2;Check(Scan().contextAccesses.Single().access=="Unclassified","Wrong receiver declaration not conflated");ctxLocal.declaredStructureSlot=1;
  ast.statements[0].expressionRoots=new[]{3};Check(Scan().contextAccesses.Single().access=="Unclassified","Non-root assignment not classified");ast.statements[0].expressionRoots=new[]{4};
  edge.effectiveSlot=3;Check(Scan().unresolvedCalls==1&&Scan().calls.Single().effectiveHandle==0,"Contradictory pass closure rejected");edge.effectiveSlot=2;
  ast.operandTokenIndices[2]=1;Check(Scan().calls.Single().destinationMember==null,"Unrelated assignment not attributed");ast.operandTokenIndices[2]=3;
  // Direct read on an arithmetic RHS, and call argument of unknown direction.
  ast.tokens[3]=new ShaderAstToken{typeCode=2,operatorCode=129,operandCount=2,firstOperand=1};
  var update=Scan().contextAccesses.Single();Check(update.access=="ReadWrite"&&update.assignmentOperator==129&&update.producerEffectiveHandle==emission.handleWord,"Compound context update retains producer");
  ast.tokens[3]=new ShaderAstToken{typeCode=2,operatorCode=42,operandCount=2,firstOperand=1};
  Check(Scan().contextAccesses.Single().access=="Read","Arithmetic context read");
  ast.tokens[3]=new ShaderAstToken{typeCode=5,recordSlot=2,argumentCount=2,operandCount=2,firstOperand=1};
  Check(Scan().contextAccesses.Single().access=="Unclassified","Unknown argument direction not inferred");
  pass.originalHandles[1]=0;Check(Scan().calls.Length==0,"Absent pixel entry not traversed");pass.originalHandles[1]=pixel.handleWord;
  Check(MaterialSurfaceAudit.Build(source,r,package,new string('0',64)).Length==0,"Surface package guard");
 }
 static void CheckSamplingBindings(){
  const string sha="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
  var tex=new ShaderPackageRecord{name="SyntheticTexture",slot=1,handleWord=0x101001,typeCode=1,offset=100,texture=new ShaderTextureRecord{typeCode=2}};
  var sampler=new ShaderPackageRecord{name="SyntheticSampler",slot=2,handleWord=0x102002,typeCode=3,offset=200,renderState=new ShaderRenderState{words=new[]{7,0,0,0,0,0,0,0}}};
  var ast=new ShaderAstSourceGraph{tokens=new[]{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0},new ShaderAstToken{typeCode=1,recordSlot=2,memberIndex=0},new ShaderAstToken{typeCode=1,localIndex=0,sourceDeclarationKind=1,sourceColumns=2,sourceRows=1},new ShaderAstToken{typeCode=6,methodCode=96,argumentCount=2,operandCount=3,functionTypeName="FT_SAMPLE"}},operandTokenIndices=new[]{1,2,3}};
  var fn=new ShaderPackageRecord{name="SyntheticSample",slot=3,handleWord=0x103003,typeCode=2,offset=300,function=new ShaderFunctionRecord{ast=ast}};
  var p=new ShaderPackageSourceGraph{records=new[]{tex,sampler,fn}};
  var tc=new MaterialSourceCommand{kind=3,index=0,slot=1,thirdWord=tex.handleWord,pcShaderObjectName=tex.name,pcShaderObjectRecordOffset=tex.offset,textureIndex=0,valueWord=1};
  var sc=new MaterialSourceCommand{kind=2,index=1,slot=2,thirdWord=sampler.handleWord,pcShaderObjectName=sampler.name,pcShaderObjectRecordOffset=sampler.offset,valueWord=42};
  var node=new MaterialShaderClosureNode{typeCode=2,packageSlot=3,handleWord=fn.handleWord,packageOffset=fn.offset};
  var r=new MaterialSourceRecord{index=0,declaredCommandCount=2,commands=new[]{tc,sc},shaderSelectionGraph=new MaterialShaderSelectionGraph{nodes=new[]{node}}};
  var source=new MaterialSourceGraph{shaderPackageSha256=sha,records=new[]{r},textures=new[]{new MaterialSourceTexture{index=0,path="synthetic/texture"}}};
  MaterialSamplingSite Site()=>MaterialSamplingBindings.Build(source,r,p,sha).Single();
  var s=Site();Check(s.texturePath=="synthetic/texture"&&s.textureCommandIndex==0&&s.samplerCommandIndex==1&&s.samplerCommandWord==42&&s.samplerRecordWords[0]==7&&s.uvDeclaredColumns==2&&s.operands.SequenceEqual(new[]{1,2,3}),"Sampling binding and UV declaration provenance");
  tc.valueWord=2;Check(Site().textureIndex==-1,"Wrong texture index rejected");tc.valueWord=1;
  sc.pcShaderObjectRecordOffset=0;Check(Site().samplerCommandIndex==-1,"Wrong sampler record identity rejected");sc.pcShaderObjectRecordOffset=sampler.offset;
  r.commands=new[]{tc};r.declaredCommandCount=1;Check(Site().status.Contains("No explicit sampler"),"Absent sampler not defaulted");
  r.commands=new[]{tc,sc,sc};r.declaredCommandCount=3;Check(Site().samplerCommandIndex==-1,"Duplicate sampler rejected");
  r.commands=new[]{tc,sc};r.declaredCommandCount=2;
  ast.operandTokenIndices[0]=4;Check(Site().textureIndex==-1,"Forward operand rejected");ast.operandTokenIndices[0]=1;
  // An exact call must be the actual coordinate operand, not just a
  // function found somewhere in the selection graph.
  var uvFn=new ShaderPackageRecord{name="SyntheticUV",slot=4,handleWord=0x104004,typeCode=2,function=new ShaderFunctionRecord{ast=new ShaderAstSourceGraph{tokens=Array.Empty<ShaderAstToken>()}}};
  var selectedUV=new ShaderPackageRecord{name="SyntheticSecondary",slot=5,handleWord=0x105005,typeCode=2,function=new ShaderFunctionRecord{ast=new ShaderAstSourceGraph{tokens=Array.Empty<ShaderAstToken>()}}};
  p.records=new[]{tex,sampler,fn,uvFn,selectedUV};
  ast.tokens[2]=new ShaderAstToken{typeCode=5,recordSlot=4};ast.objectSlots=new[]{1,2,4};
  var uvEdge=new MaterialShaderClosureEdge{ownerSlot=3,originalSlot=4,effectiveSlot=4,selectionCommandIndex=-1};
  r.shaderSelectionGraph.edges=new[]{uvEdge};
  Check(Site().uvEffectiveHandle==uvFn.handleWord,"Direct unselected UV call");
  var cmd=new MaterialSourceCommand{index=2,kind=0,slot=4,thirdWord=uvFn.handleWord,valueWord=selectedUV.handleWord,pcShaderObjectName=uvFn.name,pcFunctionSelectionName=selectedUV.name};
  r.commands=new[]{tc,sc,cmd};r.declaredCommandCount=3;
  r.shaderSelectionGraph.selections=new[]{new MaterialShaderSelection{commandIndex=2,objectHandle=uvFn.handleWord,selectionHandle=selectedUV.handleWord,objectSlot=4,selectionSlot=5,objectName=uvFn.name,selectionName=selectedUV.name,status="Exact object and selection handles"}};
  uvEdge.effectiveSlot=5;uvEdge.selectionCommandIndex=2;
  Check(Site().uvEffectiveHandle==selectedUV.handleWord&&Site().uvSelectionCommandIndex==2,"Exact selected direct UV call");
  uvEdge.effectiveSlot=4;Check(Site().uvEffectiveHandle==0,"Contradictory UV closure rejected");uvEdge.effectiveSlot=5;
  ast.tokens[2]=new ShaderAstToken{typeCode=1,localIndex=0};Check(Site().uvEffectiveHandle==0,"Closure alone does not prove sampled UV");
  // Match a decoded, unflagged float2 declaration. The descriptor's
  // default attribute bits (-1) mean unknown, not zero.
  fn.function.descriptors=new[]{new ShaderNamedDescriptor{offset=123,declaredClass=3,declaredData=1,declaredColumns=2,declaredRows=1,declaredElements=1,declaredAttributeBits=0}};
  ast.tokens=new[]{new ShaderAstToken{typeCode=5,recordSlot=4},ast.tokens[0],ast.tokens[1],new ShaderAstToken{typeCode=1,localIndex=0,sourceDeclarationKind=1,sourceDeclarationOffset=123},ast.tokens[3]};
  ast.operandTokenIndices=new[]{2,3,4};
  ast.statements=new[]{
   new ShaderAstStatement{typeCode=1,childIndices=new[]{2,4}},
   new ShaderAstStatement{typeCode=2,parentIndex=1,variableIndex=0,offset=456,childIndices=new[]{3}},
   new ShaderAstStatement{typeCode=3,parentIndex=2,firstToken=0,tokenCount=1,expressionRoots=new[]{1}},
   new ShaderAstStatement{typeCode=3,parentIndex=1,firstToken=1,tokenCount=4,expressionRoots=new[]{5}}};
  var localSite=Site();Check(localSite.uvEffectiveHandle==selectedUV.handleWord&&localSite.uvCallTokenIndex==1&&localSite.uvInitializerOffset==456&&localSite.uvCallStatus.StartsWith("Exact local initializer"),"Same-block UV initializer provenance");
  fn.function.descriptors[0].declaredAttributeBits=-1;Check(Site().uvEffectiveHandle==0,"Unknown local attributes rejected");
  fn.function.descriptors[0].declaredAttributeBits=1;Check(Site().uvEffectiveHandle==0,"Flagged local declaration rejected");
  fn.function.descriptors[0].declaredAttributeBits=0;
  ast.statements[0].childIndices=new[]{4,2};Check(Site().uvEffectiveHandle==0,"Reversed statement order rejected");ast.statements[0].childIndices=new[]{2,4};
  ast.tokens[3].sourceDeclarationOffset=124;Check(Site().uvEffectiveHandle==0,"Contradictory local identity rejected");ast.tokens[3].sourceDeclarationOffset=123;
  ast.tokens[1]=new ShaderAstToken{typeCode=1,recordSlot=0,localIndex=0};Check(Site().uvEffectiveHandle==0,"Intervening local reference rejected");
  Check(MaterialSamplingBindings.Build(source,r,p,new string('0',64)).Length==0,"Sampling package identity guard");
 }
 static void CheckPreviewPolicy(){
  var d=MaterialDrawFields.Decode(24,0,(13<<24)|(4<<21)|(1<<20)|(128<<8));
  Check(MaterialPreviewPolicy.SelectAlpha(d,out float cutoff)==MaterialPreviewPolicy.AlphaMode.Cutout&&Math.Abs(cutoff-128f/255f)<1e-7f,"Authored cutout reference");
  d.drawPass=12;d.alphaTest=false;Check(MaterialPreviewPolicy.SelectAlpha(d,out _)==MaterialPreviewPolicy.AlphaMode.Opaque,"Solid without alpha test");
  d.drawPass=13;Check(MaterialPreviewPolicy.SelectAlpha(d,out _)==MaterialPreviewPolicy.AlphaMode.Legacy,"Mask without test remains unresolved");
  d.alphaTest=true;d.alphaTestFunc=3;Check(MaterialPreviewPolicy.SelectAlpha(d,out _)==MaterialPreviewPolicy.AlphaMode.Legacy,"Unsupported comparison");
  d.alphaTestFunc=4;d.drawPass=17;Check(MaterialPreviewPolicy.SelectAlpha(d,out _)==MaterialPreviewPolicy.AlphaMode.Legacy,"Transparent pass not inferred");
  var c=new MaterialSourceCommand{index=0,kind=3,slot=0x36d,tagWord=0x36d00003,thirdWord=unchecked((int)0xcd06f36du),valueWord=1,textureIndex=0};MaterialSourceGraph.IdentifyShaderObject(c);
  var r=new MaterialSourceRecord{index=0,hashWord=42,headerWords=new int[15],commands=new[]{c},declaredCommandCount=1};
  var strict=new MaterialData.Record{Hash=42,Header=new uint[15],Commands=new[]{unchecked((uint)c.tagWord),1u,unchecked((uint)c.thirdWord)}};
  Check(MaterialPreviewPolicy.Matches(r,strict,0),"Matching strict command record");Check(!MaterialPreviewPolicy.Matches(r,strict,1),"Wrong record identity");
  Check(MaterialPreviewPolicy.FindTexture(r,"tAlbedoMap",0x36d,2)==0,"Exact named texture");Check(MaterialPreviewPolicy.FindTexture(r,"tNormalMap",0x370,2)==-1,"Absent named texture");
  c.pcShaderObjectName="Different";Check(MaterialPreviewPolicy.FindTexture(r,"tAlbedoMap",0x36d,2)==-2,"Conflicting names");c.pcShaderObjectName=null;
  c.textureIndex=2;Check(MaterialPreviewPolicy.FindTexture(r,"tAlbedoMap",0x36d,2)==-2,"Invalid texture index");c.textureIndex=0;
  c.shaderObjectName=null;Check(MaterialPreviewPolicy.FindTexture(r,"tAlbedoMap",0x36d,2)==-2,"Slot alone not accepted");c.shaderObjectName="tAlbedoMap";
  var other=new MaterialSourceCommand{kind=3,slot=0x36d,thirdWord=c.thirdWord,shaderObjectName=c.shaderObjectName,valueWord=2,textureIndex=1};r.commands=new[]{c,other};r.declaredCommandCount=2;Check(MaterialPreviewPolicy.FindTexture(r,"tAlbedoMap",0x36d,2)==-2,"Conflicting duplicate binding");
 }
}
