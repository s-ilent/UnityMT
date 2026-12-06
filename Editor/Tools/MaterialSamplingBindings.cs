using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityMT {
 // Material-bound sampling sites, not an evaluated shader or a PC sampler translation.
 [Serializable] public sealed class MaterialSamplingSite {
  public int functionHandle,functionOffset,tokenIndex,tokenOffset,methodCode;
  public int[] operands=Array.Empty<int>();
  public int textureHandle,textureSlot,textureCommandIndex=-1,textureIndex=-1,textureType=-1;
  public int samplerHandle,samplerSlot,samplerCommandIndex=-1,samplerCommandWord;
  public int[] samplerRecordWords=Array.Empty<int>();
  public int uvTokenIndex,uvTokenKind=-1,uvDeclarationOffset=-1,uvDeclaredColumns=-1,uvDeclaredRows=-1;
  public string functionName,methodName,textureName,texturePath,samplerName,status;
  public int uvOriginalHandle,uvEffectiveHandle,uvSelectionCommandIndex=-1;
  public string uvOriginalName,uvEffectiveName,uvCallStatus;
 }
 public static class MaterialSamplingBindings {
  static ShaderPackageRecord Object(ShaderPackageSourceGraph p,int slot,int type){
   if(slot<=0||slot>p.records.Length)return null;
   var o=p.records[slot-1];return o!=null&&o.slot==slot&&p.Resolve(o.handleWord,type)==o?o:null;
  }
  static MaterialSourceCommand Binding(MaterialSourceRecord r,ShaderPackageRecord o,int kind,out bool missing){
   var cs=r.commands.Where(c=>c.kind==kind&&(c.slot==o.slot||(unchecked((uint)c.thirdWord)&4095)==(uint)o.slot)).ToArray();
   missing=cs.Length==0;if(cs.Length!=1)return null;
   var c=cs[0];return c.index>=0&&c.index<r.commands.Length&&ReferenceEquals(r.commands[c.index],c)&&c.slot==o.slot&&c.thirdWord==o.handleWord&&c.pcShaderObjectName==o.name&&c.pcShaderObjectRecordOffset==o.offset?c:null;
  }
  // Include candidate technique-pass and selection closure functions once per material.
  // Do not infer that any declared pass is activated by the runtime.
  public static MaterialSamplingSite[] Build(MaterialSourceGraph source,MaterialSourceRecord record,ShaderPackageSourceGraph package,string sha){
   if(source==null||record==null||package?.records==null||string.IsNullOrEmpty(sha)||sha.Length!=64||!sha.All(Uri.IsHexDigit)||source.shaderPackageSha256!=sha||source.records==null||record.index<0||record.index>=source.records.Length||!ReferenceEquals(source.records[record.index],record)||record.commands==null||record.commands.Length!=record.declaredCommandCount||record.commands.Any(c=>c==null)||record.shaderSelectionGraph==null)return Array.Empty<MaterialSamplingSite>();
   var closure=record.shaderSelectionGraph;
   var refs=(closure.nodes??Array.Empty<MaterialShaderClosureNode>()).Concat(closure.technique?.nodes??Array.Empty<MaterialShaderClosureNode>());
   var sites=new List<MaterialSamplingSite>();
   foreach(var group in refs.Where(n=>n!=null&&n.typeCode==2).GroupBy(n=>n.packageSlot).OrderBy(g=>g.Key)){
    var fn=Object(package,group.Key,2);if(fn==null||group.Any(n=>n.handleWord!=fn.handleWord||n.packageOffset!=fn.offset))continue;
    var ast=fn.function?.ast;if(ast?.tokens==null)continue;
    for(int i=0;i<ast.tokens.Length;i++){
     var t=ast.tokens[i];
     // Inventory sampling methods (FT_SAMPLE through FT_SAMPLE_LEVEL).
     if(t.typeCode!=6||t.methodCode<96||t.methodCode>101)continue;
     var site=new MaterialSamplingSite{functionHandle=fn.handleWord,functionOffset=fn.offset,functionName=fn.name,tokenIndex=i+1,tokenOffset=t.offset,methodCode=t.methodCode,methodName=t.functionTypeName,status="Unresolved sampling operands"};
     sites.Add(site);
     Inspect(source,record,package,ast,i,site);
    InspectDirectUV(record,package,fn,ast,site);
    }
   }
   return sites.ToArray();
  }
  // A direct function-call UV operand is stronger evidence than a function
  // merely occurring elsewhere in the owner's closure. This is still syntax,
  // not a coordinate semantic or a statement/control-flow evaluation.
  static void InspectDirectUV(MaterialSourceRecord record,ShaderPackageSourceGraph package,ShaderPackageRecord owner,ShaderAstSourceGraph ast,MaterialSamplingSite site){
   site.uvCallStatus="No direct function-call UV operand";
   if(site.uvTokenIndex<=0||site.uvTokenIndex>ast.tokens.Length)return;
   var token=ast.tokens[site.uvTokenIndex-1];
   if(token.typeCode!=5)return;
   site.uvCallStatus="Unresolved direct UV call";
   var original=Object(package,token.recordSlot,2);
   if(original==null)return;
   site.uvOriginalHandle=original.handleWord;site.uvOriginalName=original.name;
   if(ast.objectSlots==null||!ast.objectSlots.Contains(original.slot)||token.argumentCount<0||token.operandCount!=token.argumentCount)return;
   if(token.operandCount>0){
    if(ast.operandTokenIndices==null||token.firstOperand<0||token.firstOperand>ast.operandTokenIndices.Length-token.operandCount)return;
    var args=ast.operandTokenIndices.Skip(token.firstOperand).Take(token.operandCount).ToArray();
    if(args.Any(x=>x<=0||x>=site.uvTokenIndex)||args.Distinct().Count()!=args.Length)return;
   }
   var graph=record.shaderSelectionGraph;
   var commands=record.commands.Where(c=>c.kind==0&&(c.slot==original.slot||(unchecked((uint)c.thirdWord)&4095)==(uint)original.slot)).ToArray();
   var effective=original;int command=-1;
   if(commands.Length>1)return;
   if(commands.Length==1){
    var c=commands[0];command=c.index;
    if(command<0||command>=record.commands.Length||!ReferenceEquals(record.commands[command],c)||c.slot!=original.slot||c.thirdWord!=original.handleWord||c.pcShaderObjectName!=original.name)return;
    effective=package.Resolve(c.valueWord,2);
    if(effective==null||effective.name!=c.pcFunctionSelectionName)return;
    var selections=(graph.selections??Array.Empty<MaterialShaderSelection>()).Where(x=>x!=null&&x.commandIndex==command).ToArray();
    if(selections.Length!=1)return;
    var sel=selections[0];
    if(sel.status!="Exact object and selection handles"||sel.objectHandle!=original.handleWord||sel.selectionHandle!=effective.handleWord||sel.objectSlot!=original.slot||sel.selectionSlot!=effective.slot||sel.objectName!=original.name||sel.selectionName!=effective.name)return;
   }
   var edges=(graph.edges??Array.Empty<MaterialShaderClosureEdge>()).Concat(graph.technique?.edges??Array.Empty<MaterialShaderClosureEdge>()).Where(e=>e!=null&&e.ownerSlot==owner.slot&&e.originalSlot==original.slot).ToArray();
   if(edges.Length==0||edges.Any(e=>e.effectiveSlot!=effective.slot||e.selectionCommandIndex!=command))return;
   site.uvEffectiveHandle=effective.handleWord;site.uvEffectiveName=effective.name;site.uvSelectionCommandIndex=command;
   site.uvCallStatus="Exact direct UV call; coordinate semantics unresolved";
  }
  static void Inspect(MaterialSourceGraph source,MaterialSourceRecord record,ShaderPackageSourceGraph package,ShaderAstSourceGraph ast,int i,MaterialSamplingSite site){
   var t=ast.tokens[i];
   if(t.argumentCount<2||t.argumentCount>16||t.operandCount!=t.argumentCount+1||ast.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>ast.operandTokenIndices.Length-t.operandCount)return;
   var args=new int[t.operandCount];Array.Copy(ast.operandTokenIndices,t.firstOperand,args,0,args.Length);
   if(args.Any(x=>x<1||x>i)||args.Distinct().Count()!=args.Length)return;
   // Keep the call's receiver and ordered argument token identities. Only direct
   // package-variable operands are eligible; locals, arrays and expressions are not guessed.
   site.operands=args;
   var tex=ast.tokens[args[0]-1];var sam=ast.tokens[args[1]-1];var uv=ast.tokens[args[2]-1];
   site.uvTokenIndex=args[2];site.uvTokenKind=uv.typeCode;site.uvDeclarationOffset=uv.sourceDeclarationKind>0?uv.sourceDeclarationOffset:-1;site.uvDeclaredColumns=uv.sourceDeclarationKind>0?uv.sourceColumns:-1;site.uvDeclaredRows=uv.sourceDeclarationKind>0?uv.sourceRows:-1;
   site.status="Texture receiver is not a direct package variable";
   if(tex.typeCode!=1||tex.memberIndex!=0||tex.operandCount!=0)return;
   var texture=Object(package,tex.recordSlot,1);if(texture?.texture==null)return;
   site.textureHandle=texture.handleWord;site.textureSlot=texture.slot;site.textureName=texture.name;site.textureType=texture.texture.typeCode;
   site.status="Texture binding missing or ambiguous";
   var tc=Binding(record,texture,3,out _);
   if(tc==null||source.textures==null||tc.textureIndex<0||tc.textureIndex>=source.textures.Length||tc.valueWord!=tc.textureIndex+1)return;
   var entry=source.textures[tc.textureIndex];if(entry==null||entry.index!=tc.textureIndex||string.IsNullOrEmpty(entry.path))return;
   site.textureCommandIndex=tc.index;site.textureIndex=tc.textureIndex;site.texturePath=entry.path;
   site.status="Sampler argument is not a direct ordinary sampler";
   if(sam.typeCode!=1||sam.memberIndex!=0||sam.operandCount!=0)return;
   var sampler=Object(package,sam.recordSlot,3);if(sampler?.renderState?.words==null)return;
   site.samplerHandle=sampler.handleWord;site.samplerSlot=sampler.slot;site.samplerName=sampler.name;site.samplerRecordWords=(int[])sampler.renderState.words.Clone();
   var sc=Binding(record,sampler,2,out bool missing);
   if(sc==null){site.status=missing?"No explicit sampler command; runtime default unresolved":"Sampler binding ambiguous or inconsistent";return;}
   site.samplerCommandIndex=sc.index;site.samplerCommandWord=sc.valueWord;
   site.status=texture.texture.typeCode!=2?"Bound non-2D texture; native sampling unsupported":"Bound texture and sampler commands; runtime state and UV interpretation unresolved";
  }
 }
}
