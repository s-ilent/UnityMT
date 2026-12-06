using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityMT {
 // A syntactic pixel-stage call inventory, not active passes or a surface evaluator.
 [Serializable] public sealed class MaterialSurfaceCall {
  public int ownerHandle,originalHandle,effectiveHandle,tokenIndex,tokenOffset,selectionCommandIndex=-1;
  public int statementOffset=-1,consumerTokenIndex,consumerOperand=-1,destinationTokenIndex,destinationStructureHandle,destinationMemberIndex=-1;
  public string ownerName,originalName,effectiveName,roleCandidate,consumer,destinationStructure,destinationMember,status;
 }
 [Serializable] public sealed class MaterialContextAccess {
  public int ownerHandle,structureHandle,memberIndex,memberDescriptorOffset,tokenIndex,tokenOffset;
  public int receiverTokenIndex,receiverLocalIndex=-1,receiverDeclarationOffset=-1,statementOffset=-1;
  public int consumerTokenIndex,consumerOperand=-1,producerTokenIndex,producerTokenOffset=-1,producerTokenKind=-1;
  public int producerOriginalHandle,producerEffectiveHandle,assignmentOperator=-1;
  public int classType,dataType,columnCount,rowCount,elementCount,structureSlot;
  public string ownerName,memberName,access,status,producerName;
 }
 [Serializable] public sealed class MaterialSurfacePass {
  public string name,status;public int passOffset,pixelHandle,pixelEffectiveHandle;
  public int visitedFunctions,unresolvedCalls;
  public MaterialSurfaceCall[] calls=Array.Empty<MaterialSurfaceCall>();
  public MaterialContextAccess[] contextAccesses=Array.Empty<MaterialContextAccess>();
 }
 public static class MaterialSurfaceAudit {
  // Exact original object names from the documented PC MFX evidence. These
  // labels are hypotheses for inspection, not a conversion or BRDF policy.
  static string Role(string name){
   switch(name){
    case "FAlbedoMap":case "FAlbedo":return "Albedo sampling candidate";
    case "FAlbedoMapBlendVertexAlpha":case "FAlbedoMapBlendTransparencyMap":case "FAlbedoMapBlendMaxAlpha":case "FAlbedoMapBlend":return "Albedo layer candidate";
    case "FEmission":return "Emission candidate";
    case "FTransparency":case "FTransparencyAlpha":return "Transparency candidate";
    case "FBumpNormalMap":return "Normal sampling candidate";
    case "FDiffuse":return "Diffuse lighting candidate";
    default:return null;
   }
  }
  static ShaderPackageRecord At(ShaderPackageSourceGraph p,int slot,int type){
   if(slot<=0||slot>p.records.Length)return null;
   var o=p.records[slot-1];return o!=null&&o.slot==slot&&p.Resolve(o.handleWord,type)==o?o:null;
  }
  public static MaterialSurfacePass[] Build(MaterialSourceGraph source,MaterialSourceRecord record,ShaderPackageSourceGraph package,string sha){
   if(source==null||record==null||package?.records==null||string.IsNullOrEmpty(sha)||sha.Length!=64||!sha.All(Uri.IsHexDigit)||source.shaderPackageSha256!=sha||source.records==null||record.index<0||record.index>=source.records.Length||!ReferenceEquals(source.records[record.index],record)||record.commands==null||record.commands.Length!=record.declaredCommandCount||record.commands.Any(c=>c==null))return Array.Empty<MaterialSurfacePass>();
   var graph=record.shaderSelectionGraph;var tech=graph?.technique;
   if(tech?.passes==null||tech.edges==null||graph.selections==null)return Array.Empty<MaterialSurfacePass>();
   var result=new List<MaterialSurfacePass>();
   foreach(var pass in tech.passes){
    if(pass==null)continue;
    var item=new MaterialSurfacePass{name=pass.name,passOffset=pass.packageOffset,status="Unresolved pixel entry"};result.Add(item);
    if(pass.originalHandles?.Length!=6||pass.effectiveSlots?.Length!=6||pass.reachableSlots==null)continue;
    item.pixelHandle=pass.originalHandles[1];if(item.pixelHandle==0){item.status="No declared pixel entry";continue;}
    var root=package.Resolve(item.pixelHandle,2);var effective=At(package,pass.effectiveSlots[1],2);
    if(root==null||effective==null||!Resolve(record,package,root,out var resolved,out _)||resolved!=effective||!pass.reachableSlots.Contains(effective.slot))continue;
    item.pixelEffectiveHandle=effective.handleWord;
    var allowed=new HashSet<int>(pass.reachableSlots);
    var edges=tech.edges.Where(x=>x!=null).ToLookup(x=>(x.ownerSlot,x.originalSlot));
    var queue=new Queue<int>();var seen=new HashSet<int>();queue.Enqueue(effective.slot);
    var calls=new List<MaterialSurfaceCall>();var accesses=new List<MaterialContextAccess>();
    while(queue.Count>0){
     int slot=queue.Dequeue();if(!seen.Add(slot))continue;
     var owner=At(package,slot,2);var ast=owner?.function?.ast;
     if(ast?.tokens==null||ast.statements==null){item.unresolvedCalls++;continue;}
     // Construct the direct parent relation once, from bounded operand slices.
     var parents=new Dictionary<int,List<(int token,int operand)>>();
     for(int i=0;i<ast.tokens.Length;i++){
      var t=ast.tokens[i];if(!Operands(ast,i,t,out var operands))continue;
      for(int j=0;j<operands.Length;j++){if(!parents.TryGetValue(operands[j],out var list))parents[operands[j]]=list=new List<(int,int)>();list.Add((i+1,j));}
     }
     int firstCall=calls.Count;
     for(int i=0;i<ast.tokens.Length;i++){
      var t=ast.tokens[i];if(t.typeCode!=5)continue;
      var original=At(package,t.recordSlot,2);var call=new MaterialSurfaceCall{ownerHandle=owner.handleWord,ownerName=owner.name,tokenIndex=i+1,tokenOffset=t.offset,originalHandle=original?.handleWord??0,originalName=original?.name,roleCandidate=Role(original?.name),status="Unresolved direct call"};
      calls.Add(call);DescribeConsumer(package,ast,parents,call);
      if(original==null||ast.objectSlots==null||!ast.objectSlots.Contains(original.slot)||!Resolve(record,package,original,out var target,out int command)||!allowed.Contains(target.slot)){item.unresolvedCalls++;continue;}
      var matches=edges[(slot,original.slot)].ToArray();
      if(matches.Length==0||matches.Any(x=>x.effectiveSlot!=target.slot||x.selectionCommandIndex!=command)){item.unresolvedCalls++;continue;}
      call.effectiveHandle=target.handleWord;call.effectiveName=target.name;call.selectionCommandIndex=command;
      call.roleCandidate=Role(target.name)??call.roleCandidate;
      call.status=t.argumentCount>=0&&t.operandCount==t.argumentCount&&Operands(ast,i,t,out _)?"Resolved syntactic call; execution unknown":"Resolved target; operand graph unresolved";
      if(call.status.StartsWith("Resolved target",StringComparison.Ordinal))item.unresolvedCalls++;
      queue.Enqueue(target.slot);
     }
     var ownerCalls=calls.Skip(firstCall).ToDictionary(x=>x.tokenIndex);
     InspectContext(package,owner,ast,parents,ownerCalls,accesses);
    }
    item.visitedFunctions=seen.Count;item.calls=calls.ToArray();item.contextAccesses=accesses.ToArray();item.status=item.unresolvedCalls==0?"Pixel-stage syntax inventory; activation unknown":"Partial pixel-stage syntax inventory; activation unknown";
   }
   return result.ToArray();
  }
  static bool Resolve(MaterialSourceRecord r,ShaderPackageSourceGraph p,ShaderPackageRecord original,out ShaderPackageRecord target,out int command){
   target=original;command=-1;
   var bindings=r.commands.Where(c=>c.kind==0&&(c.slot==original.slot||(unchecked((uint)c.thirdWord)&4095)==(uint)original.slot)).ToArray();
   if(bindings.Length==0)return true;if(bindings.Length!=1)return false;
   var b=bindings[0];if(b.index<0||b.index>=r.commands.Length||!ReferenceEquals(r.commands[b.index],b)||b.slot!=original.slot||b.thirdWord!=original.handleWord||b.pcShaderObjectName!=original.name)return false;
   target=p.Resolve(b.valueWord,2);if(target==null||target.name!=b.pcFunctionSelectionName)return false;
   var s=r.shaderSelectionGraph.selections.Where(x=>x!=null&&x.commandIndex==b.index).ToArray();
   if(s.Length!=1||s[0].status!="Exact object and selection handles"||s[0].objectHandle!=original.handleWord||s[0].selectionHandle!=target.handleWord||s[0].objectSlot!=original.slot||s[0].selectionSlot!=target.slot||s[0].objectName!=original.name||s[0].selectionName!=target.name)return false;
   command=b.index;return true;
  }
  static bool Operands(ShaderAstSourceGraph a,int i,ShaderAstToken t,out int[] values){
   values=Array.Empty<int>();if(t.operandCount==0)return true;
   if(t.operandCount<0||a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-t.operandCount)return false;
   values=new int[t.operandCount];Array.Copy(a.operandTokenIndices,t.firstOperand,values,0,values.Length);
   return values.All(x=>x>=1&&x<=i)&&values.Distinct().Count()==values.Length;
  }
  // Only explicit member tokens of the exact named original structure. Do not
  // treat two receiver instances as the same variable or infer writable arguments.
  static void InspectContext(ShaderPackageSourceGraph p,ShaderPackageRecord owner,ShaderAstSourceGraph a,Dictionary<int,List<(int token,int operand)>> parents,Dictionary<int,MaterialSurfaceCall> calls,List<MaterialContextAccess> output){
   for(int i=0;i<a.tokens.Length;i++){
    var token=a.tokens[i];if(token.typeCode!=11)continue;
    var structure=At(p,token.recordSlot,8);
    if(structure?.name!="MATERIAL_CONTEXT"||structure.structure?.members==null||token.memberIndex<0||token.memberIndex>=structure.structure.members.Length)continue;
    var member=structure.structure.members[token.memberIndex];if(member?.descriptor==null)continue;
    var access=new MaterialContextAccess{ownerHandle=owner.handleWord,ownerName=owner.name,structureHandle=structure.handleWord,memberIndex=token.memberIndex,memberName=member.descriptor.name,memberDescriptorOffset=member.descriptor.offset,tokenIndex=i+1,tokenOffset=token.offset,classType=member.classType,dataType=member.dataType,columnCount=member.columnCount,rowCount=member.rowCount,elementCount=member.elementCount,structureSlot=member.structureSlot,access="Unclassified",status="Unresolved receiver or statement"};
    output.Add(access);
    var statements=a.statements.Where(s=>s!=null&&s.typeCode==3&&s.firstToken>=0&&s.tokenCount>0&&i>=s.firstToken&&(long)i<s.firstToken+(long)s.tokenCount).ToArray();
    if(statements.Length!=1||token.operandCount!=1||!Operands(a,i,token,out var receiver))continue;
    var st=statements[0];access.statementOffset=st.offset;int ri=receiver[0]-1;
    if(ri<st.firstToken)continue;
    access.receiverTokenIndex=receiver[0];
    var rt=a.tokens[ri];var declarations=owner.function.descriptors;
    if(rt.typeCode!=1||rt.recordSlot!=0||rt.localIndex<0||declarations==null||rt.localIndex>=declarations.Length)continue;
    var decl=declarations[rt.localIndex];
    if(decl==null||decl.declaredClass!=5||decl.declaredStructureSlot!=structure.slot||rt.sourceDeclarationKind!=1||rt.sourceDeclarationOffset!=decl.offset||rt.sourceStructureSlot!=structure.slot)continue;
    access.receiverLocalIndex=rt.localIndex;access.receiverDeclarationOffset=decl.offset;access.status="Exact local receiver; use unresolved";
    if(!parents.TryGetValue(i+1,out var list)){
     if(st.expressionRoots?.Length==1&&st.expressionRoots[0]==i+1&&st.parentIndex>0&&st.parentIndex<=a.statements.Length&&a.statements[st.parentIndex-1]?.typeCode==11){access.access="Read";access.status="Direct return value";}
     continue;
    }
    if(list.Count!=1)continue;
    var parent=list[0];int pi=parent.token-1;
    if(pi<st.firstToken||pi>=st.firstToken+(long)st.tokenCount)continue;
    access.consumerTokenIndex=parent.token;access.consumerOperand=parent.operand;
    var pt=a.tokens[pi];
    // A whole-field direct assignment is recognized only as the single
    // expression root. Nested member/swizzle/index writes and compound updates
    // are intentionally not classified as reads.
    if(pt.typeCode==2&&(pt.operatorCode==61||pt.operatorCode>=128&&pt.operatorCode<=131)&&pt.operandCount==2&&Operands(a,pi,pt,out var args)){
     if(parent.operand==0&&st.expressionRoots?.Length==1&&st.expressionRoots[0]==parent.token){
      int rhs=args[1]-1;if(rhs<st.firstToken)continue;
      access.assignmentOperator=pt.operatorCode;access.access=pt.operatorCode==61?"Write":"ReadWrite";access.status=pt.operatorCode==61?"Direct whole-field assignment; execution unknown":"Direct whole-field arithmetic update; execution unknown";
      access.producerTokenIndex=args[1];access.producerTokenOffset=a.tokens[rhs].offset;access.producerTokenKind=a.tokens[rhs].typeCode;
      if(calls.TryGetValue(args[1],out var call)&&call.effectiveHandle!=0){access.producerOriginalHandle=call.originalHandle;access.producerEffectiveHandle=call.effectiveHandle;access.producerName=call.effectiveName;}
     }else if(parent.operand==1){access.access="Read";access.status="Direct assignment RHS";}
    }else if(pt.typeCode==2&&(pt.operatorCode==42||pt.operatorCode==43||pt.operatorCode==45||pt.operatorCode==47)&&pt.operandCount==2&&Operands(a,pi,pt,out _)){
     access.access="Read";access.status="Arithmetic operand";
    }
    // Unknown direction on a function argument or partial write remains
    // unclassified. No last-writer or alias analysis.
   }
  }
  static void DescribeConsumer(ShaderPackageSourceGraph p,ShaderAstSourceGraph a,Dictionary<int,List<(int token,int operand)>> parents,MaterialSurfaceCall call){
   var statements=a.statements.Where(s=>s!=null&&s.typeCode==3&&s.firstToken>=0&&s.tokenCount>0&&call.tokenIndex-1>=s.firstToken&&(long)call.tokenIndex-1<s.firstToken+(long)s.tokenCount).ToArray();
   if(statements.Length!=1)return;
   var st=statements[0];call.statementOffset=st.offset;
   if(!parents.TryGetValue(call.tokenIndex,out var list)){
    if(st.expressionRoots?.Contains(call.tokenIndex)==true&&st.parentIndex>0&&st.parentIndex<=a.statements.Length&&a.statements[st.parentIndex-1]?.typeCode==11)call.consumer="Direct return root";
    else call.consumer="No unique operand consumer";
    return;
   }
   if(list.Count!=1)return;
   var parent=list[0];int index=parent.token-1;
   if(index<st.firstToken||index>=st.firstToken+(long)st.tokenCount)return;
   var t=a.tokens[index];call.consumerTokenIndex=parent.token;call.consumerOperand=parent.operand;
   call.consumer=t.typeCode==2?t.operatorName??("Operator "+t.operatorCode):t.typeCode==5?"Function argument":t.typeCode==7?"Intrinsic argument":"Token kind "+t.typeCode;
   // Only a direct RHS of OP_SUBSTITUTION with a direct structure-member LHS.
   // No claim about the receiver instance, aliases, liveness, or final output.
   if(t.typeCode!=2||t.operatorCode!=61||parent.operand!=1||t.operandCount!=2||!Operands(a,index,t,out var operands))return;
   int lhsIndex=operands[0]-1;if(lhsIndex<st.firstToken||lhsIndex>=st.firstToken+(long)st.tokenCount)return;
   var lhs=a.tokens[lhsIndex];if(lhs.typeCode!=11||lhs.operandCount!=1||!Operands(a,lhsIndex,lhs,out var receiver)||receiver[0]-1<st.firstToken)return;
   var structure=At(p,lhs.recordSlot,8);
   if(structure?.structure?.members==null||lhs.memberIndex<0||lhs.memberIndex>=structure.structure.members.Length)return;
   call.destinationTokenIndex=operands[0];call.destinationStructureHandle=structure.handleWord;call.destinationMemberIndex=lhs.memberIndex;
   call.destinationStructure=structure.name;call.destinationMember=structure.structure.members[lhs.memberIndex]?.descriptor?.name;
  }
 }
}
