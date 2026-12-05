using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 // External offsets are in the bound MFX, never in the MRL byte stream.
 [Serializable] public sealed class MaterialShaderStateReference {
  public int materialHeaderOffset,handleWord,expectedType,packageSlot,packageOffset=-1;
  public string name;
 }
 [Serializable] public sealed class MaterialShaderSelection {
  public int commandIndex,objectSlot,selectionSlot,objectHandle,selectionHandle;
  public string status,objectName,selectionName;
 }
 [Serializable] public sealed class MaterialShaderClosureNode {
  public int packageSlot,packageOffset,handleWord,typeCode,materialCommandIndex=-1;
  public string name;
 }
 [Serializable] public sealed class MaterialShaderClosureEdge {
  public int ownerSlot,originalSlot,effectiveSlot,objectTableOffset,selectionCommandIndex=-1;
  public string originalName;
 }
 // Candidate closure rooted at material selections, not technique/pass roots.
 // One replacement lookup per original function reference, not recursive alias
 // chasing. Preserve the original reference and the selected record separately.
 [Serializable] public sealed class MaterialShaderSelectionGraph {
  public string status;
  public MaterialShaderStateReference[] states=Array.Empty<MaterialShaderStateReference>();
  public MaterialShaderSelection[] selections=Array.Empty<MaterialShaderSelection>();
  public MaterialShaderClosureNode[] nodes=Array.Empty<MaterialShaderClosureNode>();
  public MaterialShaderClosureEdge[] edges=Array.Empty<MaterialShaderClosureEdge>();
  internal static MaterialShaderSelectionGraph Build(MaterialSourceRecord r,ShaderPackageSourceGraph p){
   var g=new MaterialShaderSelectionGraph();var states=new List<MaterialShaderStateReference>();
   if(r.headerWords!=null&&r.headerWords.Length>=6)for(int i=3;i<=5;i++){
    var state=new MaterialShaderStateReference{materialHeaderOffset=r.offset+4*i,handleWord=r.headerWords[i],expectedType=i+1};
    var target=p.Resolve(state.handleWord,state.expectedType);if(target!=null){state.packageSlot=target.slot;state.packageOffset=target.offset;state.name=target.name;}states.Add(state);
   }g.states=states.ToArray();
   var selections=new List<MaterialShaderSelection>();var bySlot=new Dictionary<int,MaterialShaderSelection>();var blocked=new HashSet<int>();
   var bindings=new Dictionary<int,int>();var duplicateBindings=new HashSet<int>();int[] types={2,0,3,1};bool partial=states.Any(x=>x.packageSlot==0);
   foreach(var c in r.commands){
    var obj=c.kind>=0&&c.kind<types.Length&&(unchecked((uint)c.thirdWord)&4095)==(uint)c.slot?p.Resolve(c.thirdWord,types[c.kind]):null;
    if(obj!=null){if(bindings.ContainsKey(obj.slot))duplicateBindings.Add(obj.slot);else bindings.Add(obj.slot,c.index);}
    if(c.kind!=0)continue;
    var target=p.Resolve(c.valueWord,2);var selection=new MaterialShaderSelection{commandIndex=c.index,objectHandle=c.thirdWord,selectionHandle=c.valueWord,objectSlot=obj?.slot??0,selectionSlot=target?.slot??0,objectName=obj?.name,selectionName=target?.name};selections.Add(selection);
    if(obj==null){selection.status="Unresolved object handle";partial=true;continue;}
    if(bySlot.ContainsKey(obj.slot)){blocked.Add(obj.slot);partial=true;}else bySlot.Add(obj.slot,selection);
    if(target==null){blocked.Add(obj.slot);partial=true;}
    selection.status=target==null?"Unresolved selection handle":"Exact object and selection handles";
   }
   foreach(var s in selections)if(s.objectSlot>0&&blocked.Contains(s.objectSlot)){s.status="Unresolved or ambiguous selection; no replacement assumed";}
   g.selections=selections.ToArray();
   var queue=new Queue<int>();foreach(var s in selections)if(s.objectSlot>0&&!blocked.Contains(s.objectSlot))queue.Enqueue(s.selectionSlot);
   var seen=new HashSet<int>();var nodes=new List<MaterialShaderClosureNode>();var edges=new List<MaterialShaderClosureEdge>();
   while(queue.Count>0){int slot=queue.Dequeue();if(slot<=0||slot>p.records.Length){partial=true;continue;}if(!seen.Add(slot))continue;
    var owner=p.records[slot-1];nodes.Add(new MaterialShaderClosureNode{packageSlot=slot,packageOffset=owner.offset,handleWord=owner.handleWord,typeCode=owner.typeCode,name=owner.name,materialCommandIndex=!duplicateBindings.Contains(slot)&&bindings.TryGetValue(slot,out int cmd)?cmd:-1});
    if(owner.typeCode!=2)continue;var ast=owner.function?.ast;if(ast==null){partial=true;continue;}
    for(int i=0;i<ast.objectSlots.Length;i++){
     int original=ast.objectSlots[i],effective=original,command=-1;
     if(original<=0||original>p.records.Length){effective=0;partial=true;}
     else if(p.records[original-1].typeCode==2){
      if(blocked.Contains(original)){effective=0;partial=true;}
      else if(bySlot.TryGetValue(original,out var replacement)){effective=replacement.selectionSlot;command=replacement.commandIndex;}
     }
     edges.Add(new MaterialShaderClosureEdge{ownerSlot=slot,originalSlot=original,effectiveSlot=effective,originalName=original>0&&original<=p.records.Length?p.records[original-1].name:null,objectTableOffset=ast.objectOffset+2*i,selectionCommandIndex=command});if(effective>0)queue.Enqueue(effective);
    }
   }
   g.nodes=nodes.OrderBy(n=>n.packageSlot).ToArray();g.edges=edges.ToArray();
   g.status=partial?"Partial selection-rooted candidate closure; unresolved references retained":"Selection-rooted candidate closure; not a pass execution graph";return g;
  }
 }
}
