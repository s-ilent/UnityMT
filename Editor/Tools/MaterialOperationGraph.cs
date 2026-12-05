using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace UnityMT {
 // Backend-neutral, non-executing translation of a bounded subset of original expressions.
 // A translated selection is NOT proof that a technique executes it, or a complete shader.
 [Serializable] public sealed class MaterialOperation {
  public string kind;
  public int functionHandle,parameterIndex=-1,intrinsicCode=-1,localIndex=-1,localDeclarationOffset=-1;
  public int uvChannel=-1,textureHandle,textureIndex=-1,samplerHandle,sampleMethod=-1,samplePort=-1;
  public string texturePath,swizzle;
  public int contextStructureHandle,contextParameterIndex=-1,contextReceiverOffset=-1,contextDeclarationOffset=-1;
  public int components,tokenOffset,bufferHandle,memberIndex=-1,memberDescriptorOffset=-1,commandIndex=-1,materialOffset=-1;
  public int[] inputs=Array.Empty<int>(); // zero-based operation indices in original operand order
  public int[] words; // literal or authored property bits; no clamping or color conversion
  public string bufferName,memberName;
 }
 [Serializable] public sealed class MaterialOperationCall {
  public int callerHandle,tokenOffset,originalHandle,effectiveHandle,selectionCommandIndex=-1,firstOperation,operationCount;
  public int[] arguments=Array.Empty<int>();
 }
 [Serializable] public sealed class MaterialOperationExpression {
  public string objectName,selectionName,status,expressionKey;
  public int objectHandle,selectionHandle,commandIndex=-1,root=-1;
  public MaterialOperation[] operations=Array.Empty<MaterialOperation>();
  public MaterialOperationCall[] calls=Array.Empty<MaterialOperationCall>();
  public bool requiresContext,requiresArguments;
 }
 [Serializable] public sealed class MaterialOperationGraph {
  public string packageSha256,status;
  public int materialHash,materialIndex,drawWord,flagsWord;
  public MaterialOperationExpression[] expressions=Array.Empty<MaterialOperationExpression>();
  public MaterialOperation[] boundProperties=Array.Empty<MaterialOperation>();
  const int MaxTokens=256,MaxCallDepth=8;
  static bool Finite(int word){float f=BitConverter.Int32BitsToSingle(word);return !float.IsNaN(f)&&!float.IsInfinity(f);}
  static int Shape(ShaderNamedDescriptor d)=>d!=null&&d.declaredData==1&&d.declaredRows==1&&d.declaredColumns>=1&&d.declaredColumns<=4&&d.declaredElements==1&&(d.declaredClass==2&&d.declaredColumns==1||d.declaredClass==3&&d.declaredColumns>=2)?d.declaredColumns:0;
  // FUNCTION_TYPE identities are recovered, but numerical execution is a candidate
  // HLSL interpretation. Restrict overloads to exact-width float inputs.
  internal static bool Intrinsic(int code,int[] widths,out string kind,out int width){
   kind=null;width=0;int arity;
   switch(code){
    case 2:kind="Abs";arity=1;break;case 12:kind="Ceil";arity=1;break;
    case 13:kind="Clamp";arity=3;break;case 15:kind="Cos";arity=1;break;
    case 24:kind="Dot";arity=2;break;case 28:kind="Floor";arity=1;break;
    case 30:kind="Frac";arity=1;break;case 40:kind="Lerp";arity=3;break;
    case 45:kind="Max";arity=2;break;case 46:kind="Min";arity=2;break;
    case 50:kind="Normalize";arity=1;break;case 51:kind="Pow";arity=2;break;
    case 57:kind="Saturate";arity=1;break;case 59:kind="Sin";arity=1;break;
    case 63:kind="Sqrt";arity=1;break;
    case 3:kind="ACos";arity=1;break;case 7:kind="ASin";arity=1;break;
    case 10:kind="ATan";arity=1;break;case 11:kind="Atan2";arity=2;break;
    case 17:kind="Cross";arity=2;break;case 23:kind="Distance";arity=2;break;
    case 29:kind="Fmod";arity=2;break;case 55:kind="Round";arity=1;break;
    case 62:kind="Smoothstep";arity=3;break;case 64:kind="Step";arity=2;break;
    case 65:kind="Tan";arity=1;break;default:return false;
   }
   if(widths==null||widths.Length!=arity||widths[0]<1||widths[0]>4||widths.Any(w=>w!=widths[0]))return false;
   if((code==24||code==50||code==23)&&widths[0]==1)return false;
   if(code==17&&widths[0]!=3)return false;
   width=code==24||code==23?1:widths[0];return true;
  }
  // No shader key is emitted until surface, pass and state translation are complete.
  public static MaterialOperationGraph Build(MaterialSourceGraph source,MaterialSourceRecord record,ShaderPackageSourceGraph package,string packageSha256,bool includeProperties=false){
   var g=new MaterialOperationGraph{packageSha256=packageSha256,materialHash=record?.hashWord??0,materialIndex=record?.index??-1,drawWord=record?.drawFields?.drawWord??0,flagsWord=record?.drawFields?.flagsWord??0,status="No matching bound PC package"};
   if(source==null||record==null||package==null||string.IsNullOrEmpty(packageSha256)||packageSha256.Length!=64||!packageSha256.All(c=>Uri.IsHexDigit(c))||!string.Equals(source.shaderPackageSha256,packageSha256,StringComparison.Ordinal)||source.records==null||record.index<0||record.index>=source.records.Length||!ReferenceEquals(source.records[record.index],record))return g;
   if(record.commands==null||record.commands.Length!=record.declaredCommandCount||record.commands.Length>4095||record.commands.Any(c=>c==null)||record.shaderSelectionGraph?.selections==null){g.status="Unframed or unbound selection commands";return g;}
   var selections=record.shaderSelectionGraph.selections;
   if(selections.Length>record.commands.Length){g.status="Invalid selection count";return g;}
   if(includeProperties){
    // Reuse the same exact material/buffer/member validation as AST property
    // reads. No values from defaults, guessed slots or unbound constant spans.
    var props=new List<MaterialOperation>();
    foreach(var binding in record.commands.Where(c=>c.kind==1).OrderBy(c=>unchecked((uint)c.thirdWord))){
     var buffer=package.Resolve(binding.thirdWord,0);
     if(buffer?.members==null||buffer.members.Length>4096)continue;
     for(int j=0;j<buffer.members.Length;j++){
      var n=new MaterialOperation();
      if(ReadProperty(record,package,new ShaderAstToken{typeCode=1,recordSlot=buffer.slot,memberIndex=j},n)){
       if(props.Count>=4096){g.status="Bound property inventory budget exceeded";return g;}
       props.Add(n);
      }
     }
    }
    g.boundProperties=props.ToArray();
   }
   var results=new List<MaterialOperationExpression>();
   for(int i=0;i<record.commands.Length;i++){
    var c=record.commands[i];if(c.kind!=0)continue;
    var e=new MaterialOperationExpression{commandIndex=i,objectHandle=c.thirdWord,selectionHandle=c.valueWord,objectName=c.pcShaderObjectName,selectionName=c.pcFunctionSelectionName,status="Unresolved selection"};results.Add(e);
    var matches=selections.Where(s=>s!=null&&s.commandIndex==i).ToArray();
    if(matches.Length!=1||record.commands.Count(x=>x.kind==0&&x.thirdWord==c.thirdWord)!=1)continue;
    var sel=matches[0];
    if(c.index!=i||(unchecked((uint)c.thirdWord)&4095)!=(uint)c.slot||sel.status!="Exact object and selection handles"||sel.objectHandle!=c.thirdWord||sel.selectionHandle!=c.valueWord)continue;
    var obj=package.Resolve(c.thirdWord,2);var fn=package.Resolve(c.valueWord,2);
    if(obj==null||fn==null||obj.name!=sel.objectName||fn.name!=sel.selectionName||obj.slot!=sel.objectSlot||fn.slot!=sel.selectionSlot||obj.name!=c.pcShaderObjectName||fn.name!=c.pcFunctionSelectionName)continue;
    e.objectName=obj.name;e.selectionName=fn.name;
    Translate(record,package,obj,fn,e);
    if(e.root>=0)e.expressionKey=Key(packageSha256,e);
   }
   g.expressions=results.ToArray();g.status="Selection expression candidates only; surface/pass/state mapping unresolved";return g;
  }
  static void Translate(MaterialSourceRecord r,ShaderPackageSourceGraph p,ShaderPackageRecord obj,ShaderPackageRecord fn,MaterialOperationExpression e){
   var nodes=new List<MaterialOperation>();var calls=new List<MaterialOperationCall>();var active=new HashSet<int>();int budget=MaxTokens;
   var context=ContextSignature(p,obj,fn);
   var numeric=NumericSignature(obj,fn);
   if(!TranslateBody(r,p,obj,fn,e,nodes,calls,active,ref budget,0,Array.Empty<int>(),context,numeric,out int root))return;
   var reachable=new HashSet<int>();var pending=new Stack<int>();pending.Push(root);
   while(pending.Count>0){int i=pending.Pop();if(reachable.Add(i))foreach(int input in nodes[i].inputs)pending.Push(input);}
   if(nodes.Count>256){e.status="Expanded operation budget";return;}
   if(reachable.Count!=nodes.Count){e.status="Unused call argument or disconnected operation";return;}
   e.operations=nodes.ToArray();e.calls=calls.ToArray();e.root=root;e.requiresContext=nodes.Any(n=>n.kind=="ContextInput");
   e.requiresArguments=nodes.Any(n=>n.kind=="ArgumentInput");
   e.status=e.requiresContext||e.requiresArguments?"Translated symbolic expression; input bindings unresolved":"Translated bounded float expression; execution and surface mapping unresolved";
  }
  // Candidate one-step material replacement, as in the source selection graph.
  // Do not recursively chase aliases; reject ambiguous or unresolved commands for this slot.
  static bool ResolveCall(MaterialSourceRecord r,ShaderPackageSourceGraph p,ShaderPackageRecord caller,ShaderAstToken t,out ShaderPackageRecord original,out ShaderPackageRecord target,out int command){
   original=null;target=null;command=-1;
   if(t.recordSlot<=0||t.recordSlot>p.records.Length||caller.function?.ast?.objectSlots==null||!caller.function.ast.objectSlots.Contains(t.recordSlot))return false;
   original=p.records[t.recordSlot-1];
   if(original==null||original.typeCode!=2||original.slot!=t.recordSlot||p.Resolve(original.handleWord,2)!=original)return false;
   var bindings=r.commands.Where(c=>c.kind==0&&(c.slot==t.recordSlot||(unchecked((uint)c.thirdWord)&4095)==(uint)t.recordSlot)).ToArray();
   if(bindings.Length>1)return false;
   target=original;
   if(bindings.Length==1){
    var b=bindings[0];if(b.index<0||b.index>=r.commands.Length||!ReferenceEquals(r.commands[b.index],b)||b.slot!=t.recordSlot||b.thirdWord!=original.handleWord||b.pcShaderObjectName!=original.name)return false;
    var matches=r.shaderSelectionGraph.selections.Where(x=>x!=null&&x.commandIndex==b.index).ToArray();if(matches.Length!=1)return false;
    var sel=matches[0];target=p.Resolve(b.valueWord,2);
    if(target==null||sel.status!="Exact object and selection handles"||sel.objectHandle!=b.thirdWord||sel.selectionHandle!=b.valueWord||sel.objectSlot!=original.slot||sel.selectionSlot!=target.slot||sel.objectName!=original.name||sel.selectionName!=target.name||b.pcFunctionSelectionName!=target.name)return false;
    command=b.index;
   }
   // Check the already derived closure, including absence of contradictory effective targets.
   int os=original.slot,ts=target.slot,ci=command;
   var edges=r.shaderSelectionGraph.edges?.Where(x=>x!=null&&x.ownerSlot==caller.slot&&x.originalSlot==os).ToArray();
   return edges!=null&&edges.Length>0&&edges.All(x=>x.effectiveSlot==ts&&x.selectionCommandIndex==ci);
  }
  // Parameter direction bits are not decoded. Accept only unflagged float declarations
  // in this pure single-return subset, and never infer semantics for nonzero attributes.
  static bool CallSignature(ShaderPackageRecord f,int[] args,List<MaterialOperation> nodes){
   var sig=f.function;
   if(sig?.directoryWords?.Length!=8||(sig.directoryWords[0]&255)!=args.Length||sig.descriptors==null||sig.descriptors.Length<args.Length||(sig.ast!=null&&sig.ast.argumentCount!=args.Length))return false;
   for(int j=0;j<args.Length;j++){var p=sig.descriptors[j];if(p==null||p.declaredAttributeBits!=0||Shape(p)!=nodes[args[j]].components)return false;}
   return true;
  }
  // Exact, unflagged numeric root arguments can be represented symbolically.
  // No argument value, UV semantic, or implicit conversion is inferred.
  static ShaderNamedDescriptor[] NumericSignature(ShaderPackageRecord obj,ShaderPackageRecord fn){
   var a=obj.function;var b=fn.function;
   if(a?.directoryWords?.Length!=8||b?.directoryWords?.Length!=8)return null;
   int count=b.directoryWords[0]&255;
   if(count<1||count>16||(a.directoryWords[0]&255)!=count||a.descriptors==null||b.descriptors==null||a.descriptors.Length<count||b.descriptors.Length<count||b.ast?.argumentCount!=count||(a.ast!=null&&a.ast.argumentCount!=count))return null;
   for(int i=0;i<count;i++)if(Shape(a.descriptors[i])==0||Shape(a.descriptors[i])!=Shape(b.descriptors[i])||a.descriptors[i].declaredAttributeBits!=0||b.descriptors[i].declaredAttributeBits!=0)return null;
   return b.descriptors.Take(count).ToArray();
  }
  // The only symbolic structure input currently supported is a single exact
  // MATERIAL_CONTEXT root argument; numeric locals may be declared in the body.
  // Unknown parameter attributes are not interpreted: nonzero flags fail closed.
  static ShaderPackageRecord ContextSignature(ShaderPackageSourceGraph p,ShaderPackageRecord obj,ShaderPackageRecord fn){
   ShaderNamedDescriptor Parameter(ShaderPackageRecord f){
    var sig=f.function;
    if(sig?.directoryWords?.Length!=8||(sig.directoryWords[0]&255)!=1||sig.descriptors==null||sig.descriptors.Length<1||(sig.ast!=null&&sig.ast.argumentCount!=1))return null;
    var d=sig.descriptors[0];return d!=null&&d.declaredClass==5&&d.declaredAttributeBits==0?d:null;
   }
   var a=Parameter(obj);var b=Parameter(fn);
   if(a==null||b==null||a.declaredStructureSlot!=b.declaredStructureSlot||b.declaredStructureSlot<=0||b.declaredStructureSlot>p.records.Length)return null;
   var ctx=p.records[b.declaredStructureSlot-1];
   return ctx!=null&&ctx.slot==b.declaredStructureSlot&&ctx.name=="MATERIAL_CONTEXT"&&ctx.structure?.members!=null&&p.Resolve(ctx.handleWord,8)==ctx?ctx:null;
  }
  static bool ContextMember(ShaderPackageRecord ctx,ShaderPackageRecord fn,ShaderAstToken receiver,ShaderAstToken t,MaterialOperation n){
   var decl=fn.function.descriptors[0];
   if(receiver.typeCode!=1||receiver.recordSlot!=0||receiver.localIndex!=0||receiver.operandCount!=0||receiver.sourceDeclarationKind!=1||receiver.sourceDeclarationOffset!=decl.offset||receiver.sourceClass!=5||receiver.sourceStructureSlot!=ctx.slot||t.typeCode!=11||t.recordSlot!=ctx.slot||t.memberIndex<0||t.memberIndex>=ctx.structure.members.Length)return false;
   var m=ctx.structure.members[t.memberIndex];
   if(m?.descriptor==null||m.dataType!=1||m.rowCount!=1||m.elementCount!=1||m.columnCount<1||m.columnCount>4||(m.columnCount==1?m.classType!=2:m.classType!=3))return false;
   if(t.sourceDeclarationKind!=3||t.sourceDeclarationOffset!=m.descriptor.offset||t.sourceClass!=m.classType||t.sourceData!=m.dataType||t.sourceColumns!=m.columnCount||t.sourceRows!=1||t.sourceElements!=1)return false;
   n.kind="ContextInput";n.components=m.columnCount;n.contextStructureHandle=ctx.handleWord;n.contextParameterIndex=0;n.contextReceiverOffset=receiver.offset;n.contextDeclarationOffset=decl.offset;n.memberIndex=t.memberIndex;n.memberDescriptorOffset=m.descriptor.offset;n.memberName=m.descriptor.name;
   return true;
  }
  static bool TranslateBody(MaterialSourceRecord r,ShaderPackageSourceGraph p,ShaderPackageRecord obj,ShaderPackageRecord fn,MaterialOperationExpression e,List<MaterialOperation> nodes,List<MaterialOperationCall> calls,HashSet<int> active,ref int budget,int depth,int[] arguments,ShaderPackageRecord context,ShaderNamedDescriptor[] numeric,out int root){
   root=-1;e.status="Unsupported return declaration or body";
   if(depth>MaxCallDepth||!active.Add(fn.slot)){e.status="Recursive call or call depth budget";return false;}
   try{
   int width=Shape(fn.function?.firstDescriptor);if(width==0||width!=Shape(obj.function?.firstDescriptor)){e.status="Unsupported or mismatched return declaration";return false;}
   var a=fn.function.ast;
   if(a?.statements==null||a.tokens==null||a.statements.Length<3||a.statements.Length>MaxTokens*2||a.tokens.Length==0){e.status="Missing, empty or over-budget AST body";return false;}
   e.status="Unsupported straight-line body framing";
   if(a.tokens.Length>budget){e.status="Expanded expression token budget";return false;}budget-=a.tokens.Length;
   // Only a flat, straight-line block with a single final return. Declaration
   // initializers and direct assignments become versioned numeric locals.
   var block=a.statements[0];
   if(block.typeCode!=1||block.parentIndex!=0||block.childIndices==null||block.childIndices.Length==0)return false;
   var visited=new HashSet<int>{1};var locals=new Dictionary<int,int>();var declared=new HashSet<int>();
   int cursor=0;var mapped=new int[a.tokens.Length];
   for(int si=0;si<block.childIndices.Length;si++){
    e.status="Unsupported straight-line body framing";
    int child=block.childIndices[si];if(child<=1||child>a.statements.Length||!visited.Add(child))return false;
    var st=a.statements[child-1];if(st.parentIndex!=1)return false;
    bool final=si==block.childIndices.Length-1;
    if(final?st.typeCode!=11:st.typeCode!=2&&st.typeCode!=3){e.status="Unsupported control flow or statement kind "+st.typeCode;return false;}
    var descriptors=fn.function.descriptors;
    int argumentCount=Math.Max(a.argumentCount,context!=null?1:numeric!=null?numeric.Length:arguments.Length);
    bool Local(int index)=>index>=argumentCount&&descriptors!=null&&index<descriptors.Length&&descriptors[index]!=null&&descriptors[index].declaredAttributeBits==0&&Shape(descriptors[index])>0;
    bool ExactLocal(ShaderAstToken t)=>t.typeCode==1&&t.recordSlot==0&&t.operandCount==0&&Local(t.localIndex)&&t.sourceDeclarationKind==1&&t.sourceDeclarationOffset==descriptors[t.localIndex].offset&&t.sourceClass==descriptors[t.localIndex].declaredClass&&t.sourceData==1&&t.sourceColumns==Shape(descriptors[t.localIndex])&&t.sourceRows==1&&t.sourceElements==1;
    var expr=st;
    if(st.typeCode==2){
     if(!Local(st.variableIndex)||!declared.Add(st.variableIndex)){e.status="Unsupported or repeated local declaration";return false;}
     if(st.childIndices?.Length==1&&st.childIndices[0]==0)continue; // explicitly uninitialized until a direct assignment
    }
    if(st.typeCode==2||st.typeCode==11){
     if(st.childIndices?.Length!=1)return false;
     int c=st.childIndices[0];if(c<=1||c>a.statements.Length||!visited.Add(c))return false;
     expr=a.statements[c-1];if(expr.parentIndex!=child)return false;
    }
    if(expr.typeCode!=3||expr.firstToken!=cursor||expr.tokenCount<=0||expr.tokenCount>a.tokens.Length-cursor||expr.expressionRoots?.Length!=1||expr.expressionRoots[0]!=cursor+expr.tokenCount)return false;
    int end=cursor+expr.tokenCount,assignment=-1,assignmentCode=0;
    int start=cursor,stop=end;
    if(st.typeCode==2){
     assignment=st.variableIndex;
    }else if(st.typeCode==3){
     // Postfix direct local assignment: lhs variable, RHS subtree, assignment.
     // Never interpret compound/partial/parameter writes as plain assignments.
     var lhs=a.tokens[start];var op=a.tokens[end-1];
     if(end-start<3||!ExactLocal(lhs)||!declared.Contains(lhs.localIndex)||op.typeCode!=2||op.argumentCount!=0||op.operandCount!=2||a.operandTokenIndices==null||op.firstOperand<0||op.firstOperand>a.operandTokenIndices.Length-2||a.operandTokenIndices[op.firstOperand]!=start+1||a.operandTokenIndices[op.firstOperand+1]!=end-1){e.status="Unsupported assignment destination or operand graph";return false;}
     switch(op.operatorCode){case 61:case 128:case 129:case 130:case 131:break;default:e.status="Unsupported assignment operator";return false;}
     assignment=lhs.localIndex;assignmentCode=op.operatorCode;start++;stop--;
    }
    var stack=new List<int>(); // indices within this expression; global token identities
    for(int i=start;i<stop;i++){
    var t=a.tokens[i];var n=new MaterialOperation{tokenOffset=t.offset,functionHandle=fn.handleWord};e.status="Unsupported or unresolved token "+t.typeCode+" at "+t.offset.ToString("x",CultureInfo.InvariantCulture);
    if(t.typeCode==1){
     // Consume the direct receiver/member pair atomically. A structure never
     // enters the numeric operand stack, and cannot leak into a helper call.
     if(context!=null&&t.recordSlot==0&&t.localIndex==0){
      if(i+1>=stop){e.status="Context receiver without direct member";return false;}
      var member=a.tokens[i+1];
      if(member.operandCount!=1||a.operandTokenIndices==null||member.firstOperand<0||member.firstOperand>=a.operandTokenIndices.Length||a.operandTokenIndices[member.firstOperand]!=i+1||!ContextMember(context,fn,t,member,n)){e.status="Unsupported context member or receiver";return false;}
      i++;n.tokenOffset=member.offset;mapped[i]=nodes.Count;nodes.Add(n);stack.Add(i);continue;
     }
     if(t.recordSlot==0){
      if(t.localIndex>=0&&t.localIndex<arguments.Length&&t.operandCount==0){
       n.kind="Parameter";n.parameterIndex=t.localIndex;n.inputs=new[]{arguments[t.localIndex]};n.components=nodes[n.inputs[0]].components;
      }else if(numeric!=null&&t.localIndex>=0&&t.localIndex<numeric.Length&&t.operandCount==0){
       var decl=numeric[t.localIndex];
       if(t.sourceDeclarationKind!=1||t.sourceDeclarationOffset!=decl.offset||t.sourceClass!=decl.declaredClass||t.sourceData!=1||t.sourceColumns!=Shape(decl)||t.sourceRows!=1||t.sourceElements!=1){e.status="Unresolved numeric argument declaration";return false;}
       n.kind="ArgumentInput";n.parameterIndex=t.localIndex;n.localDeclarationOffset=decl.offset;n.components=Shape(decl);
      }else if(ExactLocal(t)&&locals.TryGetValue(t.localIndex,out int value)){
       n.kind="LocalRead";n.localIndex=t.localIndex;n.localDeclarationOffset=descriptors[t.localIndex].offset;n.inputs=new[]{value};n.components=nodes[value].components;
      }else{e.status="Unbound local or parameter";return false;}
     }else if(!ReadProperty(r,p,t,n))return false;
    }else if(t.typeCode==4){
     int count=t.columnCount;
     if(t.dataType!=1||t.rowCount!=1||count<1||count>4||t.immediateWordCount!=count||t.immediateWordIndex<0||a.immediateWords==null||t.immediateWordIndex>a.immediateWords.Length-count||(count==1?t.classType!=2:t.classType!=3))return false;
     n.kind="Literal";n.components=count;n.words=new int[count];Array.Copy(a.immediateWords,t.immediateWordIndex,n.words,0,count);if(!n.words.All(Finite))return false;
    }else if(t.typeCode==2){
     switch(t.operatorCode){case 43:n.kind="Add";break;case 45:n.kind="Subtract";break;case 42:n.kind="Multiply";break;case 47:n.kind="Divide";break;default:return false;}
     if(t.argumentCount!=0||t.operandCount!=2||stack.Count<2||a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-2)return false;
     int left=stack[stack.Count-2],right=stack[stack.Count-1];if(a.operandTokenIndices[t.firstOperand]!=left+1||a.operandTokenIndices[t.firstOperand+1]!=right+1)return false;
     // Scalar broadcast only; unequal vector widths are not implicitly truncated.
     left=mapped[left];right=mapped[right];
     int lw=nodes[left].components,rw=nodes[right].components;
     if(lw!=rw&&lw!=1&&rw!=1)return false;
     n.components=Math.Max(lw,rw);n.inputs=new[]{left,right};stack.RemoveRange(stack.Count-2,2);
    }else if(t.typeCode==10){
     // Explicit float vector concatenation with exact total component count.
     // No implicit scalar replication, truncation, casts or matrix assembly.
     int widthOut=t.columnCount,count=t.argumentCount;
     if(t.classType!=3||t.dataType!=1||t.rowCount!=1||widthOut<2||widthOut>4||count<1||count>4||t.operandCount!=count||stack.Count<count||a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-count)return false;
     var args=stack.GetRange(stack.Count-count,count).ToArray();
     for(int j=0;j<count;j++)if(a.operandTokenIndices[t.firstOperand+j]!=args[j]+1)return false;
     n.inputs=args.Select(x=>mapped[x]).ToArray();if(n.inputs.Sum(x=>nodes[x].components)!=widthOut)return false;
     n.kind="Construct";n.components=widthOut;stack.RemoveRange(stack.Count-count,count);
    }else if(t.typeCode==7){
     int count=t.argumentCount;
     if(count<1||count>3||t.operandCount!=count||stack.Count<count||a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-count){e.status="Invalid intrinsic operands";return false;}
     var local=stack.GetRange(stack.Count-count,count).ToArray();
     for(int j=0;j<count;j++)if(a.operandTokenIndices[t.firstOperand+j]!=local[j]+1){e.status="Intrinsic operand order mismatch";return false;}
     var args=local.Select(x=>mapped[x]).ToArray();
     if(!Intrinsic(t.intrinsicCode,args.Select(x=>nodes[x].components).ToArray(),out n.kind,out n.components)){e.status="Unsupported intrinsic code or overload "+t.intrinsicCode;return false;}
     n.intrinsicCode=t.intrinsicCode;n.inputs=args;stack.RemoveRange(stack.Count-count,count);
    }else if(t.typeCode==5){
     int count=t.argumentCount;
     if(count<0||count>16||t.operandCount!=count||stack.Count<count||(count>0&&(a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-count))){e.status="Invalid call operands";return false;}
     var local=stack.GetRange(stack.Count-count,count).ToArray();
     for(int j=0;j<count;j++)if(a.operandTokenIndices[t.firstOperand+j]!=local[j]+1){e.status="Call operand order mismatch";return false;}
     var args=local.Select(x=>mapped[x]).ToArray();
     if(!ResolveCall(r,p,fn,t,out var original,out var target,out int command)){e.status="Unresolved or ambiguous call substitution";return false;}
     if(!CallSignature(original,args,nodes)||!CallSignature(target,args,nodes)){e.status="Unsupported call declaration or argument shape";return false;}
     stack.RemoveRange(stack.Count-count,count);
     var trace=new MaterialOperationCall{callerHandle=fn.handleWord,tokenOffset=t.offset,originalHandle=original.handleWord,effectiveHandle=target.handleWord,selectionCommandIndex=command,firstOperation=nodes.Count,arguments=args};
     calls.Add(trace);
     if(!TranslateBody(r,p,original,target,e,nodes,calls,active,ref budget,depth+1,args,null,null,out int nested))return false;
     trace.operationCount=nodes.Count-trace.firstOperation;
     mapped[i]=nested;stack.Add(i);continue;
    }else return false;
    if((t.typeCode==1||t.typeCode==4)&&t.operandCount!=0)return false;
    mapped[i]=nodes.Count;nodes.Add(n);stack.Add(i);
   }
    if(stack.Count!=1||stack[0]!=stop-1||mapped[stack[0]]!=nodes.Count-1){e.status="Expression root mismatch";return false;}
    int valueRoot=mapped[stack[0]];
    if(final){
     if(nodes[valueRoot].components!=width){e.status="Return expression shape mismatch";return false;}
     root=valueRoot;
    }else{
     int declaredWidth=Shape(descriptors[assignment]);
     if(assignmentCode!=0&&assignmentCode!=61){
      if(!locals.TryGetValue(assignment,out int prior)){e.status="Uninitialized compound assignment";return false;}
      int rhsWidth=nodes[valueRoot].components;
      if(rhsWidth!=declaredWidth&&rhsWidth!=1){e.status="Compound assignment width mismatch";return false;}
      string kind=assignmentCode==128?"Divide":assignmentCode==129?"Multiply":assignmentCode==130?"Subtract":"Add";
      nodes.Add(new MaterialOperation{kind=kind,components=declaredWidth,functionHandle=fn.handleWord,tokenOffset=a.tokens[end-1].offset,inputs=new[]{prior,valueRoot}});valueRoot=nodes.Count-1;
     }
     if(nodes[valueRoot].components!=declaredWidth){e.status="Local assignment width mismatch";return false;}
     nodes.Add(new MaterialOperation{kind="LocalWrite",components=declaredWidth,functionHandle=fn.handleWord,tokenOffset=st.offset,localIndex=assignment,localDeclarationOffset=descriptors[assignment].offset,inputs=new[]{valueRoot}});
     locals[assignment]=nodes.Count-1;
     if(nodes.Count>MaxTokens*2){e.status="Expanded operation budget";return false;}
    }
    cursor=end;
   }
   if(root<0||cursor!=a.tokens.Length||visited.Count!=a.statements.Length){root=-1;e.status="Incomplete straight-line body";return false;}
   return true;
   }finally{active.Remove(fn.slot);}
  }
  static bool ReadProperty(MaterialSourceRecord r,ShaderPackageSourceGraph p,ShaderAstToken t,MaterialOperation n){
   if(t.recordSlot<=0||t.recordSlot>p.records.Length||t.memberIndex<0)return false;
   var buffer=p.records[t.recordSlot-1];if(buffer==null||buffer.typeCode!=0||buffer.slot!=t.recordSlot||buffer.members==null||t.memberIndex>=buffer.members.Length)return false;
   var m=buffer.members[t.memberIndex];if(m==null||!m.shapeCandidate||m.wordCount<1||m.wordCount>4||(m.typeWord&15)!=1||((m.typeWord>>4)&15)!=m.wordCount||((m.typeWord>>8)&15)!=1||(m.typeWord>>20)!=1)return false;
   var bindings=r.commands.Where(c=>c.kind==1&&c.thirdWord==buffer.handleWord).ToArray();if(bindings.Length!=1)return false;
   var b=bindings[0];if(b.pcShaderObjectName!=buffer.name||(unchecked((uint)b.thirdWord)&4095)!=(uint)b.slot||b.index<0||b.index>=r.commands.Length||!ReferenceEquals(r.commands[b.index],b)||b.constantSpanIndex<0||r.candidateConstants==null||b.constantSpanIndex>=r.candidateConstants.Length||r.commands.Count(c=>c.constantSpanIndex==b.constantSpanIndex)!=1)return false;
   var s=r.candidateConstants[b.constantSpanIndex];if(s?.words==null||s.pcMembers==null||s.words.Length!=buffer.constantWordCount||s.length!=4L*buffer.constantWordCount||m.wordOffset<0||m.wordOffset>s.words.Length-m.wordCount)return false;
   var values=s.pcMembers.Where(v=>v!=null&&v.name==m.name).ToArray();if(values.Length!=1)return false;
   var v0=values[0];if(v0.relativeOffset!=4*m.wordOffset||v0.offset!=s.offset+v0.relativeOffset||v0.componentCount!=m.wordCount||v0.words?.Length!=m.wordCount||v0.finiteFloats?.Length!=m.wordCount)return false;
   for(int i=0;i<m.wordCount;i++){int w=s.words[m.wordOffset+i];if(w!=v0.words[i]||!Finite(w)||BitConverter.Int32BitsToSingle(w)!=v0.finiteFloats[i])return false;}
   n.kind="Property";n.components=m.wordCount;n.bufferHandle=buffer.handleWord;n.bufferName=buffer.name;n.memberName=m.name;n.memberIndex=t.memberIndex;n.memberDescriptorOffset=m.descriptorOffset;n.commandIndex=b.index;n.materialOffset=v0.offset;n.words=(int[])v0.words.Clone();return true;
  }
  static string Key(string hash,MaterialOperationExpression e){
   // Keys identify one expression, not a shader; property assignments do not affect topology.
   var text=new StringBuilder("UnityMT.Expression.v3|").Append(hash).Append('|');
   void I(int v){text.Append(v.ToString("x8",CultureInfo.InvariantCulture)).Append('|');}
   I(e.objectHandle);I(e.selectionHandle);I(e.root);I(e.calls.Length);
   foreach(var c in e.calls){I(c.callerHandle);I(c.originalHandle);I(c.effectiveHandle);I(c.firstOperation);I(c.operationCount);I(c.arguments.Length);foreach(int arg in c.arguments)I(arg);}
   foreach(var n in e.operations){text.Append(n.kind).Append('|');I(n.components);I(n.functionHandle);I(n.parameterIndex);if(n.localIndex>=0){I(n.localIndex);I(n.localDeclarationOffset);}I(n.inputs.Length);foreach(int i in n.inputs)I(i);if(n.kind=="Property"){I(n.bufferHandle);I(n.memberIndex);}else if(n.kind=="Literal"){foreach(int w in n.words)I(w);}else if(n.kind=="ContextInput"){I(n.contextStructureHandle);I(n.contextParameterIndex);I(n.memberIndex);}if(n.intrinsicCode>=0)I(n.intrinsicCode);}
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-","").ToLowerInvariant();
  }
 }
}
