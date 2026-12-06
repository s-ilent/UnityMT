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
 // Original cross-version enum names (MTF05 and DDON PS4 declarations agree).
 // The width table is a candidate only: agreement of PC dynamic and PS4
 // dynamic wire widths, NOT retail DDON PC codec support.
 internal static class XfsNativeVocabulary {
  internal static string Name(int code){
   switch(code){
    case 0:return "TYPE_UNDEFINED";
    case 1:return "TYPE_CLASS";
    case 2:return "TYPE_CLASSREF";
    case 3:return "TYPE_BOOL";
    case 4:return "TYPE_U8";
    case 5:return "TYPE_U16";
    case 6:return "TYPE_U32";
    case 7:return "TYPE_U64";
    case 8:return "TYPE_S8";
    case 9:return "TYPE_S16";
    case 10:return "TYPE_S32";
    case 11:return "TYPE_S64";
    case 12:return "TYPE_F32";
    case 13:return "TYPE_F64";
    case 14:return "TYPE_STRING";
    case 15:return "TYPE_COLOR";
    case 16:return "TYPE_POINT";
    case 17:return "TYPE_SIZE";
    case 18:return "TYPE_RECT";
    case 19:return "TYPE_MATRIX";
    case 20:return "TYPE_VECTOR3";
    case 21:return "TYPE_VECTOR4";
    case 22:return "TYPE_QUATERNION";
    case 23:return "TYPE_PROPERTY";
    case 24:return "TYPE_EVENT";
    case 25:return "TYPE_GROUP";
    case 26:return "TYPE_PAGE_BEGIN";
    case 27:return "TYPE_PAGE_END";
    case 28:return "TYPE_EVENT32";
    case 29:return "TYPE_ARRAY";
    case 30:return "TYPE_PROPERTYLIST";
    case 31:return "TYPE_GROUP_END";
    case 32:return "TYPE_CSTRING";
    case 33:return "TYPE_TIME";
    case 34:return "TYPE_FLOAT2";
    case 35:return "TYPE_FLOAT3";
    case 36:return "TYPE_FLOAT4";
    case 37:return "TYPE_FLOAT3x3";
    case 38:return "TYPE_FLOAT4x3";
    case 39:return "TYPE_FLOAT4x4";
    case 40:return "TYPE_EASECURVE";
    case 41:return "TYPE_LINE";
    case 42:return "TYPE_LINESEGMENT";
    case 43:return "TYPE_RAY";
    case 44:return "TYPE_PLANE";
    case 45:return "TYPE_SPHERE";
    case 46:return "TYPE_CAPSULE";
    case 47:return "TYPE_AABB";
    case 48:return "TYPE_OBB";
    case 49:return "TYPE_CYLINDER";
    case 50:return "TYPE_TRIANGLE";
    case 51:return "TYPE_CONE";
    case 52:return "TYPE_TORUS";
    case 53:return "TYPE_ELLIPSOID";
    case 54:return "TYPE_RANGE";
    case 55:return "TYPE_RANGEF";
    case 56:return "TYPE_RANGEU16";
    case 57:return "TYPE_HERMITECURVE";
    case 58:return "TYPE_ENUMLIST";
    case 59:return "TYPE_FLOAT3x4";
    case 60:return "TYPE_LINESEGMENT4";
    case 61:return "TYPE_AABB4";
    case 62:return "TYPE_OSCILLATOR";
    case 63:return "TYPE_VARIABLE";
    case 64:return "TYPE_VECTOR2";
    case 65:return "TYPE_MATRIX33";
    case 66:return "TYPE_RECT3D_XZ";
    case 67:return "TYPE_RECT3D";
    case 68:return "TYPE_RECT3D_COLLISION";
    case 69:return "TYPE_PLANE_XZ";
    case 70:return "TYPE_RAY_Y";
    case 71:return "TYPE_POINTF";
    case 72:return "TYPE_SIZEF";
    case 73:return "TYPE_RECTF";
    case 74:return "TYPE_EVENT64";
    case 75:return "TYPE_END";
    case 128:return "TYPE_CUSTOM";
    default:return null;
   }
  }
  internal static int SharedDynamicWidth(int code){
   switch(code){
    case 3:return 1;
    case 4:return 1;
    case 5:return 2;
    case 6:return 4;
    case 7:return 8;
    case 8:return 1;
    case 9:return 2;
    case 10:return 4;
    case 11:return 8;
    case 12:return 4;
    case 13:return 8;
    case 15:return 4;
    case 16:return 8;
    case 17:return 8;
    case 18:return 16;
    case 19:return 64;
    case 20:return 16;
    case 21:return 16;
    case 22:return 16;
    case 33:return 8;
    case 34:return 8;
    case 35:return 12;
    case 36:return 16;
    case 40:return 8;
    case 41:return 32;
    case 42:return 32;
    case 43:return 32;
    case 44:return 16;
    case 45:return 16;
    case 46:return 48;
    case 47:return 32;
    case 48:return 80;
    case 49:return 48;
    case 50:return 48;
    case 51:return 32;
    case 52:return 32;
    case 53:return 32;
    case 54:return 8;
    case 55:return 8;
    case 56:return 4;
    case 57:return 64;
    case 60:return 96;
    case 61:return 96;
    case 63:return 8;
    case 64:return 8;
    case 65:return 48;
    case 66:return 48;
    case 67:return 32;
    case 68:return 160;
    case 69:return 4;
    case 70:return 16;
    case 71:return 8;
    case 72:return 8;
    case 73:return 16;
    default:return 0;
   }
  }
  internal static string AttributeNames(int flags){
   var names=new List<string>();
   string[] labels={"READONLY","NOSERIALIZE","UI_EXPAND","EVENT","NOINSTANCE","ARRAY","SINGLE","DYNAMIC","CONFIG","DEVELOP","STATE","UI_SEPARATE","AUTO_CREATE","NOBINARY"};
   for(int i=0;i<labels.Length;i++)if((flags&(1<<i))!=0)names.Add(labels[i]);
   if((flags&~0x3fff)!=0)names.Add("unknown 0x"+(flags&~0x3fff).ToString("x"));
   return string.Join(" | ",names);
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
    case 35:return 12; // Retail rCnsIK TYPE_FLOAT3, exact descriptor width required.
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
 // Optional external display catalogue. Never participates in source decoding.
 [Serializable] internal sealed class XfsClassCatalogue {
  [Serializable] internal sealed class Entry {
   public string id,registeredName,evidence;
  }
  public string profile;
  public Entry[] entries;
  internal Dictionary<uint,Entry> BuildIndex(){
   Bin.Require(!string.IsNullOrWhiteSpace(profile)&&profile.Length<=512,"Invalid class catalogue profile");
   Bin.Require(entries!=null&&entries.Length>0&&entries.Length<=50000,"Invalid class catalogue entry count");
   var index=new Dictionary<uint,Entry>();
   foreach(var e in entries){
    uint id;
    Bin.Require(e!=null&&!string.IsNullOrWhiteSpace(e.id)&&e.id.Length==8&&
     !string.IsNullOrWhiteSpace(e.registeredName)&&e.registeredName.Length<=1024&&
     !string.IsNullOrWhiteSpace(e.evidence)&&e.evidence.Length<=1024,"Invalid class catalogue entry");
    Bin.Require(uint.TryParse(e.id,System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out id),"Invalid class catalogue ID");
    Bin.Require(!index.ContainsKey(id),"Duplicate class catalogue ID");
    index.Add(id,e);
   }
   return index;
  }
  // Descriptor and object nodes use the same canonical class hash. No name-based lookup.
  internal static bool TryClassHash(XfsSourceGraph graph,SourceNode node,int nodeIndex,out uint hash){
   hash=0;
   if(graph==null||node==null||graph.types==null)return false;
   if(node.kind=="object"&&node.typeCode>=0&&node.typeCode<graph.types.Length){
    hash=unchecked((uint)graph.types[node.typeCode].classHashWord);return true;
   }
   if(node.kind=="class descriptor"){
    foreach(var t in graph.types)if(t.descriptorNode==nodeIndex+1){hash=unchecked((uint)t.classHashWord);return true;}
   }
   return false;
  }
 }
 // Canonical source values remain in SourceNode records and the byte snapshot.
 // All node links are one-based; zero means absent. IDs are original, not indices.
 [Serializable] public sealed class XfsSourceField {
  public int index,descriptorNode,nameNode,offset,typeCode,flags,width;
  public int[] descriptorWords;
  public string nativeTypeNameCandidate,nativeAttributeNamesCandidate;
  public int sharedDynamicWidthCandidate,serializerWidthCandidate;
  public bool serializerDisableCandidate;
  public bool nameUtf8;
  public int nameOffset,nameLength;
 }
 [Serializable] public sealed class XfsSourceType {
  public int index,descriptorNode,offset,classHashWord;
  public int classWord,serializerCountCandidate,serializerReservedCandidate;
  public bool serializerInitCandidate;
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
 // Separate persistent metadata for retained markers and custom parameter lists.
 // Candidate links never replace SourceNode.targetNode or confer decode status.
 [Serializable] public sealed class XfsSourceMarker {
  public int node,parentPropertyNode,propertyCode,tagWord,typeIndexCandidate,objectIdCandidate,definitionNodeCandidate;
  public bool instanceCandidate;
  public string statusCandidate;
 }
 [Serializable] public sealed class XfsCustomParameter {
  public int offset,length;
  public string value;
  public bool utf8;
 }
 [Serializable] public sealed class XfsCustomValue {
  public int node,parentPropertyNode,offset,length,count;
  public string resourceCandidate;
  public XfsCustomParameter[] parameters=Array.Empty<XfsCustomParameter>();
 }
 // Type 57 is already framed as 64 bytes in the PC reader. Native Hermite
 // declaration identifies two eight-element banks; their semantics remain
 // candidate views over the source, not evaluated or normalized curves.
 [Serializable] public sealed class XfsHermiteValue {
  public int node,offset,length;
  public int[] xWords=Array.Empty<int>(),yWords=Array.Empty<int>();
 }
 [Serializable] public sealed class XfsSourceGraph {
  public int headerNode,streamNode,schemaOffset,dataOffset,declaredCountWord;
  public int[] headerWords=Array.Empty<int>(),markerNodes=Array.Empty<int>(),resourceNodes=Array.Empty<int>(),opaqueNodes=Array.Empty<int>();
  public XfsSourceType[] types=Array.Empty<XfsSourceType>();
  public XfsSourceObject[] objects=Array.Empty<XfsSourceObject>();
  public XfsSourceMarker[] markers=Array.Empty<XfsSourceMarker>();
  public XfsCustomValue[] customValues=Array.Empty<XfsCustomValue>();
  public XfsHermiteValue[] hermiteValues=Array.Empty<XfsHermiteValue>();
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
    uint classWord=b.U32(n.offset+4);
    t.classWord=unchecked((int)classWord);t.serializerCountCandidate=XfsSerializerEvidence.ClassPropertyCount(classWord);
    t.serializerInitCandidate=XfsSerializerEvidence.ClassInit(classWord);t.serializerReservedCandidate=XfsSerializerEvidence.ClassReserved(classWord);
    foreach(int j in children[i]??new List<int>()){
     var f=nodes[j];if(f.kind!="field descriptor")continue;
     int name=0;foreach(int k in children[j]??new List<int>())if(nodes[k].kind=="string"){name=k+1;break;}
     fields.Add(new XfsSourceField{index=fields.Count,descriptorNode=j+1,nameNode=name,nameUtf8=name>0&&nodes[name-1].status=="Decoded",nameOffset=name>0?nodes[name-1].offset:0,nameLength=name>0?nodes[name-1].length:0,offset=f.offset,typeCode=b.B(f.offset+4),flags=b.B(f.offset+5),width=b.U16(f.offset+6),descriptorWords=Words(f.offset,6),
      nativeTypeNameCandidate=XfsNativeVocabulary.Name(b.B(f.offset+4)),nativeAttributeNamesCandidate=XfsNativeVocabulary.AttributeNames(b.B(f.offset+5)),
      sharedDynamicWidthCandidate=XfsNativeVocabulary.SharedDynamicWidth(b.B(f.offset+4)),serializerWidthCandidate=XfsSerializerEvidence.PropertyWidth(b.U32(f.offset+4)),
      serializerDisableCandidate=XfsSerializerEvidence.PropertyDisable(b.U32(f.offset+4))});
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
   g.objects=objects.ToArray();
   var definitions=XfsSerializerEvidence.DefinitionIndex(g.objects);
   var markerViews=new List<XfsSourceMarker>();
   foreach(int link in g.markerNodes){
    var n=nodes[link-1];uint tag=b.U32(n.offset);
    string status=XfsSerializerEvidence.ReferenceCandidate(tag,g.types.Length,definitions,out var target);
    markerViews.Add(new XfsSourceMarker{node=link,parentPropertyNode=n.parent>=0&&nodes[n.parent].kind=="property"?n.parent+1:0,
     propertyCode=n.parent>=0&&nodes[n.parent].kind=="property"?nodes[n.parent].typeCode:-1,tagWord=unchecked((int)tag),
     typeIndexCandidate=XfsSerializerEvidence.TagType(tag),objectIdCandidate=XfsSerializerEvidence.TagId(tag),
     instanceCandidate=XfsSerializerEvidence.TagInstance(tag),definitionNodeCandidate=target?.objectNode??0,statusCandidate=status});
   }
   g.markers=markerViews.ToArray();
   var custom=new List<XfsCustomValue>();
   foreach(int link in g.resourceNodes){
    var n=nodes[link-1];if(n.length<1)continue;
    int count=b.B(n.offset),p=n.offset+1,end=n.offset+n.length;
    // Only spans already framed by the production reader. Never scan beyond them.
    if(count!=0&&count!=2)continue;
    var pars=new List<XfsCustomParameter>();
    for(int j=0;j<count;j++){
     int start=p;while(p<end&&b.B(p)!=0)p++;
     if(p==end)break;
     string value=null;bool utf8=true;
     try{value=new System.Text.UTF8Encoding(false,true).GetString(bytes,start,p-start);}catch(System.Text.DecoderFallbackException){utf8=false;}
     p++;pars.Add(new XfsCustomParameter{offset=start,length=p-start,value=value,utf8=utf8});
    }
    if(pars.Count!=count||p!=end)continue;
    string candidate=count==0?"zero-parameters":!pars[0].utf8||!pars[1].utf8?"encoding-unresolved":
     pars[0].value=="null"&&pars[1].value==""?"explicit-null-candidate":"resource-pair-candidate";
    custom.Add(new XfsCustomValue{node=link,parentPropertyNode=n.parent>=0?n.parent+1:0,offset=n.offset,length=n.length,count=count,resourceCandidate=candidate,parameters=pars.ToArray()});
   }
   g.customValues=custom.ToArray();
   var hermite=new List<XfsHermiteValue>();
   for(int j=0;j<nodes.Length;j++){
    var n=nodes[j];
    if(n.kind!="fixed-width payload"||n.typeCode!=57||n.length!=64)continue;
    hermite.Add(new XfsHermiteValue{node=j+1,offset=n.offset,length=n.length,xWords=Words(n.offset,8),yWords=Words(n.offset+32,8)});
   }
   g.hermiteValues=hermite.ToArray();
   g.streamFramed=g.streamNode>0&&nodes[g.streamNode-1].status=="Framed";return g;
  }
 }
}
