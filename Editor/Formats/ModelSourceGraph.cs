using System;
using System.IO;
namespace UnityMT {
 // Source-only v210 framing. Offsets refer to the exact imported byte snapshot.
 // No triangle, hierarchy, material, or layout acceptance gate is required to retain a record.
 // Indexed source views: aliases share the same byte window; no per-vertex asset duplication.
 [Serializable] public sealed class ModelVertexAttribute {
  public string name,encoding; public int descriptorOffset,offset,componentBytes,componentCount;
  public int ByteWidth => componentBytes*componentCount;
  internal static ModelVertexAttribute Create(ShaderInputElement e,int stride){
   if(e.alternateStreamCandidate)return null;
   int size,count;string kind;
   switch(e.formatWord & ~63){
    case 0x1840: if(e.name!="Position")return null;size=4;count=3;kind="float32";break;
    case 0x1940: if(e.name!="Position")return null;size=2;count=3;kind="quantized uint16 words";break;
    case 0x1080: if(e.name!="Joint"&&e.name!="TexCoord"&&!e.name.StartsWith("UV_",StringComparison.Ordinal))return null;size=2;count=2;kind=e.name=="Joint"?"joint uint16 words (encoding unresolved)":"half candidate";break;
    case 0x8c0: if(e.name!="Joint")return null;size=2;count=1;kind="joint uint16 word";break;
    case 0x940: if(e.name!="Weight")return null;size=2;count=1;kind="weight uint16 word (encoding unresolved)";break;
    case 0xac0: if(e.name!="Normal")return null;size=4;count=1;kind="packed normal word (encoding unresolved)";break;
    case 0x1a40: case 0x1b40: size=1;count=3;kind="raw bytes";break;
    case 0xa40: case 0xa80: size=1;count=1;kind="raw byte";break;
    case 0x2240: size=1;count=4;kind="raw bytes";break;
    case 0x2200: case 0x4200: if(e.name!="Joint")return null;size=1;count=(e.formatWord&~63)==0x2200?4:8;kind="joint byte candidates";break;
    case 0x41080: case 0x141080: if(e.name!="Weight")return null;size=2;count=2;kind="weight uint16 words (encoding unresolved)";break;
    case 0x42280: if(e.name!="Weight")return null;size=1;count=4;kind="weight byte candidates";break;
    default:return null;
   }
   if(e.byteOffsetCandidate<0||e.byteOffsetCandidate+size*count>stride)return null;
   return new ModelVertexAttribute{name=e.name,encoding=kind,descriptorOffset=e.descriptorOffset,offset=e.byteOffsetCandidate,componentBytes=size,componentCount=count};
  }
  internal uint[] ReadWords(byte[] source,ModelSourceGroup group,int vertex){
   var b=new Bin(source);Bin.Require(vertex>=0&&vertex<group.vertexCount&&group.vertexOffset>=0&&offset>=0&&componentCount>0&&componentCount<=8&&(componentBytes==1||componentBytes==2||componentBytes==4)&&ByteWidth<=group.stride-offset,"Invalid attribute view");
   long p=(long)group.vertexOffset+(long)vertex*group.stride+offset;
   Bin.Require(p+ByteWidth<=(long)group.vertexOffset+group.vertexLength,"Attribute exceeds vertex window");b.Range(p,ByteWidth);var words=new uint[componentCount];for(int i=0;i<words.Length;i++){int q=(int)p+i*componentBytes;words[i]=componentBytes==1?b.B(q):componentBytes==2?b.U16(q):b.U32(q);}return words;
  }
  internal float[] ReadFiniteValues(byte[] source,ModelSourceGroup group,int vertex){
   if(encoding!="float32"&&encoding!="half candidate")return null;
   var words=ReadWords(source,group,vertex);var values=new float[words.Length];try{for(int i=0;i<values.Length;i++){uint w=words[i];if(encoding=="float32"){values[i]=BitConverter.Int32BitsToSingle(unchecked((int)w));if(float.IsNaN(values[i])||float.IsInfinity(values[i]))return null;}else{int exp=(int)(w>>10&31),fraction=(int)(w&1023);if(exp==31)return null;values[i]=(float)((w>=32768?-1:1)*(exp==0?fraction*Math.Pow(2,-24):(1+fraction/1024.0)*Math.Pow(2,exp-15)));}}return values;}catch(OverflowException){return null;}
  }
 }
 [Serializable] public sealed class ModelSourceGroup {
  public int index,offset,vertexCount,stride,declaration,materialIndex;
  public long sourceFirst,baseVertex,bufferOffset,layoutHash,indexFirst,indexCount;
  public int[] descriptorWords;
  public int vertexOffset=-1,vertexLength,indexOffset=-1,indexLength;
  public int[] indices,quantizedPosition,candidateBoneSlots;
  public float[] positions,uv0,uv1;
  public int uv0Offset=-1,uv1Offset=-1;
  public string channelStatus;
  public string pcInputLayoutName,pcInputLayoutStatus;
  public ShaderInputElement[] pcInputElements=Array.Empty<ShaderInputElement>();
  public ModelVertexAttribute[] pcAttributeViews=Array.Empty<ModelVertexAttribute>();
 }
 [Serializable] public sealed class ModelSourceBone {
  public int index,offset,id,parentSlot,aux0,aux1,matrix0Offset,matrix1Offset;
  public int[] descriptorWords,matrix0Words,matrix1Words;
  public float[] parameters,matrix0,matrix1;
 }
 [Serializable] public sealed class ModelSourceGraph {
  public int version,sourceLength,boneCount,groupCount,materialCount;
  public int[] headerWords,boneIdLookup;
  public int skeletonOffset,groupStorageOffset,materialOffset,meshOffset,vertexOffset,indexOffset,declaredEnd;
  public string[] materialNames;
  public ModelSourceBone[] bones=Array.Empty<ModelSourceBone>();
  public ModelSourceGroup[] groups=Array.Empty<ModelSourceGroup>();
  public string skeletonStatus,tableStatus,shaderPackageSha256;
  internal void BindShaderPackage(ShaderPackageSourceGraph package,string sha256){
   shaderPackageSha256=package==null?null:sha256;
   foreach(var g in groups){if(g==null)continue;g.pcInputLayoutName=null;g.pcInputElements=Array.Empty<ShaderInputElement>();g.pcAttributeViews=Array.Empty<ModelVertexAttribute>();g.pcInputLayoutStatus="No matching layout";
    var r=package?.Resolve(unchecked((int)g.layoutHash),137);if(r==null)continue;g.pcInputLayoutName=r.name;
    if(r.inputElements.Length==0||r.inputStride!=g.stride){g.pcInputLayoutStatus="Layout matched; descriptor expansion or stride mismatch";continue;}
    g.pcInputElements=r.inputElements;
    var views=new System.Collections.Generic.List<ModelVertexAttribute>();foreach(var e in r.inputElements){var view=ModelVertexAttribute.Create(e,g.stride);if(view!=null)views.Add(view);}g.pcAttributeViews=views.ToArray();g.pcInputLayoutStatus="Exact PC handle and stride; original semantic names; offset/format interpretation candidate";
   }
  }
  static int[] Words(Bin b,int p,int n){var a=new int[n];for(int i=0;i<n;i++)a[i]=unchecked((int)b.U32(p+4*i));return a;}
  static float[] Floats(Bin b,int p,int n){try{var a=new float[n];for(int i=0;i<n;i++)a[i]=b.F(p+4*i);return a;}catch(InvalidDataException){return null;}}
  internal static ModelSourceGraph Build(byte[] bytes){
   var b=new Bin(bytes);ModelSourceGraph r;
   try{b.Magic("MOD");b.Range(0,132);if(b.U16(4)!=210)return null;
    r=new ModelSourceGraph{version=210,sourceLength=bytes.Length,boneCount=b.U16(6),groupCount=b.U16(8),materialCount=b.U16(10),headerWords=Words(b,0,33),skeletonOffset=b.I(36),groupStorageOffset=b.I(40),materialOffset=b.I(44),meshOffset=b.I(48),vertexOffset=b.I(52),indexOffset=b.I(56),declaredEnd=b.I(60)};
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException){return null;}
   // Physical framing only; invalid remaps, hierarchy cycles, nonfinite values and nonrigid matrices remain inspectable.
   try{int n=r.boneCount;if(n>0){int p=r.skeletonOffset;long size=152L*n+256;b.Range(p,size);Bin.Require(p>=132&&p+size==r.groupStorageOffset,"Unresolved skeleton framing");int m=p+24*n;var bones=new ModelSourceBone[n];for(int i=0;i<n;i++){int q=p+24*i,a=m+64*i,c=m+64*(n+i);bones[i]=new ModelSourceBone{index=i,offset=q,id=b.B(q),parentSlot=b.B(q+1),aux0=b.B(q+2),aux1=b.B(q+3),matrix0Offset=a,matrix1Offset=c,descriptorWords=Words(b,q,6),matrix0Words=Words(b,a,16),matrix1Words=Words(b,c,16),parameters=Floats(b,q+4,5),matrix0=Floats(b,a,16),matrix1=Floats(b,c,16)};}r.bones=bones;r.boneIdLookup=new int[256];for(int i=0;i<256;i++)r.boneIdLookup[i]=b.B(m+128*n+i);r.skeletonStatus="Framed; hierarchy and matrix semantics not validated";}else r.skeletonStatus="No bones declared";
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException){r.skeletonStatus=e.Message;}
   try{int no=r.materialOffset,mo=r.meshOffset,vo=r.vertexOffset,io=r.indexOffset,end=r.declaredEnd;b.Range(no,128L*r.materialCount);b.Range(mo,48L*r.groupCount);b.Range(vo,io-(long)vo);b.Range(io,end-(long)io);Bin.Require(no>=132&&mo>=no+128L*r.materialCount&&vo>=mo+48L*r.groupCount,"MOD table overlap");
    r.materialNames=new string[r.materialCount];for(int i=0;i<r.materialCount;i++)r.materialNames[i]=b.Text(no+128*i,128);
    r.groups=new ModelSourceGroup[r.groupCount];long budget=bytes.Length; // Bound aggregate channel decoding even when descriptors alias storage.
    for(int i=0;i<r.groups.Length;i++){int p=mo+48*i;var g=new ModelSourceGroup{index=i,offset=p,vertexCount=b.U16(p+2),stride=b.B(p+10),declaration=b.B(p+11),materialIndex=(int)((b.U32(p+4)>>12)&4095),sourceFirst=b.U32(p+12),bufferOffset=b.U32(p+16),layoutHash=b.U32(p+20),indexFirst=b.U32(p+24),indexCount=b.U32(p+28),baseVertex=b.U32(p+32),descriptorWords=Words(b,p,12),channelStatus="Opaque vertex layout"};r.groups[i]=g;
     long v=g.bufferOffset+(g.sourceFirst+g.baseVertex)*g.stride,len=(long)g.vertexCount*g.stride,ix=2*g.indexFirst,il=2*g.indexCount;
     if(ix<=end-(long)io&&il<=end-(long)io-ix){g.indexOffset=io+(int)ix;g.indexLength=(int)il;if(il<=budget){budget-=il;g.indices=new int[(int)g.indexCount];for(int j=0;j<g.indices.Length;j++)g.indices[j]=b.U16(g.indexOffset+2*j);}}
     if(g.stride==0||v>io-(long)vo||len>io-(long)vo-v){g.channelStatus="Invalid vertex window";continue;}g.vertexOffset=vo+(int)v;g.vertexLength=(int)len;
     if(len>budget){g.channelStatus="Channel expansion budget; raw window retained";continue;}budget-=len;
     bool rigid=r.boneCount>0&&((g.layoutHash==0xa8fab018&&g.stride==20)||(g.layoutHash==0xb0983013&&g.stride==12));
     if(rigid){g.quantizedPosition=new int[g.vertexCount*3];g.candidateBoneSlots=new int[g.vertexCount];for(int j=0;j<g.vertexCount;j++){int q=g.vertexOffset+j*g.stride;for(int k=0;k<3;k++)g.quantizedPosition[3*j+k]=b.U16(q+2*k);g.candidateBoneSlots[j]=b.U16(q+6);}if(g.stride==20)g.uv0Offset=16;g.channelStatus="Quantized words; bone slot candidate";}
     else if(r.boneCount==0){switch(g.layoutHash){case 0xa7d7d036:if(g.stride==20)g.uv0Offset=16;break;case 0x207d6037:if(g.stride==24)g.uv0Offset=16;break;case 0xd8297028:if(g.stride==24)g.uv0Offset=20;break;case 0xa14e003c:case 0x49b4f029:case 0x5e7f202c:if(g.stride==28)g.uv0Offset=20;break;case 0x926fd02e:case 0x9399c033:if(g.stride==32){g.uv0Offset=20;g.uv1Offset=24;}break;}
      if(g.uv0Offset>=0){try{var a=new float[g.vertexCount*3];for(int j=0;j<g.vertexCount;j++)for(int k=0;k<3;k++)a[3*j+k]=b.F(g.vertexOffset+j*g.stride+4*k);g.positions=a;}catch(InvalidDataException){/* raw bits retained */}g.channelStatus="Known static layout; source coordinates";}}
     float[] UV(int offset){if(offset<0)return null;try{var a=new float[g.vertexCount*2];for(int j=0;j<g.vertexCount;j++)for(int k=0;k<2;k++)a[j*2+k]=b.H(g.vertexOffset+j*g.stride+offset+2*k);return a;}catch(InvalidDataException){return null;}}
     g.uv0=UV(g.uv0Offset);g.uv1=UV(g.uv1Offset);
    }r.tableStatus="Framed; individual windows and layouts may be unresolved";
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException){r.tableStatus=e.Message;}
   return r;
  }
 }
}
