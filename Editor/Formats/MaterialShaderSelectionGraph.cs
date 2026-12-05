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
 [Serializable] public sealed class MaterialShaderPassReference {
  public string name,status; public int packageOffset;
  // Original six handle slots (including zero); effective slots are one-based.
  public int[] originalHandles,effectiveSlots,reachableSlots;
  public int[] declaredStateSlots,resolvedStateSlots; public string[] declaredStateNames;
 }
 [Serializable] public sealed class MaterialShaderTechniqueGraph {
  public int classId,materialClassOffset,techniqueHandle,packageSlot,packageOffset=-1;
  public string className,techniqueName,status;
  public MaterialShaderPassReference[] passes=Array.Empty<MaterialShaderPassReference>();
  // Shared union across all declared passes; per-pass membership references slots.
  public MaterialShaderClosureNode[] nodes=Array.Empty<MaterialShaderClosureNode>();
  public MaterialShaderClosureEdge[] edges=Array.Empty<MaterialShaderClosureEdge>();
  internal static MaterialShaderTechniqueGraph Identify(MaterialSourceRecord r,ShaderPackageSourceGraph p){
   var g=new MaterialShaderTechniqueGraph{materialClassOffset=r.offset,status="Unresolved material class"};
   if(r.headerWords==null||r.headerWords.Length==0)return g;
   g.classId=r.headerWords[0];
   // PS4 DTI class CRC31 and constructor technique writes; full PC handle and
   // original name must agree. These are not runtime active-pass rules.
   switch(unchecked((uint)g.classId)){
    case 0x655a905bu:g.className="nDraw::DDMrlStdEstObj";g.techniqueName="TDDMaterialStdEstObj";g.techniqueHandle=unchecked((int)0xd8325b56u);break;
    case 0x7a116358u:g.className="nDraw::DDMrlStdEstScr";g.techniqueName="TDDMaterialStdEstScr";g.techniqueHandle=0x67026b52;break;
    case 0x6178bce8u:g.className="nDraw::DDMrlStdEstVfx";g.techniqueName="TDDMaterialStdEstVfx";g.techniqueHandle=unchecked((int)0xfaf96b57u);break;
    case 0x17ebebb4u:g.className="nDraw::DDMrlStdEstScrVtxAlpBld";g.techniqueName="TDDMaterialStdScrVtxAlpBld";g.techniqueHandle=unchecked((int)0xf5c0bb53u);break;
    case 0x2e97d054u:g.className="nDraw::DDMrlStdEstScrWater";g.techniqueName="TDDMaterialStdEstScrWater";g.techniqueHandle=unchecked((int)0x8cd93b55u);break;
    case 0x0854d484u:g.className="nDraw::MaterialNull";g.techniqueName="TMaterialNull";g.techniqueHandle=0x4af70b19;break;
    default:return g;
   }
   var t=p.Resolve(g.techniqueHandle,7);if(t==null||t.name!=g.techniqueName||t.technique==null){g.status="Class identified; constructor technique not resolved in package";return g;}
   g.packageSlot=t.slot;g.packageOffset=t.offset;g.status="PS4 constructor technique corroborated by PC class ID and exact MFX handle; declared passes only";
   g.passes=t.technique.passes.Select(x=>new MaterialShaderPassReference{name=x.name,packageOffset=x.offset,originalHandles=x.words.Take(6).ToArray(),effectiveSlots=new int[6],reachableSlots=Array.Empty<int>(),declaredStateSlots=x.stateSlots,resolvedStateSlots=x.resolvedStateSlots,declaredStateNames=x.stateNames}).ToArray();return g;
  }
 }
 // Candidate closure rooted at material selections, not technique/pass roots.
 // One replacement lookup per original function reference, not recursive alias
 // chasing. Preserve the original reference and the selected record separately.
 [Serializable] public sealed class MaterialShaderSelectionGraph {
  public string status;
  public MaterialShaderTechniqueGraph technique;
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
   int Effective(int original,out int command){
    command=-1;if(original<=0||original>p.records.Length)return 0;
    if(p.records[original-1].typeCode!=2)return original;
    if(blocked.Contains(original))return 0;
    if(bySlot.TryGetValue(original,out var replacement)){command=replacement.commandIndex;return replacement.selectionSlot;}
    return original;
   }
   bool Walk(IEnumerable<int> roots,out MaterialShaderClosureNode[] resultNodes,out MaterialShaderClosureEdge[] resultEdges){
    var queue=new Queue<int>(roots);bool incomplete=false;
    var seen=new HashSet<int>();var nodes=new List<MaterialShaderClosureNode>();var edges=new List<MaterialShaderClosureEdge>();
    while(queue.Count>0){int slot=queue.Dequeue();if(slot<=0||slot>p.records.Length){incomplete=true;continue;}if(!seen.Add(slot))continue;
     var owner=p.records[slot-1];nodes.Add(new MaterialShaderClosureNode{packageSlot=slot,packageOffset=owner.offset,handleWord=owner.handleWord,typeCode=owner.typeCode,name=owner.name,materialCommandIndex=!duplicateBindings.Contains(slot)&&bindings.TryGetValue(slot,out int cmd)?cmd:-1});
     if(owner.typeCode!=2)continue;var ast=owner.function?.ast;if(ast==null){incomplete=true;continue;}
     for(int i=0;i<ast.objectSlots.Length;i++){
      int original=ast.objectSlots[i],effective=Effective(original,out int command);if(effective==0)incomplete=true;
      edges.Add(new MaterialShaderClosureEdge{ownerSlot=slot,originalSlot=original,effectiveSlot=effective,originalName=original>0&&original<=p.records.Length?p.records[original-1].name:null,objectTableOffset=ast.objectOffset+2*i,selectionCommandIndex=command});if(effective>0)queue.Enqueue(effective);
     }
    }
    resultNodes=nodes.OrderBy(n=>n.packageSlot).ToArray();resultEdges=edges.ToArray();return incomplete;
   }
   partial|=Walk(selections.Where(s=>s.objectSlot>0&&!blocked.Contains(s.objectSlot)).Select(s=>s.selectionSlot),out g.nodes,out g.edges);
   g.status=partial?"Partial selection-rooted candidate closure; unresolved references retained":"Selection-rooted candidate closure; not a pass execution graph";
   var tech=MaterialShaderTechniqueGraph.Identify(r,p);g.technique=tech;
   if(tech.passes.Length>0){
    foreach(var pass in tech.passes)for(int i=0;i<pass.originalHandles.Length;i++)if(pass.originalHandles[i]!=0){var root=p.Resolve(pass.originalHandles[i],2);pass.effectiveSlots[i]=Effective(root?.slot??0,out _);}
    Walk(tech.passes.SelectMany(x=>x.effectiveSlots).Where(x=>x>0),out tech.nodes,out tech.edges);
    var adjacency=tech.edges.ToLookup(x=>x.ownerSlot);var nodeBySlot=tech.nodes.ToDictionary(x=>x.packageSlot);
    foreach(var pass in tech.passes){
     var seen=new HashSet<int>();var todo=new Queue<int>();bool incomplete=false;
     for(int i=0;i<pass.originalHandles.Length;i++)if(pass.originalHandles[i]!=0){if(pass.effectiveSlots[i]>0)todo.Enqueue(pass.effectiveSlots[i]);else incomplete=true;}
     while(todo.Count>0){int slot=todo.Dequeue();if(!seen.Add(slot))continue;
      if(!nodeBySlot.TryGetValue(slot,out var node)){incomplete=true;continue;}
      if(node.typeCode==2&&p.records[slot-1].function?.ast==null)incomplete=true;
      foreach(var edge in adjacency[slot])if(edge.effectiveSlot>0)todo.Enqueue(edge.effectiveSlot);else incomplete=true;
     }
     pass.reachableSlots=seen.OrderBy(x=>x).ToArray();pass.status=incomplete?"Partial candidate pass closure":"Candidate pass closure; activation unknown";
    }
   }
   return g;
  }
 }
}
