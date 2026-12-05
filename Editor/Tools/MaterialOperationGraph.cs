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
  public int components,tokenOffset,bufferHandle,memberIndex=-1,memberDescriptorOffset=-1,commandIndex=-1,materialOffset=-1;
  public int[] inputs=Array.Empty<int>(); // zero-based operation indices in original operand order
  public int[] words; // literal or authored property bits; no clamping or color conversion
  public string bufferName,memberName;
 }
 [Serializable] public sealed class MaterialOperationExpression {
  public string objectName,selectionName,status,expressionKey;
  public int objectHandle,selectionHandle,commandIndex=-1,root=-1;
  public MaterialOperation[] operations=Array.Empty<MaterialOperation>();
 }
 [Serializable] public sealed class MaterialOperationGraph {
  public string packageSha256,status;
  public int materialHash,materialIndex,drawWord,flagsWord;
  public MaterialOperationExpression[] expressions=Array.Empty<MaterialOperationExpression>();
  const int MaxTokens=256;
  static bool Finite(int word){float f=BitConverter.Int32BitsToSingle(word);return !float.IsNaN(f)&&!float.IsInfinity(f);}
  static int Shape(ShaderNamedDescriptor d)=>d!=null&&d.declaredData==1&&d.declaredRows==1&&d.declaredColumns>=1&&d.declaredColumns<=4&&d.declaredElements==1&&(d.declaredClass==2&&d.declaredColumns==1||d.declaredClass==3&&d.declaredColumns>=2)?d.declaredColumns:0;
  // No shader key is emitted until surface, pass and state translation are complete.
  public static MaterialOperationGraph Build(MaterialSourceGraph source,MaterialSourceRecord record,ShaderPackageSourceGraph package,string packageSha256){
   var g=new MaterialOperationGraph{packageSha256=packageSha256,materialHash=record?.hashWord??0,materialIndex=record?.index??-1,drawWord=record?.drawFields?.drawWord??0,flagsWord=record?.drawFields?.flagsWord??0,status="No matching bound PC package"};
   if(source==null||record==null||package==null||string.IsNullOrEmpty(packageSha256)||packageSha256.Length!=64||!packageSha256.All(c=>Uri.IsHexDigit(c))||!string.Equals(source.shaderPackageSha256,packageSha256,StringComparison.Ordinal)||source.records==null||record.index<0||record.index>=source.records.Length||!ReferenceEquals(source.records[record.index],record))return g;
   if(record.commands==null||record.commands.Length!=record.declaredCommandCount||record.commands.Length>4095||record.commands.Any(c=>c==null)||record.shaderSelectionGraph?.selections==null){g.status="Unframed or unbound selection commands";return g;}
   var selections=record.shaderSelectionGraph.selections;
   if(selections.Length>record.commands.Length){g.status="Invalid selection count";return g;}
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
   e.status="Unsupported return declaration or body";
   int width=Shape(fn.function?.firstDescriptor);if(width==0||width!=Shape(obj.function?.firstDescriptor))return;
   var a=fn.function.ast;
   if(a?.statements==null||a.tokens==null||a.statements.Length!=3||a.tokens.Length==0||a.tokens.Length>MaxTokens)return;
   var block=a.statements[0];var ret=a.statements[1];var expr=a.statements[2];
   if(block.typeCode!=1||block.parentIndex!=0||block.childIndices?.Length!=1||block.childIndices[0]!=2||ret.typeCode!=11||ret.parentIndex!=1||ret.childIndices?.Length!=1||ret.childIndices[0]!=3||expr.typeCode!=3||expr.parentIndex!=2||expr.firstToken!=0||expr.tokenCount!=a.tokens.Length||expr.expressionRoots?.Length!=1||expr.expressionRoots[0]!=a.tokens.Length)return;
   var nodes=new List<MaterialOperation>();var stack=new List<int>();
   for(int i=0;i<a.tokens.Length;i++){
    var t=a.tokens[i];var n=new MaterialOperation{tokenOffset=t.offset};e.status="Unsupported or unresolved token "+t.typeCode+" at "+t.offset.ToString("x",CultureInfo.InvariantCulture);
    if(t.typeCode==1){
     if(!ReadProperty(r,p,t,n))return;
    }else if(t.typeCode==4){
     int count=t.columnCount;
     if(t.dataType!=1||t.rowCount!=1||count<1||count>4||t.immediateWordCount!=count||t.immediateWordIndex<0||a.immediateWords==null||t.immediateWordIndex>a.immediateWords.Length-count||(count==1?t.classType!=2:t.classType!=3))return;
     n.kind="Literal";n.components=count;n.words=new int[count];Array.Copy(a.immediateWords,t.immediateWordIndex,n.words,0,count);if(!n.words.All(Finite))return;
    }else if(t.typeCode==2){
     switch(t.operatorCode){case 43:n.kind="Add";break;case 45:n.kind="Subtract";break;case 42:n.kind="Multiply";break;case 47:n.kind="Divide";break;default:return;}
     if(t.argumentCount!=0||t.operandCount!=2||stack.Count<2||a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-2)return;
     int left=stack[stack.Count-2],right=stack[stack.Count-1];if(a.operandTokenIndices[t.firstOperand]!=left+1||a.operandTokenIndices[t.firstOperand+1]!=right+1)return;
     // Scalar broadcast only; unequal vector widths are not implicitly truncated.
     int lw=nodes[left].components,rw=nodes[right].components;
     if(lw!=rw&&lw!=1&&rw!=1)return;
     n.components=Math.Max(lw,rw);n.inputs=new[]{left,right};stack.RemoveRange(stack.Count-2,2);
    }else if(t.typeCode==10){
     // Explicit float vector constructor from scalar arguments only. No casts or matrix assembly.
     int count=t.columnCount;
     if(t.classType!=3||t.dataType!=1||t.rowCount!=1||count<2||count>4||t.argumentCount!=count||t.operandCount!=count||stack.Count<count||a.operandTokenIndices==null||t.firstOperand<0||t.firstOperand>a.operandTokenIndices.Length-count)return;
     var args=stack.GetRange(stack.Count-count,count).ToArray();
     for(int j=0;j<count;j++)if(nodes[args[j]].components!=1||a.operandTokenIndices[t.firstOperand+j]!=args[j]+1)return;
     n.kind="Construct";n.components=count;n.inputs=args;stack.RemoveRange(stack.Count-count,count);
    }else return;
    if((t.typeCode==1||t.typeCode==4)&&t.operandCount!=0)return;
    nodes.Add(n);stack.Add(i);
   }
   if(stack.Count!=1||stack[0]!=nodes.Count-1||nodes[stack[0]].components!=width){e.status="Return expression shape mismatch";return;}
   e.operations=nodes.ToArray();e.root=stack[0];e.status="Translated bounded float expression; execution and surface mapping unresolved";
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
   var text=new StringBuilder("UnityMT.Expression.v1|").Append(hash).Append('|');
   void I(int v){text.Append(v.ToString("x8",CultureInfo.InvariantCulture)).Append('|');}
   I(e.objectHandle);I(e.selectionHandle);I(e.root);
   foreach(var n in e.operations){text.Append(n.kind).Append('|');I(n.components);I(n.inputs.Length);foreach(int i in n.inputs)I(i);if(n.kind=="Property"){I(n.bufferHandle);I(n.memberIndex);}else if(n.kind=="Literal"){foreach(int w in n.words)I(w);}}
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-","").ToLowerInvariant();
  }
 }
}
