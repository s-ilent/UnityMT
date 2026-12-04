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
 }
 // Original packed state payload, with only name-correlated candidate fields.
 [Serializable] public sealed class ShaderRenderState {
  public int payloadOffset; public int[] words;
  public int blendEnableBitCandidate=-1,alphaToCoverageBitCandidate=-1,sourceFactorCodeCandidate=-1,destinationFactorCodeCandidate=-1,blendOperationCodeCandidate=-1;
  public int[] colourWriteMaskCandidates=Array.Empty<int>();
  public int depthEnableBitCandidate=-1,depthWriteBitCandidate=-1,rasterDepthBiasCandidate;
  public int samplerBaseOffset=-1,samplerExtraOffset=-1,samplerExtraLength;
 }
 [Serializable] public sealed class ShaderNamedDescriptor {
  public string name; public int offset,nameOffset; public int[] words;
 }
 [Serializable] public sealed class ShaderFunctionRecord {
  public int[] directoryWords,sectionOffsets;
  public ShaderNamedDescriptor firstDescriptor;
  public ShaderNamedDescriptor[] descriptors=Array.Empty<ShaderNamedDescriptor>();
 }
 [Serializable] public sealed class ShaderTechniquePass {
  public string name; public int offset,nameOffset; public int[] words;
  // Six original handle slots; zero means absent, not a shader stage assignment.
  public string[] functionNames;
 }
 [Serializable] public sealed class ShaderTechniqueRecord {
  public int packedCount; public ShaderTechniquePass[] passes;
  public ShaderNamedDescriptor[] extraDescriptors=Array.Empty<ShaderNamedDescriptor>();
 }
 [Serializable] public sealed class ShaderPackageRecord {
  public string name; public int slot,offset,length,nameOffset,handleWord,typeCode; public int[] headerWords;
  public int inputStride; public ShaderInputElement[] inputElements=Array.Empty<ShaderInputElement>();
  public ShaderRenderState renderState;
  public ShaderFunctionRecord function; public ShaderTechniqueRecord technique;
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
    if(r.typeCode==2) ReadFunction(b,st,r);
    if(r.typeCode==137) ReadInputLayout(b,st,r);
    if((r.typeCode>=3&&r.typeCode<=6)||r.typeCode==10) ReadState(b,r);
   }g.records=rs;foreach(var r in rs)if(r.typeCode==7)g.ReadTechnique(b,st,r);g.status="Framed named records; unresolved record payloads retained";
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){g.status=e.Message;}return g;}
  static ShaderNamedDescriptor NamedDescriptor(Bin b,int st,int p){int rel=b.I(p);return new ShaderNamedDescriptor{name=Name(b,st,rel),offset=p,nameOffset=st+rel,words=Words(b,p,7)};}
  // Only the common descriptor prefix and directory are established. Do not interpret
  // remaining program-like payloads as native bytecode or assign opcode semantics.
  static void ReadFunction(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset,end=p+r.length;Bin.Require(r.length>=84,"MFX function header");var dir=Words(b,p+24,8);var sections=Words(b,p+36,5);
   int table=sections[0],next=sections[1],count=(dir[0]>>8)&255;
   Bin.Require(table-p==84||table-p==116||table-p==148,"MFX function descriptor start");
   foreach(int a in sections)Bin.Require(a>=table&&a<=end&&(a&3)==0,"MFX function section boundary");
   Bin.Require(table+28L*count<=next&&next<=sections[2]&&next<=sections[3]&&next<=sections[4],"MFX function descriptor prefix");
   var a0=NamedDescriptor(b,st,p+56);var ds=new ShaderNamedDescriptor[count];
   for(int i=0;i<count;i++)ds[i]=NamedDescriptor(b,st,table+28*i);
   r.function=new ShaderFunctionRecord{directoryWords=dir,sectionOffsets=sections,firstDescriptor=a0,descriptors=ds};
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Retain original opaque record. */}}
  void ReadTechnique(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset;Bin.Require(r.length>=28,"MFX technique header");int packed=b.I(p+24),count=packed&65535,extras=(int)(unchecked((uint)packed)>>16);
   Bin.Require(count>0&&28L+40L*count+32L*extras==r.length,"MFX technique span");
   var passes=new ShaderTechniquePass[count];for(int i=0;i<count;i++){
    int a=p+28+40*i;var w=Words(b,a,10);Bin.Require(w[7]==r.slot,"MFX pass parent slot");var names=new string[6];
    for(int j=0;j<6;j++){if(w[j]==0){names[j]="";continue;}var target=Resolve(w[j],2);Bin.Require(target!=null,"MFX pass function handle");names[j]=target.name;}
    Bin.Require(w[0]!=0&&w[1]!=0,"MFX pass required handles");passes[i]=new ShaderTechniquePass{name=Name(b,st,w[8]),nameOffset=st+w[8],offset=a,words=w,functionNames=names};
   }
   var ex=new ShaderNamedDescriptor[extras];for(int i=0;i<extras;i++){int a=p+28+40*count+32*i;var d=NamedDescriptor(b,st,a);Bin.Require(d.words[6]==a+28,"MFX technique extra value offset");d.words=Words(b,a,8);ex[i]=d;}
   r.technique=new ShaderTechniqueRecord{packedCount=packed,passes=passes,extraDescriptors=ex};
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){/* Retain original opaque record. */}}
  static void DescriptorTree(SourceTree t,int parent,ShaderNamedDescriptor d){int n=t.Add(parent,d.name,"named descriptor",d.offset,d.words.Length*4,"Partial",string.Join(", ",Array.ConvertAll(d.words,x=>SourceTree.Hex(unchecked((uint)x)))));t.Add(n,"Original descriptor name","string",d.nameOffset,Encoding.UTF8.GetByteCount(d.name)+1,"Decoded",d.name);}
  static void FunctionTree(SourceTree t,int n,ShaderFunctionRecord f,ShaderPackageRecord r){int a=t.Add(n,"Function directory","function directory",r.offset+24,32,"Framed","Absolute section offsets: "+string.Join(", ",f.sectionOffsets));DescriptorTree(t,a,f.firstDescriptor);foreach(var d in f.descriptors)DescriptorTree(t,n,d);
   var boundaries=new SortedSet<int>(f.sectionOffsets);boundaries.Add(r.offset+r.length);int previous=-1;foreach(int q in boundaries){if(previous>=f.sectionOffsets[1]&&q>previous)t.Add(n,"Original function section","opaque",previous,q-previous,"Opaque","Program-like data; opcode semantics unresolved");previous=q;}
  }
  static void TechniqueTree(SourceTree t,int n,ShaderTechniqueRecord tech){foreach(var pass in tech.passes){int a=t.Add(n,pass.name,"technique pass",pass.offset,40,"Framed","Original pass words and exact function references");t.Add(a,"Original pass name","string",pass.nameOffset,Encoding.UTF8.GetByteCount(pass.name)+1,"Decoded",pass.name);for(int i=0;i<6;i++)if(pass.words[i]!=0){int k=t.Add(a,"Function slot "+i,"shader handle",pass.offset+4*i,4,"Decoded",pass.functionNames[i]+" "+SourceTree.Hex(unchecked((uint)pass.words[i])));t.Nodes[k].integer=unchecked((uint)pass.words[i]);}}foreach(var d in tech.extraDescriptors)DescriptorTree(t,n,d);}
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
   r.renderState=state;
  }
  // Type 0x89: fixed 32-byte header followed by name/packed-word pairs.
  // High bit is separate from the offset candidate (observed instancing records).
  // Format codes are retained, not translated to DXGI types without evidence.
  static void ReadInputLayout(Bin b,int st,ShaderPackageRecord r){try{
   int p=r.offset;Bin.Require(r.length>=32,"MFX input header");int count=b.U16(p+24),stride=b.U16(p+26);
   Bin.Require(count>0&&stride>0&&32L+8L*count==r.length,"MFX input record size");
   var elements=new ShaderInputElement[count];for(int i=0;i<count;i++){
    int q=p+32+8*i,rel=b.I(q);uint w=b.U32(q+4);int offset=(int)((w>>22)&511);bool alternate=(w&0x80000000u)!=0;
    Bin.Require(offset<stride,"MFX input offset candidate exceeds stride");
    elements[i]=new ShaderInputElement{name=Name(b,st,rel),nameOffset=st+rel,descriptorOffset=q,packedWord=unchecked((int)w),byteOffsetCandidate=offset,formatWord=(int)(w&0x3fffff),semanticIndexCandidate=(int)(w&63),alternateStreamCandidate=alternate};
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
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"MFX shader package");if(records.Length==0){t.Add(0,"Unresolved envelope","opaque",0,bytes.Length,"Opaque",status);return t;}t.Add(0,"Header and offset table","table",0,24+4*records.Length,"Framed",records.Length+" named records");int tab=t.Add(0,"Shader records","table",records[0].offset,stringOffset-records[0].offset,"Framed");var recordNodes=new int[records.Length+1];foreach(var r in records){int n=t.Add(tab,r.slot+" — "+r.name,"shader record",r.offset,r.length,"Partial",$"Handle {SourceTree.Hex(unchecked((uint)r.handleWord))}; type byte {r.typeCode}");recordNodes[r.slot]=n+1;t.Nodes[n].typeCode=r.typeCode;t.Add(n,"Original name","string",r.nameOffset,Encoding.UTF8.GetByteCount(r.name)+1,"Decoded",r.name);if(r.inputElements.Length>0){int a=t.Add(n,"Input layout header","input header",r.offset+24,8,"Partial",$"Stride {r.inputStride}; {r.inputElements.Length} descriptors");foreach(var el in r.inputElements){int k=t.Add(a,el.name,"input element",el.descriptorOffset,8,"Partial",$"Byte offset candidate {el.byteOffsetCandidate}; format {SourceTree.Hex((uint)el.formatWord)}; index candidate {el.semanticIndexCandidate}; alternate stream flag {el.alternateStreamCandidate}");t.Add(k,"Semantic name","string",el.nameOffset,Encoding.UTF8.GetByteCount(el.name)+1,"Decoded",el.name);}}if(r.members.Length>0){foreach(var m in r.members){int k=t.Add(n,m.name,"constant descriptor",m.descriptorOffset,28,"Partial",$"Word {m.wordOffset}; {(m.shapeCandidate?m.wordCount+" candidate words":"unresolved shape")}; bounded {m.boundedWordCount} words; type {SourceTree.Hex(unchecked((uint)m.typeWord))}");t.Add(k,"Default value words","constant words",r.defaultValueOffset+4*m.wordOffset,4*(m.shapeCandidate?m.wordCount:m.boundedWordCount),m.shapeCandidate?"Framed":"Opaque");} }if(r.function!=null)FunctionTree(t,n,r.function,r);if(r.technique!=null)TechniqueTree(t,n,r.technique);if(r.renderState!=null){var state=r.renderState;int a=t.Add(n,"Packed render state","render state",state.payloadOffset,state.words.Length*4,"Framed","Original words; candidate fields are name-correlated, not runtime API enums");for(int i=0;i<state.words.Length;i++)t.Add(a,"Word "+i,"state word",state.payloadOffset+4*i,4,"Decoded",SourceTree.Hex(unchecked((uint)state.words[i])));if(r.typeCode==4){t.Add(a,"Blend candidates","state bits",state.payloadOffset,4,"Partial",$"Enable bit {state.blendEnableBitCandidate}; alpha-to-coverage bit {state.alphaToCoverageBitCandidate}; source code {state.sourceFactorCodeCandidate}; destination code {state.destinationFactorCodeCandidate}; operation code {state.blendOperationCodeCandidate}");if(state.colourWriteMaskCandidates.Length==8)t.Add(a,"Colour write mask candidates","state bits",state.payloadOffset+8,8,"Partial",string.Join(", ",state.colourWriteMaskCandidates));}else if(r.typeCode==5)t.Add(a,"Depth candidates","state bits",state.payloadOffset,4,"Partial",$"Enable bit {state.depthEnableBitCandidate}; write bit {state.depthWriteBitCandidate}");else if(r.typeCode==6)t.Add(a,"Signed depth bias candidate","state word",state.payloadOffset+4,4,"Partial",state.rasterDepthBiasCandidate.ToString());else if(state.samplerExtraLength>0)t.Add(a,"Extended sampler payload","opaque",state.samplerExtraOffset,state.samplerExtraLength,"Opaque");}t.Add(n,"Original record payload","opaque",r.offset+24,r.length-24,"Opaque","Uninterpreted fields retained");}t.Add(0,"String table","table",stringOffset,bytes.Length-stringOffset,"Framed");foreach(var node in t.Nodes)if(node.kind=="shader handle"){var target=Resolve(unchecked((int)node.integer),2);if(target!=null)node.targetNode=recordNodes[target.slot];}return t;}
 }
}
