using System;
using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using System.Buffers.Binary;
using System.Linq;
using UnityMT;
static class SchedulerTimelineChecks {
 static byte[] Fixture(int padding,bool nonfinite){int strings=72+padding;var b=new byte[strings+2];void W(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}W(0,0x004c4453);W(4,0x00010016);W(20,(uint)strings);W(24,0x00020009);W(48,56);W(52,64);W(56,7);W(60,19);W(64,0x3f800000);W(68,nonfinite?0x7fc00000u:0x40000000u);b[strings]=65;return b;}
 static void Check(bool ok){if(!ok)throw new InvalidDataException("SDL timeline candidate regression");}
 static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
 static void AlignedSynthetic(){
  // Two integer keys, zero alignment suffix, exact value array.
  byte[] bytes=new byte[74];void W(int p,uint v)=>BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(p,4),v);
  W(0,0x004c4453);W(4,0x00010016);W(20,72);W(24,0x00020006);
  // Need 16-aligned values: key words at 52 would overlap descriptor; use 64/80.
  Array.Resize(ref bytes,90);W(20,88);W(48,64);W(52,80);W(64,0x03000000);W(68,0x03000bbb);W(80,3);W(84,7);bytes[88]=65;
  var graph=SchedulerSourceGraph.Build(bytes);var t=graph.tracks.Single();
  Check(t.alignedKeyTailCandidate&&t.keys.Length==2&&t.keyRemainderOffset==72&&t.keyRemainderLength==8&&t.keys[1].valueWords[0]==7);
  var tree=SchedulerSourceTree.Build(bytes,new Scheduler(bytes),out _);
  Check(tree.Nodes.Count(n=>n.kind=="scheduler key word")==2&&tree.Nodes.Any(n=>n.name=="Key storage remainder"&&n.offset==72&&n.length==8));
  bytes[75]=1;Check(SchedulerSourceGraph.Build(bytes).tracks.Single().keys.Length==0);bytes[75]=0;
  W(20,89);Check(SchedulerSourceGraph.Build(bytes).tracks.Single().keys.Length==0);
 }
 internal static int AlignedRetail(string root,string manifest){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));int samples=0,tracks=0,keys=0;
  foreach(var row in doc.RootElement.EnumerateArray()){
   string full=Path.GetFullPath(Path.Combine(root,row.GetProperty("file").GetString()));
   string relative=Path.GetRelativePath(Path.GetFullPath(root),full);
   Check(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal));
   byte[] bytes=File.ReadAllBytes(full);Check(Digest(bytes)==row.GetProperty("sha256").GetString());
   var graph=SchedulerSourceGraph.Build(bytes);var actual=graph.tracks.Where(x=>x.alignedKeyTailCandidate).ToArray();var expected=row.GetProperty("tracks");
   Check(graph.framed&&actual.Length==expected.GetArrayLength());
   for(int i=0;i<actual.Length;i++){
    var t=actual[i];var e=expected[i];int width=e.GetProperty("width").GetInt32();
    Check(t.index==e.GetProperty("track").GetInt32()&&t.keyOffsetWord==e.GetProperty("keyOffset").GetInt32()&&t.valueOffsetWord==e.GetProperty("valueOffset").GetInt32()&&t.keyRemainderOffset==e.GetProperty("keyTailOffset").GetInt32()&&t.keyRemainderLength==e.GetProperty("keyTailLength").GetInt32()&&t.keys.Length==e.GetProperty("count").GetInt32());
    byte[] keyBytes=new byte[4*t.keys.Length],valueBytes=new byte[width*t.keys.Length];
    for(int j=0;j<t.keys.Length;j++){
     var k=t.keys[j];Check(k.valueLength==width&&k.valueWords.Length==width/4);
     BinaryPrimitives.WriteUInt32LittleEndian(keyBytes.AsSpan(4*j,4),unchecked((uint)k.keyWord));
     for(int w=0;w<k.valueWords.Length;w++)BinaryPrimitives.WriteUInt32LittleEndian(valueBytes.AsSpan(j*width+4*w,4),unchecked((uint)k.valueWords[w]));
    }
    Check(Digest(keyBytes)==e.GetProperty("keySha256").GetString()&&Digest(valueBytes)==e.GetProperty("valueSha256").GetString());
    for(int j=t.keyRemainderOffset;j<t.valueOffsetWord;j++){bytes[j]=1;Check(!SchedulerSourceGraph.Build(bytes).tracks[t.index].alignedKeyTailCandidate);bytes[j]=0;}
    tracks++;keys+=t.keys.Length;
   }
   samples++;
  }
  Check(samples>0&&tracks>0);Console.WriteLine($"PASS {samples} distinct SDLs; {tracks} aligned tracks; {keys} original keys");return 0;
 }
 internal static int Run(){AlignedSynthetic();foreach(var padding in new[]{0,4})foreach(var bad in new[]{false,true}){var b=Fixture(padding,bad);var d=new Scheduler(b);var tree=SchedulerSourceTree.Build(b,d,out _);var keys=tree.Nodes.Where(n=>n.kind=="scheduler key word").ToArray();var values=tree.Nodes.Where(n=>n.kind=="scheduler value candidate").ToArray();Check(!d.Tracks[0].Decoded);Check(keys.Length==(padding==0?2:0)&&values.Length==keys.Length);if(padding==0){Check(keys[0].integer==7&&keys[1].integer==19);Check(values[0].floats[0]==1);Check(bad?values[1].floats==null:values[1].floats[0]==2);}}foreach(bool bad in new[]{false,true}){var b=new byte[126];void W(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}W(0,0x004c4453);W(4,0x00010016);W(20,124);W(24,0x00010010);W(48,56);W(52,60);W(60,bad?0x7fc00000u:0x3f800000u);b[124]=65;var tree=SchedulerSourceTree.Build(b,new Scheduler(b),out _);var payload=tree.Nodes.Single(n=>n.name==(bad?"Nonfinite curve payload":"16 float components"));Check(payload.offset==60&&payload.length==64);Check(bad?payload.floats==null:payload.floats.Length==16&&payload.floats[0]==1);Check(!tree.Nodes.Any(n=>n.kind=="scheduler value candidate"));}Console.WriteLine("PASS 6 synthetic SDL timeline cases");return 0;}
}
