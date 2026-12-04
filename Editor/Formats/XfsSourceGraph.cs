using System;
using System.Collections.Generic;

namespace UnityMT {
 // Canonical source values remain in SourceNode records and the byte snapshot.
 // All node links are one-based; zero means absent. IDs are original, not indices.
 [Serializable] public sealed class XfsSourceField {
  public int index,descriptorNode,nameNode,offset,typeCode,flags,width;
  public int[] descriptorWords;
 }
 [Serializable] public sealed class XfsSourceType {
  public int index,descriptorNode,offset,classHashWord;
  public XfsSourceField[] fields=Array.Empty<XfsSourceField>();
 }
 [Serializable] public sealed class XfsSourceProperty {
  public int index,descriptorNode,propertyNode,offset,length,countWord;
  public bool countAvailable,framed;
  public int[] valueNodes=Array.Empty<int>();
 }
 [Serializable] public sealed class XfsSourceObject {
  public int objectNode,objectId,typeIndex,typeNode,parentObjectNode,parentPropertyNode,offset,length,tagWord,sizeWord;
  public bool framed;
  public XfsSourceProperty[] properties=Array.Empty<XfsSourceProperty>();
 }
 [Serializable] public sealed class XfsSourceGraph {
  public int headerNode,streamNode,schemaOffset,dataOffset,declaredCountWord;
  public int[] headerWords=Array.Empty<int>(),markerNodes=Array.Empty<int>(),resourceNodes=Array.Empty<int>(),opaqueNodes=Array.Empty<int>();
  public XfsSourceType[] types=Array.Empty<XfsSourceType>();
  public XfsSourceObject[] objects=Array.Empty<XfsSourceObject>();
  public bool schemaFramed,streamFramed;
  // Build only from the existing bounded traversal; no independent value parser.
  internal static XfsSourceGraph Build(byte[] bytes,SourceNode[] nodes){
   var g=new XfsSourceGraph();if(nodes==null)return g;var b=new Bin(bytes);
   var children=new List<int>[nodes.Length];var markers=new List<int>();var resources=new List<int>();var opaque=new List<int>();
   int schema=-1;
   for(int i=0;i<nodes.Length;i++){
    var n=nodes[i];int p=n.parent;if(p>=0&&p<i){if(children[p]==null)children[p]=new List<int>();children[p].Add(i);}
    switch(n.kind){case "header":if(n.name=="XFS header")g.headerNode=i+1;break;case "schema":schema=i;break;case "stream":g.streamNode=i+1;break;case "object marker":markers.Add(i+1);break;case "resource":resources.Add(i+1);break;}
    if(n.status=="Opaque")opaque.Add(i+1);
   }
   g.markerNodes=markers.ToArray();g.resourceNodes=resources.ToArray();g.opaqueNodes=opaque.ToArray();
   if(g.headerNode==0||schema<0)return g;
   int[] Words(int p,int count){var a=new int[count];for(int i=0;i<count;i++)a[i]=unchecked((int)b.U32(p+4*i));return a;}
   g.schemaFramed=true;g.schemaOffset=nodes[g.headerNode-1].offset;g.headerWords=Words(g.schemaOffset,6);g.declaredCountWord=g.headerWords[2];g.dataOffset=nodes[schema].offset+nodes[schema].length;
   var types=new List<XfsSourceType>();
   foreach(int i in children[schema]??new List<int>()){
    var n=nodes[i];if(n.kind!="class descriptor")continue;
    var t=new XfsSourceType{index=types.Count,descriptorNode=i+1,offset=n.offset,classHashWord=unchecked((int)b.U32(n.offset))};var fields=new List<XfsSourceField>();
    foreach(int j in children[i]??new List<int>()){
     var f=nodes[j];if(f.kind!="field descriptor")continue;
     int name=0;foreach(int k in children[j]??new List<int>())if(nodes[k].kind=="string"){name=k+1;break;}
     fields.Add(new XfsSourceField{index=fields.Count,descriptorNode=j+1,nameNode=name,offset=f.offset,typeCode=b.B(f.offset+4),flags=b.B(f.offset+5),width=b.U16(f.offset+6),descriptorWords=Words(f.offset,6)});
    }
    t.fields=fields.ToArray();types.Add(t);
   }
   g.types=types.ToArray();var objects=new List<XfsSourceObject>();
   for(int i=0;i<nodes.Length;i++){
    var n=nodes[i];if(n.kind!="object"||n.typeCode<0||n.typeCode>=g.types.Length)continue;
    var t=g.types[n.typeCode];var o=new XfsSourceObject{objectNode=i+1,objectId=n.objectId,typeIndex=n.typeCode,typeNode=t.descriptorNode,offset=n.offset,length=n.length,tagWord=unchecked((int)b.U32(n.offset)),sizeWord=unchecked((int)b.U32(n.offset+4)),framed=n.status=="Decoded"};
    n.targetNode=t.descriptorNode;
    int p=n.parent;if(p>=0&&nodes[p].kind=="property"){o.parentPropertyNode=p+1;int q=nodes[p].parent;if(q>=0&&nodes[q].kind=="object")o.parentObjectNode=q+1;}
    var props=new List<XfsSourceProperty>();
    foreach(int j in children[i]??new List<int>()){
     var f=nodes[j];bool complete=f.kind=="property";bool unresolved=f.kind=="opaque"&&f.name.StartsWith("Unresolved from ",StringComparison.Ordinal);
     if(!complete&&!unresolved||props.Count>=t.fields.Length)continue;
     var field=t.fields[props.Count];var prop=new XfsSourceProperty{index=props.Count,descriptorNode=field.descriptorNode,propertyNode=j+1,offset=f.offset,length=f.length,framed=complete,countAvailable=f.length>=4};
     if(prop.countAvailable)prop.countWord=unchecked((int)b.U32(f.offset));
     if(complete&&children[j]!=null)prop.valueNodes=children[j].ConvertAll(k=>k+1).ToArray();
     f.targetNode=field.descriptorNode;props.Add(prop);
    }
    o.properties=props.ToArray();objects.Add(o);
   }
   g.objects=objects.ToArray();g.streamFramed=g.streamNode>0&&nodes[g.streamNode-1].status=="Framed";return g;
  }
 }
}
