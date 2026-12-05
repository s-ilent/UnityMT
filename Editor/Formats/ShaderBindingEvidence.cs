using System;
namespace UnityMT {
 // Native evidence from PS4 state initialization and setters; no runtime state
 // construction, no inferred texture CRC, no pass activation.
 public static class ShaderBindingEvidence {
  public static uint FunctionCrc(uint original,uint selected)=>((original^selected)&0xfffff000u)|(selected&4095u);
  public static uint TextureCrc(uint original,int resourceCrc){
   if(resourceCrc<0||resourceCrc>255)throw new ArgumentOutOfRangeException(nameof(resourceCrc));
   return (original&0xfffff000u)|(uint)resourceCrc;
  }
  public static int DecodeMode(uint flags)=>(int)((flags>>12)&63);
  public static int EncodeMode(uint flags)=>(int)((flags>>20)&15);
  public static int InitializedTextureCrc(uint flags)=>(int)((flags>>12)&255);
 }
 [Serializable] public sealed class ShaderParameterWordCandidate {
  public int offset,rawWord,slot,index,sizeOrReserved;
  internal static ShaderParameterWordCandidate Read(int offset,int raw){
   uint w=unchecked((uint)raw);return new ShaderParameterWordCandidate{offset=offset,rawWord=raw,slot=(int)(w&63),index=(int)((w>>6)&1023),sizeOrReserved=(int)(w>>16)};
  }
 }
 [Serializable] public sealed class ShaderParameterInfoCandidate {
  public int rawWord,parameterCount,samplerCount,textureCount,constantBufferCount;
  internal static ShaderParameterInfoCandidate Read(int raw){
   uint w=unchecked((uint)raw);return new ShaderParameterInfoCandidate{rawWord=raw,parameterCount=(int)(w&255),samplerCount=(int)((w>>8)&255),textureCount=(int)((w>>16)&255),constantBufferCount=(int)(w>>24)};
  }
 }
}
