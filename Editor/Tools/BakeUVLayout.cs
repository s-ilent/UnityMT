using System;
namespace UnityMT {
 // Projection contract only: UV1 is reserved for baked lightmaps; UV2 is
 // untouched (Unity may use it for dynamic lightmaps). Source channels are
 // not discarded. Only certified logical secondary consumers are rebound.
 [Serializable] public sealed class BakeUVLayout {
  public string mode,reason,sourceUV1Pair;
  public int sourceUV1Channel=-1;
  public bool CanUnwrap=>mode=="FreeUV1"||mode=="PackUV1"||mode=="MoveUV1";
  // One bit per physical xy/zw pair; the separate logical bit denotes an
  // explicit rebindable secondary source coordinate. -1 means unknown.
  public const int LogicalSecondary=1<<16;
  public const string SecondaryBindingProperty="_MT_SourceUV1Binding";
  public const int RoleSecondary=1<<17,RoleExtend=1<<18,RoleMask=RoleSecondary|RoleExtend;
  public const string RoleSecondaryProperty="_MT_UVSecondaryBinding",RoleExtendProperty="_MT_UVExtendBinding";
  public const string RoleSecondaryHlsl=@"float2 UnityMTUVSecondary(float binding, float4 UV0, float2 UV1, float4 UV3)
{
    if (binding == 1.0) return UV0.zw;
    if (binding == 2.0) return UV3.zw;
    if (binding == 3.0) return UV3.xy;
    if (binding == 0.0) return UV1;
    return UV0.xy;
}";
  public const string RoleExtendHlsl=@"float2 UnityMTUVExtend(float binding, float4 UV0, float2 UV1, float4 UV3)
{
    if (binding == 1.0) return UV0.zw;
    if (binding == 2.0) return UV3.zw;
    if (binding == 3.0) return UV3.xy;
    if (binding == 0.0) return UV1;
    return UV0.xy;
}";
  // Audited layout aliases, independent of lightmap allocation. 4 = source
  // primary, 0 = original second stored pair, -1 = unsupported projection.
  public static int RoleSelector(uint layout,int stride,int primary,int second,int role){
   if(primary!=20||(role!=RoleSecondary&&role!=RoleExtend))return -1;
   if(layout==0x49b4f029&&stride==28&&second==-1)return 4;
   if(layout==0x926fd02e&&stride==32&&second==24)return role==RoleSecondary?0:4;
   if(layout==0x9399c033&&stride==32&&second==24)return role==RoleExtend?0:4;
   return -1;
  }
  public static int ResolveRoleReads(int reads,int secondary,int extend){
   if(reads<0)return -1;
   int result=reads&~RoleMask;
   if((reads&RoleSecondary)!=0){if(secondary!=0&&secondary!=4)return -1;result|=secondary==0?LogicalSecondary:PairMask(0,"xy");}
   if((reads&RoleExtend)!=0){if(extend!=0&&extend!=4)return -1;result|=extend==0?LogicalSecondary:PairMask(0,"xy");}
   return result;
  }
  // Shared selector values for the mesh allocator and shader lowering.
  public int SecondarySelector(){
   if(mode=="PackUV1"&&sourceUV1Pair=="zw")return sourceUV1Channel==0?1:sourceUV1Channel==3?2:throw new InvalidOperationException("Invalid packed UV channel");
   if(mode=="MoveUV1"&&sourceUV1Channel==3&&sourceUV1Pair=="xy")return 3;
   if(mode=="FreeUV1"||mode=="ProbeOnly")return 0;
   throw new InvalidOperationException("Invalid UV relocation");
  }
  // This describes the existing MOD projection's secondary coordinate,
  // not a claim that it corresponds to a particular MT shader semantic.
  public const string SecondaryBindingHlsl=@"float2 UnityMTSourceSecondaryUV(float binding, float4 UV0, float2 UV1, float4 UV3)
{
    if (binding == 1.0) return UV0.zw;
    if (binding == 2.0) return UV3.zw;
    if (binding == 3.0) return UV3.xy;
    return UV1;
}";
  public static int PairMask(int channel,string pair){
   if(channel<0||channel>7||(pair!="xy"&&pair!="zw"))throw new ArgumentException("Invalid physical UV pair");
   return 1<<(channel*2+(pair=="zw"?1:0));
  }
  public static BakeUVLayout Plan(int[] dimensions,bool[] float32,int materialReads=0){
   if(dimensions==null||float32==null||dimensions.Length!=8||float32.Length!=8)throw new ArgumentException("Expected eight channel dimensions and storage flags");
   foreach(int d in dimensions)if(d<0||d>4)throw new ArgumentException("Invalid channel dimension");
   if(materialReads<0||(materialReads&~(65535|LogicalSecondary))!=0)return new BakeUVLayout{mode="ProbeOnly",reason="Material UV dependencies unknown"};
   if((materialReads&(PairMask(1,"xy")|PairMask(1,"zw")))!=0)return new BakeUVLayout{mode="ProbeOnly",reason="Material reads original UV1; lightmap replacement would change sampling"};
   if(dimensions[1]==0){
    if((materialReads&LogicalSecondary)!=0)return new BakeUVLayout{mode="ProbeOnly",reason="Logical secondary coordinate absent"};
    return new BakeUVLayout{mode="FreeUV1",reason="No original UV1"};
   }
   if(dimensions[1]!=2||!float32[1])return new BakeUVLayout{mode="ProbeOnly",reason="Original UV1 is not a float32 pair"};
   // Prefer primary xy plus secondary zw. UV3 is the only alternative
   // supported here by Graphlit and not reserved for lightmap semantics.
   foreach(int channel in new[]{0,3})if(dimensions[channel]==2&&float32[channel]&&(materialReads&PairMask(channel,"zw"))==0)
    return new BakeUVLayout{mode="PackUV1",sourceUV1Channel=channel,sourceUV1Pair="zw",reason="Pack original UV1 into unused zw; preserve xy"};
   if(dimensions[3]==0&&(materialReads&PairMask(3,"xy"))==0)return new BakeUVLayout{mode="MoveUV1",sourceUV1Channel=3,sourceUV1Pair="xy",reason="Move original UV1 to vacant UV3"};
   return new BakeUVLayout{mode="ProbeOnly",reason="No safe UV allocation compatible with material reads"};
  }
 }
}
