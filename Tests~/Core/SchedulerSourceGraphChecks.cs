using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class SchedulerSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void ExtendedSpans(){
  foreach(var spec in new (int kind,int width)[]{(7,8),(10,8),(12,4),(14,4),(15,4),(16,64)}){
   int strings=64+2*spec.width;
   var bytes=new byte[strings+4];void W(int p,uint v){for(int j=0;j<4;j++)bytes[p+j]=(byte)(v>>(j*8));}
   W(0,0x004c4453);W(4,0x00010016);W(8,0x12345678);W(12,0x81000064);W(16,0);W(20,(uint)strings);
   W(24,0x00020600u|(uint)spec.kind);W(28,0);W(48,56);W(52,64);
   W(56,0x03000007);W(60,0x05000013);bytes[strings+2]=65;
   if(spec.kind==14){W(64,2);W(68,0);}
   else W(64,0xffffffff);
   var graph=SchedulerSourceGraph.Build(bytes);var track=graph.tracks.Single();
   Check(graph.frameMaxCandidate==100&&graph.floorFrameCandidate&&graph.frameReservedBits==64&&graph.crcWord==0x12345678,"Header bitfield candidates");
   Check(track.extendedWidthCandidate&&track.propertyTypeCandidate==6&&track.bindingTrackCandidate==0&&track.keys.Length==2,"Extended track candidate framing");
   Check(track.keys[0].frameCandidate==7&&track.keys[0].modeCandidate==3&&track.keys[1].modeCandidate==5&&track.keys[0].valueLength==spec.width,"Key fields and value widths");
   if(spec.kind==14)Check(track.keys[0].stringValueCandidate=="A"&&track.keys[0].stringLengthCandidate==2,"String offset candidate");
   if(spec.kind==12)Check(track.keys[0].trackIndexCandidate==-1&&track.keys[1].referenceStatusCandidate=="null-track candidate","Class reference candidates");
   W(20,(uint)(strings-1));Check(SchedulerSourceGraph.Build(bytes).tracks[0].keys.Length==0,"Extended span mismatch rejected");
  }
 }
 static void LightingOwnership(){
  // Labels deliberately do not agree with class names. Unknown units and
  // cycles must not inherit a light's ownership through arbitrary chains.
  var tracks=new SchedulerSourceTrack[10];
  for(int i=0;i<tracks.Length;i++)tracks[i]=new SchedulerSourceTrack{index=i,name="arbitrary"};
  tracks[0].kind=2;tracks[0].hashWord=0x5982031d;
  tracks[1].kind=5;tracks[1].parentWord=0;
  tracks[2].kind=9;tracks[2].parentWord=1;
  tracks[3].kind=2;tracks[3].name="PointLight";tracks[3].hashWord=123;tracks[3].parentWord=0;
  tracks[4].kind=9;tracks[4].parentWord=3;
  tracks[5].kind=5;tracks[5].parentWord=6;
  tracks[6].kind=5;tracks[6].parentWord=5;
  tracks[7].kind=8;tracks[7].parentWord=6;
  tracks[8].kind=13;tracks[8].parentWord=0;
  tracks[9].kind=9;tracks[9].parentWord=99;
  var units=LightingSourceIndex.Build(tracks);
  Check(units.Length==1&&units[0].classNameCandidate=="uInfiniteLight"&&units[0].propertyTracks.SequenceEqual(new[]{1,2,8}),"Lighting ownership: class hash, nested binding, unknown unit, cycle and invalid parent");
 }
 static void LightingAlignedOwnership(){
  // Integration fixture: a recognised original unit owns a multi-key track
  // with a bounded alignment suffix. Rejected values must not erase ownership.
  var bytes=new byte[122];void W(int p,uint v){for(int i=0;i<4;i++)bytes[p+i]=(byte)(v>>(8*i));}
  W(0,0x004c4453);W(4,0x00020016);W(20,120);
  W(24,2);W(36,0x5982031d);
  W(56,0x00020006);W(60,0);W(80,96);W(84,112);
  W(96,0x03000000);W(100,0x03000007);W(112,3);W(116,7);bytes[120]=65;
  var g=SchedulerSourceGraph.Build(bytes);
  Check(g.framed&&g.lightingUnits.Single().propertyTracks.SequenceEqual(new[]{1}),"Aligned track ownership");
  var t=g.tracks[1];Check(t.alignedKeyTailCandidate&&t.keys.Length==2&&t.keyRemainderOffset==104&&t.keyRemainderLength==8&&t.keys[1].valueWords[0]==7,"Owned aligned values");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<SchedulerSourceGraph>(JsonSerializer.Serialize(g,opt),opt);
  Check(copy.lightingUnits.Single().propertyTracks.SequenceEqual(new[]{1})&&copy.tracks[1].alignedKeyTailCandidate&&copy.tracks[1].keys[1].valueWords[0]==7,"Integrated source graph round trip");
  bytes[107]=1;g=SchedulerSourceGraph.Build(bytes);
  Check(g.lightingUnits.Single().propertyTracks.SequenceEqual(new[]{1})&&!g.tracks[1].alignedKeyTailCandidate&&g.tracks[1].keys.Length==0,"Rejected aligned values retain owner");
 }
 static void StageLightingClasses(){
  var expected=new (uint id,string name,string role)[]{
   (0x39452261u,"uHemiSphereLightExt","hemisphere"),(0x3da32165u,"uColorFogExt","fog"),
   (0x6047e73cu,"uDayNightPointLight","point"),(0x1b77ffbdu,"uBlinkPointLight","point"),(0x06a42f65u,"uPointShadowExt","shadow")
  };
  var tracks=new SchedulerSourceTrack[expected.Length*2+1];
  for(int i=0;i<expected.Length;i++){
   int owner=2*i;tracks[owner]=new SchedulerSourceTrack{index=owner,kind=2,hashWord=unchecked((int)expected[i].id),name="arbitrary"};
   tracks[owner+1]=new SchedulerSourceTrack{index=owner+1,kind=9,parentWord=owner};
  }
  tracks[tracks.Length-1]=new SchedulerSourceTrack{index=tracks.Length-1,kind=2,hashWord=123,name="PointShadowExt"};
  var units=LightingSourceIndex.Build(tracks);Check(units.Length==expected.Length,"Primary stage lighting class count");
  for(int i=0;i<expected.Length;i++)Check(units[i].classNameCandidate==expected[i].name&&units[i].roleCandidate==expected[i].role&&units[i].propertyTracks.SequenceEqual(new[]{2*i+1}),"Stage class exact hash and ownership");
 }
 internal static int LightingRetail(string root,string manifest){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));int samples=0,units=0,properties=0;
  foreach(var entry in doc.RootElement.EnumerateArray()){
   string file=Path.GetFullPath(Path.Combine(root,entry.GetProperty("file").GetString()));
   string relative=Path.GetRelativePath(Path.GetFullPath(root),file);
   Check(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal),"Fixture outside root");
   byte[] data=File.ReadAllBytes(file);
   Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant()==entry.GetProperty("sha256").GetString(),"Fixture digest");
   var graph=SchedulerSourceGraph.Build(data);var expected=entry.GetProperty("units");
   Check(graph.framed&&graph.lightingUnits.Length==expected.GetArrayLength(),"Lighting unit count");
   for(int j=0;j<graph.lightingUnits.Length;j++){
    var a=graph.lightingUnits[j];var e=expected[j];
    Check(a.trackIndex==e.GetProperty("track").GetInt32()&&unchecked((uint)a.classWord)==e.GetProperty("classId").GetUInt32()&&a.classNameCandidate==e.GetProperty("className").GetString()&&a.roleCandidate==e.GetProperty("role").GetString(),"Lighting identity");
    Check(a.propertyTracks.SequenceEqual(e.GetProperty("properties").EnumerateArray().Select(x=>x.GetInt32())),"Lighting property ownership");
    units++;properties+=a.propertyTracks.Length;
   }
   samples++;
  }
  Check(samples>0,"No original lighting samples");Console.WriteLine($"PASS {samples} distinct lighting SDLs; {units} units; {properties} owned tracks");return 0;
 }
 internal static int Run(){
  LightingOwnership();LightingAlignedOwnership();StageLightingClasses();ExtendedSpans();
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
