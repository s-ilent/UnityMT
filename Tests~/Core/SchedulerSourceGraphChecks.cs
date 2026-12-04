using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class SchedulerSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(){
  // Object + multi-key float property + resource property, with exact stream boundaries.
  var b=new byte[160];void W(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
  W(0,0x004c4453);W(4,0x00030016);W(20,144);
  W(24,2);W(56,0x00020009);W(60,0);W(64,2);W(80,120);W(84,128);
  W(88,0x0001000d);W(92,0);W(96,4);W(112,136);W(116,140);
  W(120,7);W(124,19);W(128,0x3f800000);W(132,0x7fc00000);W(136,0);W(140,6);W(150,0x58a15856);
  b[144]=65;b[146]=66;b[148]=67;b[154]=82;
  var g=SchedulerSourceGraph.Build(b);Check(g.framed&&g.tracks.Length==3,"Descriptor framing");
  var t=g.tracks[1];Check(t.parentTrack==0&&t.keys.Length==2&&t.keys[0].keyWord==7&&t.keys[1].keyWord==19,"Parent and multi-key words");
  Check(t.keys[0].finiteValues[0]==1&&t.keys[1].finiteValues==null&&t.keys[1].valueWords[0]==0x7fc00000,"Nonfinite bits retained");
  Check(g.tracks[2].keys[0].resourcePath=="R"&&g.tracks[2].keys[0].resourceTypeWord==0x58a15856,"Resource reference");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<SchedulerSourceGraph>(JsonSerializer.Serialize(g,opt),opt);
  Check(copy.tracks[1].keys[1].valueWords[0]==0x7fc00000&&copy.tracks[2].keys[0].resourceRecordOffset==150,"Graph round trip");
  W(64,uint.MaxValue);W(116,uint.MaxValue);g=SchedulerSourceGraph.Build(b);
  Check(g.framed&&g.tracks.Length==3&&g.tracks[1].name==null&&g.tracks[1].keys.Length==2&&g.tracks[2].keys.Length==0,"Invalid fields do not erase neighbors");
  var tree=SchedulerGraphTree.Build(b,g);Check(tree.Nodes.Count(n=>n.kind=="track"||n.kind=="object track")==3&&tree.Nodes.Count(n=>n.kind=="scheduler key word")==2,"Fallback inspection");
  bool reject=false;try{new Scheduler(b);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){reject=true;}Check(reject,"Strict parser unchanged");
  W(20,119);Check(!SchedulerSourceGraph.Build(b).framed,"Invalid table boundary");
  Console.WriteLine("PASS SDL source graph: multi-key, resource, nonfinite, malformed descriptor, round trip, strict gate");return 0;
 }
}
