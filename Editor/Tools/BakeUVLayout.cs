using System;
namespace UnityMT {
 // Projection contract only: UV1 is reserved for baked lightmaps; UV2 is
 // untouched (Unity may use it for dynamic lightmaps). Source channels are
 // not discarded, and no shader consumer is automatically retargeted.
 [Serializable] public sealed class BakeUVLayout {
  public string mode,reason,sourceUV1Pair;
  public int sourceUV1Channel=-1;
  public bool CanUnwrap=>mode=="FreeUV1"||mode=="PackUV1"||mode=="MoveUV1";
  public static BakeUVLayout Plan(int[] dimensions,bool[] float32){
   if(dimensions==null||float32==null||dimensions.Length!=8||float32.Length!=8)throw new ArgumentException("Expected eight channel dimensions and storage flags");
   foreach(int d in dimensions)if(d<0||d>4)throw new ArgumentException("Invalid channel dimension");
   if(dimensions[1]==0)return new BakeUVLayout{mode="FreeUV1",reason="No original UV1"};
   if(dimensions[1]!=2||!float32[1])return new BakeUVLayout{mode="ProbeOnly",reason="Original UV1 is not a float32 pair"};
   // Prefer primary xy plus secondary zw. UV3 is the only alternative
   // supported here by Graphlit and not reserved for lightmap semantics.
   foreach(int channel in new[]{0,3})if(dimensions[channel]==2&&float32[channel])
    return new BakeUVLayout{mode="PackUV1",sourceUV1Channel=channel,sourceUV1Pair="zw",reason="Pack original UV1 into unused zw; preserve xy"};
   if(dimensions[3]==0)return new BakeUVLayout{mode="MoveUV1",sourceUV1Channel=3,sourceUV1Pair="xy",reason="Move original UV1 to vacant UV3"};
   return new BakeUVLayout{mode="ProbeOnly",reason="No safe Graphlit-accessible UV allocation"};
  }
 }
}
