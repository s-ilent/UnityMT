using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
namespace UnityMT {
 [Serializable] public sealed class ShaderPackageMember {
  public string name; public int descriptorOffset,nameOffset,wordOffset,wordCount,typeWord,layoutWord,boundedWordCount; public bool shapeCandidate; public int[] descriptorWords;
 }
 [Serializable] public sealed class ShaderInputElement {
  public string name; public int descriptorOffset,nameOffset,packedWord,byteOffsetCandidate,formatWord,semanticIndexCandidate;
  public bool alternateStreamCandidate;
  // PS4 nDraw::InputLayout::read and getFormatSize/getElementCount, checked against PC MFX.
  public int storageFormatCode,storedElementCount,destinationStart,storageElementBytes,decodedComponentsPerElement;
  public bool storageWindowValid;
  public string storageFormatName;
  internal static readonly int[] StorageSizes={0,4,2,2,2,2,2,1,1,1,1,4,4,1,4};
  internal static readonly int[] OutputCounts={0,1,1,1,1,1,1,1,1,1,1,3,3,1,4};
  static readonly string[] StorageNames={null,"F32","F16","S16","U16","S16N","U16N","S8","U8","S8N","U8N","SCMP3N","format 12 (unsigned packed 10:10:10)","U8NL","COLOR4N"};
  internal void DecodeStorage(int stride){storageWindowValid=false;storageElementBytes=decodedComponentsPerElement=0;storageFormatName=null;uint w=unchecked((uint)packedWord);storageFormatCode=(int)(w>>6&31);storedElementCount=(int)(w>>11&127);destinationStart=(int)(w>>18&15);
   if(storageFormatCode<=0||storageFormatCode>=StorageSizes.Length)return;
   storageElementBytes=StorageSizes[storageFormatCode];decodedComponentsPerElement=OutputCounts[storageFormatCode];storageFormatName=StorageNames[storageFormatCode];
   storageWindowValid=storedElementCount>0&&byteOffsetCandidate>=0&&storedElementCount*storageElementBytes<=stride-byteOffsetCandidate;
  }
  // Cross-record correspondence, not a replacement for the packed descriptor.
  public int structureSlot,structureMemberIndex=-1,structureMemberOffset=-1,formatAnnotationOffset=-1,weightStart=-1;
  public string originalMemberName,originalFormat,originalSemantic;
  public int originalClassType=-1,originalDataType=-1,originalColumns=-1,originalRows=-1,originalElements=-1;
 }
 // Named PC views using PS4 descriptor bit ranges; unknown codes and padding retained.
 [Serializable] public sealed class ShaderStateField {
  public string name,enumName,valueKind; public int byteOffset,bitShift,bitWidth,rawBits;
  // A separate PS4 backend translation, never an original PC enum identity.
  public int ps4TranslationCode=-1; public string ps4Translation;
  public string ValueText()=>(enumName??(valueKind=="float32"?BitConverter.ToSingle(BitConverter.GetBytes(rawBits),0).ToString("R",System.Globalization.CultureInfo.InvariantCulture):valueKind=="int32"?rawBits.ToString():unchecked((uint)rawBits).ToString()))+(ps4Translation==null?"":"; PS4 backend: "+ps4Translation);
 }
 // Original packed state payload, with compatibility candidate fields and named views.
 [Serializable] public sealed class ShaderRenderState {
  public int payloadOffset; public int[] words;
  public ShaderStateField[] fields=Array.Empty<ShaderStateField>();
  public int blendEnableBitCandidate=-1,alphaToCoverageBitCandidate=-1,sourceFactorCodeCandidate=-1,destinationFactorCodeCandidate=-1,blendOperationCodeCandidate=-1;
  public int[] colourWriteMaskCandidates=Array.Empty<int>();
  public int depthEnableBitCandidate=-1,depthWriteBitCandidate=-1,rasterDepthBiasCandidate;
  public int samplerBaseOffset=-1,samplerExtraOffset=-1,samplerExtraLength;
 }
 [Serializable] public sealed class ShaderNamedDescriptor {
  public string name; public int offset,nameOffset; public int[] words;
  // Declared VARIABLE shape, not inferred expression result type.
  public int declaredClass=-1,declaredData=-1,declaredColumns=-1,declaredRows=-1,declaredElements=-1,declaredStructureSlot;
  public int declaredSizeCode=-1,declaredAttributeBits=-1;
  public string declaredTypeStatus;
 }
 [Serializable] public sealed class ShaderStructureAnnotation {
  public ShaderNamedDescriptor descriptor; public int valueOffset,rawValue; public string stringValue;
 }
 [Serializable] public sealed class ShaderStructureMember {
  public ShaderNamedDescriptor descriptor; public string semanticName;
  public int classType,sizeCode,attributeBits,dataType=-1,columnCount=-1,rowCount=-1,elementCount=-1,structureSlot;
  public ShaderStructureAnnotation[] annotations=Array.Empty<ShaderStructureAnnotation>();
 }
 [Serializable] public sealed class ShaderStructureRecord {
  public int packedHeader,sizeCode,referenceCount,memberOffset;
  public ShaderStructureMember[] members;
 }
 [Serializable] public sealed class ShaderFunctionReference {
  public int targetSlot,objectTableOffset=-1,dependencyTableOffset=-1;
  public int[] callTokenIndices=Array.Empty<int>(); // one-based indices into original AST
 }
 [Serializable] public sealed class ShaderFunctionAnnotation {
  public ShaderNamedDescriptor descriptor;
  public int valueOffset,rawWord,stringOffset=-1,targetSlot,referenceCrcCandidate;
  public byte[] stringBytes=Array.Empty<byte>();
  public string stringValue,stringEncoding,relation,status;
  public bool referenceCrcAvailable;
 }
 [Serializable] public sealed class ShaderFunctionRecord {
  public int[] directoryWords,sectionOffsets;
  public ShaderAstSourceGraph ast; public string astStatus;
  public ShaderNamedDescriptor firstDescriptor;
  public ShaderFunctionAnnotation[] annotations=Array.Empty<ShaderFunctionAnnotation>();
  public string annotationStatus;
  public ShaderFunctionReference[] references=Array.Empty<ShaderFunctionReference>();
  public ShaderNamedDescriptor[] descriptors=Array.Empty<ShaderNamedDescriptor>();
 }
 [Serializable] public sealed class ShaderTechniquePass {
  public string name; public int offset,nameOffset; public int[] words;
  // PS4 PASS DIE 0x22d03: original stage order; zero means absent.
  public static string StageName(int i)=>i==0?"vs_handle":i==1?"ps_handle":i==2?"gs_handle":i==3?"hs_handle":i==4?"ds_handle":i==5?"cs_handle":"Unknown";
  public string[] functionNames;
  // Packed PASS.states: blend/rasterizer/depthstencil record indices.
  // Zero is unspecified; do not infer inheritance or runtime precedence.
  public int[] stateSlots=Array.Empty<int>();
  public int[] resolvedStateSlots=Array.Empty<int>();
  public string[] stateNames=Array.Empty<string>();
  public static string StateName(int i)=>i==0?"blend":i==1?"rasterizer":"depthstencil";
 }
 [Serializable] public sealed class ShaderTechniqueRecord {
  public int packedCount; public ShaderTechniquePass[] passes;
  public ShaderNamedDescriptor[] extraDescriptors=Array.Empty<ShaderNamedDescriptor>();
 }
 // Texture declarations are not TEX image payloads. Null/default words are
 // original shader-object data, not a request to generate a fallback texture.
 [Serializable] public sealed class ShaderTextureAnnotation {
  public ShaderNamedDescriptor descriptor;
  public int valueOffset,stringOffset=-1;
  public int[] valueWords=Array.Empty<int>();
  public byte[] stringBytes=Array.Empty<byte>();
  public string stringValue,stringEncoding;
 }
 [Serializable] public sealed class ShaderTextureRecord {
  public int packedType,typeCode,annotationCount,annotationOffset;
  public string typeName;
  public int[] defaultWords;
  public ShaderTextureAnnotation[] annotations;
 }
 [Serializable] public sealed class ShaderPackageRecord {
  public string name; public int slot,offset,length,nameOffset,handleWord,typeCode; public int[] headerWords;
  public int inputStride; public string inputStructureStatus; public ShaderInputElement[] inputElements=Array.Empty<ShaderInputElement>();
  public ShaderRenderState renderState;
  public ShaderTextureRecord texture;
  public ShaderFunctionRecord function; public ShaderTechniqueRecord technique; public ShaderStructureRecord structure;
  public int constantWordCount,defaultValueOffset=-1;
  public ShaderPackageMember[] members=Array.Empty<ShaderPackageMember>();
 }
 [Serializable] public sealed class ShaderPackageSourceGraph {
  public int[] headerWords; public int stringOffset; public string status;
  public ShaderPackageRecord[] records=Array.Empty<ShaderPackageRecord>();
  static int[] Words(Bin b,int p,int n){var a=new int[n];for(int i=0;i<n;i++)a[i]=unchecked((int)b.U32(p+4*i));return a;}
  static string Name(Bin b,int start,int rel){int p=checked(start+rel);Bin.Require(rel>0&&p<b.Data.Length,"MFX name offset");int end=p;while(end<b.Data.Length&&end-p<=4096&&b.Data[end]!=0)end++;Bin.Require(end>p&&end<b.Data.Length&&b.Data[end]==0,"MFX unterminated name");return new UTF8Encoding(false,true).GetString(b.Data,p,end-p);}
  internal static ShaderPackageSourceGraph Build(byte[] bytes){var g=new ShaderPackageSourceGraph();var b=new Bin(bytes);try{
   b.Range(0,24);Bin.Require(b.U32(0)==0x0058464d,"Unexpected MFX magic");g.headerWords=Words(b,0,6);Bin.Require(b.U32(4)==0x00214035,"Unsupported MFX revision word");int n=b.I(12)-1;int st=b.I(16);Bin.Require(n>0&&n<=4095&&st>=24+4*n&&st<bytes.Length,"MFX table bounds");b.Range(24,4L*n);g.stringOffset=st;Bin.Require(b.B(st)==0&&b.I(24)==24+4*n,"MFX table boundary");var rs=new ShaderPackageRecord[n];var names=new HashSet<string>(StringComparer.Ordinal);
   for(int i=0;i<n;i++){int p=b.I(24+4*i),end=i+1<n?b.I(28+4*i):st;Bin.Require(p>=24+4*n&&end<=st&&end-p>=24&&(p&3)==0&&(end&3)==0,"MFX record span");int slot=i+1;Bin.Require(b.U32(p+12)>>16==(uint)slot,"MFX record slot mismatch");int no=b.I(p);string name=Name(b,st,no);Bin.Require(names.Add(name),"MFX duplicate record name");var r=new ShaderPackageRecord{name=name,slot=slot,offset=p,length=end-p,nameOffset=st+no,handleWord=unchecked((int)((Bin.NameHash(name)&0xfffffu)<<12|(uint)slot)),typeCode=(int)(b.U32(p+8)&255),headerWords=Words(b,p,6)};rs[i]=r;
    // The original PC constant-buffer records share this framing.
    if(r.typeCode==0) ReadMembers(b,st,r);
    if(r.typeCode==1) ReadTexture(b,st,r);
    if(r.typeCode==2){ReadFunction(b,st,r);if(r.function!=null){try{r.function.ast=ShaderAstSourceGraph.Read(b,r,n);r.function.astStatus="Framed original statements and expression tokens";}catch(Exception e) when(e is InvalidDataException||e is OverflowException){r.function.astStatus=e.Message;}}}
    if(r.typeCode==137) ReadInputLayout(b,st,r);
    if((r.typeCode>=3&&r.typeCode<=6)||r.typeCode==10) ReadState(b,r);
   }g.records=rs;foreach(var r in rs)if(r.typeCode==7)g.ReadTechnique(b,st,r);else if(r.typeCode==8)g.ReadStructure(b,st,r);g.BindInputStructures();g.BindFunctionTypes();g.BindTokenDeclarations();g.BindFunctionReferences();g.BindFunctionAnnotations();g.status="Framed named records; unresolved record payloads retained";
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){g.status=e.Message;}return g;}
  // Same VARIABLE declaration union as the original structure members. A malformed
  // type target remains a raw descriptor; it does not invalidate the function body.
  void BindFunctionTypes(){foreach(var r in records){if(r.function==null)continue;
   BindDeclaredType(r.function.firstDescriptor);foreach(var d in r.function.descriptors)BindDeclaredType(d);
  }}
  void BindDeclaredType(ShaderNamedDescriptor d){uint w=unchecked((uint)d.words[1]),v=unchecked((uint)d.words[2]);
   d.declaredClass=(int)(w>>19&7);d.declaredSizeCode=(int)(w>>22);d.declaredAttributeBits=(int)(w&0x7ffff);
   if(d.declaredClass>=2&&d.declaredClass<=4){int dt=(int)(v&15),col=(int)(v>>4&15),row=(int)(v>>8&15),count=(int)(v>>20);
    if(dt>=1&&dt<=8&&col>=1&&col<=4&&row>=1&&row<=4&&count>0){d.declaredData=dt;d.declaredColumns=col;d.declaredRows=row;d.declaredElements=count;d.declaredTypeStatus="Original numeric declaration";return;}
   }else if(d.declaredClass==5){int slot=(int)(v&4095);if(slot>0&&slot<=records.Length&&records[slot-1].typeCode==8){d.declaredStructureSlot=slot;d.declaredTypeStatus="Original structure declaration";return;}}
   d.declaredTypeStatus="Unresolved declaration union; original words retained";
  }
  // Source declarations are independent of the expression's eventual inferred type.
  // In particular array declarations retain their full element count, not an indexed result.
  void BindTokenDeclarations(){foreach(var r in records){var f=r.function;if(f==null||f.ast==null)continue;
   for(int i=0;i<f.ast.tokens.Length;i++){var t=f.ast.tokens[i];int[] words=null;int offset=0,kind=0;
    if(t.typeCode==1&&t.localIndex>=0&&t.localIndex<f.descriptors.Length){var d=f.descriptors[t.localIndex];words=d.words;offset=d.offset;kind=1;}
    else if(t.recordSlot>0&&t.recordSlot<=records.Length){var target=records[t.recordSlot-1];
     if(t.typeCode==1&&target.typeCode==0&&t.memberIndex>=0&&t.memberIndex<target.members.Length){var m=target.members[t.memberIndex];words=m.descriptorWords;offset=m.descriptorOffset;kind=2;}
     else if(t.typeCode==11&&target.structure!=null&&t.memberIndex>=0&&t.memberIndex<target.structure.members.Length){var d=target.structure.members[t.memberIndex].descriptor;words=d.words;offset=d.offset;kind=3;}
     else if(t.typeCode==5&&target.function!=null){var d=target.function.firstDescriptor;words=d.words;offset=d.offset;kind=4;}
    }
    if(words==null)continue;
    t.sourceDeclarationKind=kind;t.sourceDeclarationOffset=offset;
    uint w=unchecked((uint)words[1]),v=unchecked((uint)words[2]);int ct=(int)(w>>19&7);
    if(ct>=2&&ct<=4){int dt=(int)(v&15),col=(int)(v>>4&15),row=(int)(v>>8&15),count=(int)(v>>20);
     if(dt>=1&&dt<=8&&col>=1&&col<=4&&row>=1&&row<=4&&count>0){t.sourceClass=ct;t.sourceData=dt;t.sourceColumns=col;t.sourceRows=row;t.sourceElements=count;}}
    else if(ct==5){int slot=(int)(v&4095);if(slot>0&&slot<=records.Length&&records[slot-1].typeCode==8){t.sourceClass=ct;t.sourceStructureSlot=slot;}}
    f.ast.tokens[i]=t;
   }
  }}
  // Preserve distinct provenance: a declared dependency is not necessarily a call,
  // and a direct call is not necessarily a declared dependency. No override evaluation.
  void BindFunctionReferences(){foreach(var r in records){var f=r.function;var a=f?.ast;if(a==null)continue;
   var refs=new SortedDictionary<int,ShaderFunctionReference>();var calls=new Dictionary<int,List<int>>();
   for(int i=0;i<a.objectSlots.Length;i++){int slot=a.objectSlots[i];if(!refs.ContainsKey(slot))refs.Add(slot,new ShaderFunctionReference{targetSlot=slot,objectTableOffset=a.objectOffset+2*i});}
   for(int i=0;i<a.dependencySlots.Length;i++){int slot=a.dependencySlots[i];if(!refs.TryGetValue(slot,out var entry)){entry=new ShaderFunctionReference{targetSlot=slot};refs.Add(slot,entry);}if(entry.dependencyTableOffset<0)entry.dependencyTableOffset=a.dependencyOffset+2*i;}
   for(int i=0;i<a.tokens.Length;i++){var token=a.tokens[i];if(token.typeCode!=5)continue;int slot=token.recordSlot;if(!refs.ContainsKey(slot))refs.Add(slot,new ShaderFunctionReference{targetSlot=slot});if(!calls.TryGetValue(slot,out var list)){list=new List<int>();calls.Add(slot,list);}list.Add(i+1);}
   foreach(var pair in calls)refs[pair.Key].callTokenIndices=pair.Value.ToArray();f.references=new ShaderFunctionReference[refs.Count];refs.Values.CopyTo(f.references,0);
  }}
  static ShaderNamedDescriptor NamedDescriptor(Bin b,int st,int p){int rel=b.I(p);return new ShaderNamedDescriptor{name=Name(b,st,rel),offset=p,nameOffset=st+rel,words=Words(b,p,7)};}
  // Read the common function prefix before attempting the independently bounded AST.
  // A malformed AST does not invalidate the original function identity.
  static void ReadFunction(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset,end=p+r.length;Bin.Require(r.length>=84,"MFX function header");var dir=Words(b,p+24,8);var sections=Words(b,p+36,5);
   int table=sections[0],next=sections[1],count=(dir[0]>>8)&4095;
   Bin.Require(table-p==84||table-p==116||table-p==148,"MFX function descriptor start");
   foreach(int a in sections)Bin.Require(a>=table&&a<=end&&(a&3)==0,"MFX function section boundary");
   Bin.Require(table+28L*count<=next&&next<=sections[2]&&next<=sections[3]&&next<=sections[4],"MFX function descriptor prefix");
   var a0=NamedDescriptor(b,st,p+56);var ds=new ShaderNamedDescriptor[count];
   for(int i=0;i<count;i++)ds[i]=NamedDescriptor(b,st,table+28*i);
   r.function=new ShaderFunctionRecord{directoryWords=dir,sectionOffsets=sections,firstDescriptor=a0,descriptors=ds};
   ReadFunctionAnnotations(b,st,r);
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Retain original opaque record. */}}
  // Original PC function prefix: 0/1/2 x 28-byte descriptors followed by
  // one 4-byte value each. Keep local/AST framing independent of annotations.
  static void ReadFunctionAnnotations(Bin b,int st,ShaderPackageRecord r){
   var f=r.function;int start=r.offset+84,end=f.sectionOffsets[0],count=(end-start)/32;
   try{
    var rows=new ShaderFunctionAnnotation[count];
    for(int i=0;i<count;i++){
     var d=NamedDescriptor(b,st,start+28*i);int at=start+28*count+4*i;
     Bin.Require(d.words[6]==at&&at<=end-4,"Function annotation value boundary");
     var a=new ShaderFunctionAnnotation{descriptor=d,valueOffset=at,rawWord=unchecked((int)b.U32(at)),status="Original scalar word; type interpretation unresolved"};
     uint w=unchecked((uint)d.words[1]),v=unchecked((uint)d.words[2]);
     if((w>>19&7)==2&&(v&15)==7&&(v>>4&15)==1&&(v>>8&15)==1&&(v>>20)==1){
      try{
       a.stringBytes=TextureString(b,st,a.rawWord,out a.stringOffset);
       a.status="Bounded original string bytes";
       try{a.stringValue=new UTF8Encoding(false,true).GetString(a.stringBytes);a.stringEncoding="UTF-8/ASCII";}
       catch(DecoderFallbackException){try{a.stringValue=Encoding.GetEncoding(932,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback).GetString(a.stringBytes);a.stringEncoding="CP932 candidate";}
        catch(Exception ex) when(ex is ArgumentException||ex is NotSupportedException){a.stringEncoding="Original bytes; CP932 unavailable or invalid";}}
      }catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){a.stringOffset=-1;a.status=ex.Message;}
     }
     rows[i]=a;
    }
    f.annotations=rows;f.annotationStatus="Framed original annotation descriptors and value words";
   }catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException||ex is DecoderFallbackException){f.annotationStatus=ex.Message;}
  }
  void BindFunctionAnnotations(){
   var names=new Dictionary<string,ShaderPackageRecord>(StringComparer.Ordinal);
   foreach(var r in records)if(r.typeCode==2)names.Add(r.name,r);
   foreach(var r in records)if(r.function!=null)foreach(var a in r.function.annotations){
    string n=a.descriptor.name;if(n!="ReferenceFunction"&&n!="DefaultFunction")continue;
    a.relation=n=="ReferenceFunction"?"Owner is replacement; target is original (native candidate)":"Declared default target; activation unresolved";
    if(a.stringValue==null||!names.TryGetValue(a.stringValue,out var target)){a.status+="; unresolved function name";continue;}
    a.targetSlot=target.slot;
    if(n=="ReferenceFunction"){a.referenceCrcAvailable=true;a.referenceCrcCandidate=unchecked((int)ShaderBindingEvidence.FunctionCrc((uint)target.handleWord,(uint)r.handleWord));}
   }
  }
  void ReadTechnique(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset;Bin.Require(r.length>=28,"MFX technique header");int packed=b.I(p+24),count=packed&65535,extras=(int)(unchecked((uint)packed)>>16);
   Bin.Require(count>0&&28L+40L*count+32L*extras==r.length,"MFX technique span");
   var passes=new ShaderTechniquePass[count];for(int i=0;i<count;i++){
    int a=p+28+40*i;var w=Words(b,a,10);Bin.Require(w[7]==r.slot,"MFX pass parent slot");var names=new string[6];
    for(int j=0;j<6;j++){if(w[j]==0){names[j]="";continue;}var target=Resolve(w[j],2);Bin.Require(target!=null,"MFX pass function handle");names[j]=target.name;}
    Bin.Require(w[0]!=0&&w[1]!=0,"MFX pass required handles");uint state=unchecked((uint)w[6]);var stateSlots=new[]{(int)(state&1023),(int)(state>>10&1023),(int)(state>>20)};var resolved=new int[3];var stateNames=new string[3];int[] kinds={4,6,5};
    for(int j=0;j<3;j++){int slot=stateSlots[j];if(slot>0&&slot<=records.Length&&records[slot-1].typeCode==kinds[j]){resolved[j]=slot;stateNames[j]=records[slot-1].name;}}
    passes[i]=new ShaderTechniquePass{name=Name(b,st,w[8]),nameOffset=st+w[8],offset=a,words=w,functionNames=names,stateSlots=stateSlots,resolvedStateSlots=resolved,stateNames=stateNames};
   }
   var ex=new ShaderNamedDescriptor[extras];for(int i=0;i<extras;i++){int a=p+28+40*count+32*i;var d=NamedDescriptor(b,st,a);Bin.Require(d.words[6]==a+28,"MFX technique extra value offset");d.words=Words(b,a,8);ex[i]=d;}
   r.technique=new ShaderTechniqueRecord{packedCount=packed,passes=passes,extraDescriptors=ex};
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Retain original opaque record. */}}
  // PC OT_TEXTURE records: 44-byte fixed prefix, contiguous VARIABLE
  // annotations and value arrays. Retain the original packed type and words.
  // String values may be CP932; identifiers elsewhere remain strict UTF-8.
  static byte[] TextureString(Bin b,int st,int rel,out int offset){offset=checked(st+rel);Bin.Require(rel>0&&offset<b.Data.Length,"MFX texture annotation string offset");int end=offset;while(end<b.Data.Length&&end-offset<=4096&&b.Data[end]!=0)end++;Bin.Require(end>offset&&end<b.Data.Length&&b.Data[end]==0,"MFX texture annotation string boundary");return b.Slice(offset,end-offset);}
  static void ReadTexture(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset,end=checked(p+r.length);Bin.Require(r.length>=44,"MFX texture prefix");int n=(int)(b.U32(p+8)>>22),ap=b.I(p+20);uint packed=b.U32(p+24);int kind=(int)(packed&255);
   Bin.Require(n==0?ap==0&&end==p+44:ap==p+44&&ap+28L*n<=end,"MFX texture annotation table");
   int cursor=p+44+28*n;var annotations=new ShaderTextureAnnotation[n];
   for(int i=0;i<n;i++){
    int a=ap+28*i;var d=NamedDescriptor(b,st,a);uint w=b.U32(a+4),v=b.U32(a+8);int ct=(int)(w>>19&7),dt=(int)(v&15),col=(int)(v>>4&15),row=(int)(v>>8&15),elements=(int)(v>>20);int ip=b.I(a+24);
    // Only shapes corroborated in this revision; unknown payloads stay opaque.
    bool scalarString=ct==2&&dt==7&&col==1&&row==1&&elements==1;
    bool floatVector=ct==3&&dt==1&&col==4&&row==1&&elements==1;
    Bin.Require((scalarString||floatVector)&&d.words[5]==0&&(unchecked((uint)d.words[4])>>24)==0,"MFX texture annotation shape");
    int count=scalarString?1:4;Bin.Require(ip==cursor&&ip+4L*count<=end,"MFX texture annotation value boundary");cursor+=4*count;
    var ann=new ShaderTextureAnnotation{descriptor=d,valueOffset=ip,valueWords=Words(b,ip,count)};
    if(scalarString){ann.stringBytes=TextureString(b,st,b.I(ip),out ann.stringOffset);
     try{ann.stringValue=new UTF8Encoding(false,true).GetString(ann.stringBytes);ann.stringEncoding="UTF-8/ASCII";}
     catch(DecoderFallbackException){try{ann.stringValue=Encoding.GetEncoding(932,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback).GetString(ann.stringBytes);ann.stringEncoding="CP932 candidate";}catch(Exception e) when(e is ArgumentException||e is NotSupportedException){ann.stringEncoding="Original bytes; CP932 decoder unavailable or invalid";}}
    }
    annotations[i]=ann;
   }
   Bin.Require(cursor==end,"MFX texture tail boundary");
   // The original TEXTURE_TYPE enum uses these four observed codes. No runtime
   // allocation, colour-space, or texture-format decision is derived here.
   string typeName=kind==1?"TT_1D":kind==2?"TT_2D":kind==3?"TT_3D":kind==6?"TT_CUBE":null;
   r.texture=new ShaderTextureRecord{packedType=unchecked((int)packed),typeCode=kind,typeName=typeName,annotationCount=n,annotationOffset=ap,defaultWords=Words(b,p+28,4),annotations=annotations};
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Original record retained. */}}
  static void TextureTree(SourceTree t,int n,ShaderPackageRecord r){var x=r.texture;
   int a=t.Add(n,"Texture declaration","shader texture declaration",r.offset+24,4,"Partial",(x.typeName??"Unresolved texture type")+"; packed "+SourceTree.Hex(unchecked((uint)x.packedType)));t.Nodes[a].integer=x.typeCode;
   t.Add(n,"Original default value","shader texture default",r.offset+28,16,"Decoded",string.Join(", ",Array.ConvertAll(x.defaultWords,v=>SourceTree.Hex(unchecked((uint)v)))));
   foreach(var ann in x.annotations){int z=DescriptorTree(t,n,ann.descriptor);int v=t.Add(z,"Original annotation value","shader texture annotation value",ann.valueOffset,ann.valueWords.Length*4,"Decoded",string.Join(", ",Array.ConvertAll(ann.valueWords,w=>SourceTree.Hex(unchecked((uint)w)))));
    if(ann.stringOffset>=0)t.Add(v,"Original annotation string","shader texture annotation string",ann.stringOffset,ann.stringBytes.Length+1,ann.stringValue==null?"Opaque":"Decoded",(ann.stringValue??BitConverter.ToString(ann.stringBytes))+"; "+ann.stringEncoding);
   }
  }
  // STRUCT and VARIABLE, PS4 DWARF 0x26d93253 / 0x26d90593.
  // PC pointers are 32-bit absolute offsets; preserve all packed descriptor words.
  void ReadStructure(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset,end=checked(p+r.length);Bin.Require(r.length>=32,"MFX structure header");uint h=b.U32(p+24);int count=(int)(h>>10&4095),start=b.I(p+28);
   Bin.Require(count>0&&start==p+32&&start+28L*count<=end,"MFX structure member table");int tail=start+28*count;
   var ms=new ShaderStructureMember[count];var spans=new List<(int start,int end)>();
   for(int i=0;i<count;i++){
    int a=start+28*i;var d=NamedDescriptor(b,st,a);uint w=b.U32(a+4),v=b.U32(a+8),flags=b.U32(a+16);int ct=(int)(w>>19&7);
    var m=new ShaderStructureMember{descriptor=d,classType=ct,sizeCode=(int)(w>>22),attributeBits=(int)(w&0x7ffff),semanticName=d.words[3]==0?null:Name(b,st,d.words[3])};ms[i]=m;
    if(ct>=2&&ct<=4){m.dataType=(int)(v&15);m.columnCount=(int)(v>>4&15);m.rowCount=(int)(v>>8&15);m.elementCount=(int)(v>>20);}
    else if(ct==5){int slot=(int)(v&4095);Bin.Require(slot>0&&slot<=records.Length&&records[slot-1].typeCode==8,"MFX nested structure slot");m.structureSlot=slot;}
    // Observed structure members have no initializer; annotations are scalar values.
    Bin.Require(d.words[6]==0,"MFX unsupported structure member initializer");int n=(int)(flags>>24),ap=b.I(a+20);
    Bin.Require(n==0?ap==0:ap>=tail&&(ap&3)==0&&ap+28L*n<=end,"MFX structure annotation table");
    if(n==0)continue;spans.Add((ap,ap+28*n));m.annotations=new ShaderStructureAnnotation[n];
    for(int j=0;j<n;j++){int z=ap+28*j;var ad=NamedDescriptor(b,st,z);uint aw=b.U32(z+4),av=b.U32(z+8);int ip=b.I(z+24),dt=(int)(av&15);
     Bin.Require((aw>>19&7)==2&&(av>>4&15)==1&&(av>>8&15)==1&&(av>>20)==1&&(dt==3||dt==4||dt==7)&&ad.words[5]==0&&(unchecked((uint)ad.words[4])>>24)==0,"MFX structure annotation shape");
     Bin.Require(ip>=tail&&ip<=end-4&&(ip&3)==0,"MFX structure annotation value");spans.Add((ip,ip+4));
     m.annotations[j]=new ShaderStructureAnnotation{descriptor=ad,valueOffset=ip,rawValue=unchecked((int)b.U32(ip)),stringValue=dt==7?Name(b,st,b.I(ip)):null};
    }
   }
   spans.Sort((a,b_)=>a.start.CompareTo(b_.start));int cursor=tail;foreach(var range in spans){Bin.Require(range.start==cursor,"MFX structure annotation overlap or gap");cursor=range.end;}Bin.Require(cursor==end,"MFX structure tail boundary");
   r.structure=new ShaderStructureRecord{packedHeader=unchecked((int)h),sizeCode=(int)(h&1023),referenceCount=(int)(h>>22),memberOffset=start,members=ms};
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Original record retained. */}}
  static int[] StructureTree(SourceTree t,int n,ShaderStructureRecord structure){
   int h=t.Add(n,"Structure header","shader structure header",structure.memberOffset-8,8,"Framed","size "+structure.sizeCode+"; rcount "+structure.referenceCount);t.Nodes[h].integer=unchecked((uint)structure.packedHeader);
   var nodes=new int[structure.members.Length];for(int i=0;i<nodes.Length;i++){
    var m=structure.members[i];var d=m.descriptor;int k=t.Add(n,d.name,"shader structure member",d.offset,28,"Partial","ctype "+m.classType+"; dtype "+m.dataType+"; dimensions "+m.columnCount+" x "+m.rowCount+"; element_num "+m.elementCount+"; semantic "+m.semanticName);nodes[i]=k+1;t.Nodes[k].integer=i;t.Nodes[k].objectId=m.structureSlot;DescriptorTree(t,k,d);
    foreach(var a in m.annotations){int z=DescriptorTree(t,k,a.descriptor);int v=t.Add(z,"Original annotation value","shader annotation value",a.valueOffset,4,"Decoded",a.stringValue??a.rawValue.ToString());t.Nodes[v].integer=unchecked((uint)a.rawValue);}
   }return nodes;
  }
  static int DescriptorTree(SourceTree t,int parent,ShaderNamedDescriptor d){int n=t.Add(parent,d.name,"named descriptor",d.offset,d.words.Length*4,"Partial",string.Join(", ",Array.ConvertAll(d.words,x=>SourceTree.Hex(unchecked((uint)x)))));t.Add(n,"Original descriptor name","string",d.nameOffset,Encoding.UTF8.GetByteCount(d.name)+1,"Decoded",d.name);return n;}
  static void DeclaredTypeTree(SourceTree t,int parent,ShaderNamedDescriptor d,string label){if(d.declaredTypeStatus==null)return;int k=t.Add(parent,label,"shader declared type",d.offset+4,8,"Partial",d.declaredTypeStatus+"; ctype "+d.declaredClass+"; dtype "+d.declaredData+"; columns "+d.declaredColumns+"; rows "+d.declaredRows+"; elements "+d.declaredElements+"; size code "+d.declaredSizeCode);t.Nodes[k].objectId=d.declaredStructureSlot;}
  void FunctionTree(SourceTree t,int n,ShaderFunctionRecord f,ShaderPackageRecord r){int a=t.Add(n,"Function directory","function directory",r.offset+24,32,"Framed","Absolute section offsets: "+string.Join(", ",f.sectionOffsets));int ret=DescriptorTree(t,a,f.firstDescriptor);DeclaredTypeTree(t,ret,f.firstDescriptor,"Return declaration");var locals=new int[f.descriptors.Length];for(int i=0;i<locals.Length;i++){locals[i]=DescriptorTree(t,n,f.descriptors[i]);DeclaredTypeTree(t,locals[i],f.descriptors[i],i< (f.directoryWords[0]&255)?"Argument declaration":"Local declaration");}
   foreach(var ann in f.annotations){
    int an=t.Add(n,ann.descriptor.name,"shader function annotation",ann.descriptor.offset,28,"Framed",ann.status);
    int v=t.Add(an,"Original annotation value","shader annotation value",ann.valueOffset,4,"Partial",SourceTree.Hex(unchecked((uint)ann.rawWord))+(ann.relation==null?"":"; "+ann.relation));
    t.Nodes[v].integer=unchecked((uint)ann.rawWord);
    if(ann.targetSlot>0)t.Nodes[v].objectId=ann.targetSlot;
    if(ann.stringOffset>=0)t.Add(an,"Original annotation string","string",ann.stringOffset,ann.stringBytes.Length+1,ann.stringValue==null?"Opaque":"Partial",ann.stringValue??ann.stringEncoding);
    if(ann.referenceCrcAvailable)t.Add(an,"Native state CRC candidate","shader state candidate",ann.valueOffset,4,"Partial",SourceTree.Hex(unchecked((uint)ann.referenceCrcCandidate)));
   }
   if(f.annotations.Length==0&&f.sectionOffsets[0]>r.offset+84)t.Add(n,"Unresolved annotation prefix","opaque",r.offset+84,f.sectionOffsets[0]-r.offset-84,"Opaque",f.annotationStatus);
   if(f.ast!=null){f.ast.Tree(t,n,records,locals,f.descriptors,r.offset+r.length);
    int graph=t.Add(n,"Function reference summary","shader reference summary",r.offset,r.length,"Framed","Distinct original object slots, declared dependency slots and direct call sites; no substitutions evaluated");
    foreach(var link in f.references){var target=records[link.targetSlot-1];int at=link.objectTableOffset>=0?link.objectTableOffset:link.dependencyTableOffset>=0?link.dependencyTableOffset:f.ast.tokens[link.callTokenIndices[0]-1].offset;
     int k=t.Add(graph,target.name,"shader reference summary link",at,link.objectTableOffset>=0||link.dependencyTableOffset>=0?2:4,"Framed","Object table @ "+link.objectTableOffset+"; dependency table @ "+link.dependencyTableOffset+"; direct call sites "+link.callTokenIndices.Length);t.Nodes[k].objectId=link.targetSlot;t.Nodes[k].integer=link.callTokenIndices.Length;
    }return;}
   var boundaries=new SortedSet<int>(f.sectionOffsets);boundaries.Add(r.offset+r.length);int previous=-1;foreach(int q in boundaries){if(previous>=f.sectionOffsets[1]&&q>previous)t.Add(n,"Original function section","opaque",previous,q-previous,"Opaque",f.astStatus??"AST framing unresolved");previous=q;}
  }
  static void TechniqueTree(SourceTree t,int n,ShaderTechniqueRecord tech){foreach(var pass in tech.passes){int a=t.Add(n,pass.name,"technique pass",pass.offset,40,"Framed","Original pass words and exact function references");t.Add(a,"Original pass name","string",pass.nameOffset,Encoding.UTF8.GetByteCount(pass.name)+1,"Decoded",pass.name);for(int i=0;i<6;i++)if(pass.words[i]!=0){int k=t.Add(a,ShaderTechniquePass.StageName(i),"shader handle",pass.offset+4*i,4,"Decoded",pass.functionNames[i]+" "+SourceTree.Hex(unchecked((uint)pass.words[i])));t.Nodes[k].integer=unchecked((uint)pass.words[i]);}for(int i=0;i<pass.stateSlots.Length;i++){int slot=pass.stateSlots[i];int k=t.Add(a,ShaderTechniquePass.StateName(i),"shader pass state",pass.offset+24,4,pass.resolvedStateSlots[i]>0?"Decoded":"Partial",slot==0?"Unspecified (zero)":(pass.stateNames[i]??"Unresolved")+"; slot "+slot);t.Nodes[k].objectId=pass.resolvedStateSlots[i];t.Nodes[k].integer=slot;}}foreach(var d in tech.extraDescriptors)DescriptorTree(t,n,d);}
  static void ReadState(Bin b,ShaderPackageRecord r){
   int length=r.length-24,kind=r.typeCode,p=r.offset+24;
   if(kind==4||kind==6){if(length!=16)return;}
   else if(kind==5){if(length!=8)return;}
   else if(length!=32&&length!=64&&length!=96)return;
   var state=new ShaderRenderState{payloadOffset=p,words=Words(b,p,length/4)};
   uint w=unchecked((uint)state.words[0]);
   if(kind==4){
    // Names BSAlphaToCoverage, BSAdd, BSBlendAlpha, BSAddRWrite etc.
    // corroborate the bit positions, not a complete API enum mapping.
    state.alphaToCoverageBitCandidate=(int)(w&1);state.blendEnableBitCandidate=(int)(w>>1&1);
    state.sourceFactorCodeCandidate=(int)(w>>9&127);state.destinationFactorCodeCandidate=(int)(w>>17&127);state.blendOperationCodeCandidate=(int)(w>>25&127);
    var masks=new int[8];bool valid=true;for(int i=0;i<8;i++){masks[i]=(int)(unchecked((uint)state.words[2+i/4])>>(8*(i%4))&255);if(masks[i]>15)valid=false;}
    if(valid)state.colourWriteMaskCandidates=masks;
   }else if(kind==5){state.depthEnableBitCandidate=(int)(w&1);state.depthWriteBitCandidate=(int)(w>>1&1);}
   else if(kind==6)state.rasterDepthBiasCandidate=state.words[1];
   else{state.samplerBaseOffset=p;state.samplerExtraOffset=p+32;state.samplerExtraLength=length-32;}
   state.fields=ReadStateFields(state,kind);
   r.renderState=state;
  }
  // PS4 DWARF BLEND_DESC 0x26d916ae, DEPTHSTENCIL_DESC 0x26d91a90,
  // RASTERIZER_DESC 0x26d918bd, SAMPLER_DESC 0x0e26154. PC blend write masks
  // begin at +8 rather than PS4 +7; sampler tail has different framing.
  static readonly string[] BlendFactors={"BLEND_ZERO","BLEND_ONE","BLEND_SRC_COLOR","BLEND_INV_SRC_COLOR","BLEND_SRC_ALPHA","BLEND_INV_SRC_ALPHA","BLEND_DEST_ALPHA","BLEND_INV_DEST_ALPHA","BLEND_DEST_COLOR","BLEND_INV_DEST_COLOR","BLEND_SRC_ALPHA_SAT","BLEND_BLEND_FACTOR","BLEND_INV_BLEND_FACTOR","BLEND_SRC1_COLOR","BLEND_INV_SRC1_COLOR","BLEND_SRC1_ALPHA","BLEND_INV_SRC1_ALPHA"};
  static readonly string[] BlendOps={"BLEND_OP_ADD","BLEND_OP_SUBTRACT","BLEND_OP_REV_SUBTRACT","BLEND_OP_MIN","BLEND_OP_MAX"};
  static readonly string[] CompareFuncs={"CMP_NEVER","CMP_LESS","CMP_EQUAL","CMP_LESS_EQUAL","CMP_GREATER","CMP_NOT_EQUAL","CMP_GREATER_EQUAL","CMP_ALWAYS"};
  static readonly string[] CullModes={"CULL_NONE","CULL_FRONT","CULL_BACK"};
  static readonly string[] FillModes={"FILL_WIREFRAME","FILL_SOLID"};
  // Original PS4 backend tables, not MT enum declarations or PC API values.
  static readonly int[] StencilGnmCodes={0,1,4,5,6,7,8,9};
  static readonly string[] StencilGnmNames={"kStencilOpKeep","kStencilOpZero","kStencilOpReplaceOp","kStencilOpAddClamp","kStencilOpSubClamp","kStencilOpInvert","kStencilOpAddWrap","kStencilOpSubWrap"};
  static readonly int[] AddressGnmCodes={0,1,2,6,3};
  static readonly string[] AddressGnmNames={"kWrapModeWrap","kWrapModeMirror","kWrapModeClampLastTexel","kWrapModeClampBorder","kWrapModeMirrorOnceLastTexel"};
  static void AttachPs4Translation(ShaderStateField field){
   uint raw=unchecked((uint)field.rawBits);
   if(field.name.StartsWith("fface_op_",StringComparison.Ordinal)||field.name.StartsWith("bface_op_",StringComparison.Ordinal)){
    if(raw<(uint)StencilGnmCodes.Length){field.ps4TranslationCode=StencilGnmCodes[(int)raw];field.ps4Translation=StencilGnmNames[(int)raw];}
   }else if(field.name.StartsWith("address_",StringComparison.Ordinal)){
    if(raw<(uint)AddressGnmCodes.Length){field.ps4TranslationCode=AddressGnmCodes[(int)raw];field.ps4Translation=AddressGnmNames[(int)raw];}
   }else if(field.name=="filter"){
    // Only the five filter cases observed in the PC corpus. These are the
    // filter-specific bits of PS4 sampler word 2 (not the whole register).
    switch(raw){
     case 0:field.ps4TranslationCode=0x05000000;field.ps4Translation="point; word2 filter bits 0x05000000; comparison disabled";break;
     case 6:field.ps4TranslationCode=0x05500000;field.ps4Translation="linear, mip point; word2 filter bits 0x05500000; comparison disabled";break;
     case 7:field.ps4TranslationCode=0x0a500000;field.ps4Translation="linear; word2 filter bits 0x0A500000; comparison disabled";break;
     case 8:field.ps4TranslationCode=0x0af00000;field.ps4Translation="anisotropic; word2 filter bits 0x0AF00000; comparison disabled";break;
     case 15:field.ps4TranslationCode=0x05500000;field.ps4Translation="word2 filter bits 0x05500000; comparison enabled";break;
    }
   }
  }
  static ShaderStateField[] ReadStateFields(ShaderRenderState state,int kind){
   var fields=new List<ShaderStateField>();
   void Add(string name,int word,int shift,int width,string[] names=null,string valueKind="uint"){
    uint mask=width==32?uint.MaxValue:(1u<<width)-1;uint raw=unchecked((uint)state.words[word])>>shift&mask;
    fields.Add(new ShaderStateField{name=name,byteOffset=state.payloadOffset+4*word,bitShift=shift,bitWidth=width,rawBits=unchecked((int)raw),valueKind=valueKind,enumName=names!=null&&raw<(uint)names.Length?names[(int)raw]:null});
   }
   if(kind==4){
    Add("atc_enable",0,0,1);Add("blend_enable",0,1,8);
    Add("blend_src",0,9,8,BlendFactors);Add("blend_dest",0,17,8,BlendFactors);Add("blend_op",0,25,7,BlendOps);
    Add("blend_asrc",1,0,8,BlendFactors);Add("blend_adest",1,8,8,BlendFactors);Add("blend_aop",1,16,7,BlendOps);
    for(int i=0;i<8;i++)Add("wmask["+i+"]",2+i/4,(i%4)*8,8);
   }else if(kind==5){
    Add("depth_enable",0,0,1);Add("depth_wmask",0,1,1);Add("depth_func",0,2,4,CompareFuncs);Add("stencil_enable",0,6,1);
    Add("stencil_rmask",0,7,8);Add("stencil_wmask",0,15,8);Add("fface_op_fail",0,23,4);Add("fface_op_dfail",0,27,4);
    Add("fface_op_pass",1,0,4);Add("fface_func",1,4,4,CompareFuncs);Add("bface_op_fail",1,8,4);Add("bface_op_dfail",1,12,4);Add("bface_op_pass",1,16,4);Add("bface_func",1,20,4,CompareFuncs);
   }else if(kind==6){
    Add("fill_mode",0,0,3,FillModes);Add("cull_mode",0,3,3,CullModes);Add("front_counter",0,6,1);Add("dclip_enable",0,7,1);Add("scissor_enable",0,8,1);Add("msaa_enable",0,9,1);Add("aline_enable",0,10,1);
    Add("dbias",1,0,32,null,"int32");Add("dbias_clamp",2,0,32,null,"float32");Add("dbias_slope",3,0,32,null,"float32");
   }else{
    Add("filter",0,0,8);Add("address_u",0,8,3);Add("address_v",0,11,3);Add("address_w",0,14,3);Add("max_aniso",0,17,5);Add("cmp_func",0,22,4,CompareFuncs);
    Add("lod_bias",1,0,32,null,"float32");
   }
   foreach(var field in fields)AttachPs4Translation(field);
   return fields.ToArray();
  }
  // Type 0x89: fixed 32-byte header followed by name/packed-word pairs.
  // High bit is separate from the offset candidate (observed instancing records).
  // Format codes are retained, not translated to DXGI types without evidence.
  // Candidate correspondence only: unique normalized name, identical member count,
  // ordered offsets and stream annotations. Never bind partial/mismatched layouts.
  static string InputNameKey(string name)=>name.Replace("_", "");
  static ShaderStructureAnnotation UniqueAnnotation(ShaderStructureMember m,string name){
   ShaderStructureAnnotation result=null;foreach(var a in m.annotations)if(a.descriptor.name==name){if(result!=null)return null;result=a;}return result;
  }
  internal void BindInputStructures(){
   var byName=new Dictionary<string,ShaderPackageRecord>(StringComparer.OrdinalIgnoreCase);
   foreach(var r in records)if(r.typeCode==8){string key=InputNameKey(r.name);if(byName.ContainsKey(key))byName[key]=null;else byName.Add(key,r);}
   foreach(var r in records)if(r.typeCode==137){
    foreach(var e in r.inputElements){e.structureSlot=0;e.structureMemberIndex=e.structureMemberOffset=e.formatAnnotationOffset=e.weightStart=-1;e.originalMemberName=e.originalFormat=e.originalSemantic=null;e.originalClassType=e.originalDataType=e.originalColumns=e.originalRows=e.originalElements=-1;}
    r.inputStructureStatus="No unique normalized structure name";
    if(!byName.TryGetValue(InputNameKey(r.name),out var target)||target==null)continue;
    r.inputStructureStatus="Structure name candidate; annotations or member order unresolved";
    var members=target.structure?.members;
    if(members==null||r.inputElements.Length==0||members.Length!=r.inputElements.Length)continue;
    bool valid=true;
    for(int i=0;i<members.Length;i++){
     var m=members[i];var e=r.inputElements[i];var f=UniqueAnnotation(m,"Format");var o=UniqueAnnotation(m,"Offset");var stream=UniqueAnnotation(m,"Instance");
     if(f==null||string.IsNullOrEmpty(f.stringValue)||o==null||o.stringValue!=null||o.rawValue!=e.byteOffsetCandidate||e.alternateStreamCandidate!=(stream!=null&&stream.rawValue!=0)){valid=false;break;}
    }
    if(!valid)continue;
    for(int i=0;i<members.Length;i++){
     var m=members[i];var e=r.inputElements[i];var f=UniqueAnnotation(m,"Format");var start=UniqueAnnotation(m,"Start");
     e.structureSlot=target.slot;e.structureMemberIndex=i;e.structureMemberOffset=m.descriptor.offset;e.formatAnnotationOffset=f.valueOffset;
     e.originalMemberName=m.descriptor.name;e.originalFormat=f.stringValue;e.originalSemantic=m.semanticName;
     e.originalClassType=m.classType;e.originalDataType=m.dataType;e.originalColumns=m.columnCount;e.originalRows=m.rowCount;e.originalElements=m.elementCount;
     if(start!=null&&start.stringValue==null)e.weightStart=start.rawValue;
    }
    r.inputStructureStatus="Candidate: unique normalized name, ordered member offsets and stream annotations agree";
   }
  }
  static void ReadInputLayout(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset;Bin.Require(r.length>=32,"MFX input header");int count=b.U16(p+24),stride=b.U16(p+26);
   Bin.Require(count>0&&stride>0&&32L+8L*count==r.length,"MFX input record size");
   var elements=new ShaderInputElement[count];for(int i=0;i<count;i++){
    int q=p+32+8*i,rel=b.I(q);uint w=b.U32(q+4);int offset=(int)((w>>22)&511);bool alternate=(w&0x80000000u)!=0;
    Bin.Require(offset<stride,"MFX input offset candidate exceeds stride");
    elements[i]=new ShaderInputElement{name=Name(b,st,rel),nameOffset=st+rel,descriptorOffset=q,packedWord=unchecked((int)w),byteOffsetCandidate=offset,formatWord=(int)(w&0x3fffff),semanticIndexCandidate=(int)(w&63),alternateStreamCandidate=alternate};elements[i].DecodeStorage(stride);
   }r.inputStride=stride;r.inputElements=elements;
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* original record remains opaque */}}
  static void ReadMembers(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset,end=p+r.length;Bin.Require(r.length>=40,"MFX constant header");int n=b.U16(p+26),words=b.U16(p+24),table=b.I(p+32),defaults=b.I(p+36);
   Bin.Require(n>0&&words>0&&table==p+40&&table+28L*n<=defaults&&defaults+4L*words==end,"MFX constant descriptor bounds");
   var members=new ShaderPackageMember[n];for(int i=0;i<n;i++){
    int q=table+28*i;var w=Words(b,q,7);int rel=w[0];string name=Name(b,st,rel);uint ty=unchecked((uint)w[2]),layout=unchecked((uint)w[4]);int start=(int)(layout>>8&65535);
    int next=i+1<n?(int)(b.U32(q+28+16)>>8&65535):words;
    Bin.Require(start<next&&next<=words&&(i==0||start>members[i-1].wordOffset),"MFX constant member boundary");
    int cols=(int)(ty>>4&15),rows=(int)(ty>>8&15),arrays=(int)(ty>>20),kind=(int)(ty&15);int count=cols*rows*arrays;
    bool shaped=(kind==1||kind==3||kind==4)&&cols>=1&&cols<=4&&rows>=1&&rows<=4&&arrays>=1&&count<=next-start;
    members[i]=new ShaderPackageMember{name=name,nameOffset=st+rel,descriptorOffset=q,wordOffset=start,wordCount=shaped?count:0,boundedWordCount=next-start,shapeCandidate=shaped,typeWord=w[2],layoutWord=w[4],descriptorWords=w};
   }r.constantWordCount=words;r.defaultValueOffset=defaults;r.members=members;
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Keep full record, decline member expansion. */}}
  internal ShaderPackageRecord Resolve(int word,int type){uint h=unchecked((uint)word);int slot=(int)(h&4095);if(slot<1||slot>records.Length)return null;var r=records[slot-1];return r.handleWord==word&&r.typeCode==type?r:null;}
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"MFX shader package");if(records.Length==0){t.Add(0,"Unresolved envelope","opaque",0,bytes.Length,"Opaque",status);return t;}t.Add(0,"Header and offset table","table",0,24+4*records.Length,"Framed",records.Length+" named records");int tab=t.Add(0,"Shader records","table",records[0].offset,stringOffset-records[0].offset,"Framed");var recordNodes=new int[records.Length+1];var structureNodes=new int[records.Length+1][];var constantNodes=new int[records.Length+1][];foreach(var r in records){int n=t.Add(tab,r.slot+" — "+r.name,"shader record",r.offset,r.length,"Partial",$"Handle {SourceTree.Hex(unchecked((uint)r.handleWord))}; type byte {r.typeCode}");recordNodes[r.slot]=n+1;t.Nodes[n].typeCode=r.typeCode;t.Add(n,"Original name","string",r.nameOffset,Encoding.UTF8.GetByteCount(r.name)+1,"Decoded",r.name);if(r.inputElements.Length>0){int a=t.Add(n,"Input layout header","input header",r.offset+24,8,"Partial",$"Stride {r.inputStride}; {r.inputElements.Length} descriptors");foreach(var el in r.inputElements){int k=t.Add(a,el.name,"input element",el.descriptorOffset,8,"Partial",$"Byte offset candidate {el.byteOffsetCandidate}; format {SourceTree.Hex((uint)el.formatWord)}; index candidate {el.semanticIndexCandidate}; alternate stream flag {el.alternateStreamCandidate}; original format {el.originalFormat??"unresolved"}; member {el.originalMemberName}; storage {el.storageFormatCode} {el.storageFormatName}; stored elements {el.storedElementCount} × {el.storageElementBytes} bytes; output {el.decodedComponentsPerElement} per element; destination start {el.destinationStart}; bounded {el.storageWindowValid}");t.Nodes[k].objectId=el.structureSlot;t.Nodes[k].integer=el.structureMemberIndex;t.Add(k,"Semantic name","string",el.nameOffset,Encoding.UTF8.GetByteCount(el.name)+1,"Decoded",el.name);}}if(r.members.Length>0){constantNodes[r.slot]=new int[r.members.Length];for(int mi=0;mi<r.members.Length;mi++){var m=r.members[mi];int k=t.Add(n,m.name,"constant descriptor",m.descriptorOffset,28,"Partial",$"Word {m.wordOffset}; {(m.shapeCandidate?m.wordCount+" candidate words":"unresolved shape")}; bounded {m.boundedWordCount} words; type {SourceTree.Hex(unchecked((uint)m.typeWord))}");constantNodes[r.slot][mi]=k+1;t.Add(k,"Default value words","constant words",r.defaultValueOffset+4*m.wordOffset,4*(m.shapeCandidate?m.wordCount:m.boundedWordCount),m.shapeCandidate?"Framed":"Opaque");} }if(r.texture!=null)TextureTree(t,n,r);if(r.structure!=null)structureNodes[r.slot]=StructureTree(t,n,r.structure);if(r.function!=null)FunctionTree(t,n,r.function,r);if(r.technique!=null)TechniqueTree(t,n,r.technique);if(r.renderState!=null){var state=r.renderState;int a=t.Add(n,"Packed render state","render state",state.payloadOffset,state.words.Length*4,"Framed","Original words; candidate fields are name-correlated, not runtime API enums");for(int i=0;i<state.words.Length;i++)t.Add(a,"Word "+i,"state word",state.payloadOffset+4*i,4,"Decoded",SourceTree.Hex(unchecked((uint)state.words[i])));foreach(var f in state.fields){int k=t.Add(a,f.name,"shader state field",f.byteOffset,4,"Partial",f.ValueText()+"; bits "+f.bitShift+".."+(f.bitShift+f.bitWidth-1)+"; PS4 descriptor / PC candidate");t.Nodes[k].integer=unchecked((uint)f.rawBits);}if(r.typeCode==4){t.Add(a,"Blend candidates","state bits",state.payloadOffset,4,"Partial",$"Enable bit {state.blendEnableBitCandidate}; alpha-to-coverage bit {state.alphaToCoverageBitCandidate}; source code {state.sourceFactorCodeCandidate}; destination code {state.destinationFactorCodeCandidate}; operation code {state.blendOperationCodeCandidate}");if(state.colourWriteMaskCandidates.Length==8)t.Add(a,"Colour write mask candidates","state bits",state.payloadOffset+8,8,"Partial",string.Join(", ",state.colourWriteMaskCandidates));}else if(r.typeCode==5)t.Add(a,"Depth candidates","state bits",state.payloadOffset,4,"Partial",$"Enable bit {state.depthEnableBitCandidate}; write bit {state.depthWriteBitCandidate}");else if(r.typeCode==6)t.Add(a,"Signed depth bias candidate","state word",state.payloadOffset+4,4,"Partial",state.rasterDepthBiasCandidate.ToString());else if(state.samplerExtraLength>0)t.Add(a,"Extended sampler payload","opaque",state.samplerExtraOffset,state.samplerExtraLength,"Opaque");}t.Add(n,"Original record payload","opaque",r.offset+24,r.length-24,"Opaque","Uninterpreted fields retained");}t.Add(0,"String table","table",stringOffset,bytes.Length-stringOffset,"Framed");foreach(var node in t.Nodes)if(node.kind=="shader handle"){var target=Resolve(unchecked((int)node.integer),2);if(target!=null)node.targetNode=recordNodes[target.slot];}else if(node.kind=="input element"&&node.objectId>0&&node.objectId<structureNodes.Length){var members=structureNodes[node.objectId];if(members!=null&&node.integer>=0&&node.integer<members.Length)node.targetNode=members[(int)node.integer];}else if(node.kind=="shader pass state"&&node.objectId>0&&node.objectId<recordNodes.Length)node.targetNode=recordNodes[node.objectId];else if((node.kind=="shader annotation value"||node.kind=="shader reference summary link"||node.kind=="shader record index"||node.kind=="shader expression token"||node.kind=="shader structure member"||node.kind=="shader declared type")&&node.objectId>0&&node.objectId<recordNodes.Length){node.targetNode=recordNodes[node.objectId];if(node.kind=="shader expression token"&&node.typeCode==11){int index=(int)(unchecked((uint)node.integer)>>4&4095);var members=structureNodes[node.objectId];if(members!=null&&index<members.Length)node.targetNode=members[index];}else if(node.kind=="shader expression token"&&node.typeCode==1&&records[node.objectId-1].typeCode==0){int index=(int)(unchecked((uint)node.integer)>>20);var members=constantNodes[node.objectId];if(members!=null&&index<members.Length)node.targetNode=members[index];}}return t;}
 }
}
