using System;
namespace UnityMT {
 // Unity-independent preview policy, tested by the existing native harness.
 // Authored source state is not a complete runtime draw-state evaluation.
 internal static class MaterialPreviewPolicy {
  internal enum AlphaMode { Legacy, Opaque, Cutout }
  internal static AlphaMode SelectAlpha(MaterialDrawFields d,out float cutoff){
   cutoff=0.5f;
   if(d==null)return AlphaMode.Legacy;
   if(d.drawPass==12&&!d.alphaTest)return AlphaMode.Opaque;
   if((d.drawPass==12||d.drawPass==13)&&d.alphaTest&&d.alphaTestFunc==4&&d.alphaTestRef>=0&&d.alphaTestRef<=255){
    cutoff=d.alphaTestRef/255f;return AlphaMode.Cutout;
   }
   return AlphaMode.Legacy;
  }
  // -1 absent, -2 unresolved/conflicting. Do not infer an identity from slot alone.
  internal static int FindTexture(MaterialSourceRecord r,string name,int legacySlot,int textureCount){
   int found=-1;
   if(r?.commands==null||r.commands.Length!=r.declaredCommandCount)return -2;
   foreach(var c in r.commands){
    if(c==null)return -2;
    if(c.kind!=3)continue;
    bool pc=c.pcShaderObjectName==name,symbol=c.shaderObjectName==name;
    if(!pc&&!symbol){if(c.slot==legacySlot)return -2;continue;}
    if((c.pcShaderObjectName!=null&&c.pcShaderObjectName!=name)||(c.shaderObjectName!=null&&c.shaderObjectName!=name))return -2;
    if((unchecked((uint)c.thirdWord)&4095)!=(uint)c.slot||c.textureIndex<0||c.textureIndex>=textureCount||c.valueWord!=c.textureIndex+1)return -2;
    if(found>=0&&found!=c.textureIndex)return -2;
    found=c.textureIndex;
   }
   return found;
  }
  internal static bool Matches(MaterialSourceRecord source,MaterialData.Record strict,int index){
   if(source==null||strict==null||source.index!=index||unchecked((uint)source.hashWord)!=strict.Hash||source.headerWords==null||source.headerWords.Length!=strict.Header.Length||source.commands==null||source.commands.Length*3!=strict.Commands.Length||source.declaredCommandCount!=source.commands.Length)return false;
   for(int i=0;i<strict.Header.Length;i++)if(unchecked((uint)source.headerWords[i])!=strict.Header[i])return false;
   for(int i=0;i<source.commands.Length;i++){var c=source.commands[i];if(c==null||c.index!=i||unchecked((uint)c.tagWord)!=strict.Commands[3*i]||unchecked((uint)c.valueWord)!=strict.Commands[3*i+1]||unchecked((uint)c.thirdWord)!=strict.Commands[3*i+2])return false;}
   return true;
  }
 }
}
