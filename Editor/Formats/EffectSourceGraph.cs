using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 // Serializable source index, not a list of convertible emitters. All references
 // are one-based indices into SourceDataAsset.nodes, including shared blocks.
 [Serializable] public sealed class EffectSourceEntry {
  public int index,entryNode,jointIndex,jointNode,generatorType,particleType,lifeType,moveType,alternativeFlag;
  public int generatorNode,particleNode,lifeNode,moveNode;
 }
 [Serializable] public sealed class EffectSourceGraph {
  public EffectSourceEntry[] entries;
  public int[] jointNodes,blockNodes;
  internal static EffectSourceGraph Build(SourceNode[] nodes){
   if(nodes==null)return null;
   var children=new List<int>[nodes.Length];
   for(int i=0;i<nodes.Length;i++){int p=nodes[i].parent;if(p>=0&&p<i){if(children[p]==null)children[p]=new List<int>();children[p].Add(i);}}
   int Child(int parent,string kind,string name=null){if(parent<0||parent>=nodes.Length||children[parent]==null)return -1;foreach(int i in children[parent])if(nodes[i].kind==kind&&(name==null||nodes[i].name==name))return i;return -1;}
   int Target(int reference){int span=Child(reference,"parameter span reference");if(span<0)return 0;var s=nodes[span];int target=s.targetNode;if(target<=0||target>nodes.Length)return 0;var n=nodes[target-1];return n.kind=="parameter block"&&n.offset==s.offset&&n.length==s.length?target:0;}
   int Bit(int schema,string name){int i=Child(schema,"effect bitfield",name);return i<0?-1:(int)nodes[i].integer;}
   var jointNodes=Enumerable.Range(0,nodes.Length).Where(i=>nodes[i].kind=="secondary reference").OrderBy(i=>nodes[i].offset).Select(Target).ToArray();
   var entries=new List<EffectSourceEntry>();
   foreach(int i in Enumerable.Range(0,nodes.Length).Where(i=>nodes[i].kind=="effect entry").OrderBy(i=>nodes[i].offset)){
    int schema=Child(i,"effect schema","EFL_INDEX"),joint=Bit(schema,"JointIndex");
    int jointLink=Child(schema,"effect joint reference");
    int jointNode=joint>=0&&joint<jointNodes.Length&&jointLink>=0?jointNodes[joint]:0;
    entries.Add(new EffectSourceEntry{index=entries.Count,entryNode=i+1,jointIndex=joint,jointNode=jointNode,generatorType=Bit(schema,"GeneratorType"),particleType=Bit(schema,"ParticleType"),lifeType=Bit(schema,"LifeType"),moveType=Bit(schema,"MoveType"),alternativeFlag=Bit(schema,"ParticleAlternativeFlag"),generatorNode=Target(Child(i,"parameter reference","Parameter slot 0")),particleNode=Target(Child(i,"parameter reference","Parameter slot 1")),lifeNode=Target(Child(i,"parameter reference","Parameter slot 2")),moveNode=Target(Child(i,"parameter reference","Parameter slot 3"))});
   }
   return new EffectSourceGraph{entries=entries.ToArray(),jointNodes=jointNodes,blockNodes=Enumerable.Range(0,nodes.Length).Where(i=>nodes[i].kind=="parameter block"||nodes[i].kind=="trailing span").Select(i=>i+1).ToArray()};
  }
 }
 // Access already-decoded source fields within their canonical block. A missing
 // or ambiguous field is not a default value. Never scans or decodes bytes.
 internal sealed class EffectSourceFields {
  readonly SourceNode[] nodes;
  readonly Dictionary<int,List<int>> children=new Dictionary<int,List<int>>();
  internal EffectSourceFields(SourceNode[] nodes){this.nodes=nodes;for(int i=0;i<nodes.Length;i++){int p=nodes[i].parent;if(p<0||p>=i)continue;if(!children.TryGetValue(p,out var list)){list=new List<int>();children.Add(p,list);}list.Add(i);}}
  internal SourceNode Block(int id)=>id>0&&id<=nodes.Length&&nodes[id-1].kind=="parameter block"?nodes[id-1]:null;
  internal SourceNode Find(int id,string kind,string name,int relative){var block=Block(id);if(block==null||relative<0||relative>=block.length)return null;SourceNode found=null;var pending=new Stack<int>();pending.Push(id-1);while(pending.Count>0){int i=pending.Pop();if(children.TryGetValue(i,out var list))foreach(int child in list){var n=nodes[child];if(n.kind=="effect usage table")continue;if(n.kind==kind&&(name==null||n.name==name)&&n.offset==block.offset+relative&&n.length<=block.length-relative){if(found!=null)return null;found=n;}pending.Push(child);}}return found;}
 }
}
