using System;
using System.Linq;
namespace UnityMT {
 // Read only streams already accepted by the bounded EFL source schema.
 // The preview deliberately normalizes the key span, not original lifetime.
 internal sealed class ParticleAppearanceCurve {
  internal uint Header;
  internal uint[] Frames;
  internal float[] Base,Range;
  internal static ParticleAppearanceCurve Read(SourceTree tree,int p,int size,int slot){
   return Read(tree.Nodes.ToArray(),p,size,slot);
  }
  // Consume serialized source nodes, not the original binary or a second parser.
  internal static ParticleAppearanceCurve Read(SourceNode[] nodes,int p,int size,int slot){
   if(nodes==null||(slot!=56&&slot!=58)||size<368)return null;
   var link=nodes.FirstOrDefault(n=>n.kind=="effect internal offset"&&n.offset==p+slot&&n.length==2&&n.name==(slot==56?"Intensity keyframe offset":"Scale keyframe offset"));
   if(link==null||link.integer<368||link.integer>size-4||link.targetNode<=0||link.targetNode>nodes.Length)return null;
   int root=link.targetNode-1;var node=nodes[root];
   if(node.parent!=Array.IndexOf(nodes,link)||node.kind!="effect particle keyframes"||node.offset!=p+link.integer||node.integer<0||node.integer>uint.MaxValue)return null;
   uint header=(uint)node.integer;uint flags=header&0xffffff00u;
   if(flags!=0x40000000u&&flags!=0x40000200u&&flags!=0x48000000u&&flags!=0x48000200u)return null;
   int count=(int)(header&255);
   if(count==0||node.length!=4+12*count||node.length>size-link.integer)return null;
   var result=new ParticleAppearanceCurve{Header=header,Frames=new uint[count],Base=new float[count],Range=new float[count]};
   for(int i=0;i<count;i++){
    int at=node.offset+4+12*i;
    int key=Array.FindIndex(nodes,n=>n.parent==root&&n.name=="Key "+i&&n.kind=="effect schema"&&n.offset==at&&n.length==12);
    if(key<0)return null;
    var frame=nodes.FirstOrDefault(n=>n.parent==key&&n.name=="Frame"&&n.kind=="effect integer field"&&n.offset==at&&n.length==4);
    var value=nodes.FirstOrDefault(n=>n.parent==key&&n.name=="Value base/range"&&n.kind=="effect float field"&&n.offset==at+4&&n.length==8);
    if(frame==null||frame.integer<0||frame.integer>uint.MaxValue||value?.floats==null||value.floats.Length!=2||!Finite(value.floats[0])||!Finite(value.floats[1]))return null;
    result.Frames[i]=(uint)frame.integer;result.Base[i]=value.floats[0];result.Range[i]=value.floats[1];
    if(i>0&&result.Frames[i]<=result.Frames[i-1])return null;
   }
   return result;
  }
  static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
  // A user-selected fixed coefficient, one pass, linear interpolation, first
  // evaluated key corresponds to user-selected initial Unity size. No RNG,
  // original interpolation, scale-add, generator scale or loop inference.
  internal bool TryNormalizedSize(float coefficient,float initialSize,out float[] times,out float[] factors){
   times=factors=null;
   if(!Finite(coefficient)||coefficient<0||coefficient>1||!Finite(initialSize)||initialSize<=0||initialSize>10000||Frames==null||Base==null||Range==null||Frames.Length<2||Base.Length!=Frames.Length||Range.Length!=Frames.Length||Frames[0]!=0||Frames[Frames.Length-1]==0)return false;
   float first=Base[0]+coefficient*Range[0];if(!Finite(first)||first<=0)return false;
   var t=new float[Frames.Length];var v=new float[Frames.Length];
   for(int i=0;i<t.Length;i++){
    float value=Base[i]+coefficient*Range[i];float factor=value/first;
    t[i]=(float)((double)Frames[i]/Frames[Frames.Length-1]);v[i]=factor;
    if(!Finite(factor)||factor<0||factor>10000||!Finite(initialSize*factor)||initialSize*factor>10000||(i>0&&t[i]<=t[i-1]))return false;
   }
   times=t;factors=v;return true;
  }
 }
}
