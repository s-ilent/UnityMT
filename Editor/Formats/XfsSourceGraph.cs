using System;
using System.Collections.Generic;

namespace UnityMT {
 // Read-only cross-version serializer candidates. The current DDON PC
 // parser's raw descriptor width, object markers and traversal are unchanged.
 // CLASSDATA: original PC declaration; identity/null semantics from DDON PS4.
 // PROPERTYDATA / OBJECTDATA: recovered native packed words, not PC wire proof.
 internal static class XfsSerializerEvidence {
  internal static int TagType(uint tag)=>(int)((tag>>1)&0x7fff);
  internal static int TagId(uint tag)=>(int)(tag>>16);
  internal static bool TagInstance(uint tag)=>(tag&1)!=0;
  internal static int PropertyWidth(uint word)=>(int)((word>>16)&0x7fff);
  internal static bool PropertyDisable(uint word)=>(word&0x80000000u)!=0;
  internal static int ClassPropertyCount(uint word)=>(int)(word&0x7fff);
  internal static bool ClassInit(uint word)=>(word&0x8000)!=0;
  internal static int ClassReserved(uint word)=>(int)(word>>16);

  // An ID belongs to the entire stream, not to a per-class namespace.
  // Duplicate definitions are ambiguous even if one has the expected type.
  internal static Dictionary<int,XfsSourceObject> DefinitionIndex(XfsSourceObject[] objects){
   var index=new Dictionary<int,XfsSourceObject>();
   foreach(var o in objects){
    if(index.ContainsKey(o.objectId))index[o.objectId]=null;
    else index.Add(o.objectId,o);
   }
   return index;
  }
  internal static string ReferenceCandidate(uint tag,int typeCount,Dictionary<int,XfsSourceObject> definitions,out XfsSourceObject target){
   target=null;
   if(tag==0x0000fffeu)return "null-candidate";
   if(TagInstance(tag))return "instance-tag";
   int type=TagType(tag);
   if(type>=typeCount||type==0x7fff)return "type-outside-schema";
   if(!definitions.TryGetValue(TagId(tag),out var definition))return "definition-not-recovered";
   if(definition==null)return "ambiguous-id";
   if(definition.typeIndex!=type)return "type-mismatch";
   target=definition;return "matching-definition-candidate";
  }
 }
 // Fixed-width rules and read-only views of framed values.
 // The node's original byte range and unsigned integer field remain authoritative.
 internal static class XfsFixedValueView {
  internal static int Width(int code) {
   switch(code) {
    case 3:case 4:case 8:return 1;
    case 5:case 9:return 2;
    case 6:case 10:case 12:case 15:return 4;
    case 7:return 8;
    case 20:case 21:case 45:return 16;
    case 47:return 32;
    case 49:return 48;
    case 19:case 57:return 64;
    case 48:return 80;
    default:return 0;
   }
  }
  static bool Valid(byte[] bytes,SourceNode n) {
   if(bytes==null||n==null||n.offset<0||n.length<=0||n.offset>bytes.Length-n.length)return false;
   int width=Width(n.typeCode);
   if(width!=n.length)return false;
   string kind=n.typeCode==7?"unsigned 64-bit value":n.typeCode==12||n.typeCode==20||n.typeCode==21?"float components":
    width<=4?"integer / packed bits":"fixed-width payload";
   return n.kind==kind;
  }
  // Signed interpretation is a candidate based on reflected type names. Do
  // not replace the canonical unsigned word or infer a sign for other types.
  internal static bool TrySigned(byte[] bytes,SourceNode n,out long candidate) {
   candidate=0;
   if(!Valid(bytes,n))return false;
   var b=new Bin(bytes);
   switch(n.typeCode) {
    case 8:candidate=unchecked((sbyte)b.B(n.offset));return true;
    case 9:candidate=unchecked((short)b.U16(n.offset));return true;
    case 10:candidate=unchecked((int)b.U32(n.offset));return true;
    default:return false;
   }
  }
  internal static bool TryUnsigned64(byte[] bytes,SourceNode n,out ulong value) {
   value=0;
   if(!Valid(bytes,n)||n.typeCode!=7)return false;
   var b=new Bin(bytes);
   value=b.U32(n.offset)|((ulong)b.U32(n.offset+4)<<32);
   return true;
  }
  // Only 32-bit-aligned element widths; offsets themselves need not be aligned.
  // Raw words include every lane, NaN payload and opaque component.
  internal static uint[] ReadWords(byte[] bytes,SourceNode n) {
   if(!Valid(bytes,n)||n.length%4!=0)return null;
   var b=new Bin(bytes);
   var words=new uint[n.length/4];
   for(int i=0;i<words.Length;i++)words[i]=b.U32(n.offset+4*i);
   return words;
  }
 }
 // Canonical source values remain in SourceNode records and the byte snapshot.
 // All node links are one-based; zero means absent. IDs are original, not indices.
 [Serializable] public sealed class XfsSourceField {
  public int index,descriptorNode,nameNode,offset,typeCode,flags,width;
  public int[] descriptorWords;
  public bool nameUtf8;
  public int nameOffset,nameLength;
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
     fields.Add(new XfsSourceField{index=fields.Count,descriptorNode=j+1,nameNode=name,nameUtf8=name>0&&nodes[name-1].status=="Decoded",nameOffset=name>0?nodes[name-1].offset:0,nameLength=name>0?nodes[name-1].length:0,offset=f.offset,typeCode=b.B(f.offset+4),flags=b.B(f.offset+5),width=b.U16(f.offset+6),descriptorWords=Words(f.offset,6)});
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
