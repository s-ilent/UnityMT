using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UnityMT;
static class PlacementSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(){
  void W(byte[] b,int o,uint v){for(int j=0;j<4;j++)b[o+j]=(byte)(v>>(j*8));}
  var obj=new byte[406];Encoding.ASCII.GetBytes("OMPP").CopyTo(obj,0);W(obj,4,69);W(obj,8,0);W(obj,28,0xdeadbeef);W(obj,32,0x76820d81);W(obj,337,0x80000000);W(obj,341,0x51fc779f);
  var og=ObjectSourceGraph.Build(obj);Check(og.references.Length==13&&og.references[2].hashWord==unchecked((int)0xdeadbeef)&&og.references[11].offset==337,"Unaligned and invalid-ID source references");Check(OtherResources.Build(obj).Nodes.Count(n=>n.kind=="resource hash pair")==13,"Invalid ID remains inspectable");
  bool reject=false;try{new ObjectParameters(obj);}catch(InvalidDataException){reject=true;}Check(reject,"Strict object ID unchanged");
  var b=new byte[300];Encoding.ASCII.GetBytes("lot\0").CopyTo(b,0);W(b,4,138);W(b,20,2);W(b,96,2);
  for(int i=0;i<2;i++){int p=100+i*100;W(b,p,(uint)i);W(b,p+4,40);b[p+35]=3;Encoding.ASCII.GetBytes("om123456\0").CopyTo(b,p+47);W(b,p+56,123456);W(b,p+96,uint.MaxValue);}
  W(b,160,0x7fc00000);var g=PlacementSourceGraph.Build(b);Check(g.complete&&g.records.Length==2&&g.records[0].transformCandidate==null&&g.records[0].transformWords[0]==0x7fc00000&&g.records[1].transformCandidate.Length==9&&g.records[1].numericIdWord==123456&&g.records[1].identityKindByte==3,"Nonfinite first record and following record retained");
  reject=false;try{reject=!new Layout(b).Supported;}catch(InvalidDataException){reject=true;}Check(reject,"Nonfinite record does not authorize projection");
  var tree=PlacementGraphTree.Build(b,g,false);Check(tree.Nodes.Count(n=>n.kind=="layout record")==2&&tree.Nodes.Count(n=>n.name.StartsWith("Component bits"))==18,"Graph inspection");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<PlacementSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.complete&&copy.records[0].transformWords[0]==0x7fc00000,"LOT graph round trip");var oc=JsonSerializer.Deserialize<ObjectSourceGraph>(JsonSerializer.Serialize(og,opt),opt);Check(oc.references[11].hashWord==int.MinValue,"OMPP graph round trip");
  W(b,204,99);g=PlacementSourceGraph.Build(b);Check(!g.complete&&g.sourceEnd==200&&g.records.Length==1,"Unknown framing stops at exact boundary");
  W(b,204,40);W(b,96,uint.MaxValue);g=PlacementSourceGraph.Build(b);Check(!g.complete&&g.records.Length==2&&g.declaredCountWord==-1,"Oversized declared count retained");
  Console.WriteLine("PASS placement/object source graphs, invalid ID, nonfinite words, unknown framing, count and round trips");return 0;
 }
}
