using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityMT {
 // Native LUT_INFO is a 64-byte union alternative to the resource path.
 // PC field offsets are candidates until a DTI-zero retail record is sampled.
 [Serializable] public sealed class MaterialLutCandidate {
  public int offset,modeWord,formatWord,widthWord,heightWord,minWord,maxWord,param1Word,param2Word;
  public int[] hermiteX=Array.Empty<int>(),hermiteY=Array.Empty<int>();
  internal static MaterialLutCandidate Read(Bin b,int at){
   int W(int p)=>unchecked((int)b.U32(at+p));
   var g=new MaterialLutCandidate{offset=at,modeWord=W(0),formatWord=W(4),widthWord=W(8),heightWord=W(12),minWord=W(16),maxWord=W(20),param1Word=W(24),param2Word=W(28),hermiteX=new int[8],hermiteY=new int[8]};
   for(int i=0;i<8;i++){g.hermiteX[i]=b.U16(at+32+2*i);g.hermiteY[i]=b.U16(at+48+2*i);}return g;
  }
 }
 [Serializable] public sealed class MaterialSourceTexture {
  public int index,offset; public int[] headerWords; public string path;
  public int dtiWord;
  public string resourceKindCandidate;
  public MaterialLutCandidate lutCandidate;
 }
 [Serializable] public sealed class MaterialSourceCommand {
  public int index,offset,kind,slot,tagWord,valueWord,thirdWord;
  public int textureIndex=-1,constantSpanIndex=-1;
  public int groupCandidate,stateCrcCandidate;
  public string kindNameCandidate,textureBindingCandidate;
  public bool stateCrcAvailable,duplicateDestinationCandidate,objectHandleSlotAgrees;
  public string pcShaderObjectName,pcFunctionSelectionName; public int pcShaderObjectRecordOffset=-1,pcFunctionSelectionRecordOffset=-1;
  public string shaderObjectName; public int shaderObjectDwarfOffset=-1;
  // Kind-0 value word identifies a separate selection; self-selection is not
  // proof of default/no-op behavior. Keep unknown selections numeric.
  public int functionSelectionSlot=-1,functionSelectionHash20=-1,functionSelectionDwarfOffset=-1;
  public string functionSelectionName;
  public bool functionSelectionMatchesObject;
 }
 [Serializable] public sealed class MaterialSourceMember {
  public string name,evidence; public int offset,relativeOffset,componentCount,memberHandle,dwarfOffset=-1;
  public int[] words; public float[] finiteFloats;
 }
 [Serializable] public sealed class MaterialSourceSpan {
  public int offset,length; public int[] words; public float[] finiteFloatWords;
  public string[] shaderObjectNames=Array.Empty<string>();
  public MaterialSourceMember[] members=Array.Empty<MaterialSourceMember>();
  public MaterialSourceMember[] pcMembers=Array.Empty<MaterialSourceMember>();
 }
 // rMaterial::MATERIAL_INFO (PS4 DIE 0x1e02ceb). PC v34 removes the
 // initial padding word and uses 32-bit pointers. These fields describe
 // authored material state, not the runtime renderer's active pass.
 [Serializable] public sealed class MaterialDrawFields {
  public int offset,flagsWord,drawWord,stateCount,reserved1,id,stencilRef,alphaTestRef,polygonOffset,alphaTestFunc,drawPass,layerId;
  public bool fog,tangent,halfLambert,alphaTest,deferredLighting;
  public string drawPassName,alphaTestFuncName;
  static readonly string[] passNames={"PASS_SUBSCENE","PASS_BEGIN","PASS_BACKFACE_ZPASS","PASS_ZPREPASS","PASS_GBUFFER","PASS_GBUFFER_OVERLAP","PASS_LIGHT_MASK","PASS_LIGHTING","PASS_GBUFFER_TRANS","PASS_LIGHTING_TRANS","PASS_AMBIENT_MASK","PASS_TANGENT","PASS_SOLID","PASS_ALPHA_MASK","PASS_FILL","PASS_OVERLAP","PASS_WATER","PASS_TRANSPARENT","PASS_ZPOSTPASS","PASS_EFFECT","PASS_PREFILTER","PASS_DISTORTION","PASS_FILTER","PASS_SCREEN","PASS_END"};
  static readonly string[] compareNames={"CMP_NEVER","CMP_LESS","CMP_EQUAL","CMP_LESS_EQUAL","CMP_GREATER","CMP_NOT_EQUAL","CMP_GREATER_EQUAL","CMP_ALWAYS"};
  internal static MaterialDrawFields Decode(int offset,int a,int b){
   uint f=unchecked((uint)a),d=unchecked((uint)b);int pass=(int)(d>>24&31),cmp=(int)(d>>21&7);
   return new MaterialDrawFields{offset=offset,flagsWord=a,drawWord=b,stateCount=(int)(f&4095),reserved1=(int)(f>>12&1),id=(int)(f>>13&65535),fog=(f&0x20000000)!=0,tangent=(f&0x40000000)!=0,halfLambert=(f&0x80000000)!=0,stencilRef=(int)(d&255),alphaTestRef=(int)(d>>8&255),polygonOffset=(int)(d>>16&15),alphaTest=(d&0x100000)!=0,alphaTestFunc=cmp,alphaTestFuncName=compareNames[cmp],drawPass=pass,drawPassName=pass<passNames.Length?passNames[pass]:null,layerId=(int)(d>>29&3),deferredLighting=(d&0x80000000)!=0};
  }
 }
 [Serializable] public sealed class MaterialSourceRecord {
  public int index,offset,hashWord; public int[] headerWords;
  public int commandOffset=-1,declaredCommandCount,payloadOffset=-1,payloadLength;
  public string status;
  public MaterialDrawFields drawFields;
  public MaterialShaderSelectionGraph shaderSelectionGraph;
  public int duplicateDestinationCount;
  public int animationSizeWord,animationOffsetWord;
  public MaterialSourceCommand[] commands=Array.Empty<MaterialSourceCommand>();
  public MaterialSourceSpan[] candidateConstants=Array.Empty<MaterialSourceSpan>();
 }
 // Original source framing only. Command kind 1 offsets and size word +8 are
 // corpus-corroborated candidates, not a shader reflection schema.
 [Serializable] public sealed class MaterialSourceGraph {
  static readonly string[] KindNames={"FUNCTION","CBUFFER","SAMPLER","TEXTURE","PROCEDURAL"};
  internal static void AnnotateCommand(MaterialSourceCommand c,MaterialSourceTexture[] textures){
   c.groupCandidate=(int)(unchecked((uint)c.tagWord)>>4&65535);c.kindNameCandidate=c.kind>=0&&c.kind<KindNames.Length?KindNames[c.kind]:null;
   c.objectHandleSlotAgrees=(unchecked((uint)c.thirdWord)&4095u)==(uint)c.slot;
   c.stateCrcAvailable=false;c.textureBindingCandidate=null;
   if(c.kind==3){uint index=unchecked((uint)c.valueWord);
    c.textureBindingCandidate=index==0?"Shader default (native candidate)":index>(uint)textures.Length?"Unresolved table index":textures[(int)index-1].resourceKindCandidate;
   }
  }
  internal static void AnnotateBoundCommand(MaterialSourceCommand c){
   c.stateCrcAvailable=false;
   if(c.kind==0&&c.pcShaderObjectName!=null&&c.pcFunctionSelectionName!=null){c.stateCrcAvailable=true;c.stateCrcCandidate=unchecked((int)ShaderBindingEvidence.FunctionCrc(unchecked((uint)c.thirdWord),unchecked((uint)c.valueWord)));}
  }
  public int version,sourceLength,textureCount,materialCount,textureOffset=-1,materialOffset=-1;
  public int[] headerWords;
  public string textureStatus,materialStatus,shaderPackageSha256;
  public MaterialSourceTexture[] textures=Array.Empty<MaterialSourceTexture>();
  public MaterialSourceRecord[] records=Array.Empty<MaterialSourceRecord>();
  static int[] Words(Bin b,int p,int n){var a=new int[n];for(int i=0;i<n;i++)a[i]=unchecked((int)b.U32(p+4*i));return a;}
  static float[] Floats(int[] words){var a=new float[words.Length];for(int i=0;i<a.Length;i++){a[i]=BitConverter.Int32BitsToSingle(words[i]);if(float.IsNaN(a[i])||float.IsInfinity(a[i]))return null;}return a;}
  // Exact PC command handle and kind, corroborated by PS4 DW_TAG_variable
  // DW_AT_const_value. The low 12 handle bits must agree with the tag slot.
  // Names identify shader objects, not the selected function or buffer members.
  internal static void IdentifyShaderObject(MaterialSourceCommand c){
   uint handle=unchecked((uint)c.thirdWord);
   if((handle&0xfffu)!=(uint)c.slot)return;
   switch(handle){
    case 0x1a1c755au: if(c.kind==0){c.shaderObjectName="FBRDF";c.shaderObjectDwarfOffset=0x25e719a1;} break;
    case 0x2399055cu: if(c.kind==0){c.shaderObjectName="FLighting";c.shaderObjectDwarfOffset=0x25e71893;} break;
    case 0x171dd565u: if(c.kind==0){c.shaderObjectName="FTransparency";c.shaderObjectDwarfOffset=0x24d9d801;} break;
    case 0x1c76e570u: if(c.kind==0){c.shaderObjectName="FAlbedo";c.shaderObjectDwarfOffset=0x25e71871;} break;
    case 0x7b9ec57au: if(c.kind==0){c.shaderObjectName="FOcclusion";c.shaderObjectDwarfOffset=0x25e71860;} break;
    case 0x05cb5580u: if(c.kind==0){c.shaderObjectName="FUVDetailNormalMap";c.shaderObjectDwarfOffset=0xfde12d3;} break;
    case 0xffbd0582u: if(c.kind==0){c.shaderObjectName="FBump";c.shaderObjectDwarfOffset=0x277ab75d;} break;
    case 0xfdb6f599u: if(c.kind==0){c.shaderObjectName="FDiffuse";c.shaderObjectDwarfOffset=0x25e718b5;} break;
    case 0xac3575bau: if(c.kind==0){c.shaderObjectName="FReflect";c.shaderObjectDwarfOffset=0xfde1305;} break;
    case 0x50eba5c1u: if(c.kind==0){c.shaderObjectName="FSpecular";c.shaderObjectDwarfOffset=0x25e718c6;} break;
    case 0x9d7bb5c7u: if(c.kind==0){c.shaderObjectName="FShininess";c.shaderObjectDwarfOffset=0x25e71882;} break;
    case 0x870175cbu: if(c.kind==0){c.shaderObjectName="FEmission";c.shaderObjectDwarfOffset=0x25e718d7;} break;
    case 0x782055d1u: if(c.kind==0){c.shaderObjectName="FUVTransformPrimary";c.shaderObjectDwarfOffset=0x25e5c42f;} break;
    case 0xd779a5d2u: if(c.kind==0){c.shaderObjectName="FUVTransformSecondary";c.shaderObjectDwarfOffset=0x25e5c440;} break;
    case 0xd403c5d3u: if(c.kind==0){c.shaderObjectName="FUVTransformUnique";c.shaderObjectDwarfOffset=0x25e5c451;} break;
    case 0x65f675d4u: if(c.kind==0){c.shaderObjectName="FUVTransformExtend";c.shaderObjectDwarfOffset=0x25e5c462;} break;
    case 0x89da25d5u: if(c.kind==0){c.shaderObjectName="FDistortion";c.shaderObjectDwarfOffset=0x25e718e8;} break;
    case 0x5e6c5642u: if(c.kind==0){c.shaderObjectName="FVertexDisplacement";c.shaderObjectDwarfOffset=0x246f53bf;} break;
    case 0x37f0ead0u: if(c.kind==0){c.shaderObjectName="FIntegratedOutlineColor";c.shaderObjectDwarfOffset=0x1dfde1d;} break;
    case 0x01763ad3u: if(c.kind==0){c.shaderObjectName="FAppOutline";c.shaderObjectDwarfOffset=0x1dfde0c;} break;
    case 0x13f1faf9u: if(c.kind==0){c.shaderObjectName="FDDMaterialAlbedo";c.shaderObjectDwarfOffset=0x1dfdcb9;} break;
    case 0xc491cafcu: if(c.kind==0){c.shaderObjectName="FDDMaterialBump";c.shaderObjectDwarfOffset=0x1dfdcdd;} break;
    case 0x77e03affu: if(c.kind==0){c.shaderObjectName="FDDMaterialSpecular";c.shaderObjectDwarfOffset=0x1dfdd01;} break;
    case 0xc6df3b02u: if(c.kind==0){c.shaderObjectName="FDDMaterialFinalCombiner";c.shaderObjectDwarfOffset=0x1dfdd25;} break;
    case 0x7b2c216eu: if(c.kind==1){c.shaderObjectName="CBLocal";c.shaderObjectDwarfOffset=0x25e2d23c;} break;
    case 0x6c80120eu: if(c.kind==1){c.shaderObjectName="CBMaterial";c.shaderObjectDwarfOffset=0x277ab671;} break;
    case 0x6d828326u: if(c.kind==1){c.shaderObjectName="CBBurnCommon";c.shaderObjectDwarfOffset=0xb65918b;} break;
    case 0x7275e328u: if(c.kind==1){c.shaderObjectName="CBAppClipPlane";c.shaderObjectDwarfOffset=0xfde1436;} break;
    case 0x050d232du: if(c.kind==1){c.shaderObjectName="CBOutlineEx";c.shaderObjectDwarfOffset=0x1dfde2f;} break;
    case 0x8347a334u: if(c.kind==1){c.shaderObjectName="CBWaterColor";c.shaderObjectDwarfOffset=0x1dfdecf;} break;
    case 0xcc68b335u: if(c.kind==1){c.shaderObjectName="CBDDMaterialParam";c.shaderObjectDwarfOffset=0x1dfdd37;} break;
    case 0xcaa79220u: if(c.kind==2){c.shaderObjectName="SSAlbedoMap";c.shaderObjectDwarfOffset=0x24aefd46;} break;
    case 0x25c76223u: if(c.kind==2){c.shaderObjectName="SSNormalMap";c.shaderObjectDwarfOffset=0x26caeeb1;} break;
    case 0xbbf6322cu: if(c.kind==2){c.shaderObjectName="SSEnvMap";c.shaderObjectDwarfOffset=0x26caeec2;} break;
    case 0x8043e233u: if(c.kind==2){c.shaderObjectName="SSSpecularMap";c.shaderObjectDwarfOffset=0x26caeea0;} break;
    case 0xcd06f36du: if(c.kind==3){c.shaderObjectName="tAlbedoMap";c.shaderObjectDwarfOffset=0xb6591c0;} break;
    case 0xff5be36eu: if(c.kind==3){c.shaderObjectName="tAlbedoBlendMap";c.shaderObjectDwarfOffset=0xb659208;} break;
    case 0x22660370u: if(c.kind==3){c.shaderObjectName="tNormalMap";c.shaderObjectDwarfOffset=0x24831e9b;} break;
    case 0x75a53372u: if(c.kind==3){c.shaderObjectName="tDetailNormalMap";c.shaderObjectDwarfOffset=0x249303d3;} break;
    case 0x64c4337du: if(c.kind==3){c.shaderObjectName="tEnvMap";c.shaderObjectDwarfOffset=0xfde1316;} break;
   }
  }
  internal static void IdentifyFunctionSelection(MaterialSourceCommand c){
   c.functionSelectionSlot=-1;c.functionSelectionHash20=-1;c.functionSelectionDwarfOffset=-1;
   c.functionSelectionName=null;c.functionSelectionMatchesObject=false;
   uint handle=unchecked((uint)c.thirdWord),selection=unchecked((uint)c.valueWord);
   if(c.kind!=0||(handle&0xfffu)!=(uint)c.slot)return;
   c.functionSelectionSlot=(int)(selection&0xfffu);c.functionSelectionHash20=(int)(selection>>12);
   c.functionSelectionMatchesObject=selection==handle;
   if(c.functionSelectionMatchesObject){c.functionSelectionName=c.shaderObjectName;c.functionSelectionDwarfOffset=c.shaderObjectDwarfOffset;}
   else if(handle==0xfdb6f599u&&selection==0xfe58e59au){c.functionSelectionName="FDiffuseConstant";c.functionSelectionDwarfOffset=0xd496f61;}
  }
  // PS4 code explicitly fetches CBLocal then indexes float words using bits 12..21.
  // Vector setter uses bits 10..11 + 1 components. PC spans have consistent sizes;
  // names are cross-build candidates, not proven PC runtime shader reflection.
  internal static void IdentifyMembers(MaterialSourceRecord record){
   for(int i=0;i<record.candidateConstants.Length;i++){
    var span=record.candidateConstants[i];span.members=Array.Empty<MaterialSourceMember>();
    var refs=record.commands.Where(c=>c.constantSpanIndex==i).ToArray();
    if(refs.Length==0||refs.Any(c=>c.kind!=1||c.thirdWord!=refs[0].thirdWord||c.shaderObjectName!=refs[0].shaderObjectName))continue;
    var members=new List<MaterialSourceMember>();
    void Add(string name,uint handle,int relative,int count,int die,string evidence){
     if(relative<0||relative%4!=0||relative+4L*count>span.length||span.words==null||relative/4+count>span.words.Length)return;
     var words=new int[count];Array.Copy(span.words,relative/4,words,0,count);
     members.Add(new MaterialSourceMember{name=name,memberHandle=unchecked((int)handle),offset=span.offset+relative,relativeOffset=relative,componentCount=count,dwarfOffset=die,words=words,finiteFloats=Floats(words),evidence=evidence});
    }
    void Local(string name,uint handle,int die){Add(name,handle,(int)((handle>>12)&1023)*4,(int)((handle>>10)&3)+1,die,"PS4 CBLocal accessor and named DWARF handle; PC layout candidate");}
    if(unchecked((uint)refs[0].thirdWord)==0x7b2c216eu&&refs[0].shaderObjectName=="CBLocal"&&span.length==352){
     Local("fAlbedoColor",0x5b801801u,0x1dfdebd);
     Local("fAlbedoBlendColor",0x5b804c01u,0x1dfdeab);
     Local("fDetailNormalPower",0x5b808001u,0x1dfdf16);
     Local("fSpecularColor",0x5b828801u,0x1dfde99);
     Local("fShininess",0x5b82b001u,0x1dfdf28);
     Local("fEmissionColor",0x5b82c801u,0x1dfddfa);
    }else if(unchecked((uint)refs[0].thirdWord)==0x6c80120eu&&refs[0].shaderObjectName=="CBMaterial"&&span.length==128){
     Add("BaseColor (accessor)",0,0,4,-1,"PS4 base-colour getter/setter accesses first four CBMaterial floats; RGB overlaps fDiffuseColor; alpha name unresolved");
     Add("fDiffuseColor",0x83800801u,0,3,0x1dfde87,"PS4 CBMaterial RGB read and handle-indexed write at 0x88120–0x883d5; aliases base-colour RGB; PC layout candidate");
     Add("fReflectiveColor",0x83804801u,16,3,0x1dfddd6,"PS4 CBMaterial RGB read and handle-indexed write at 0x88208–0x883d5; PC layout candidate");
    }
    span.members=members.ToArray();
   }
  }
  internal void BindShaderPackage(ShaderPackageSourceGraph package,string sha256){
   shaderPackageSha256=null;
   bool matched=package?.headerWords!=null&&package.headerWords.Length>=3&&headerWords!=null&&headerWords.Length>=5&&headerWords[4]==package.headerWords[2]&&package.records.Length>0;
   if(!matched){
    foreach(var r in records){foreach(var c in r.commands){c.pcShaderObjectName=null;c.pcFunctionSelectionName=null;c.pcShaderObjectRecordOffset=-1;c.pcFunctionSelectionRecordOffset=-1;c.stateCrcAvailable=false;}foreach(var span in r.candidateConstants)span.pcMembers=Array.Empty<MaterialSourceMember>();r.shaderSelectionGraph=null;}
    return;
   }
   shaderPackageSha256=sha256;int[] types={2,0,3,1};foreach(var r in records){foreach(var c in r.commands){c.pcShaderObjectName=null;c.pcFunctionSelectionName=null;c.pcShaderObjectRecordOffset=-1;c.pcFunctionSelectionRecordOffset=-1;c.stateCrcAvailable=false;if(c.kind<0||c.kind>=types.Length||(unchecked((uint)c.thirdWord)&4095)!=(uint)c.slot)continue;var obj=package.Resolve(c.thirdWord,types[c.kind]);if(obj==null)continue;c.pcShaderObjectName=obj.name;c.pcShaderObjectRecordOffset=obj.offset;if(c.kind==0){var sel=package.Resolve(c.valueWord,2);if(sel!=null){c.pcFunctionSelectionName=sel.name;c.pcFunctionSelectionRecordOffset=sel.offset;}}AnnotateBoundCommand(c);}
    for(int i=0;i<r.candidateConstants.Length;i++){var span=r.candidateConstants[i];span.pcMembers=Array.Empty<MaterialSourceMember>();var refs=r.commands.Where(c=>c.constantSpanIndex==i).ToArray();if(refs.Length==0||refs.Any(c=>c.kind!=1||c.thirdWord!=refs[0].thirdWord||c.pcShaderObjectName==null))continue;var obj=package.Resolve(refs[0].thirdWord,0);if(obj==null||obj.members.Length==0||span.words==null||span.words.Length!=obj.constantWordCount||span.length!=4*obj.constantWordCount)continue;var members=new List<MaterialSourceMember>();foreach(var m in obj.members){int count=m.shapeCandidate?m.wordCount:m.boundedWordCount;if(count<=0||m.wordOffset<0||count>span.words.Length-m.wordOffset)continue;var words=new int[count];Array.Copy(span.words,m.wordOffset,words,0,words.Length);members.Add(new MaterialSourceMember{name=m.name,offset=span.offset+4*m.wordOffset,relativeOffset=4*m.wordOffset,componentCount=count,words=words,finiteFloats=m.shapeCandidate&&(m.typeWord&15)==1?Floats(words):null,evidence="PC MFX descriptor at 0x"+m.descriptorOffset.ToString("x")+"; original type 0x"+unchecked((uint)m.typeWord).ToString("x8")+(m.shapeCandidate?"; member shape candidate":"; opaque bounded member window")});}span.pcMembers=members.ToArray();}
    r.shaderSelectionGraph=MaterialShaderSelectionGraph.Build(r,package);
   }
  }
  internal static MaterialSourceGraph Build(byte[] bytes){
   var b=new Bin(bytes);var g=new MaterialSourceGraph{sourceLength=bytes.Length};
   try{b.Magic("MRL");b.Range(0,28);g.version=b.I(4);g.headerWords=Words(b,0,7);if(g.version!=34)return g;g.materialCount=b.I(8);g.textureCount=b.I(12);}
   catch(Exception e) when(e is InvalidDataException||e is OverflowException){return g;}
   try{int p=b.I(20);b.Range(p,76L*g.textureCount);Bin.Require(g.textureCount==0||p>=28,"Texture table overlaps header");g.textureOffset=p;var a=new MaterialSourceTexture[g.textureCount];for(int i=0;i<a.Length;i++){int q=p+76*i;a[i]=new MaterialSourceTexture{index=i,offset=q,headerWords=Words(b,q,3),path=b.U32(q)==0?null:b.Text(q+12,64),lutCandidate=b.U32(q)==0?MaterialLutCandidate.Read(b,q+12):null,dtiWord=unchecked((int)b.U32(q)),resourceKindCandidate=b.U32(q)==0?"Generated LUT (native candidate)":"External resource (native candidate)"};}g.textures=a;g.textureStatus="Framed";}
   catch(Exception e) when(e is InvalidDataException||e is OverflowException){g.textureStatus=e.Message;}
   try{int p=b.I(24);b.Range(p,60L*g.materialCount);Bin.Require(g.materialCount==0||p>=28,"Material table overlaps header");g.materialOffset=p;var a=new MaterialSourceRecord[g.materialCount];g.records=a;long budget=bytes.Length;var commandStarts=new SortedSet<uint>();for(int k=0;k<a.Length;k++)commandStarts.Add(b.U32(p+60*k+52));var startsSorted=commandStarts.ToArray();
    for(int i=0;i<a.Length;i++){
     int q=p+60*i;var r=new MaterialSourceRecord{index=i,offset=q,headerWords=Words(b,q,15),hashWord=unchecked((int)b.U32(q+4)),declaredCommandCount=(int)(b.U32(q+24)&4095),status="Descriptor retained"};r.drawFields=MaterialDrawFields.Decode(q+24,r.headerWords[6],r.headerWords[7]);r.animationSizeWord=r.headerWords[12];r.animationOffsetWord=r.headerWords[14];a[i]=r;
     try{int o=b.I(q+52),n=r.declaredCommandCount;long commandBytes=12L*n;b.Range(o,commandBytes);Bin.Require(n==0||o>=p+60L*a.Length,"Command window overlaps material table");Bin.Require(commandBytes<=budget,"Command expansion budget exceeded");budget-=commandBytes;r.commandOffset=o;
      r.commands=new MaterialSourceCommand[n];for(int j=0;j<n;j++){int at=o+12*j;uint tag=b.U32(at),v=b.U32(at+4);var c=new MaterialSourceCommand{index=j,offset=at,kind=(int)(tag&15),slot=(int)(tag>>20),tagWord=unchecked((int)tag),valueWord=unchecked((int)v),thirdWord=unchecked((int)b.U32(at+8))};IdentifyShaderObject(c);IdentifyFunctionSelection(c);if(c.kind==3&&v>0&&v<=g.textures.Length)c.textureIndex=(int)v-1;AnnotateCommand(c,g.textures);r.commands[j]=c;}
      foreach(var group in r.commands.GroupBy(c=>c.slot))if(group.Count()>1){r.duplicateDestinationCount++;foreach(var c in group)c.duplicateDestinationCandidate=true;}
      r.status="Commands framed";
      // The descriptor's +8 size includes the command table and candidate constants.
      // Never extend into another descriptor's data or infer a shader field from a float.
      int size=b.I(q+8);b.Range(o,size);Bin.Require(size>=commandBytes,"Candidate payload shorter than commands");
      int end=o+size;int next=bytes.Length;int pos=Array.BinarySearch(startsSorted,(uint)o);if(pos>=0&&pos+1<startsSorted.Length&&startsSorted[pos+1]<(uint)next)next=(int)startsSorted[pos+1];Bin.Require(end<=next,"Candidate payload overlaps next command start");
      r.payloadOffset=o+(int)commandBytes;r.payloadLength=size-(int)commandBytes;
      var starts=new SortedSet<int>();foreach(var c in r.commands)if(c.kind==1&&c.valueWord>=commandBytes&&c.valueWord<size&&(c.valueWord&15)==0)starts.Add(c.valueWord);
      var offsets=starts.ToArray();var spans=new List<MaterialSourceSpan>();var lookup=new Dictionary<int,int>();
      for(int k=0;k<offsets.Length;k++){int start=offsets[k],stop=k+1<offsets.Length?offsets[k+1]:size;int len=stop-start;if(len>budget||len%4!=0)continue;budget-=len;var words=Words(b,o+start,len/4);lookup.Add(start,spans.Count);spans.Add(new MaterialSourceSpan{offset=o+start,length=len,words=words,finiteFloatWords=Floats(words)});}
      r.candidateConstants=spans.ToArray();foreach(var c in r.commands)if(c.kind==1&&lookup.TryGetValue(c.valueWord,out int idx))c.constantSpanIndex=idx;
      foreach(var group in r.commands.Where(c=>c.constantSpanIndex>=0&&c.shaderObjectName!=null).GroupBy(c=>c.constantSpanIndex))
       r.candidateConstants[group.Key].shaderObjectNames=group.Select(c=>c.shaderObjectName).Distinct().ToArray();
      IdentifyMembers(r);
      r.status="Commands framed; candidate payload bounded";
     }catch(Exception e) when(e is InvalidDataException||e is OverflowException){r.status=e.Message;}
    }g.materialStatus="Framed descriptors; individual payloads may be unresolved";
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException){g.materialStatus=e.Message;}
   return g;
  }
 }
}
