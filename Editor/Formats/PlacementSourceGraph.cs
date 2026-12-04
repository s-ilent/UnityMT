using System;
using System.Collections.Generic;
using System.IO;

namespace UnityMT {
 [Serializable] public sealed class ObjectSourceReference {
  public string name;
  public int offset,hashWord,typeWord;
  public bool hasPathHash;
 }
 [Serializable] public sealed class ObjectSourceGraph {
  public int version,idWord;
  public string status;
  public ObjectSourceReference[] references=Array.Empty<ObjectSourceReference>();
  internal static ObjectSourceGraph Build(byte[] bytes){
   var g=new ObjectSourceGraph{status="Unresolved OMPP envelope"};var b=new Bin(bytes);
   if(bytes.Length<8||b.Text(0,4)!="OMPP")return g;
   g.version=unchecked((int)b.U32(4));if(g.version!=69||bytes.Length!=406)return g;
   g.idWord=unchecked((int)b.U32(8));var refs=new List<ObjectSourceReference>();
   // Shared serialized offsets with the strict object dependency parser. ID validity is not an ingestion gate.
   foreach(var slot in ObjectParameters.ReferenceSlots){uint hash=b.U32(slot.offset);refs.Add(new ObjectSourceReference{name=slot.name,offset=slot.offset,hashWord=unchecked((int)hash),typeWord=unchecked((int)b.U32(slot.offset+4)),hasPathHash=hash!=0});}
   g.references=refs.ToArray();g.status=g.idWord>=100000&&g.idWord<=999999?"Framed reference slots; remaining fields opaque":"Framed reference slots; invalid object ID retained";return g;
  }
 }
 [Serializable] public sealed class PlacementSourceRecord {
  public int index,type,offset,length,identifierOffset,identifierLength,transformOffset;
  public int identityKindOffset=-1,identityKindByte,numericIdOffset=-1,numericIdWord,endMarkerOffset,endMarkerWord;
  public string identifier;
  public int[] transformWords;
  public float[] transformCandidate;
  public bool environmentalObjectCandidate;
 }
 [Serializable] public sealed class PlacementSourceGraph {
  public int version,declaredCountWord,sourceEnd;
  public int[] headerWords=Array.Empty<int>();
  public PlacementSourceRecord[] records=Array.Empty<PlacementSourceRecord>();
  public string status;
  public bool complete;
  internal static PlacementSourceGraph Build(byte[] bytes){
   var g=new PlacementSourceGraph{status="Unresolved LOT envelope"};var b=new Bin(bytes);
   if(bytes.Length<8||b.Text(0,4)!="lot")return g;
   g.version=unchecked((int)b.U32(4));if(g.version!=138||bytes.Length<100)return g;
   g.headerWords=new int[25];for(int j=0;j<25;j++)g.headerWords[j]=unchecked((int)b.U32(4*j));
   g.declaredCountWord=g.headerWords[24];g.sourceEnd=100;var records=new List<PlacementSourceRecord>();
   // Count and record framing are independent of renderability. Do not scan for the next plausible record.
   uint declared=b.U32(96);int o=100;
   for(int i=0;i<declared&&i<30000;i++){
    if(o>bytes.Length-8||b.U32(o)!=(uint)i)break;
    uint type=b.U32(o+4);if(!Layout.TrySourceRecordLayout(type,out int size,out int name,out int t)||o>bytes.Length-size)break;
    int nameSize=type==3?22:9;string id=b.Text(o+name,nameSize);
    if(!Layout.ValidSourceRecordIdentity(b,o,type,size,name,id))break;
    var words=new int[9];var values=new float[9];bool finite=true;
    for(int j=0;j<9;j++){words[j]=unchecked((int)b.U32(o+t+j*4));values[j]=BitConverter.Int32BitsToSingle(words[j]);finite&=!float.IsNaN(values[j])&&!float.IsInfinity(values[j]);}
    var record=new PlacementSourceRecord{index=i,type=(int)type,offset=o,length=size,identifierOffset=o+name,identifierLength=nameSize,identifier=id,transformOffset=o+t,transformWords=words,transformCandidate=finite?values:null,environmentalObjectCandidate=type!=1&&type!=3,endMarkerOffset=o+(type==3?70:size-4),endMarkerWord=-1};
    if(record.environmentalObjectCandidate){record.identityKindOffset=o+name-12;record.identityKindByte=b.B(record.identityKindOffset);record.numericIdOffset=o+name+9;record.numericIdWord=unchecked((int)b.U32(record.numericIdOffset));}
    records.Add(record);o+=size;g.sourceEnd=o;
   }
   g.records=records.ToArray();g.complete=(uint)records.Count==declared&&o==bytes.Length;
   g.status=g.complete?"Complete record framing; not a projection decision":"Bounded prefix; remainder opaque (unknown framing, invalid identity, truncation or budget)";return g;
  }
 }
 internal static class PlacementGraphTree {
  static void Word(SourceTree tree,int parent,string name,int offset,int word){int n=tree.Add(parent,name,"word",offset,4,"Partial",SourceTree.Hex(unchecked((uint)word)));tree.Nodes[n].integer=unchecked((uint)word);}
  internal static SourceTree Build(byte[] bytes,PlacementSourceGraph g,bool supported){
   var tree=new SourceTree(bytes,"Layout source");
   if(g.headerWords.Length!=25){tree.Add(0,"Unresolved envelope","opaque",0,bytes.Length,"Opaque",g.status);return tree;}
   int h=tree.Add(0,"Header","header",0,100,"Partial",g.status);for(int j=0;j<25;j++)Word(tree,h,j==24?"Declared count":"Header word "+j,j*4,g.headerWords[j]);
   foreach(var r in g.records){int n=tree.Add(0,r.index+": "+r.identifier,"layout record",r.offset,r.length,"Partial",r.transformCandidate==null?"Nonfinite candidate transform; original words retained":"Candidate transform: "+SourceTree.Floats(r.transformCandidate));tree.Nodes[n].typeCode=r.type;tree.Nodes[n].objectId=r.index;if(!supported)tree.Nodes[n].projection="Not projected: incomplete or unsupported layout";
    Word(tree,n,"Record index",r.offset,r.index);Word(tree,n,"Record type",r.offset+4,r.type);
    int prefix=r.offset+8;if(r.identityKindOffset>=0){if(r.identityKindOffset>prefix)tree.Add(n,"Unresolved prefix","opaque",prefix,r.identityKindOffset-prefix,"Opaque");int k=tree.Add(n,"Identity kind byte","byte",r.identityKindOffset,1,"Partial",r.identityKindByte.ToString());tree.Nodes[k].integer=r.identityKindByte;prefix=r.identityKindOffset+1;}if(r.identifierOffset>prefix)tree.Add(n,"Unresolved prefix","opaque",prefix,r.identifierOffset-prefix,"Opaque");
    tree.Add(n,"Identifier","string",r.identifierOffset,r.identifierLength,"Decoded",r.identifier);
    int e=r.identifierOffset+r.identifierLength;if(r.numericIdOffset>=0){Word(tree,n,"Numeric object ID",r.numericIdOffset,r.numericIdWord);e=r.numericIdOffset+4;}if(r.transformOffset>e)tree.Add(n,"Intermediate fields","opaque",e,r.transformOffset-e,"Opaque");
    int t=tree.Add(n,"Transform candidate","float components",r.transformOffset,36,r.transformCandidate==null?"Opaque":"Partial",r.transformCandidate==null?"Nonfinite values; inspect raw words":SourceTree.Floats(r.transformCandidate));tree.Nodes[t].floats=r.transformCandidate;
    for(int j=0;j<9;j++)Word(tree,t,"Component bits "+j,r.transformOffset+4*j,r.transformWords[j]);
    e=r.transformOffset+36;if(r.endMarkerOffset>e)tree.Add(n,"Remaining record bytes","opaque",e,r.endMarkerOffset-e,"Opaque");Word(tree,n,"Observed marker",r.endMarkerOffset,r.endMarkerWord);e=r.endMarkerOffset+4;if(e<r.offset+r.length)tree.Add(n,"Remaining record bytes","opaque",e,r.offset+r.length-e,"Opaque");
   }
   if(g.sourceEnd<bytes.Length)tree.Add(0,"Unresolved placement records","opaque",g.sourceEnd,bytes.Length-g.sourceEnd,"Opaque",g.status);return tree;
  }
 }
}
