using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 // Strict source framing, independent of Unity projection. Only the path-bearing
 // primitive and model layouts are offered for explicit, single-entry authoring.
 internal sealed class ParticlePreviewEntry {
  internal int Index,ParticleType,GeneratorType,LifeType,MoveType,JointIndex,ParticleOffset,ParticleLength;
  internal int ParticleLimit,SetCount,SetRange,LoopCount,LoopRange,Appear,Keep,Vanish;
  internal int SetFrame,SetFrameRange,IntervalFrame,IntervalFrameRange,AppearRange,KeepRange,VanishRange;
  internal float SetFrameDist,IntervalFrameDist;
  internal uint LifeFlags;
  // Nominal authoring aid, not the original emitter or lifetime evaluator.
  // Only unheld type-1 lifetime records, without distance timing or nested flags.
  internal bool TryNominalTiming(float fps,out float delay,out float lifetime){
   delay=lifetime=0;
   if(float.IsNaN(fps)||float.IsInfinity(fps)||fps<1||fps>240||LifeType!=1||LifeFlags!=0||SetFrameDist!=0||IntervalFrameDist!=0)return false;
   int total=Appear+Keep+Vanish;
   if(total<=0)return false;
   delay=SetFrame/fps;lifetime=total/fps;return true;
  }
  // Inclusive source frame bounds; not a claim about RNG distribution or correlation.
  internal bool TryTimingBounds(float fps,out float delayMin,out float delayMax,out float lifeMin,out float lifeMax){
   delayMin=delayMax=lifeMin=lifeMax=0;
   if(!TryNominalTiming(fps,out delayMin,out lifeMin))return false;
   delayMax=(SetFrame+SetFrameRange)/fps;
   lifeMax=(Appear+AppearRange+Keep+KeepRange+Vanish+VanishRange)/fps;
   return true;
  }
  internal float ScaleBase,ScaleRange;
  internal string ResourcePath;
  internal bool Model=>ParticleType==5;
  internal static List<ParticlePreviewEntry> Read(byte[] data){
   var b=new Bin(data);b.Magic("EFL");var tree=OtherResources.Build(data);
   var spans=tree.Nodes.Where(n=>n.kind=="parameter block").ToDictionary(n=>n.offset,n=>n.length);
   var rows=new List<ParticlePreviewEntry>();int count=b.U16(16),joints=b.U16(18);
   for(int i=0;i<count;i++){
    int at=48+16*i;uint a=b.U32(at),c=b.U32(at+4),d=b.U32(at+8),e=b.U32(at+12);
    int g=48+(int)(a>>8),p=48+(int)(c>>8),l=48+(int)(d>>8),type=(int)(c&255),life=(int)((d>>4)&15);
    if(type!=0&&type!=1&&type!=5)continue;
    if((a&255)>=joints||!spans.TryGetValue(g,out int gs)||gs!=192||!spans.TryGetValue(p,out int ps)||ps<(type==5?144:368)||!spans.TryGetValue(l,out int ls)||ls!=16||(life!=1&&life!=2))continue;
    int pathAt=p+(type==5?80:112);string prefix=type==5?"effect/mod/":"effect/tex/";
    // Require a typed field produced by the existing bounded schema decoder,
    // not a string found by generic path scanning.
    var path=tree.Nodes.FirstOrDefault(n=>n.offset==pathAt&&n.kind=="effect path field"&&n.resourceClass==(type==5?"rModel":"rTexture"));
    if(path==null||string.IsNullOrEmpty(path.resourcePath)||!path.resourcePath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
    int limit=b.U16(g+12),set=b.U16(g+72);if(limit==0||limit>10000||set==0||set>limit)continue;
    float scale,range,sd,id;try{scale=b.F(p+40);range=b.F(p+44);sd=b.F(g+88);id=b.F(g+92);}catch(System.IO.InvalidDataException){continue;}
    if(scale<=0||range<0)continue;
    rows.Add(new ParticlePreviewEntry{Index=i,ParticleType=type,GeneratorType=(int)(d&15),LifeType=life,MoveType=(int)(e&15),JointIndex=(int)(a&255),ParticleOffset=p,ParticleLength=ps,ParticleLimit=limit,SetCount=set,SetRange=b.U16(g+74),LoopCount=b.U16(g+76),LoopRange=b.U16(g+78),SetFrame=b.U16(g+80),SetFrameRange=b.U16(g+82),IntervalFrame=b.U16(g+84),IntervalFrameRange=b.U16(g+86),SetFrameDist=sd,IntervalFrameDist=id,Appear=b.U16(l),AppearRange=b.U16(l+2),Keep=b.U16(l+4),KeepRange=b.U16(l+6),Vanish=b.U16(l+8),VanishRange=b.U16(l+10),LifeFlags=b.U32(l+12),ScaleBase=scale,ScaleRange=range,ResourcePath=path.resourcePath});
   }return rows;
  }
 }
}
