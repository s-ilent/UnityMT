using System;
using System.Collections.Generic;
using System.Text;
namespace UnityMT {
 [Serializable] public sealed class EffectIndexRecord {
  public int index,node,offset;
  public int[] rawWords=Array.Empty<int>(),offsetWords=Array.Empty<int>(),typeWords=Array.Empty<int>(),blockNodes=Array.Empty<int>();
  public int jointIndex=-1,alternativeFlag=-1;
 }
 [Serializable] public sealed class EffectBlockRecord {
  public int node,offset,length;
  public int[] schemaNodes=Array.Empty<int>(),fieldNodes=Array.Empty<int>(),pathNodes=Array.Empty<int>(),referenceNodes=Array.Empty<int>(),opaqueNodes=Array.Empty<int>();
  public int[] incomingNodes=Array.Empty<int>(),curveNodes=Array.Empty<int>();
 }
 [Serializable] public sealed class EffectKeyRecord {
  public int node,offset,frameWord;
  public int[] payloadWords=Array.Empty<int>();
 }
 [Serializable] public sealed class EffectCurveRecord {
  public int node,blockNode,offset,length,headerWord,count,components,referenceTypeCandidate,interpolationTypeCandidate,reservedBits;
  public bool fixedAngle,singleParameter,loop,initialOnly,packedColor;
  public string encoding;
  public EffectKeyRecord[] keys=Array.Empty<EffectKeyRecord>();
 }
 [Serializable] public sealed class EffectProviderRecord {
  public int node,index,offset,length,leadingWord,pathOffset,pathLength,parameterOffset,parameterLength;
  public string path;
  public int[] positionWords=Array.Empty<int>();
 }
 [Serializable] public sealed class EffectProviderGroup {
  public int node,index,offset,length,declaredCount;
  public EffectProviderRecord[] entries=Array.Empty<EffectProviderRecord>();
 }
 [Serializable] public sealed class EffectAtlasEntryRecord {
  public int node,index,offset,recordOffset,recordCount;
  public int[] descriptorWords=Array.Empty<int>();
  // The original 24-byte records are accessible in source order from the snapshot.
  public int[] recordNodes=Array.Empty<int>();
 }
 [Serializable] public sealed class EffectPathSourceRecord {
  public int node,blockNode,offset,length;
  public string path,originalClass,classCandidate;
  public bool scanned,candidateClassOnly;
 }
 [Serializable] public sealed class EffectHeaderReference {
  public int offset,rawWord,targetNode;
  public string name,status;
 }
 // Source-first index of framed records; original schema nodes remain the
 // canonical field store and the snapshot remains the canonical raw byte store.
 [Serializable] public sealed class EffectRecordGraph {
  public string signature,status;
  public bool envelopeMatches,tableFramed,sourceTreeFramed;
  public int sourceEnd,declaredEntries,declaredSecondary,baseFpsWord,unitFlagsWord,unitGeneratorTypeCandidate,unitMoveTypeCandidate,jointShareCandidate;
  public int[] headerWords=Array.Empty<int>(),secondaryWords=Array.Empty<int>(),resourcePathNodes=Array.Empty<int>();
  public EffectHeaderReference[] headerReferences=Array.Empty<EffectHeaderReference>();
  public EffectPathSourceRecord[] pathRecords=Array.Empty<EffectPathSourceRecord>();
  public EffectIndexRecord[] indices=Array.Empty<EffectIndexRecord>();
  public EffectBlockRecord[] blocks=Array.Empty<EffectBlockRecord>();
  public EffectCurveRecord[] curves=Array.Empty<EffectCurveRecord>();
  public EffectProviderGroup[] providerGroups=Array.Empty<EffectProviderGroup>();
  public EffectAtlasEntryRecord[] atlasEntries=Array.Empty<EffectAtlasEntryRecord>();
  public int stripPartsWord,stripJointsWord,stripVerticesWord,stripIndicesWord;
  public int unresolvedTailOffset=-1,unresolvedTailLength;
  internal static EffectRecordGraph Build(byte[] bytes,SourceNode[] nodes,string signature,EffectSourceGraph graph=null){
   var g=new EffectRecordGraph{signature=signature,status="Unresolved envelope; original snapshot retained"};
   var b=new Bin(bytes);int header=signature=="EFL"?48:signature=="EAN"?16:signature=="epv"?12:32;
   int W(int p)=>unchecked((int)b.U32(p));
   int[] Words(int p,int count){var v=new int[count];for(int j=0;j<count;j++)v[j]=W(p+4*j);return v;}
   g.headerWords=Words(0,Math.Min(header,bytes.Length)/4);
   if(bytes.Length<header||b.Text(0,4)!=signature)return g;
   uint version=signature=="EFL"?0x20120306u:signature=="EAN"?0x20120224u:signature=="EFS"?0x20080912u:22u;
   if(b.U32(4)!=version||signature!="epv"&&b.U32(8)!=bytes.Length-header)return g;
   g.envelopeMatches=true;g.sourceEnd=header;
   var children=new List<int>[nodes.Length];var owner=new int[nodes.Length];
   var pathNodes=new List<int>();var blockMap=new Dictionary<int,EffectBlockRecord>();
   var groups=new List<EffectProviderGroup>();var atlases=new List<EffectAtlasEntryRecord>();
   var curveRows=new List<EffectCurveRecord>();
   for(int i=0;i<nodes.Length;i++){
    var n=nodes[i];int p=n.parent;
    if(p>=0&&p<i){if(children[p]==null)children[p]=new List<int>();children[p].Add(i);owner[i]=owner[p];}
    if(n.kind=="parameter block"||n.kind=="trailing span"){owner[i]=i+1;blockMap.Add(i+1,new EffectBlockRecord{node=i+1,offset=n.offset,length=n.length});}
    if(!string.IsNullOrEmpty(n.resourcePath))pathNodes.Add(i+1);
   }
   g.resourcePathNodes=pathNodes.ToArray();
   var pathRecords=new List<EffectPathSourceRecord>();
   foreach(int id in pathNodes){
    var n=nodes[id-1];bool strip=n.name=="PathStripPath"&&n.kind=="effect path field"&&n.resourcePath.StartsWith("effect/efs/",StringComparison.OrdinalIgnoreCase);
    pathRecords.Add(new EffectPathSourceRecord{node=id,blockNode=owner[id-1],offset=n.offset,length=n.length,path=n.resourcePath,originalClass=n.resourceClass,
     classCandidate=strip?"rEffectStrip":n.resourceClass,scanned=n.kind=="path candidate",candidateClassOnly=strip});
   }
   g.pathRecords=pathRecords.ToArray();
   if(signature=="EFL"){
    g.baseFpsWord=W(12);g.declaredEntries=b.U16(16);g.declaredSecondary=b.U16(18);g.unitFlagsWord=W(20);
    g.unitGeneratorTypeCandidate=g.unitFlagsWord&15;g.unitMoveTypeCandidate=(g.unitFlagsWord>>4)&15;g.jointShareCandidate=(g.unitFlagsWord>>8)&15;
    int end=48+16*g.declaredEntries+4*g.declaredSecondary;
    if(end<=bytes.Length){
     g.tableFramed=true;g.sourceEnd=end;g.indices=new EffectIndexRecord[g.declaredEntries];g.secondaryWords=Words(48+16*g.declaredEntries,g.declaredSecondary);
     for(int i=0;i<g.indices.Length;i++){
      int p=48+16*i;var raw=Words(p,4);var row=new EffectIndexRecord{index=i,offset=p,rawWords=raw,offsetWords=Array.ConvertAll(raw,x=>(int)(unchecked((uint)x)>>8)),
       typeWords=new[]{raw[2]&15,raw[1]&255,(raw[2]>>4)&15,raw[3]&15},jointIndex=raw[0]&255,alternativeFlag=(raw[3]>>4)&15,blockNodes=new int[4]};
      if(graph!=null&&i<graph.entries.Length){var e=graph.entries[i];row.node=e.entryNode;row.blockNodes=new[]{e.generatorNode,e.particleNode,e.lifeNode,e.moveNode};}
      g.indices[i]=row;
     }
    }
    var refs=new List<EffectHeaderReference>();
    string[] names={"UnitGeneratorParamOffset","UnitMoveParamOffset","UnitJointParamOffset","UnitParamOffset"};
    for(int i=0;i<4;i++){int p=32+4*i,raw=W(p);var row=new EffectHeaderReference{offset=p,rawWord=raw,name=names[i],status=raw==0?"Zero / absent candidate":"Unresolved payload-relative offset candidate"};
     if(raw>0&&raw<bytes.Length-48){int at=48+raw;foreach(var block in blockMap.Values)if(block.offset==at){row.targetNode=block.node;row.status="Matches existing span start; role unverified";break;}}
     refs.Add(row);
    }g.headerReferences=refs.ToArray();
    g.sourceTreeFramed=g.tableFramed&&graph!=null&&graph.entries.Length==g.declaredEntries&&graph.blockNodes.Length>0;
    if(g.sourceTreeFramed)g.sourceEnd=bytes.Length;
   }else if(signature=="epv"){
    g.declaredEntries=W(8);
    for(int i=0;i<nodes.Length;i++)if(nodes[i].kind=="effect group"){
     var n=nodes[i];var group=new EffectProviderGroup{node=i+1,index=groups.Count,offset=n.offset,length=n.length,declaredCount=W(n.offset)};
     var entries=new List<EffectProviderRecord>();
     if(children[i]!=null)foreach(int j in children[i])if(nodes[j].kind=="effect provider entry"){
      var e=nodes[j];int link=-1;if(children[j]!=null)foreach(int k in children[j])if(nodes[k].kind=="resource"&&nodes[k].resourceClass=="rEffectList"){link=k;break;}
      if(link<0)continue;var path=nodes[link];int param=path.offset+path.length;
      if(e.offset+e.length-param!=226)continue;
      entries.Add(new EffectProviderRecord{node=j+1,index=entries.Count,offset=e.offset,length=e.length,leadingWord=W(e.offset),pathOffset=path.offset,pathLength=path.length,path=path.resourcePath,parameterOffset=param,parameterLength=226,positionWords=Words(param+32,3)});
     }
     group.entries=entries.ToArray();groups.Add(group);
    }
    g.providerGroups=groups.ToArray();
    foreach(var n in nodes)if(n.name=="Trailing fields"&&n.length==8){g.unresolvedTailOffset=n.offset;g.unresolvedTailLength=8;g.sourceEnd=n.offset;g.sourceTreeFramed=groups.Count==g.declaredEntries;}
    g.tableFramed=g.sourceTreeFramed;
   }else if(signature=="EAN"){
    g.declaredEntries=W(12);
    for(int i=0;i<nodes.Length;i++)if(nodes[i].kind=="animation entry"){
     var n=nodes[i];var row=new EffectAtlasEntryRecord{node=i+1,index=atlases.Count,offset=n.offset,descriptorWords=Words(n.offset,8),recordOffset=16+W(n.offset),recordCount=W(n.offset+4)};
     var records=new List<int>();if(children[i]!=null)foreach(int j in children[i])if(nodes[j].kind=="table"&&nodes[j].name=="Records"&&children[j]!=null)foreach(int k in children[j])if(nodes[k].kind=="animation record")records.Add(k+1);
     row.recordNodes=records.ToArray();atlases.Add(row);
    }
    g.atlasEntries=atlases.ToArray();g.tableFramed=g.declaredEntries>=0&&atlases.Count==g.declaredEntries&&16L+32L*g.declaredEntries<=bytes.Length;
    g.sourceTreeFramed=g.tableFramed&&Array.TrueForAll(g.atlasEntries,x=>x.recordNodes.Length==x.recordCount)&&nodes.Length>2;
    if(g.sourceTreeFramed)g.sourceEnd=bytes.Length;
   }else if(signature=="EFS"){
    g.stripPartsWord=W(16);g.stripJointsWord=W(20);g.stripVerticesWord=W(24);g.stripIndicesWord=W(28);
    g.unresolvedTailOffset=32;g.unresolvedTailLength=bytes.Length-32;
   }
   var members=new Dictionary<int,List<int>>();foreach(int id in blockMap.Keys)members.Add(id,new List<int>());
   for(int i=0;i<nodes.Length;i++)if(owner[i]!=0&&i+1!=owner[i])members[owner[i]].Add(i);
   foreach(var block in blockMap.Values){
    var schemas=new List<int>();var fields=new List<int>();var paths=new List<int>();var references=new List<int>();var opaque=new List<int>();var incoming=new List<int>();var curves=new List<int>();
    foreach(int i in members[block.node]){
     var n=nodes[i];string kind=n.kind;
     if(kind=="effect schema"||kind=="effect inherited schema"||kind=="effect common fields"||kind=="effect subclass layout"||kind=="effect movement layout"||kind=="effect lens flare array"||kind=="effect path array")schemas.Add(i+1);
     if(kind=="effect bitfield"||kind=="effect integer field"||kind=="effect float field"||kind=="effect U16 range"||kind=="effect integer array"||kind=="effect word"||kind=="effect lifetime raw word"||kind=="effect enum"||kind=="effect float candidates")fields.Add(i+1);
     if(!string.IsNullOrEmpty(n.resourcePath)||kind=="effect path field")paths.Add(i+1);
     if(kind=="effect internal offset"||kind=="effect subclass reference")references.Add(i+1);
     if(kind=="opaque"||kind=="effect subclass target")opaque.Add(i+1);
     if(kind=="effect usage")incoming.Add(i+1);
     if(kind=="effect movement keyframes"||kind=="effect particle keyframes"||kind=="effect particle colour keyframes"||kind=="effect subclass keyframes"){
      int count=(int)(b.U32(n.offset)&255),stride=count>0?(n.length-4)/count:0;
      if(count<=0||(stride!=12&&stride!=28)||4+count*stride!=n.length)continue;
      bool packed=kind=="effect particle colour keyframes"||(kind=="effect subclass keyframes"&&n.name=="Place colour keyframes");
      int raw=W(n.offset);var curve=new EffectCurveRecord{node=i+1,blockNode=block.node,offset=n.offset,length=n.length,headerWord=raw,count=count,
       components=packed?0:stride==28?3:1,encoding=n.name,packedColor=packed,
       fixedAngle=(raw&256)!=0,singleParameter=(raw&512)!=0,reservedBits=(raw>>10)&0x3fff,referenceTypeCandidate=(raw>>24)&7,interpolationTypeCandidate=(raw>>27)&7,loop=(raw&(1<<30))!=0,initialOnly=raw<0};
      var keys=new List<EffectKeyRecord>();if(children[i]!=null)foreach(int j in children[i]){
       var key=nodes[j];if(key.kind!="effect schema"||!key.name.StartsWith("Key ",StringComparison.Ordinal)||key.length!=stride||key.offset!=n.offset+4+keys.Count*stride)continue;
       keys.Add(new EffectKeyRecord{node=j+1,offset=key.offset,frameWord=W(key.offset),payloadWords=Words(key.offset+4,(stride-4)/4)});
      }
      if(keys.Count==count){curve.keys=keys.ToArray();curveRows.Add(curve);curves.Add(i+1);}
     }
    }
    block.schemaNodes=schemas.ToArray();block.fieldNodes=fields.ToArray();block.pathNodes=paths.ToArray();block.referenceNodes=references.ToArray();block.opaqueNodes=opaque.ToArray();block.incomingNodes=incoming.ToArray();block.curveNodes=curves.ToArray();
   }
   var ordered=new List<EffectBlockRecord>(blockMap.Values);ordered.Sort((x,y)=>x.offset.CompareTo(y.offset));
   g.blocks=ordered.ToArray();g.curves=curveRows.ToArray();
   g.status=g.sourceTreeFramed?"Existing source framing indexed; semantics remain candidate":g.tableFramed?"Bounded descriptor table only; unresolved spans":"Header retained; payload framing unresolved";
   return g;
  }
  public int[] AtlasWords(byte[] snapshot,int entry,int row){
   if(entry<0||entry>=atlasEntries.Length)throw new ArgumentOutOfRangeException(nameof(entry));
   var e=atlasEntries[entry];if(row<0||row>=e.recordNodes.Length)throw new ArgumentOutOfRangeException(nameof(row));
   var b=new Bin(snapshot);int p=checked(e.recordOffset+24*row);b.Range(p,24);var words=new int[6];for(int i=0;i<6;i++)words[i]=unchecked((int)b.U32(p+4*i));return words;
  }
 }
}
