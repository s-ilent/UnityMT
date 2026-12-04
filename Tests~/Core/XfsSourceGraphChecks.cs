using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class XfsSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(){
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
