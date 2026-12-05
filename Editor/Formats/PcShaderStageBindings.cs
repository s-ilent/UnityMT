using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
namespace UnityMT {
 // PC DX9 v36, corroborated by independent original CTAB and MFX comparison.
 // These are source bindings, not runtime upload instructions.
 [Serializable] public sealed class PcShaderBinding {
  public int wordIndex,rawWord,registerSet,registerIndex,registerCount,resourceListIndex,resourceSlot;
  public int textureListIndex=-1,textureSlot,sourceRegister=-1,specialCode=-1,unknownLowBit=-1;
  public int reflectionOffset=-1,memberDescriptorOffset=-1;
  public string kind,reflectionName,resourceName,textureName,nameStatus;
 }
 [Serializable] public sealed class PcShaderStageBindings {
  public int rawCountWord,total,pairCount,constantCount,unknownByte,specialCount,wordIndex,programIndex;
  public bool framed,namesVerified;
  public string status;
  public PcShaderBinding[] bindings=Array.Empty<PcShaderBinding>();
  internal static PcShaderStageBindings Counts(int raw,int start,int program){
   uint w=unchecked((uint)raw);
   return new PcShaderStageBindings{rawCountWord=raw,total=(int)(w&255),pairCount=(int)(w>>8&15),constantCount=(int)(w>>12&255),unknownByte=(int)(w>>20&255),specialCount=(int)(w>>28),wordIndex=start,programIndex=program};
  }
  internal bool CountsCorroborable=>total==pairCount+constantCount+specialCount&&unknownByte==0;
  internal void Frame(CompiledShaderMetadata m,CompiledShaderVariant v,CompiledShaderProgram program){
   framed=false;namesVerified=false;bindings=Array.Empty<PcShaderBinding>();
   try{
    Bin.Require(CountsCorroborable,"Uncorroborated PC count word");
    Bin.Require(wordIndex>=v.parameterWordIndex&&wordIndex-v.parameterWordIndex<=v.parameterCandidateCount-total,"PC declared stage outside parameter window");
    Bin.Require(program.reflection.Length==1&&program.reflection[0].complete,"PC stage CTAB unavailable");
    var constants=program.reflection[0].constants;
    Bin.Require(constants.Length==total,"PC stage CTAB count mismatch");
    var byRegister=new Dictionary<(int,int,int),CompiledShaderConstant>();
    foreach(var c in constants){var key=(c.registerSet,c.registerIndex,c.registerCount);Bin.Require(!byRegister.ContainsKey(key),"Duplicate CTAB register tuple");byRegister.Add(key,c);}
    var used=new HashSet<(int,int,int)>();var rows=new PcShaderBinding[total];
    for(int i=0;i<total;i++){
     int at=wordIndex+i;uint w=unchecked((uint)m.parameterWords[at]);
     var b=new PcShaderBinding{wordIndex=at,rawWord=unchecked((int)w)};
     if(i<pairCount){b.kind="sampler-texture";b.registerSet=3;b.registerIndex=(int)(w&4095);b.registerCount=1;b.resourceListIndex=(int)(w>>12&1023);b.textureListIndex=(int)(w>>22);}
     else{bool special=i>=pairCount+constantCount;b.kind=special?"generated-constant":"constant";b.registerSet=2;b.resourceListIndex=(int)(w>>1&127);b.unknownLowBit=(int)(w&1);int src=(int)(w>>8&255);if(special)b.specialCode=src;else b.sourceRegister=src;b.registerIndex=(int)(w>>16&255);b.registerCount=(int)(w>>24);Bin.Require(b.registerCount>0&&(!special||src==3),"Uncorroborated constant descriptor");}
     Bin.Require(b.resourceListIndex<v.resourceCount&&(b.textureListIndex<0||b.textureListIndex<v.resourceCount),"PC binding outside variant resource list");
     b.resourceSlot=m.resourceSlots[v.resourceIndex+b.resourceListIndex];if(b.textureListIndex>=0)b.textureSlot=m.resourceSlots[v.resourceIndex+b.textureListIndex];
     var key=(b.registerSet,b.registerIndex,b.registerCount);Bin.Require(byRegister.TryGetValue(key,out var c)&&used.Add(key),"PC binding CTAB register mismatch");
     b.reflectionOffset=c.offset;b.reflectionName=c.name;rows[i]=b;
    }
    bindings=rows;framed=true;status="PC stage window and register tuples corroborated by CTAB";
   }catch(InvalidDataException e){status=e.Message;bindings=Array.Empty<PcShaderBinding>();}
  }
  internal void Bind(ShaderPackageSourceGraph mfx){
   namesVerified=false;
   foreach(var b in bindings){b.resourceName=null;b.textureName=null;b.memberDescriptorOffset=-1;b.nameStatus=null;}
   if(!framed||mfx==null)return;
   int matched=0;
   ShaderPackageRecord Get(int slot,int kind){if(slot<=0||slot>mfx.records.Length)return null;var r=mfx.records[slot-1];return r.slot==slot&&r.typeCode==kind?r:null;}
   foreach(var b in bindings){
    var r=Get(b.resourceSlot,b.kind=="sampler-texture"?3:b.kind=="constant"?0:1);bool ok=false;
    if(r!=null){b.resourceName=r.name;
     if(b.kind=="sampler-texture"){var tex=Get(b.textureSlot,1);b.textureName=tex?.name;ok=tex!=null&&b.reflectionName==r.name+"__"+tex.name;}
     else if(b.kind=="generated-constant")ok=b.reflectionName=="__"+r.name+"__invsize";
     else if(b.sourceRegister*4<r.constantWordCount){
      foreach(var member in r.members)if(member.name==b.reflectionName&&member.wordOffset==b.sourceRegister*4){b.memberDescriptorOffset=member.descriptorOffset;ok=true;break;}
      string prefix=(r.name=="$Globals"?"Globals":r.name)+"__packed";
      if(b.reflectionName.StartsWith(prefix,StringComparison.Ordinal)&&int.TryParse(b.reflectionName.Substring(prefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out int n)&&n==b.sourceRegister)ok=true;
     }
    }
    b.nameStatus=ok?"MFX identity and CTAB name corroborated":"Unresolved MFX/CTAB name or kind";if(ok)matched++;
   }
   namesVerified=matched==bindings.Length;
  }
 }
}
