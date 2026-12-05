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
  // Only an explicit exact function replacement with a single direct return of a
  // PC constant-buffer float3 member is eligible. This is not a general evaluator.
  internal static bool TryDirectRgb(MaterialSourceRecord r,ShaderPackageSourceGraph package,string objectName,string memberName,out float[] rgb,out string status){
   rgb=null;status=objectName+": no exact PC selection";
   if(r?.commands==null||package==null||r.shaderSelectionGraph?.selections==null)return false;
   MaterialShaderSelection selection=null;
   foreach(var s in r.shaderSelectionGraph.selections){if(s==null||s.objectName!=objectName)continue;if(selection!=null){status=objectName+": duplicate selections";return false;}selection=s;}
   if(selection==null||selection.status!="Exact object and selection handles"||selection.commandIndex<0||selection.commandIndex>=r.commands.Length)return false;
   var command=r.commands[selection.commandIndex];if(command==null||command.kind!=0||command.thirdWord!=selection.objectHandle||command.valueWord!=selection.selectionHandle)return false;
   var obj=package.Resolve(selection.objectHandle,2);var fn=package.Resolve(selection.selectionHandle,2);
   if(obj==null||obj.name!=objectName||obj.slot!=selection.objectSlot||fn==null||fn.slot!=selection.selectionSlot||fn.name!=selection.selectionName)return false;
   status=objectName+" -> "+fn.name+": not a direct constant return";
   var a=fn.function?.ast;
   if(a?.statements==null||a.tokens==null||a.statements.Length!=3||a.tokens.Length!=1)return false;
   var block=a.statements[0];var ret=a.statements[1];var expr=a.statements[2];var token=a.tokens[0];
   if(block.typeCode!=1||block.parentIndex!=0||block.childIndices==null||block.childIndices.Length!=1||block.childIndices[0]!=2||ret.typeCode!=11||ret.parentIndex!=1||ret.childIndices==null||ret.childIndices.Length!=1||ret.childIndices[0]!=3||expr.typeCode!=3||expr.parentIndex!=2||expr.firstToken!=0||expr.tokenCount!=1||expr.expressionRoots==null||expr.expressionRoots.Length!=1||expr.expressionRoots[0]!=1||token.typeCode!=1||token.recordSlot<=0||token.recordSlot>package.records.Length||token.memberIndex<0)return false;
   var buffer=package.records[token.recordSlot-1];if(buffer==null||buffer.typeCode!=0||buffer.members==null||token.memberIndex>=buffer.members.Length)return false;
   var member=buffer.members[token.memberIndex];if(member==null||member.name!=memberName||!member.shapeCandidate||member.wordCount!=3||(member.typeWord&15)!=1||((member.typeWord>>4)&15)!=3||((member.typeWord>>8)&15)!=1)return false;
   status=objectName+" -> "+fn.name+": missing or ambiguous authored PC member "+buffer.name+"."+memberName;
   MaterialSourceCommand binding=null;
   foreach(var c in r.commands){if(c==null)return false;if(c.kind!=1||c.thirdWord!=buffer.handleWord)continue;if(binding!=null)return false;binding=c;}
   if(binding==null||binding.pcShaderObjectName!=buffer.name||binding.constantSpanIndex<0||r.candidateConstants==null||binding.constantSpanIndex>=r.candidateConstants.Length)return false;
   var span=r.candidateConstants[binding.constantSpanIndex];if(span==null||span.pcMembers==null||span.words==null||span.words.Length!=buffer.constantWordCount||span.length!=4*buffer.constantWordCount||member.wordOffset<0||member.wordOffset>span.words.Length-3)return false;
   foreach(var c in r.commands)if(c!=binding&&c.constantSpanIndex==binding.constantSpanIndex)return false;
   MaterialSourceMember value=null;foreach(var x in span.pcMembers){if(x==null||x.name!=memberName)continue;if(value!=null)return false;value=x;}
   if(value==null||value.relativeOffset!=4*member.wordOffset||value.componentCount!=3||value.words==null||value.words.Length!=3||value.finiteFloats==null||value.finiteFloats.Length!=3)return false;
   for(int i=0;i<3;i++){float f=BitConverter.Int32BitsToSingle(span.words[member.wordOffset+i]);if(value.words[i]!=span.words[member.wordOffset+i]||float.IsNaN(f)||float.IsInfinity(f)||f<0||f!=value.finiteFloats[i])return false;}
   rgb=(float[])value.finiteFloats.Clone();status=objectName+" -> "+fn.name+" returns "+buffer.name+"."+memberName;return true;
  }
  internal static bool Matches(MaterialSourceRecord source,MaterialData.Record strict,int index){
   if(source==null||strict==null||source.index!=index||unchecked((uint)source.hashWord)!=strict.Hash||source.headerWords==null||source.headerWords.Length!=strict.Header.Length||source.commands==null||source.commands.Length*3!=strict.Commands.Length||source.declaredCommandCount!=source.commands.Length)return false;
   for(int i=0;i<strict.Header.Length;i++)if(unchecked((uint)source.headerWords[i])!=strict.Header[i])return false;
   for(int i=0;i<source.commands.Length;i++){var c=source.commands[i];if(c==null||c.index!=i||unchecked((uint)c.tagWord)!=strict.Commands[3*i]||unchecked((uint)c.valueWord)!=strict.Commands[3*i+1]||unchecked((uint)c.thirdWord)!=strict.Commands[3*i+2])return false;}
   return true;
  }
 }
}
