using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
namespace UnityMT {
 // Arrays are typed views into the immutable imported byte snapshot, not scene instances.
 [Serializable] public sealed class VegetationTreeGroup {
  public int offset,pointOffset,pointCount; public uint objectId,declaredCount;
 }
 [Serializable] public sealed class VegetationCell {
  public int offset; public uint first,count,indexCount;
  public int[] words=Array.Empty<int>();
 }
 [Serializable] public sealed class VegetationTextureToken {
  public int offset,length; public string path;
 }
 [Serializable] public sealed class VegetationSourceGraph {
  public string signature,diagnostic; public bool complete;
  public int sourceEnd,vertexOffset=25,vertexStride=8,vertexCount,tailOffset=-1;
  public uint declaredGroups,declaredVertices,declaredCells;
  public VegetationTreeGroup[] groups=Array.Empty<VegetationTreeGroup>();
  public VegetationCell[] cells=Array.Empty<VegetationCell>();
  public VegetationTextureToken[] textureTokens=Array.Empty<VegetationTextureToken>();
  internal static VegetationSourceGraph Build(byte[] bytes){
   var g=new VegetationSourceGraph();var b=new Bin(bytes);int len=bytes.Length;
   var groups=new List<VegetationTreeGroup>();var cells=new List<VegetationCell>();
   bool Window(int p,long n)=>p>=0&&p<=len&&n>=0&&n<=len-p;
   VegetationSourceGraph Stop(string reason){g.groups=groups.ToArray();g.cells=cells.ToArray();g.diagnostic=reason;return g;}
   if(len<4)return Stop("Truncated signature");g.signature=b.Text(0,4);
   if(g.signature=="plt"){
    if(!Window(0,16)||b.U32(4)!=2)return Stop("Unsupported or truncated PLT header");
    g.declaredGroups=b.U32(8);int p=16;g.sourceEnd=p;
    for(uint i=0;i<g.declaredGroups;i++){
     if(groups.Count>=100000||!Window(p,8))return Stop("PLT group budget or truncated descriptor");
     uint count=b.U32(p+4);int available=(int)Math.Min((long)count,(len-p-8)/36L);
     groups.Add(new VegetationTreeGroup{offset=p,pointOffset=p+8,objectId=b.U32(p),declaredCount=count,pointCount=available});
     p+=8+36*available;g.sourceEnd=p;
     if(available!=count)return Stop("Truncated PLT point array");
    }
    g.groups=groups.ToArray();g.complete=p==len;if(!g.complete)g.diagnostic="Unresolved PLT tail";return g;
   }
   if(g.signature!="GRS"||!Window(0,25)||b.U16(4)!=0x0fd0||b.U32(8)!=1||b.U32(17)!=8)return Stop("Unsupported or truncated vegetation header");
   g.declaredVertices=b.U32(13);g.vertexCount=(int)Math.Min((long)g.declaredVertices,(len-25)/8L);
   int cursor=25+8*g.vertexCount;g.sourceEnd=cursor;
   if(g.vertexCount!=g.declaredVertices||!Window(cursor,4))return Stop("Truncated GRS vertex array or cell count");
   g.declaredCells=b.U32(cursor);cursor+=4;g.sourceEnd=cursor;
   for(uint i=0;i<g.declaredCells;i++){
    if(cells.Count>=100000||!Window(cursor,44))return Stop("GRS cell budget or truncated descriptor");
    var c=new VegetationCell{offset=cursor,first=b.U32(cursor),count=b.U32(cursor+4),indexCount=b.U32(cursor+8),words=new int[11]};
    for(int k=0;k<11;k++)c.words[k]=unchecked((int)b.U32(cursor+4*k));cells.Add(c);cursor+=44;g.sourceEnd=cursor;
   }
   g.cells=cells.ToArray();g.tailOffset=cursor;
   // Token scan only, not a decoded template schema. Cap work; raw tail is always retained.
   if(len-cursor<=16*1024*1024){var tokens=new List<VegetationTextureToken>();foreach(Match m in Regex.Matches(Encoding.ASCII.GetString(bytes,cursor,len-cursor),@"scr\\[A-Za-z0-9_\\]+_BM(?=\x00)")){if(tokens.Count>=10000)break;tokens.Add(new VegetationTextureToken{offset=cursor+m.Index,length=m.Length+1,path=m.Value});}g.textureTokens=tokens.ToArray();}
   g.complete=cursor==len;g.diagnostic=g.complete?null:"GRS template tail retained; token matches are scan-derived";return g;
  }
  public int[] PointWords(byte[] snapshot,int group,int point){var r=groups[group];if(point<0||point>=r.pointCount)throw new ArgumentOutOfRangeException(nameof(point));var b=new Bin(snapshot);int p=checked(r.pointOffset+36*point);var words=new int[9];for(int i=0;i<9;i++)words[i]=unchecked((int)b.U32(p+4*i));return words;}
  public byte[] VertexBytes(byte[] snapshot,int index){if(index<0||index>=vertexCount)throw new ArgumentOutOfRangeException(nameof(index));return new Bin(snapshot).Slice(checked(vertexOffset+vertexStride*index),vertexStride);}
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"Vegetation source data");t.VegetationGraph=this;
   int header=signature=="plt"?16:25;t.Add(0,"Original header","header",0,Math.Min(header,bytes.Length),"Partial",diagnostic);
   foreach(var r in groups){int n=t.Add(0,"Tree group "+r.objectId,"tree group",r.offset,8,"Decoded",$"{r.pointCount}/{r.declaredCount} points; original object ID {r.objectId}");t.Add(n,"Placement array","tree points",r.pointOffset,36*r.pointCount,"Partial","Nine original float words per point; position, rotation, scale");}
   if(signature=="GRS"&&sourceEnd>=25){t.Add(0,"Packed vertices","grass vertices",vertexOffset,vertexStride*vertexCount,"Partial",$"{vertexCount}/{declaredVertices} vertices; eight original bytes each");foreach(var c in cells){int n=t.Add(0,"Cell "+c.first,"grass cell",c.offset,44,"Partial",$"First {c.first}; count {c.count}; indices {c.indexCount}");if(c.first<=(uint)vertexCount&&c.count<=(uint)vertexCount-c.first)t.Add(n,"Cell vertex window","grass vertices",vertexOffset+8*(int)c.first,8*(int)c.count,"Partial");}}
   if(sourceEnd<bytes.Length){int n=t.Add(0,"Unresolved bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",diagnostic);foreach(var r in textureTokens){int q=t.Add(n,"Texture token","resource",r.offset,r.length,"Partial",r.path);t.Nodes[q].resourceClass="rTexture (scan candidate)";t.Nodes[q].resourcePath=r.path;}}return t;
  }
 }
}
