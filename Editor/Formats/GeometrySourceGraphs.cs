using System;
using System.Collections.Generic;
namespace UnityMT {
 [Serializable] public sealed class SourceRecordWindow {
  public string role; public int offset,stride,count,declaredCount;
  public byte[] Record(byte[] snapshot,int index){if(index<0||index>=count)throw new ArgumentOutOfRangeException(nameof(index));return new Bin(snapshot).Slice(checked(offset+index*stride),stride);}
 }
 [Serializable] public sealed class CollisionSourceGraph {
  public bool complete; public string diagnostic; public int sourceEnd;
  public int[] headerWords=Array.Empty<int>();
  public SourceRecordWindow[] windows=Array.Empty<SourceRecordWindow>();
  internal static CollisionSourceGraph Build(byte[] bytes){
   var g=new CollisionSourceGraph();var b=new Bin(bytes);int len=bytes.Length,p=0;var windows=new List<SourceRecordWindow>();
   CollisionSourceGraph Stop(string reason){g.windows=windows.ToArray();g.sourceEnd=p;g.diagnostic=reason;return g;}
   int h=Math.Min(len,84)/4;g.headerWords=new int[h];for(int i=0;i<h;i++)g.headerWords[i]=unchecked((int)b.U32(i*4));
   if(len<84||b.U32(0)!=0xff434253u||b.U32(4)!=0x77df43d8u||b.U32(8)!=0||b.U32(12)!=0)return Stop("Unsupported or truncated SBC header/division");
   p=84;int np=b.U16(16),nm=b.U16(18),nl=unchecked((int)b.U32(20)),nt=unchecked((int)b.U32(24)),nv=unchecked((int)b.U32(28));
   bool Table(string role,int stride,int declared){if(declared<0)return false;int count=Math.Min(declared,(len-p)/stride);windows.Add(new SourceRecordWindow{role=role,offset=p,stride=stride,count=count,declaredCount=declared});p+=count*stride;return count==declared;}
   if(!Table("Part descriptor",80,np))return Stop("Truncated parts");
   for(int i=0;i<=np;i++){
    if(len-p<64||b.U32(p)!=0x43485642u||b.U32(p+4)!=0x77b17b24u)return Stop("Unresolved BVHC header");
    int kind=unchecked((int)b.U32(p+8)),count=unchecked((int)b.U32(p+48));if(kind!=1&&kind!=2)return Stop("Unknown BVHC kind");
    if(!Table("BVHC header",64,1)||!Table("BVHC kind "+kind+" node",kind==1?112:80,count))return Stop("Truncated or invalid BVHC node count");
   }
   if(!Table("Triangle",32,nt)||!Table("Vertex",16,nv)||!Table("Material",32,nm)||!Table("Link",10,nl))return Stop("Truncated or invalid payload table");
   g.windows=windows.ToArray();g.sourceEnd=p;g.complete=p==len;g.diagnostic=g.complete?null:"Unresolved SBC tail";return g;
  }
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"Collision source data");t.CollisionGraph=this;t.Add(0,"Original header","header",0,Math.Min(84,bytes.Length),"Partial",diagnostic);foreach(var w in windows)t.Add(0,w.role,"collision records",w.offset,w.count*w.stride,"Partial",$"{w.count}/{w.declaredCount} records; stride {w.stride}");if(sourceEnd<bytes.Length)t.Add(0,"Unresolved bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",diagnostic);return t;}
 }
 [Serializable] public sealed class TextureMipSource {
  public int face,mip,tableOffset,offsetWord,expectedSize=-1,availableSize=-1;
  public bool bounded;
 }
 [Serializable] public sealed class TextureSourceGraph {
  public int width,height,mips,faces,format,tableOffset,declaredEntries;
  public string nativeFormatNameCandidate,storageFamilyCandidate,logicalDecodeStatus;
  public bool nativeSrgbNameCandidate;
  public string pcStorageEvidence,pcChannelEvidence;
  public int[] headerWords=Array.Empty<int>(),cubemapWords=Array.Empty<int>();
  public TextureMipSource[] entries=Array.Empty<TextureMipSource>();
  public bool complete; public string diagnostic;
  internal static TextureSourceGraph Build(byte[] bytes){var g=new TextureSourceGraph();var b=new Bin(bytes);int len=bytes.Length;
   int h=Math.Min(16,len)/4;g.headerWords=new int[h];for(int i=0;i<h;i++)g.headerWords[i]=unchecked((int)b.U32(4*i));
   if(len<16||b.Text(0,4)!="TEX"){g.diagnostic="Unsupported or truncated TEX header";return g;}
   uint x=b.U32(8);g.width=(int)(x>>6&8191);g.height=(int)(x>>19);g.mips=(int)(x&63);g.faces=b.B(12);g.format=b.B(13);
   switch(g.format){
    case 0x0e:g.nativeFormatNameCandidate="R32_FLOAT";g.storageFamilyCandidate="32-bit scalar";break;
    case 0x13:g.nativeFormatNameCandidate="BC1_UNORM";g.storageFamilyCandidate="8-byte blocks";break;
    case 0x14:g.nativeFormatNameCandidate="BC1_UNORM_SRGB";g.storageFamilyCandidate="8-byte blocks";break;
    case 0x18:g.nativeFormatNameCandidate="BC3_UNORM_SRGB";g.storageFamilyCandidate="16-byte blocks";break;
    case 0x19:g.nativeFormatNameCandidate="BCX_GRAYSCALE";g.storageFamilyCandidate="8-byte blocks";break;
    case 0x1f:g.nativeFormatNameCandidate="BCX_NM2";g.storageFamilyCandidate="16-byte blocks";break;
    case 0x28:g.nativeFormatNameCandidate="B8G8R8A8_UNORM_SRGB";g.storageFamilyCandidate="32-bit texel";break;
    case 0x2b:g.nativeFormatNameCandidate="BCX_YCCA_SRGB";g.storageFamilyCandidate="16-byte blocks";break;
   }
   g.nativeSrgbNameCandidate=g.nativeFormatNameCandidate!=null&&g.nativeFormatNameCandidate.EndsWith("_SRGB",StringComparison.Ordinal);
   g.logicalDecodeStatus=g.nativeFormatNameCandidate==null?"Original format code; native name not mapped":"PS4 native name candidate; PC logical channel conversion and runtime texture flags unresolved";
   if(g.faces!=1&&g.faces!=6){g.diagnostic="Unknown face table layout";return g;}
   g.tableOffset=g.faces==6?124:16;if(g.faces==6){g.cubemapWords=new int[Math.Min(108,len-16)/4];for(int i=0;i<g.cubemapWords.Length;i++)g.cubemapWords[i]=unchecked((int)b.U32(16+4*i));}
   g.declaredEntries=g.faces*g.mips;int tableEnd=g.tableOffset+4*g.declaredEntries;
   int count=Math.Min(g.declaredEntries,Math.Max(0,len-g.tableOffset)/4);g.entries=new TextureMipSource[count];
   bool bc1=g.format==0x13||g.format==0x14||g.format==0x19,raw=g.format==0x28||g.format==0x0e,known=bc1||raw||g.format==0x18||g.format==0x1f||g.format==0x2b;
   bool validDimensions=g.width>0&&g.height>0&&g.mips>0&&g.mips<=1+(int)Math.Floor(Math.Log(Math.Max(g.width,g.height),2));
   bool exact=count==g.declaredEntries&&count>0&&known&&validDimensions;long cursor=tableEnd;
   for(int i=0;i<count;i++){int at=g.tableOffset+4*i,offset=unchecked((int)b.U32(at)),mip=i%g.mips;var r=new TextureMipSource{face=i/g.mips,mip=mip,tableOffset=at,offsetWord=offset};g.entries[i]=r;
    if(known&&validDimensions){int w=Math.Max(1,g.width>>mip),hh=Math.Max(1,g.height>>mip);r.expectedSize=raw?w*hh*4:(w+3)/4*((hh+3)/4)*(bc1?8:16);}
    int next=i+1<count?unchecked((int)b.U32(at+4)):len;
    // An incomplete offset table cannot establish payload windows.
    if(count==g.declaredEntries&&offset>=tableEnd&&offset<=len&&next>=offset&&next<=len){r.bounded=true;r.availableSize=next-offset;}
    exact &= r.bounded&&offset==cursor&&r.availableSize==r.expectedSize;cursor+=Math.Max(0,r.expectedSize);
   }
   g.complete=exact&&cursor==len;
   // Cross-version names are not PC GPU storage identifiers. Restrict the
   // independent original-file evidence to the observed PC header profile.
   if(g.complete&&b.U16(4)==0x209d&&g.faces==1){
    if(g.format==0x19){g.pcStorageEvidence="BC1-like grayscale (PC sampled blocks)";g.pcChannelEvidence="Near-grayscale RGB; original shaders use G or RGB, not universally R";}
    if(g.format==0x1f){g.pcStorageEvidence="BC3/DXT5nm (PC sampled blocks)";g.pcChannelEvidence="Normal X from A, Y from G; observed XY = 2*(AG-127/255); Z safeguard varies by shader; tangent convention unresolved";}
    if(g.pcStorageEvidence!=null)g.logicalDecodeStatus="PC original-file and shader evidence; no automatic colour/normal conversion";
   }
   g.diagnostic=g.complete?null:"Unsupported format or unresolved mip layout; offsets retained";return g;
  }
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"Texture source data");t.TextureGraph=this;t.Add(0,"Original header","header",0,Math.Min(16,bytes.Length),"Partial",$"{width}x{height}; {faces} faces; {mips} mips; format 0x{format:X2} ({nativeFormatNameCandidate??"unresolved"}); {diagnostic}");if(cubemapWords.Length>0)t.Add(0,"Cubemap metadata","opaque",16,cubemapWords.Length*4,"Opaque");foreach(var r in entries){int n=t.Add(0,$"Face {r.face} mip {r.mip}","mip offset",r.tableOffset,4,"Partial",$"Offset {unchecked((uint)r.offsetWord):X8}; expected size {r.expectedSize}; bounded size {r.availableSize}");if(r.bounded)t.Add(n,"Original mip bytes","pixel payload",r.offsetWord,r.availableSize,"Partial");}return t;}
 }
}
