using System;
using System.Collections.Generic;
using System.Text;
namespace UnityMT {
 [Serializable] public sealed class Effect2dPathCandidate {
  public int offset,length=64,declaredOffsetWord;
  public string name,classCandidate,text;
  public bool terminated,utf8;
 }
 [Serializable] public sealed class Effect2dBlock {
  public int offset,length,node,roleMask,referenceCount;
 }
 [Serializable] public sealed class Effect2dSourceGraph {
  public int versionWord,declaredEntriesWord,baseFpsWord,sourceEnd;
  public bool envelopeMatches,descriptorTableFramed,spanCandidatesFramed;
  public string status;
  public int[] headerWords=Array.Empty<int>(),unitWords=Array.Empty<int>();
  public Effect2dPathCandidate[] unitPaths=Array.Empty<Effect2dPathCandidate>();
  public EffectIndexRecord[] entries=Array.Empty<EffectIndexRecord>();
  public Effect2dBlock[] blocks=Array.Empty<Effect2dBlock>();
  // Candidate source layout from reconstructed Season 2 rEffect2D::load and
  // setupResourceInfo; E2D_INDEX follows 448 bytes of E2D_UNIT. Not PC parity.
  internal static Effect2dSourceGraph Build(byte[] bytes){
   var g=new Effect2dSourceGraph{status="Unresolved E2D header"};var b=new Bin(bytes);
   int W(int p)=>unchecked((int)b.U32(p));
   int[] Words(int p,int n){var a=new int[n];for(int j=0;j<n;j++)a[j]=W(p+4*j);return a;}
   g.headerWords=Words(0,Math.Min(32,bytes.Length)/4);
   if(bytes.Length<32||b.U32(0)!=0x00443245u)return g;
   g.versionWord=W(4);g.declaredEntriesWord=W(12);g.baseFpsWord=W(16);
   if(g.versionWord!=0x20120306||b.U32(8)!=bytes.Length-32)return g;
   g.envelopeMatches=true;g.sourceEnd=32;
   const int unit=448,header=32;
   int count=g.declaredEntriesWord;
   if(count<0||count>30000||unit+16L*count>bytes.Length-header){g.status="Unresolved E2D unit/index candidate";return g;}
   g.unitWords=Words(header,16);
   string[] names={"RTBaseMapPath","RTNormalMapPath","RTMaskMapPath","BackBaseMapPath","BackNormalMapPath","BackMaskMapPath"};
   var utf8=new UTF8Encoding(false,true);g.unitPaths=new Effect2dPathCandidate[6];
   for(int i=0;i<6;i++){
    int p=header+64+64*i,q=p;while(q<p+64&&bytes[q]!=0)q++;
    var path=new Effect2dPathCandidate{offset=p,name=names[i],classCandidate=i<3?"rRenderTargetTexture":"rTexture",declaredOffsetWord=b.U16(header+36+2*i),terminated=q<p+64};
    if(path.terminated){try{path.text=utf8.GetString(bytes,p,q-p);path.utf8=true;}catch(DecoderFallbackException){}}
    g.unitPaths[i]=path;
   }
   int tableEnd=unit+16*count;g.descriptorTableFramed=true;g.sourceEnd=header+tableEnd;
   var offsets=new SortedDictionary<int,Effect2dBlock>();bool valid=true;
   g.entries=new EffectIndexRecord[count];
   for(int i=0;i<count;i++){
    int p=header+unit+16*i;var row=new EffectIndexRecord{index=i,offset=p,rawWords=Words(p,4),offsetWords=new int[4],typeWords=new int[4],blockNodes=new int[4]};g.entries[i]=row;
    for(int j=0;j<4;j++){
     uint raw=unchecked((uint)row.rawWords[j]);int off=(int)(raw>>8);row.offsetWords[j]=off;row.typeWords[j]=(int)(raw&255);
     if(off==0)continue;
     if(off<tableEnd||off>=bytes.Length-header){valid=false;continue;}
     if(!offsets.TryGetValue(off,out var block))offsets.Add(off,block=new Effect2dBlock{offset=header+off});
     block.roleMask|=1<<j;block.referenceCount++;
    }
   }
   if(!valid){g.status="E2D descriptor candidates retained; invalid offset suppresses all span interpretation";return g;}
   var rows=new List<Effect2dBlock>(offsets.Values);
   for(int i=0;i<rows.Count;i++)rows[i].length=(i+1<rows.Count?rows[i+1].offset:bytes.Length)-rows[i].offset;
   g.blocks=rows.ToArray();g.spanCandidatesFramed=true;
   g.status="Bounded earlier-source unit/index and shared spans; subclass and PC semantics unverified";return g;
  }
  internal SourceTree Tree(byte[] bytes){
   var t=new SourceTree(bytes,"2D effect source candidate");t.Effect2dGraph=this;
   if(!envelopeMatches){t.Add(0,"Unresolved original bytes","opaque",0,bytes.Length,"Opaque",status);return t;}
   t.Add(0,"E2D header candidate","header",0,32,"Partial",status);
   if(!descriptorTableFramed){if(sourceEnd<bytes.Length)t.Add(0,"Unresolved payload","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",status);return t;}
   int unit=t.Add(0,"E2D_UNIT candidate","effect2d unit",32,448,"Partial");
   t.Add(unit,"Original unit words","opaque",32,64,"Opaque");
   foreach(var path in unitPaths)t.Add(unit,path.name,"effect2d path candidate",path.offset,path.length,"Partial",path.utf8?path.text:"Unresolved text");
   int table=t.Add(0,"E2D_INDEX candidate","table",480,16*entries.Length,"Partial");
   foreach(var row in entries){
    int n=t.Add(table,"Entry "+row.index,"effect2d entry",row.offset,16,"Partial");row.node=n+1;t.Nodes[n].objectId=row.index;
    for(int j=0;j<4;j++){int k=t.Add(n,"Role "+j,"effect2d offset",row.offset+4*j,4,"Partial",SourceTree.Hex(unchecked((uint)row.rawWords[j])));t.Nodes[k].integer=row.offsetWords[j];t.Nodes[k].typeCode=row.typeWords[j];}
   }
   if(!spanCandidatesFramed){if(sourceEnd<bytes.Length)t.Add(0,"Unresolved parameter bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",status);return t;}
   var map=new Dictionary<int,int>();int first=blocks.Length==0?bytes.Length:blocks[0].offset;
   if(first>sourceEnd)t.Add(0,"Unreferenced original bytes","opaque",sourceEnd,first-sourceEnd,"Opaque");
   foreach(var block in blocks){int n=t.Add(0,"Block +0x"+(block.offset-32).ToString("x"),"effect2d block",block.offset,block.length,"Opaque","Offset-bounded candidate span");block.node=n+1;map.Add(block.offset-32,n+1);}
   foreach(var row in entries)for(int j=0;j<4;j++)if(map.TryGetValue(row.offsetWords[j],out int target)){row.blockNodes[j]=target;t.Nodes[row.node+j].targetNode=target;}
   return t;
  }
 }
}
