using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UnityMT;
static class WeatherSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 internal static int Run(){
  var b=new byte[12+6*(4+40)];Encoding.ASCII.GetBytes("wep\0").CopyTo(b,0);
  void W(byte[] bytes,int p,uint v){for(int i=0;i<4;i++)bytes[p+i]=(byte)(v>>(8*i));}
  W(b,4,3);for(int i=0;i<6;i++){int p=12+i*44;W(b,p,1);W(b,p+4,1000);W(b,p+8,0xdeadbeef);W(b,p+12,0x3f800000);}
  var t=OtherResources.Build(b);var g=t.WeatherGraph;Check(g.complete&&g.headerWords.Length==2&&g.curves.Length==7&&g.curves[0].offset==8&&g.curves[0].keys.Length==0&&g.curves[0].categoryNameCandidate==null&&g.curves.Skip(1).All(c=>c.framed&&c.observedScheduleValid&&c.keys.Length==1),"Complete weather graph");
  Check(g.curves[1].keys[0].words[1]==unchecked((int)0xdeadbeef)&&t.Nodes.Count(n=>n.kind=="weather key")==6,"Raw colour and tree");
  W(b,16,uint.MaxValue);W(b,24,0x7fc01234);t=OtherResources.Build(b);g=t.WeatherGraph;
  Check(g.complete&&!g.curves[1].observedScheduleValid&&g.curves[1].keys[0].words[2]==0x7fc01234&&g.curves[6].keys.Length==1,"Invalid time and nonfinite scalar retain following curves");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<WeatherSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.curves[1].keys[0].words[2]==0x7fc01234,"Raw bits round trip");
  W(b,56,uint.MaxValue);g=OtherResources.Build(b).WeatherGraph;Check(!g.complete&&g.curves.Length==3&&g.curves[2].declaredCountWord==-1&&g.sourceEnd==60,"Malformed count leaves opaque remainder");
  // Nonempty authored track zero must not be swallowed as a header.
  var nonempty=new byte[8+7*44];Encoding.ASCII.GetBytes("wep\0").CopyTo(nonempty,0);W(nonempty,4,3);
  for(int j=0;j<7;j++){int at=8+44*j;W(nonempty,at,1);W(nonempty,at+4,(uint)(100+j));}
  g=OtherResources.Build(nonempty).WeatherGraph;
  Check(g.complete&&g.curves[0].keys[0].words[0]==100&&g.curves[6].keys[0].words[0]==106&&g.curves[1].categoryNameCandidate=="Base"&&g.curves[6].categoryNameCandidate=="ColorOff","Original track ordinals");
  for(int j=8;j<nonempty.Length;j++)Check(!WeatherSourceGraph.Build(nonempty.Take(j).ToArray()).complete,"Truncated weather stream");
  var skyPrefix=Encoding.ASCII.GetBytes("rTexture\0scr\\sky\\example\0");var sky=new byte[12+skyPrefix.Length+45];Encoding.ASCII.GetBytes("WSI_").CopyTo(sky,0);W(sky,4,7);skyPrefix.CopyTo(sky,12);int q=12+skyPrefix.Length;sky[q]=5;W(sky,q+1,0x7f800000);
  t=OtherResources.Build(sky);g=t.WeatherGraph;Check(g.complete&&g.sky.recognizedTextureReference&&g.sky.flagByte==5&&g.sky.scalarWords[0]==0x7f800000&&t.Nodes.Count(n=>n.kind=="resource")==1,"Sky source with nonfinite scalar");
  sky[12]=0xff;g=OtherResources.Build(sky).WeatherGraph;Check(g.complete&&!g.sky.recognizedTextureReference&&g.sky.resourceClass==null&&g.sky.scalarWords.Length==11,"Invalid UTF8 with known boundary");
  Array.Resize(ref sky,sky.Length-1);g=OtherResources.Build(sky).WeatherGraph;Check(!g.complete&&g.sky.pathLength>0&&g.sourceEnd==q,"Unknown sky tail retained");
  Console.WriteLine("PASS weather source graph: curves, invalid times, raw nonfinite words, counts, sky strings, payload bounds and round trip");return 0;
 }
}
