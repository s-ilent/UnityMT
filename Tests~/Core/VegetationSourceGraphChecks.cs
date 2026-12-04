using System;
using System.IO;
using System.Text;
using System.Text.Json;
using UnityMT;
static class VegetationSourceGraphChecks {
 static void Check(bool v,string name){if(!v)throw new InvalidDataException(name);}
 static void W(byte[] b,int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
 internal static int Run(){
  var plt=new byte[16+8+36+8];Encoding.ASCII.GetBytes("plt").CopyTo(plt,0);W(plt,4,2);W(plt,8,2);W(plt,16,123);W(plt,20,1);W(plt,24,0x7fc01234);W(plt,60,456);
  var g=VegetationSourceGraph.Build(plt);Check(g.complete&&g.groups.Length==2&&g.groups[1].pointCount==0&&g.PointWords(plt,0,0)[0]==0x7fc01234,"PLT nonfinite and empty group retained");Check(g.Tree(plt).Nodes.Count==6,"PLT tree windows");
  var options=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<VegetationSourceGraph>(JsonSerializer.Serialize(g,options),options);Check(copy.PointWords(plt,0,0)[0]==0x7fc01234,"PLT graph round trip");Array.Resize(ref plt,plt.Length-1);g=VegetationSourceGraph.Build(plt);Check(!g.complete&&g.groups.Length==1,"PLT truncated next group");
  var tail=Encoding.ASCII.GetBytes("scr\\test_BM\0");var grs=new byte[25+32+4+44+tail.Length];Encoding.ASCII.GetBytes("GRS").CopyTo(grs,0);grs[4]=0xd0;grs[5]=0x0f;W(grs,8,1);W(grs,13,4);W(grs,17,8);grs[25]=23;W(grs,57,1);W(grs,61,99);W(grs,65,4);W(grs,69,6);W(grs,73,0x7fc01234);tail.CopyTo(grs,105);g=VegetationSourceGraph.Build(grs);Check(!g.complete&&g.cells.Length==1&&g.cells[0].first==99&&g.cells[0].words[3]==0x7fc01234&&g.VertexBytes(grs,0)[0]==23&&g.textureTokens.Length==1,"GRS invalid cell and opaque tail retained");g.Tree(grs);
  Array.Resize(ref grs,42);g=VegetationSourceGraph.Build(grs);Check(g.vertexCount==2&&g.cells.Length==0&&!g.complete,"GRS truncated vertex array retains prefix");g.Tree(grs);
  Console.WriteLine("PASS vegetation source graph, raw words, malformed windows and serialization");return 0;
 }
}
