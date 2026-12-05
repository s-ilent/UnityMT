using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class XfsSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void FixedValues(){
  // Synthetic values exercise the view without claiming new retail decoding.
  int[] codes={3,4,5,6,7,8,9,10,12,15,19,20,21,45,47,48,49,57};
  int[] widths={1,1,2,4,8,1,2,4,4,4,64,16,16,16,32,80,48,64};
  int nameStart=36+24*codes.Length, dataStart=nameStart+2*codes.Length;
  int end=dataStart+8+4*codes.Length+widths.Sum();
  var bytes=new byte[end];
  void W(int p,uint v){for(int j=0;j<4;j++)bytes[p+j]=(byte)(v>>(8*j));}
  W(0,0x00534658);W(4,15);W(8,1);W(16,1);W(20,(uint)(dataStart-24));W(24,4);
  W(28,0x12345678);W(32,(uint)codes.Length);
  for(int j=0;j<codes.Length;j++){
   int at=36+j*24;
   W(at,(uint)(nameStart+2*j-24));bytes[at+4]=(byte)codes[j];bytes[at+6]=(byte)widths[j];
   bytes[nameStart+2*j]=(byte)('A'+j);
  }
  W(dataStart,1);W(dataStart+4,(uint)(end-dataStart-4));
  int p=dataStart+8;
  for(int j=0;j<codes.Length;j++){
   W(p,1);p+=4;
   for(int k=0;k<widths[j];k++)bytes[p+k]=0xff;
   if(codes[j]==20||codes[j]==21){W(p,0x3f800000);W(p+4,0x7fc01234);W(p+8,0x40000000);W(p+12,0x80000000);}
   p+=widths[j];
  }
  var tree=XfsValues.Build(bytes,new XfsSchema(bytes));
  var nodes=tree.Nodes.ToArray();var graph=XfsSourceGraph.Build(bytes,nodes);
  Check(graph.streamFramed&&graph.objects.Length==1,"Fixed values preserve stream framing");
  var props=graph.objects[0].properties;
  Check(props.Length==codes.Length,"Fixed property count");
  for(int j=0;j<codes.Length;j++){
   Check(props[j].framed&&props[j].valueNodes.Length==1,"Fixed element links");
   var n=nodes[props[j].valueNodes[0]-1];
   Check(n.typeCode==codes[j]&&n.length==widths[j],"Fixed element type and width");
   var words=XfsFixedValueView.ReadWords(bytes,n);
   if(widths[j]<4)Check(words==null,"Subword width not expanded");
   else{
    Check(words.Length==widths[j]/4,"Fixed word count");
    for(int k=0;k<words.Length;k++)Check(words[k]==BitConverter.ToUInt32(bytes,n.offset+k*4),"Original word parity");
   }
   bool signed=XfsFixedValueView.TrySigned(bytes,n,out long candidate);
   Check(signed==(codes[j]==8||codes[j]==9||codes[j]==10),"Signed view restricted to known signed codes");
   if(signed)Check(candidate==-1&&n.integer==(codes[j]==8?255L:codes[j]==9?65535L:4294967295L),"Signed candidate preserves raw unsigned value");
   bool u64=XfsFixedValueView.TryUnsigned64(bytes,n,out ulong unsigned);
   Check(u64==(codes[j]==7),"Unsigned view restricted to U64");
   if(u64)Check(unsigned==ulong.MaxValue&&n.value.StartsWith("18446744073709551615"),"Full unsigned range");
   if(codes[j]==20||codes[j]==21)Check(n.status=="Opaque"&&words[1]==0x7fc01234&&words[2]==0x40000000&&words[3]==0x80000000,"Nonfinite lane does not erase neighbouring bits");
   if(codes[j]==19||codes[j]==45||codes[j]==47||codes[j]==48||codes[j]==49||codes[j]==57)Check(n.status=="Opaque","Word view does not promote semantic status");
  }
  // A property node or forged length cannot be used as a fixed-value view.
  Check(XfsFixedValueView.ReadWords(bytes,nodes[props[3].propertyNode-1])==null,"Property is not an element");
  var invalid=new SourceNode{kind="fixed-width payload",typeCode=57,offset=end-1,length=64};
  Check(XfsFixedValueView.ReadWords(bytes,invalid)==null,"Invalid fixed range rejected");
  bytes[36+6]=2; // Existing width guard must still reject a mismatched descriptor.
  tree=XfsValues.Build(bytes,new XfsSchema(bytes));
  graph=XfsSourceGraph.Build(bytes,tree.Nodes.ToArray());
  Check(!graph.streamFramed&&!graph.objects[0].properties[0].framed,"Width mismatch remains unresolved");
 }
 internal static int RunRetail(string root,string manifest){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));
  var records=doc.RootElement;
  Check(records.GetProperty("failures").GetArrayLength()==0&&records.GetProperty("missing_codes").GetArrayLength()==0,"Incomplete reference evidence");
  var covered=new System.Collections.Generic.HashSet<int>();
  int samples=0;
  foreach(var sample in records.GetProperty("samples").EnumerateArray()){
   string name=sample.GetProperty("file").GetString();
   string path=Path.GetFullPath(Path.Combine(root,name));
   string relative=Path.GetRelativePath(Path.GetFullPath(root),path);
   Check(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar),"Sample outside root");
   byte[] bytes=File.ReadAllBytes(path);
   Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant()==sample.GetProperty("sha256").GetString(),"Sample digest");
   var nodes=XfsValues.Build(bytes,new XfsSchema(bytes)).Nodes.ToArray();
   var graph=XfsSourceGraph.Build(bytes,nodes);
   var frames=sample.GetProperty("frames");
   Check(graph.streamFramed&&graph.objects.Length==frames.GetArrayLength(),"Retail frame coverage: "+name);
   for(int j=0;j<graph.objects.Length;j++){
    var o=graph.objects[j];var f=frames[j];
    Check(o.objectId==f.GetProperty("id").GetInt32()&&o.typeIndex==f.GetProperty("type").GetInt32()&&o.offset==f.GetProperty("offset").GetInt32()&&o.length==f.GetProperty("length").GetInt32(),"Retail object frame");
    var props=f.GetProperty("properties");
    Check(o.framed&&o.properties.Length==props.GetArrayLength(),"Retail property coverage");
    for(int k=0;k<o.properties.Length;k++){
     var p=o.properties[k];var a=props[k];var d=graph.types[o.typeIndex].fields[k];
     Check(p.framed&&p.offset==a[0].GetInt32()&&p.length==a[1].GetInt32()&&p.countAvailable&&p.countWord==a[2].GetInt32()&&p.valueNodes.Length==p.countWord&&d.typeCode==a[3].GetInt32()&&d.width==a[4].GetInt32(),"Retail property span");
     if(p.countWord>0&&new[]{7,8,19,21,45,48,49}.Contains(d.typeCode)){
      covered.Add(d.typeCode);
      for(int v=0;v<p.valueNodes.Length;v++){
       var n=nodes[p.valueNodes[v]-1];
       Check(n.typeCode==d.typeCode&&n.offset==p.offset+4+v*d.width&&n.length==d.width,"Candidate element span");
      }
     }
    }
   }
   var markers=sample.GetProperty("markers");
   Check(graph.markerNodes.Length==markers.GetArrayLength(),"Retail marker count");
   for(int j=0;j<graph.markerNodes.Length;j++){
    var n=nodes[graph.markerNodes[j]-1];Check(n.offset==markers[j][0].GetInt32()&&n.integer==markers[j][1].GetInt64(),"Retail marker parity");
   }
   samples++;
  }
  Check(samples>0&&covered.SetEquals(new[]{7,8,19,21,45,48,49}),"Missing candidate sample coverage");
  Console.WriteLine("PASS "+samples+" retail samples; all seven candidate codes covered");return 0;
 }
 internal static int Run(){
  FixedValues();
  // One class: child object array, integer property, typed resource. The nested
  // object has zero children and values; the root has one child and one marker.
  var b=new byte[256];void W(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
  W(0,0x00534658);W(4,15);W(8,2);W(16,1);W(20,96);W(24,4);W(28,0x12345678);W(32,3);
  W(36,84);b[40]=1;W(60,86);b[64]=6;b[66]=4;W(84,88);b[88]=128;b[108]=65;b[110]=66;b[112]=67;
  // Root at 120, child at 132 (20 bytes), marker at 152, integer at 160,
  // then resource count and class/path strings.
  W(120,1);W(128,2);W(132,0x10001);W(136,16);W(152,0xfffe);W(156,1);W(160,0xffffffff);W(164,1);b[168]=2;b[169]=82;b[171]=80;W(124,49);
  Array.Resize(ref b,173);
  XfsSourceGraph Build()=>XfsSourceGraph.Build(b,XfsValues.Build(b,new XfsSchema(b)).Nodes.ToArray());
  var g=Build();Check(g.schemaFramed&&g.streamFramed&&g.objects.Length==2&&g.types.Length==1,"Framed graph");
  var root=g.objects[0];var child=g.objects[1];Check(child.parentObjectNode==root.objectNode&&child.parentPropertyNode==root.properties[0].propertyNode&&child.objectId==1,"Original hierarchy");
  Check(root.properties.Length==3&&root.properties[0].valueNodes.Length==2&&g.markerNodes.Length==1&&g.resourceNodes.Length==1,"Property values and marker");
  Check(child.properties.All(p=>p.countAvailable&&p.countWord==0&&p.valueNodes.Length==0),"Empty properties retained");
  Check(root.properties[1].descriptorNode==g.types[0].fields[1].descriptorNode&&g.types[0].fields[1].descriptorWords[1]==0x00040006,"Descriptor identity");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<XfsSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.objects[1].parentObjectNode==root.objectNode&&copy.objects[0].properties[2].valueNodes[0]==g.resourceNodes[0],"Graph round trip");
  b[168]=99;g=Build();Check(g.schemaFramed&&!g.streamFramed&&g.objects.Length==2&&g.objects[0].properties.Length==3&&!g.objects[0].properties[2].framed&&g.objects[0].properties[2].countWord==1,"Unresolved field retained without resync");
  var opaque=new SourceTree(b,"Unsupported");opaque.Add(0,"Raw","opaque",0,b.Length,"Opaque");g=XfsSourceGraph.Build(b,opaque.Nodes.ToArray());Check(!g.schemaFramed&&g.opaqueNodes.Length==1,"Opaque fallback");
  Console.WriteLine("PASS XFS source graph: schema, nesting, empty arrays, markers, resource links, unresolved property and round trip");return 0;
 }
}
