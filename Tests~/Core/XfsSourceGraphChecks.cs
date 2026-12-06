using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class XfsSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void FixedValues(){
  // Synthetic values exercise the view without claiming new retail decoding.
  int[] codes={3,4,5,6,7,8,9,10,12,15,19,20,21,35,45,47,48,49,57};
  int[] widths={1,1,2,4,8,1,2,4,4,4,64,16,16,12,16,32,80,48,64};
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
   if(codes[j]==19||codes[j]==35||codes[j]==45||codes[j]==47||codes[j]==48||codes[j]==49||codes[j]==57)Check(n.status=="Opaque","Word view does not promote semantic status");
  }
  var hermite=graph.hermiteValues.Single();
  Check(hermite.length==64&&hermite.xWords.Length==8&&hermite.yWords.Length==8&&nodes[hermite.node-1].typeCode==57,"Hermite candidate banks");
  for(int j=0;j<8;j++){
   Check(unchecked((uint)hermite.xWords[j])==BitConverter.ToUInt32(bytes,hermite.offset+4*j),"Hermite X word parity");
   Check(unchecked((uint)hermite.yWords[j])==BitConverter.ToUInt32(bytes,hermite.offset+32+4*j),"Hermite Y word parity");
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
 static void NameBytes(){
  // Three descriptors: UTF-8 multibyte name and two aliases of an invalid UTF-8 name.
  // Name byte ranges include the NUL; object/property identities use ordinals, not text.
  const int names=108,data=114;
  var bytes=new byte[data+8+15];
  void W(int p,uint v){for(int j=0;j<4;j++)bytes[p+j]=(byte)(v>>(8*j));}
  W(0,0x00534658);W(4,15);W(8,1);W(16,1);W(20,data-24);W(24,4);W(28,0x12345678);W(32,3);
  for(int j=0;j<3;j++){int p=36+24*j;W(p,(uint)(names+(j==0?0:3)-24));bytes[p+4]=4;bytes[p+6]=1;}
  bytes[names]=0xc3;bytes[names+1]=0xa9;
  bytes[names+3]=0x90;bytes[names+4]=0x40;
  W(data,1);W(data+4,19);
  for(int j=0;j<3;j++){W(data+8+5*j,1);bytes[data+12+5*j]=(byte)(10+j);}
  var schema=new XfsSchema(bytes);
  var fields=schema.Types[0].Fields;
  Check(fields[0].Name=="\u00e9"&&fields[0].NameUtf8&&fields[0].NameLength==3,"Multibyte UTF-8 name");
  Check(!fields[1].NameUtf8&&!fields[2].NameUtf8&&fields[1].Name==fields[2].Name&&fields[1].NameOffset==names+3,"Unknown name alias");
  var nodes=XfsValues.Build(bytes,schema).Nodes.ToArray();
  var graph=XfsSourceGraph.Build(bytes,nodes);
  Check(graph.streamFramed&&graph.objects[0].properties.Length==3,"Name encoding does not affect traversal");
  for(int j=0;j<3;j++){
   var f=graph.types[0].fields[j];var n=nodes[f.nameNode-1];var p=graph.objects[0].properties[j];
   Check(f.nameUtf8==(j==0)&&f.nameOffset==fields[j].NameOffset&&f.nameLength==3&&n.length==3&&n.offset==f.nameOffset,"Exact name range");
   Check(n.status==(j==0?"Decoded":"Opaque"),"Name status");
   Check(p.descriptorNode==f.descriptorNode&&nodes[p.valueNodes[0]-1].integer==10+j,"Ordinal association");
  }
  var opt=new JsonSerializerOptions{IncludeFields=true};
  var copy=JsonSerializer.Deserialize<XfsSourceGraph>(JsonSerializer.Serialize(graph,opt),opt);
  Check(!copy.types[0].fields[1].nameUtf8&&copy.types[0].fields[1].nameLength==3,"Name metadata round trip");
  void Reject(byte[] malformed,string label){
   try{new XfsSchema(malformed);}catch(InvalidDataException){return;}throw new InvalidDataException(label);
  }
  var bad=(byte[])bytes.Clone();bad[names+5]=1;Reject(bad,"Unterminated name accepted");
  bad=(byte[])bytes.Clone();bad[names+3]=0;Reject(bad,"Empty name accepted");
  bad=(byte[])bytes.Clone();bad[36]=4;bad[37]=0;bad[38]=0;bad[39]=0;Reject(bad,"Overlapping name accepted");
  bad=(byte[])bytes.Clone();bad[36]=(byte)(data-24);bad[37]=0;bad[38]=0;bad[39]=0;Reject(bad,"Out of schema name accepted");
 }
 internal static int RunNamesRetail(string root,string manifest){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));
  int samples=0,unknown=0;
  Check(doc.RootElement.GetProperty("failures").GetArrayLength()==0,"Reference schema failures");
  foreach(var sample in doc.RootElement.GetProperty("samples").EnumerateArray()){
   string path=Path.GetFullPath(Path.Combine(root,sample.GetProperty("file").GetString()));
   string relative=Path.GetRelativePath(Path.GetFullPath(root),path);
   Check(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar),"Sample outside root");
   byte[] bytes=File.ReadAllBytes(path);
   string Hash(byte[] b)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b)).ToLowerInvariant();
   Check(Hash(bytes)==sample.GetProperty("sha256").GetString(),"Retail sample digest");
   var schema=new XfsSchema(bytes);var nodes=XfsValues.Build(bytes,schema).Nodes.ToArray();var graph=XfsSourceGraph.Build(bytes,nodes);
   Check(graph.schemaFramed&&graph.dataOffset==sample.GetProperty("data_offset").GetInt32(),"Schema boundary");
   var classes=sample.GetProperty("classes");
   Check(graph.types.Length==classes.GetArrayLength(),"Class count");
   for(int i=0;i<graph.types.Length;i++){
    var type=graph.types[i];var c=classes[i];var fields=c.GetProperty("fields");
    Check(unchecked((uint)type.classHashWord)==c.GetProperty("hash").GetUInt32()&&type.fields.Length==fields.GetArrayLength(),"Class metadata");
    for(int j=0;j<type.fields.Length;j++){
     var f=type.fields[j];var a=fields[j];var n=nodes[f.nameNode-1];
     Check(f.nameOffset==a.GetProperty("offset").GetInt32()&&f.nameLength==a.GetProperty("length").GetInt32()&&f.nameUtf8==a.GetProperty("utf8").GetBoolean(),"Name span / UTF-8 status");
     Check(n.offset==f.nameOffset&&n.length==f.nameLength&&n.status==(f.nameUtf8?"Decoded":"Opaque"),"Name node");
     Check(Hash(bytes.Skip(f.nameOffset).Take(f.nameLength).ToArray())==a.GetProperty("sha256").GetString(),"Original name digest");
     if(f.nameUtf8)Check(n.value==a.GetProperty("text").GetString(),"Decoded UTF-8 text");else unknown++;
    }
   }
   samples++;
  }
  Check(samples>0&&unknown>0,"No non-UTF-8 retail evidence");
  Console.WriteLine("PASS "+samples+" retail schemas; "+unknown+" unidentified name occurrences");return 0;
 }
 static void ClassCatalogue(){
  var catalogue=new XfsClassCatalogue{profile="Synthetic evidence profile",entries=new[]{
   new XfsClassCatalogue.Entry{id="12345678",registeredName="ExampleClass",evidence="Synthetic"},
   new XfsClassCatalogue.Entry{id="fedcba98",registeredName="ExampleClass",evidence="Synthetic second ID"}}};
  var index=catalogue.BuildIndex();
  Check(index.Count==2&&index[0x12345678].registeredName=="ExampleClass"&&!index.ContainsKey(0),"Exact class ID lookup");
  var graph=new XfsSourceGraph{types=new[]{new XfsSourceType{descriptorNode=2,classHashWord=unchecked((int)0xfedcba98u)}}};
  var obj=new SourceNode{kind="object",typeCode=0};
  Check(XfsClassCatalogue.TryClassHash(graph,obj,4,out uint hash)&&hash==0xfedcba98u&&index.ContainsKey(hash),"Object class identity");
  Check(XfsClassCatalogue.TryClassHash(graph,new SourceNode{kind="class descriptor"},1,out hash)&&hash==0xfedcba98u,"Descriptor class identity");
  Check(!XfsClassCatalogue.TryClassHash(graph,new SourceNode{kind="property",typeCode=0},2,out hash),"Property code not class index");
  Check(obj.name==null&&graph.types[0].classHashWord==unchecked((int)0xfedcba98u),"No source graph mutation");
  catalogue.entries[1].id="12345678";
  try{catalogue.BuildIndex();}catch(InvalidDataException){return;}
  throw new InvalidDataException("Duplicate catalogue ID accepted");
 }
 static void SerializerCandidates(){
  // Packed declarations are tested as bit arithmetic, not new PC codecs.
  Check(XfsSerializerEvidence.PropertyWidth(0x80040606u)==4&&XfsSerializerEvidence.PropertyDisable(0x80040606u),"Width and disable independent");
  Check(XfsSerializerEvidence.PropertyWidth(0x7fff0000u)==32767&&!XfsSerializerEvidence.PropertyDisable(0x7fff0000u),"Full candidate width");
  Check(XfsSerializerEvidence.ClassPropertyCount(0x12348002u)==2&&XfsSerializerEvidence.ClassInit(0x12348002u)&&XfsSerializerEvidence.ClassReserved(0x12348002u)==0x1234,"Class word bitfields");
  Check(!XfsSerializerEvidence.TagInstance(0)&&XfsSerializerEvidence.TagType(0)==0&&XfsSerializerEvidence.TagId(0)==0,"Zero tag bitfields");
  Check(XfsSerializerEvidence.TagInstance(0x12340005u)&&XfsSerializerEvidence.TagType(0x12340005u)==2&&XfsSerializerEvidence.TagId(0x12340005u)==0x1234,"Instance tag bitfields");
  var root=new XfsSourceObject{objectId=0,typeIndex=0,offset=100};
  var other=new XfsSourceObject{objectId=3,typeIndex=2,offset=150};
  var index=XfsSerializerEvidence.DefinitionIndex(new[]{root,other});
  Check(XfsSerializerEvidence.ReferenceCandidate(0,3,index,out var candidate)=="matching-definition-candidate"&&candidate==root,"Zero tag may name object zero");
  Check(XfsSerializerEvidence.ReferenceCandidate(0xfffe,3,index,out candidate)=="null-candidate"&&candidate==null,"Null sentinel candidate");
  Check(XfsSerializerEvidence.ReferenceCandidate(0x00030004,3,index,out candidate)=="matching-definition-candidate"&&candidate==other,"Nonzero even tag candidate");
  Check(XfsSerializerEvidence.ReferenceCandidate(0x00030002,3,index,out candidate)=="type-mismatch"&&candidate==null,"Mismatched class");
  Check(XfsSerializerEvidence.ReferenceCandidate(0x00040004,3,index,out candidate)=="definition-not-recovered"&&candidate==null,"Unrecovered ID");
  Check(XfsSerializerEvidence.ReferenceCandidate(6,3,index,out candidate)=="type-outside-schema"&&candidate==null,"Out-of-schema type");
  Check(XfsSerializerEvidence.ReferenceCandidate(1,3,index,out candidate)=="instance-tag"&&candidate==null,"Instance is not a reference");
  index=XfsSerializerEvidence.DefinitionIndex(new[]{root,new XfsSourceObject{objectId=0,typeIndex=1},root});
  Check(XfsSerializerEvidence.ReferenceCandidate(0,3,index,out candidate)=="ambiguous-id"&&candidate==null,"Duplicate IDs never linked");
 }
 internal static int Run(){
  NameBytes();
  FixedValues();
  SerializerCandidates();
  ClassCatalogue();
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
  var g=Build();
  Check(g.markers.Length==1&&g.markers[0].statusCandidate=="null-candidate"&&g.markers[0].definitionNodeCandidate==0,"Persistent null marker candidate");
  Check(g.customValues.Length==1&&g.customValues[0].count==2&&g.customValues[0].parameters[0].offset==169&&g.customValues[0].parameters[1].offset==171&&g.customValues[0].parameters[0].value=="R","Persistent custom parameter spans");
  Check(g.types[0].fields[1].nativeTypeNameCandidate=="TYPE_U32"&&g.types[0].fields[1].sharedDynamicWidthCandidate==4,"Persistent native vocabulary candidate");
  Check(g.schemaFramed&&g.streamFramed&&g.objects.Length==2&&g.types.Length==1,"Framed graph");
  var root=g.objects[0];var child=g.objects[1];Check(child.parentObjectNode==root.objectNode&&child.parentPropertyNode==root.properties[0].propertyNode&&child.objectId==1,"Original hierarchy");
  Check(root.properties.Length==3&&root.properties[0].valueNodes.Length==2&&g.markerNodes.Length==1&&g.resourceNodes.Length==1,"Property values and marker");
  Check(child.properties.All(p=>p.countAvailable&&p.countWord==0&&p.valueNodes.Length==0),"Empty properties retained");
  Check(root.properties[1].descriptorNode==g.types[0].fields[1].descriptorNode&&g.types[0].fields[1].descriptorWords[1]==0x00040006,"Descriptor identity");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<XfsSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.objects[1].parentObjectNode==root.objectNode&&copy.objects[0].properties[2].valueNodes[0]==g.resourceNodes[0],"Graph round trip");
  W(152,0);
  var zeroNodes=XfsValues.Build(b,new XfsSchema(b)).Nodes.ToArray();
  var zeroGraph=XfsSourceGraph.Build(b,zeroNodes);
  var marker=zeroNodes[zeroGraph.markerNodes.Single()-1];
  Check(zeroGraph.streamFramed&&marker.kind=="object marker"&&marker.status=="Opaque"&&marker.targetNode==0&&marker.integer==0,"Zero marker stays opaque without a canonical link");
  Check(XfsSerializerEvidence.ReferenceCandidate(0,zeroGraph.types.Length,XfsSerializerEvidence.DefinitionIndex(zeroGraph.objects),out var zeroTarget)=="matching-definition-candidate"&&zeroTarget.objectId==0,"Read-only zero reference candidate");
  Check(zeroGraph.markers[0].definitionNodeCandidate==zeroGraph.objects[0].objectNode&&zeroGraph.markers[0].propertyCode==1,"Persistent candidate identity does not alter node link");
  W(152,0xfffe);
  b[169]=0xff;
  var unknownNodes=XfsValues.Build(b,new XfsSchema(b)).Nodes.ToArray();
  var unknown=XfsSourceGraph.Build(b,unknownNodes);
  Check(unknown.streamFramed&&unknown.customValues.Length==1&&unknown.customValues[0].resourceCandidate=="encoding-unresolved","Custom encoding does not erase known framing");
  Check(!unknown.customValues[0].parameters[0].utf8&&unknown.customValues[0].parameters[1].utf8&&unknown.customValues[0].parameters[1].value=="P","Parameter spans independent of encoding");
  var unknownResource=unknownNodes[unknown.resourceNodes[0]-1];
  Check(unknownResource.status=="Opaque"&&unknownResource.resourceClass==null&&unknownResource.resourcePath==null,"Unknown encoding does not expose dependency");
  b[169]=82;
  b[168]=99;g=Build();Check(g.schemaFramed&&!g.streamFramed&&g.objects.Length==2&&g.objects[0].properties.Length==3&&!g.objects[0].properties[2].framed&&g.objects[0].properties[2].countWord==1,"Unresolved field retained without resync");
  var opaque=new SourceTree(b,"Unsupported");opaque.Add(0,"Raw","opaque",0,b.Length,"Opaque");g=XfsSourceGraph.Build(b,opaque.Nodes.ToArray());Check(!g.schemaFramed&&g.opaqueNodes.Length==1,"Opaque fallback");
  Console.WriteLine("PASS XFS source graph: schema, nesting, empty arrays, markers, resource links, unresolved property and round trip");return 0;
 }
}
