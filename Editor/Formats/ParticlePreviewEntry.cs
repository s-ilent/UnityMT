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
  internal ParticleAppearanceCurve ScaleCurve,IntensityCurve;
  internal string ResourcePath,AnimationPath;
  internal int SequenceMin,SequenceRange;
  internal bool Model=>ParticleType==5;
  internal static List<ParticlePreviewEntry> Read(byte[] data){
   var nodes=OtherResources.Build(data).Nodes.ToArray();return Read(nodes,EffectSourceGraph.Build(nodes));
  }
  // Compatibility overload for callers with an already imported graph.
  internal static List<ParticlePreviewEntry> Read(byte[] data,SourceNode[] nodes){
   new Bin(data).Magic("EFL");return Read(nodes,EffectSourceGraph.Build(nodes));
  }
  // Projection eligibility is deliberately separate from source import.
  internal static List<ParticlePreviewEntry> Read(SourceNode[] nodes,EffectSourceGraph graph){
   var rows=new List<ParticlePreviewEntry>();if(nodes==null||graph?.entries==null)return rows;
   var fields=new EffectSourceFields(nodes);
   foreach(var e in graph.entries){
    int type=e.particleType,life=e.lifeType;
    if(type!=0&&type!=1&&type!=5)continue;
    var g=fields.Block(e.generatorNode);var p=fields.Block(e.particleNode);var l=fields.Block(e.lifeNode);
    if(e.jointIndex<0||e.jointIndex>=graph.jointNodes.Length||g==null||g.length!=192||p==null||p.length<(type==5?144:368)||l==null||l.length!=16||(life!=1&&life!=2))continue;
    SourceNode Find(int id,string kind,string name,int off)=>fields.Find(id,kind,name,off);
    int Bit(int id,string name,int off){var n=Find(id,"effect bitfield",name,off);return n==null||n.integer<0||n.integer>int.MaxValue?-1:(int)n.integer;}
    float[] Floats(int id,string kind,string name,int off,int count){var n=Find(id,kind,name,off);return n?.floats!=null&&n.floats.Length==count&&n.floats.All(x=>!float.IsNaN(x)&&!float.IsInfinity(x))?n.floats:null;}
    var path=Find(e.particleNode,"effect path field",null,type==5?80:112);string prefix=type==5?"effect/mod/":"effect/tex/";
    if(path==null||path.resourceClass!=(type==5?"rModel":"rTexture")||string.IsNullOrEmpty(path.resourcePath)||!path.resourcePath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
    int limit=Bit(e.generatorNode,"ParticleNum",12);
    var set=Floats(e.generatorNode,"effect U16 range","SetNum",72,2);var loop=Floats(e.generatorNode,"effect U16 range","LoopNum",76,2);
    var start=Floats(e.generatorNode,"effect U16 range","SetFrame",80,2);var interval=Floats(e.generatorNode,"effect U16 range","IntervalFrame",84,2);
    var sd=Floats(e.generatorNode,"effect float field","SetFrameDist",88,1);var id=Floats(e.generatorNode,"effect float field","IntervalFrameDist",92,1);
    var scale=Floats(e.particleNode,"effect float field","Scale",40,2);
    if(limit<=0||limit>10000||set==null||set[0]<=0||set[0]>limit||loop==null||start==null||interval==null||sd==null||id==null||scale==null||scale[0]<=0||scale[1]<0)continue;
    var words=new uint[4];bool valid=true;for(int i=0;i<4;i++){var w=Find(e.lifeNode,"effect lifetime raw word","Lifetime word "+i,i*4);if(w==null||w.integer<0||w.integer>uint.MaxValue){valid=false;break;}words[i]=(uint)w.integer;}if(!valid)continue;
    var anim=type==5?null:Find(e.particleNode,"effect path field","AnimPath",304);if(anim!=null&&anim.resourceClass!="rEffectAnim")anim=null;
    int seq=anim==null?0:Bit(e.particleNode,"SeqNoMin",80),range=anim==null?0:Bit(e.particleNode,"SeqNoRange",80);if(seq<0||range<0)continue;
    int Low(uint w)=>(int)(w&65535);int High(uint w)=>(int)(w>>16);
    rows.Add(new ParticlePreviewEntry{Index=e.index,ParticleType=type,GeneratorType=e.generatorType,LifeType=life,MoveType=e.moveType,JointIndex=e.jointIndex,ParticleOffset=p.offset,ParticleLength=p.length,ParticleLimit=limit,SetCount=(int)set[0],SetRange=(int)set[1],LoopCount=(int)loop[0],LoopRange=(int)loop[1],SetFrame=(int)start[0],SetFrameRange=(int)start[1],IntervalFrame=(int)interval[0],IntervalFrameRange=(int)interval[1],SetFrameDist=sd[0],IntervalFrameDist=id[0],Appear=Low(words[0]),AppearRange=High(words[0]),Keep=Low(words[1]),KeepRange=High(words[1]),Vanish=Low(words[2]),VanishRange=High(words[2]),LifeFlags=words[3],ScaleBase=scale[0],ScaleRange=scale[1],ResourcePath=path.resourcePath,AnimationPath=anim?.resourcePath,SequenceMin=seq,SequenceRange=range,ScaleCurve=ParticleAppearanceCurve.Read(nodes,p.offset,p.length,58),IntensityCurve=ParticleAppearanceCurve.Read(nodes,p.offset,p.length,56)});
   }
   return rows;
  }
 }
}
