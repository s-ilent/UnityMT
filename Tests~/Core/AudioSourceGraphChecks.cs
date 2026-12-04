using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UnityMT;
static class AudioSourceGraphChecks {
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 static void W(byte[] b,int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
 static byte[] Header(string magic,int size,int version){var b=new byte[size];Encoding.ASCII.GetBytes(magic).CopyTo(b,0);W(b,4,(uint)version);return b;}
 internal static int Run(){
  var sar=Header("sar",72,17);W(sar,17,uint.MaxValue);W(sar,56,0x7fc01234);var g=AudioSourceGraph.Build(sar);Check(g.bgmIds[0]==-1&&g.equalizerWords[0]==0x7fc01234&&g.Tree(sar).Nodes.Count>9,"SAR signed BGM and nonfinite raw bits");
  var rev=Header("REVR",12+2*64,1);rev[6]=2;W(rev,8,56);W(rev,12,9);W(rev,76,9);W(rev,72,0x7fc00000);g=AudioSourceGraph.Build(rev);Check(g.complete&&g.records.Length==2&&g.records[0].id==g.records[1].id&&g.records[0].words[15]==0x7fc00000,"REVR duplicate IDs and nonfinite output retained");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<AudioSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.records[1].offset==76&&copy.records[0].words[15]==0x7fc00000,"Audio round trip");
  var rq=Header("SRQR",52+132+8+2,3);W(rq,8,1);W(rq,32,184);W(rq,36,(uint)rq.Length);W(rq,184,192);W(rq,188,uint.MaxValue);rq[192]=65;g=AudioSourceGraph.Build(rq);Check(g.records.Length==3&&g.records[1].path=="A"&&g.records[2].path==null,"Invalid SRQR path preserves neighboring records");
  var st=Header("STQR",96,2);W(st,8,1);W(st,32,56);W(st,36,92);W(st,40,96);W(st,56,uint.MaxValue);g=AudioSourceGraph.Build(st);Check(g.records.Length==1&&g.records[0].path==null,"Invalid STQR path retained");
  var bank=Header("SBKR",20+12+1+80,4);W(bank,8,1);W(bank,12,1);W(bank,20,2u<<17);g=AudioSourceGraph.Build(bank);Check(g.complete&&g.records.Length==2&&g.records[0].count==2,"Invalid program range does not erase elements");Array.Resize(ref bank,bank.Length-1);g=AudioSourceGraph.Build(bank);Check(!g.complete&&g.records.Length==1,"Truncated element preserves program");
  Console.WriteLine("PASS audio source graphs, malformed fields, raw bit preservation and round trip");return 0;
 }
}
