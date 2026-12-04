using System;
using System.IO;
using System.Text.Json;
using UnityMT;
static class ModelSourceGraphChecks {
 static void Check(bool value,string context){if(!value)throw new InvalidDataException(context);}
 internal static int Run(){
  // Synthetic MOD with a self-parented bone and a layout the renderer cannot decode.
  byte[] b=new byte[132+152+256+128+48+12+6];void U16(int p,int v){b[p]=(byte)v;b[p+1]=(byte)(v>>8);}void U32(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
  b[0]=77;b[1]=79;b[2]=68;U16(4,210);U16(6,1);U16(8,1);U16(10,1);int bo=132,go=bo+408,no=go,mo=no+128,vo=mo+48,io=vo+12;
  int[] offsets={bo,go,no,mo,vo,io,b.Length};for(int i=0;i<7;i++)U32(36+4*i,(uint)offsets[i]);b[bo]=7;b[bo+1]=0;U16(mo+2,1);b[mo+10]=12;U32(mo+20,0xdeadbeef);U32(mo+28,3);U16(io+2,1);U16(io+4,2);
  var g=ModelSourceGraph.Build(b);Check(g.bones.Length==1&&g.bones[0].id==7&&g.bones[0].parentSlot==0,"Invalid hierarchy must not erase framed bone");Check(g.groups.Length==1&&g.groups[0].layoutHash==0xdeadbeef&&g.groups[0].vertexOffset==vo&&g.groups[0].indices.Length==3&&g.groups[0].positions==null,"Unknown layout must retain descriptor and index values");
  var options=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<ModelSourceGraph>(JsonSerializer.Serialize(g,options),options);Check(copy.groups[0].descriptorWords[5]==unchecked((int)0xdeadbeef)&&copy.bones[0].matrix1Words.Length==16,"Graph round trip");
  U32(mo+16,uint.MaxValue);g=ModelSourceGraph.Build(b);Check(g.groups[0].vertexOffset==-1&&g.groups[0].indices.Length==3,"Invalid vertex window preserves other fields");
  Console.WriteLine("PASS MOD source graph, invalid hierarchy, unknown layout, round trip and invalid vertex window");return 0;
 }
}
