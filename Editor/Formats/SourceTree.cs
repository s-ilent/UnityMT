using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
namespace UnityMT {
 // Flat, serializable source graph. Parents are indices, never scene object references.
 [Serializable] public sealed class SourceNode {
  public int parent,offset,length;
  public string name,kind,status,value,projection;
  public int typeCode=-1,objectId=-1;
  // One-based index into the same source graph; zero means no resolved link.
  public int targetNode;
  public long integer;
  public float[] floats;
  public string resourceClass,resourcePath;
 }
 internal sealed class SourceTree {
  internal readonly List<SourceNode> Nodes=new List<SourceNode>();
  internal readonly byte[] Bytes;
  internal WeatherSourceGraph WeatherGraph;
  internal AudioSourceGraph AudioGraph;
  internal VegetationSourceGraph VegetationGraph;
  internal StageDefinitionSourceGraph StageDefinitionGraph;
  internal CollisionSourceGraph CollisionGraph;
  internal TextureSourceGraph TextureGraph;
  internal WorldTableSourceGraph WorldTableGraph;
  internal GraphPatchSourceGraph GraphPatchGraph;
  internal Effect2dSourceGraph Effect2dGraph;
  internal SourceTree(byte[] bytes,string name){Bytes=bytes;Add(-1,name,"file",0,bytes.Length,"Container");}
  internal int Add(int parent,string name,string kind,int offset,int length,string status="Decoded",string value=null){
   Bin.Require(parent>=-1&&parent<Nodes.Count&&offset>=0&&length>=0&&offset<=Bytes.Length-length,"Source node range");
   Bin.Require(Nodes.Count<1000000,"Source node budget exceeded");Nodes.Add(new SourceNode{parent=parent,name=name,kind=kind,offset=offset,length=length,status=status,value=value});return Nodes.Count-1;
  }
  internal void End(int node,int end){var n=Nodes[node];Bin.Require(end>=n.offset&&end<=Bytes.Length,"Source node end");n.length=end-n.offset;}
  internal void Rollback(int count){Nodes.RemoveRange(count,Nodes.Count-count);}
  internal static string Hex(uint x)=>"0x"+x.ToString("x8");
  internal static string Floats(float[] v)=>string.Join(", ",Array.ConvertAll(v,x=>x.ToString("R",CultureInfo.InvariantCulture)));
 }
 // XFS v15 object frames. Unknown property types stop at the enclosing object boundary;
 // never scan for plausible tags inside an unparsed payload.
 internal sealed class XfsValues {
  readonly SourceTree tree;readonly XfsSchema schema;readonly Bin b;
  internal int Objects,Markers,Partial;internal readonly HashSet<int> Ids=new HashSet<int>();
  internal XfsValues(SourceTree tree,XfsSchema schema){this.tree=tree;this.schema=schema;b=new Bin(tree.Bytes);}
  void Range(int p,int n,int end){Bin.Require(p>=0&&n>=0&&p<=end&&n<=end-p,"XFS field exceeds object frame");b.Range(p,n);}
  uint Read(ref int p,int end){Range(p,4,end);uint v=b.U32(p);p+=4;return v;}
  string Str(ref int p,int end){int s=p;while(p<end&&b.B(p)!=0)p++;Bin.Require(p<end,"XFS unterminated string");int length=p-s;p++;try{return new UTF8Encoding(false,true).GetString(b.Data,s,length);}catch(DecoderFallbackException){return null;}}
  internal int ReadRoot(int parent,int end){int p=schema.DataOffset;int before=tree.Nodes.Count;try{return Object(parent,"Root object",p,end,0);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){tree.Rollback(before);Objects=0;Markers=0;Ids.Clear();Partial++;tree.Add(parent,"Unresolved root stream","opaque",p,end-p,"Opaque",e.Message);return end;}}
  int Object(int parent,string name,int p,int limit,int depth){
   Bin.Require(depth<128,"XFS nesting limit");int start=p;uint tag=Read(ref p,limit);
   if(tag==0||tag==0xfffe){Markers++;int marker=tree.Add(parent,name,"object marker",start,4,"Opaque",SourceTree.Hex(tag));tree.Nodes[marker].integer=tag;return p;}
   int type=(int)((tag&65535)>>1),id=(int)(tag>>16);Bin.Require((tag&1)!=0&&type<schema.Types.Count,"Unknown XFS object tag "+SourceTree.Hex(tag));
   uint size=Read(ref p,limit);Bin.Require(size>=4&&size<=limit-start-4L,"Invalid XFS frame size");int end=checked(start+4+(int)size);
   var t=schema.Types[type];int node=tree.Add(parent,name+" #"+id,"object",start,end-start,"Decoded","Class hash "+SourceTree.Hex(t.Hash));tree.Nodes[node].objectId=id;tree.Nodes[node].typeCode=type;Objects++;Ids.Add(id);
   int tagNode=tree.Add(node,"Object tag","header word",start,4,"Decoded",SourceTree.Hex(tag));tree.Nodes[tagNode].integer=tag;
   int sizeNode=tree.Add(node,"Declared frame size","header word",start+4,4,"Decoded",size.ToString());tree.Nodes[sizeNode].integer=size;
   foreach(var f in t.Fields){int at=p,checkpoint=tree.Nodes.Count;try{
    uint count=Read(ref p,end);Bin.Require(count<=1000000&&count<=end-p,"XFS element count exceeds frame");int code=f.Descriptor[4];int width=f.Descriptor[6]|f.Descriptor[7]<<8;
    int field=tree.Add(node,f.Name,"property",at,4,"Decoded",count+" element(s), type "+code+", flags 0x"+f.Descriptor[5].ToString("x2"));tree.Nodes[field].typeCode=code;
    for(int i=0;i<count;i++){
     string label="["+i+"]";int s=p;
     if(code==1||code==2){p=Object(field,label,p,end,depth+1);continue;}
     if(code==128){Range(p,1,end);byte marker=b.B(p++);string cls=null,path=null;
      if(marker==2){cls=Str(ref p,end);path=Str(ref p,end);}else Bin.Require(marker==0,"Unknown resource marker "+marker);
      // Framing of the observed two-string record is independent of text encoding.
      // Do not expose a resource lookup for a pair whose class or path is unidentified.
      bool valid=marker==0||cls!=null&&path!=null;
      int k=tree.Add(field,label,"resource",s,p-s,valid?"Decoded":"Opaque",marker==0?"Zero custom parameters":valid?cls+": "+path:"Unknown custom string encoding; original bytes retained");
      tree.Nodes[k].typeCode=128;
      if(valid){tree.Nodes[k].resourceClass=cls;tree.Nodes[k].resourcePath=path;}continue;}
     if(code==14){while(p<end&&b.B(p)!=0)p++;Bin.Require(p<end,"XFS unterminated string");int stringBytes=p-s;p++;string v;string status="Decoded";try{v=new UTF8Encoding(false,true).GetString(b.Data,s,stringBytes);}catch(DecoderFallbackException){v="Non-UTF-8 string; source bytes retained";status="Opaque";}tree.Add(field,label,"string",s,p-s,status,v);continue;}
     int expected=XfsFixedValueView.Width(code);if(expected==0)throw new InvalidDataException("Unknown XFS property type "+code);
     Bin.Require(width==expected,"Unexpected XFS element width");Range(p,width,end);p+=width;
     if(code==12||code==20||code==21){var v=new float[width/4];bool finite=true;for(int j=0;j<v.Length;j++){v[j]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(s+4*j)));finite&=!float.IsNaN(v[j])&&!float.IsInfinity(v[j]);}int k=tree.Add(field,label,"float components",s,width,finite?"Decoded":"Opaque",SourceTree.Floats(v));if(finite)tree.Nodes[k].floats=v;}
     else if(code==7){ulong v=b.U32(s)|((ulong)b.U32(s+4)<<32);tree.Add(field,label,"unsigned 64-bit value",s,width,"Decoded",v.ToString(CultureInfo.InvariantCulture)+" (0x"+v.ToString("x16")+")");}
     else if(width<=4){uint v=width==1?b.B(s):width==2?b.U16(s):b.U32(s);int k=tree.Add(field,label,"integer / packed bits",s,width,"Decoded",v.ToString()+" ("+SourceTree.Hex(v)+")");tree.Nodes[k].integer=v;}
     else tree.Add(field,label,"fixed-width payload",s,width,"Opaque","Known width; component semantics unresolved");
     tree.Nodes[tree.Nodes.Count-1].typeCode=code; // Element code, distinct from an object node's schema index.
    }
    tree.End(field,p);
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){tree.Rollback(checkpoint); // Counters are derived from the retained tree after traversal.
    tree.Add(node,"Unresolved from "+f.Name,"opaque",at,end-at,"Opaque",e.Message);tree.Nodes[node].status="Partial";Partial++;return end;}}
   if(p!=end){tree.Add(node,"Unresolved trailing bytes","opaque",p,end-p,"Opaque");tree.Nodes[node].status="Partial";Partial++;}
   return end;
  }
  internal static SourceTree Build(byte[] bytes,XfsSchema schema){var tree=new SourceTree(bytes,"Source data");if(schema.Offset>0)tree.Add(0,"Outer envelope","opaque",0,schema.Offset,"Opaque");int header=tree.Add(0,"XFS header","header",schema.Offset,24,"Decoded","Declared objects: "+schema.DeclaredCount);int basePos=schema.Offset+24;var b=new Bin(bytes);int types=tree.Add(0,"Schema","schema",basePos,schema.DataOffset-basePos,"Decoded");
   for(int i=0;i<schema.Types.Count;i++){var t=schema.Types[i];int p=basePos+b.I(basePos+4*i);int n=tree.Add(types,"Type "+i+" "+SourceTree.Hex(t.Hash),"class descriptor",p,8+24*t.Fields.Count);for(int j=0;j<t.Fields.Count;j++){var f=t.Fields[j];int q=p+8+24*j;int field=tree.Add(n,f.Name,"field descriptor",q,24,"Decoded","Type "+f.Descriptor[4]+", flags 0x"+f.Descriptor[5].ToString("x2")+", width "+(f.Descriptor[6]|f.Descriptor[7]<<8));tree.Nodes[field].typeCode=f.Descriptor[4];tree.Add(field,"Name bytes","string",f.NameOffset,f.NameLength,f.NameUtf8?"Decoded":"Opaque",f.NameUtf8?f.Name:"Unidentified encoding; original name bytes retained");}}
   int values=tree.Add(0,"Object values","stream",schema.DataOffset,bytes.Length-schema.DataOffset,"Partial");var reader=new XfsValues(tree,schema);int stop=reader.ReadRoot(values,bytes.Length);tree.End(values,stop);int count=0,markers=0;bool sequential=true;var ids=new HashSet<int>();bool partial=false;foreach(var n in tree.Nodes){if(n.kind=="object"){sequential &= n.objectId==count;count++;ids.Add(n.objectId);}if(n.kind=="object marker")markers++;if(n.status=="Partial"&&n!=tree.Nodes[values]||n.kind=="opaque"&&n.offset>=schema.DataOffset&&n.offset<stop)partial=true;}tree.Nodes[values].value=count+" / "+schema.DeclaredCount+" declared objects";tree.Nodes[values].status=!partial&&count==schema.DeclaredCount&&ids.Count==count?"Framed":"Partial";tree.Nodes[values].value+="; unique IDs: "+ids.Count+"; sequential IDs: "+(sequential?"yes":"no")+"; markers: "+markers;if(stop<bytes.Length)tree.Add(0,"Outer trailing payload","opaque",stop,bytes.Length-stop,"Opaque","Not part of first XFS object stream");return tree;
  }
 }
}
