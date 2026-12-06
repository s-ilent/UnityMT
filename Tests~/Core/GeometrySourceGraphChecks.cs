using System;
using System.Linq;
using System.Text.Json;
using UnityMT;
internal static class GeometrySourceGraphChecks {
 static void Set(byte[] b,int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
 static void Check(bool v,string msg){if(!v)throw new Exception(msg);}
 internal static int Run(){
  var t=new byte[28];Set(t,0,0x00584554);Set(t,8,(4u<<19)|(4u<<6)|1u);t[12]=1;t[13]=0x14;Set(t,16,20);
  var g=TextureSourceGraph.Build(t);Check(g.complete&&g.entries.Length==1&&g.entries[0].availableSize==8,"TEX exact chain");
  t[13]=0x19;g=TextureSourceGraph.Build(t);Check(g.complete&&g.nativeFormatNameCandidate=="BCX_GRAYSCALE"&&!g.nativeSrgbNameCandidate&&g.entries[0].expectedSize==8,"Logical name distinct from BC1 storage");
  Set(t,4,0x209d);g=TextureSourceGraph.Build(t);Check(g.pcStorageEvidence!=null&&g.pcChannelEvidence.Contains("G or RGB"),"PC grayscale evidence");
  var nm=new byte[36];Array.Copy(t,nm,20);nm[13]=0x1f;g=TextureSourceGraph.Build(nm);
  Check(g.complete&&g.pcStorageEvidence.Contains("DXT5nm")&&g.pcChannelEvidence.Contains("127/255"),"PC NM2 evidence");
  Set(nm,4,0);Check(TextureSourceGraph.Build(nm).pcStorageEvidence==null,"Other header does not inherit PC observation");
  t[13]=0x27;g=TextureSourceGraph.Build(t);Check(!g.complete&&g.entries[0].bounded&&g.entries[0].expectedSize==-1,"TEX unknown encoding retention");
  Set(t,16,uint.MaxValue);g=TextureSourceGraph.Build(t);Check(!g.entries[0].bounded&&g.entries[0].offsetWord==-1,"TEX invalid offset retention");
  g=TextureSourceGraph.Build(t.Take(18).ToArray());Check(g.entries.Length==0&&!g.complete,"TEX partial offset table");
  var b=new byte[164];Set(b,0,0xff434253);Set(b,4,0x77df43d8);Set(b,28,1);Set(b,84,0x43485642);Set(b,88,0x77b17b24);Set(b,92,1);Set(b,148,0x7fc00000);
  var c=CollisionSourceGraph.Build(b);Check(c.complete,"SBC framing independent of nonfinite position");var v=c.windows.Single(w=>w.role=="Vertex");Check(v.count==1&&v.offset==148&&v.Record(b,0)[3]==0x7f,"SBC raw vertex");
  c=CollisionSourceGraph.Build(b.Take(160).ToArray());Check(!c.complete&&c.windows.Single(w=>w.role=="Vertex").count==0,"SBC truncated vertex array");
  Set(b,28,uint.MaxValue);c=CollisionSourceGraph.Build(b);Check(!c.complete,"SBC invalid count");
  var options=new JsonSerializerOptions{IncludeFields=true};var round=JsonSerializer.Deserialize<TextureSourceGraph>(JsonSerializer.Serialize(TextureSourceGraph.Build(t),options),options);Check(round.entries[0].offsetWord==-1,"TEX serialization");
  Console.WriteLine("PASS geometry source graph: supported/unknown TEX, invalid offsets, truncation, nonfinite SBC vertex and invalid count");return 0;
 }
}
