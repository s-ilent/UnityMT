using System;
using System.Collections.Generic;
namespace UnityMT {
 // These graphs index already framed PC source-tree nodes. They do not add
 // accepted binary layouts or use native object sizes as wire widths.
 [Serializable] public sealed class GplSourceChild {
  public int node,offset,length,stageWord,groupWord,splitXWord,splitZWord;
 }
 [Serializable] public sealed class GplSourceGroup {
  public int node,slot,offset,length,packedWord,priorityCandidate,unknownHighBits,suffixOffset,suffixLength;
  public bool disableSplitCandidate,partsCandidate,markerPositionCandidate;
  public GplSourceChild[] children=Array.Empty<GplSourceChild>();
 }
 [Serializable] public sealed class GplSourceGraph {
  public int version,declaredGroupsWord,sourceEnd;
  public bool simpleFramed;
  public int[] slotWords=Array.Empty<int>(),counterWords=Array.Empty<int>();
  public GplSourceGroup[] groups=Array.Empty<GplSourceGroup>();
  public GplSourceGroup firstGroupPrefixCandidate;
  internal static GplSourceGraph Build(SourceTree tree){
   var g=new GplSourceGraph();var b=new Bin(tree.Bytes);
   if(tree.Bytes.Length<12||b.U32(0)!=0x006c7067u||b.U32(4)!=70||b.U32(8)!=512)return g;
   g.version=70;g.sourceEnd=12;
   var groups=new List<GplSourceGroup>();var children=new Dictionary<int,List<GplSourceChild>>();
   foreach(var n in tree.Nodes){
    if(n.name=="Indexed flag table"&&n.length==2048){
     g.slotWords=new int[512];for(int j=0;j<512;j++)g.slotWords[j]=unchecked((int)b.U32(n.offset+4*j));
     g.sourceEnd=n.offset+n.length;
    }else if(n.name=="Flagged slot count"){g.declaredGroupsWord=unchecked((int)b.U32(n.offset));g.sourceEnd=n.offset+n.length;}
    else if(n.name=="Record counters"&&n.length==36){g.counterWords=new int[9];for(int j=0;j<9;j++)g.counterWords[j]=unchecked((int)b.U32(n.offset+4*j));g.sourceEnd=n.offset+n.length;}
    else if(n.name=="Gimmick group records"&&n.status=="Framed"){g.simpleFramed=true;g.sourceEnd=n.offset+n.length;}
   }
   if(g.slotWords.Length==512&&g.declaredGroupsWord==0&&tree.Bytes.Length==2064){g.simpleFramed=true;return g;}
   if(!g.simpleFramed){
    for(int i=0;i<tree.Nodes.Count;i++){
     var n=tree.Nodes[i];if(n.kind!="gpl prefix group")continue;
     var raw=b.U32(n.offset);var prefix=new GplSourceGroup{node=i+1,slot=n.objectId,offset=n.offset,length=n.length,packedWord=unchecked((int)raw),priorityCandidate=(int)((raw>>9)&0x3ffff),
      disableSplitCandidate=(raw&(1u<<27))!=0,partsCandidate=(raw&(1u<<28))!=0,markerPositionCandidate=(raw&(1u<<29))!=0,unknownHighBits=(int)(raw>>30),suffixOffset=n.offset+n.length,suffixLength=0};
     var candidates=new List<GplSourceChild>();
     for(int j=i+1;j<tree.Nodes.Count;j++){
      var c=tree.Nodes[j];if(c.parent!=i||c.kind!="gpl prefix child")continue;int p=c.offset;
      candidates.Add(new GplSourceChild{node=j+1,offset=p,length=c.length,stageWord=unchecked((int)b.U32(p)),groupWord=unchecked((int)b.U32(p+4)),splitXWord=unchecked((int)b.U32(p+8)),splitZWord=unchecked((int)b.U32(p+12))});
     }
     prefix.children=candidates.ToArray();g.firstGroupPrefixCandidate=prefix;g.sourceEnd=prefix.suffixOffset;break;
    }
    return g;
   }
   for(int i=0;i<tree.Nodes.Count;i++){
    var n=tree.Nodes[i];if(n.kind=="gpl group"){
     uint raw=b.U32(n.offset);int count=b.I(n.offset+4);
     groups.Add(new GplSourceGroup{node=i+1,slot=n.objectId,offset=n.offset,length=n.length,packedWord=unchecked((int)raw),
      priorityCandidate=(int)((raw>>9)&0x3ffff),disableSplitCandidate=(raw&(1u<<27))!=0,partsCandidate=(raw&(1u<<28))!=0,
      markerPositionCandidate=(raw&(1u<<29))!=0,unknownHighBits=(int)(raw>>30),suffixOffset=n.offset+8+16*count,suffixLength=81});
     children.Add(i,new List<GplSourceChild>());
    }else if(n.kind=="gpl child"&&children.TryGetValue(n.parent,out var list)){
     int p=n.offset;
     list.Add(new GplSourceChild{node=i+1,offset=p,length=n.length,stageWord=unchecked((int)b.U32(p)),groupWord=unchecked((int)b.U32(p+4)),
      splitXWord=unchecked((int)b.U32(p+8)),splitZWord=unchecked((int)b.U32(p+12))});
    }
   }
   foreach(var row in groups)row.children=children[row.node-1].ToArray();
   g.groups=groups.ToArray();return g;
  }
 }
 [Serializable] public sealed class NavigationSourceLink {
  public int node,offset,targetTriangle,unknownWord,edge,costWord,word4,word5,targetNode;
  public bool sharedEdgeCandidate;
 }
 [Serializable] public sealed class NavigationSourceTriangle {
  public int node,index,offset,length,flagOffset=-1,flagByte;
  public int[] attributeWords=Array.Empty<int>(),flagFloatWords=Array.Empty<int>(),areaWords=Array.Empty<int>(),corners=Array.Empty<int>();
  public NavigationSourceLink[] links=Array.Empty<NavigationSourceLink>();
 }
 [Serializable] public sealed class NavigationSourceGraph {
  public int version,nameOffset=-1,nameLength,vertexOffset,vertexStride,vertexCount,sourceEnd;
  public int[] headerWords=Array.Empty<int>();
  public int countsOffset=-1,declaredVertices,declaredTriangles,additionalCountWord,vertexExtras;
  public bool geometryFramed;
  public NavigationSourceTriangle[] triangles=Array.Empty<NavigationSourceTriangle>();
  public byte[] Vertex(byte[] snapshot,int index){
   if(index<0||index>=vertexCount)throw new ArgumentOutOfRangeException(nameof(index));
   return SourceRecordWindowRules.Row(snapshot,vertexOffset,vertexCount,vertexStride,index);
  }
  internal static NavigationSourceGraph Build(SourceTree tree){
   var g=new NavigationSourceGraph();var b=new Bin(tree.Bytes);
   if(tree.Bytes.Length<16||b.U32(0)!=0x0056414eu||b.U32(4)!=33)return g;
   g.version=33;g.sourceEnd=16;g.headerWords=new int[4];for(int i=0;i<4;i++)g.headerWords[i]=unchecked((int)b.U32(4*i));
   var triangles=new List<NavigationSourceTriangle>();
   var byParent=new Dictionary<int,NavigationSourceTriangle>();
   var attrs=new Dictionary<int,List<int>>();var areas=new Dictionary<int,List<int>>();
   var corners=new Dictionary<int,List<int>>();var links=new Dictionary<int,List<NavigationSourceLink>>();
   for(int i=0;i<tree.Nodes.Count;i++){
    var n=tree.Nodes[i];
    if(n.name=="Name"&&n.kind=="string"){g.nameOffset=n.offset+4;g.nameLength=n.length-4;}
    else if(n.name=="Counts"&&n.length==13){g.countsOffset=n.offset;g.declaredVertices=b.I(n.offset);g.declaredTriangles=b.I(n.offset+4);g.additionalCountWord=unchecked((int)b.U32(n.offset+8));g.vertexExtras=b.B(n.offset+12);}
    else if(n.name=="Vertices"&&n.kind=="table"){g.vertexOffset=n.offset;g.vertexStride=12+3*g.vertexExtras;g.vertexCount=n.length/g.vertexStride;}
    else if(n.name=="Triangles"&&n.kind=="table"){g.sourceEnd=n.offset+n.length;g.geometryFramed=true;}
    else if(n.kind=="triangle"){
     var tri=new NavigationSourceTriangle{node=i+1,index=b.I(n.offset),offset=n.offset,length=n.length};triangles.Add(tri);byParent.Add(i,tri);
     attrs.Add(i,new List<int>());areas.Add(i,new List<int>());corners.Add(i,new List<int>());links.Add(i,new List<NavigationSourceLink>());
    }else if(byParent.TryGetValue(n.parent,out var t)){
     int p=n.offset;
     if(n.kind=="word"&&n.name.StartsWith("Attribute ",StringComparison.Ordinal))attrs[n.parent].Add(unchecked((int)b.U32(p)));
     else if(n.kind=="word"&&n.name.StartsWith("Area ",StringComparison.Ordinal))areas[n.parent].Add(unchecked((int)b.U32(p)));
     else if(n.kind=="vertex index")corners[n.parent].Add(b.I(p));
     else if(n.name=="Flag and four floats"){t.flagOffset=p;t.flagByte=b.B(p);t.flagFloatWords=new int[4];for(int j=0;j<4;j++)t.flagFloatWords[j]=unchecked((int)b.U32(p+1+4*j));}
     else if(n.kind=="adjacency")links[n.parent].Add(new NavigationSourceLink{node=i+1,offset=p,targetTriangle=b.I(p),unknownWord=unchecked((int)b.U32(p+4)),edge=b.I(p+8),
      costWord=unchecked((int)b.U32(p+12)),word4=unchecked((int)b.U32(p+16)),word5=unchecked((int)b.U32(p+20))});
    }
   }
   foreach(var t in triangles){int p=t.node-1;t.attributeWords=attrs[p].ToArray();t.areaWords=areas[p].ToArray();t.corners=corners[p].ToArray();t.links=links[p].ToArray();}
   g.triangles=triangles.ToArray();
   // A link's target ID is an identity edge, not proof of a shared edge,
   // reciprocity, a portal, or a valid Unity navigation route.
   foreach(var t in g.triangles)foreach(var link in t.links){
    if(link.targetTriangle<0||link.targetTriangle>=g.triangles.Length)continue;
    var target=g.triangles[link.targetTriangle];link.targetNode=target.node;
    if(t.corners.Length!=3||target.corners.Length!=3||link.edge<0||link.edge>=3)continue;
    int a=t.corners[link.edge],z=t.corners[(link.edge+1)%3];
    link.sharedEdgeCandidate=a!=z&&Array.IndexOf(target.corners,a)>=0&&Array.IndexOf(target.corners,z)>=0;
   }
   return g;
  }
 }
}
