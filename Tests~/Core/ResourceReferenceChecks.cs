using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using System.Globalization;
using UnityMT;
static class ResourceReferenceChecks {
 static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 static void W(byte[] b,int p,uint v){for(int j=0;j<4;j++)b[p+j]=(byte)(v>>(8*j));}
 static void Text(byte[] b,int p,string s){Encoding.ASCII.GetBytes(s).CopyTo(b,p);}
 static void Materials(){
  // One external row, one generated union and an invalid material command window.
  const int tex=28,mat=180;var b=new byte[240];
  W(b,0,0x004c524d);W(b,4,34);W(b,8,1);W(b,12,2);W(b,20,tex);W(b,24,mat);
  W(b,tex,0x241f5deb);Text(b,tex+12,"tex/retained");Text(b,tex+76+12,"not/a/resource");
  W(b,mat+24,1);W(b,mat+52,uint.MaxValue);
  var r=ResourceReferences.ReadDetailed("test.mrl",b);var e=r.Edges.Single();
  Check(e.Path=="tex/retained"&&e.TypeId==0x241f5debu&&!e.Candidate&&e.Offset==tex+12&&e.Length==64,"Independent material texture table");
  W(b,20,uint.MaxValue);r=ResourceReferences.ReadDetailed("test.mrl",b);
  Check(r.Edges.Count==0&&r.Issues.Count>0,"Unframed material table not traversed");
 }
 static void SchedulerKeys(){
  // Two resource keys plus a second descriptor with an invalid name offset.
  // A strict reader rejects the descriptor, but the first track is framed.
  const int strings=104;var b=new byte[144];
  W(b,0,0x004c4453);W(b,4,0x00020016);W(b,20,strings);
  W(b,24,0x0002000d);W(b,48,88);W(b,52,96);
  W(b,56,2);W(b,64,uint.MaxValue);W(b,88,1);W(b,92,2);W(b,96,4);W(b,100,20);
  Text(b,strings,"a");W(b,108,0x58a15856);Text(b,112,"mod/a");
  W(b,124,0x418ee289);Text(b,128,"weather/b");
  var r=ResourceReferences.ReadDetailed("test.sdl",b);
  Check(r.Issues.Any(s=>s.StartsWith("SDL strict reader"))&&r.Edges.Count==2,"Multi-key paths survive strict rejection");
  var a=r.Edges[0];var c=r.Edges[1];
  Check(a.Path=="mod/a"&&a.TypeId==0x58a15856u&&a.Candidate&&a.Offset==96&&a.Extensions.Single()==".mtmod","Retained known resource key");
  Check(c.Path=="weather/b"&&c.TypeId==0x418ee289u&&c.Candidate&&c.Offset==100&&c.Extensions.Length==0,"Unmapped raw type retained");
  Check(ResourceReferences.Matches(c,"weather/b.res_418ee289.mtres",0x418ee289u),"Exact opaque ARC type");
  Check(!ResourceReferences.Matches(c,"weather/b.tex",0x241f5debu)&&!ResourceReferences.Matches(c,"weather/b.tex",null),"No arbitrary same-stem match for raw type");
  Check(ResourceReferences.Matches(a,"mod/a.mtmod",null)&&!ResourceReferences.Matches(a,"mod/a.mtmod",0x241f5debu),"Extension fallback, not override of actual ARC type");
  W(b,52,uint.MaxValue);r=ResourceReferences.ReadDetailed("test.sdl",b);
  Check(r.Edges.Count==0&&r.Issues.Any(s=>s.Contains("unresolved value span")),"Invalid resource span not followed");
 }
 static void StageAndEffect(){
  var sti=new byte[8+Encoding.ASCII.GetByteCount("scr\\sdl\\root\0unknown\0effect\\efl\\tail\0")];
  W(sti,0,0x00697473);W(sti,4,0x109);Text(sti,8,"scr\\sdl\\root\0unknown\0effect\\efl\\tail\0");
  var r=ResourceReferences.ReadDetailed("test.sti",sti);
  Check(r.Issues.Count>0&&r.Edges.Any(e=>e.Path=="scr/sdl/root"&&!e.Candidate&&e.Offset==8&&e.Extensions.Single()==".sdl"),"Framed STI prefix survives rejection");
  Check(r.Edges.Any(e=>e.Path=="effect/efl/tail"&&e.Candidate),"Later token stays a candidate");
  Check(ResourceReferences.GroupForCollection(r.Edges).Count(e=>e.Path=="scr/sdl/root")==1,"STI prefix token is duplicate evidence only");
  var tail=Encoding.ASCII.GetBytes("scr\\sdl\\root\0unknown\0rStartPos\0scr\\st0322\\etc\\st0322\0");
  sti=new byte[8+tail.Length];W(sti,0,0x00697473);W(sti,4,0x109);tail.CopyTo(sti,8);
  r=ResourceReferences.ReadDetailed("test.sti",sti);
  var pos=r.Edges.Single(e=>e.Path=="scr/st0322/etc/st0322");
  Check(pos.Candidate&&pos.TypeId==0x671f21dau&&pos.Extensions.Single()==".xfs"&&pos.TokenScan,"Adjacent original class narrows same-stem STI/XFS candidate");
  Check(ResourceReferences.Matches(pos,"scr/st0322/etc/st0322.xfs",0x671f21dau)&&!ResourceReferences.Matches(pos,"scr/st0322/etc/st0322.sti",0x2e11e10eu),"Exact start position type, not same stem STI");
  var e2d=new byte[480];W(e2d,0,0x00443245);W(e2d,4,0x20120306);W(e2d,8,448);
  Text(e2d,96,"render/target");Text(e2d,288,"tex/background");e2d[352]=255;
  r=ResourceReferences.ReadDetailed("test.mte2d",e2d);
  Check(r.Edges.Count==2&&r.Edges.All(e=>e.Candidate),"Only valid E2D candidate strings");
  Check(r.Edges.Any(e=>e.Path=="tex/background"&&e.Class=="rTexture"&&e.Offset==288&&e.Extensions.Single()==".tex"),"E2D original path span");
  Check(r.Edges.Any(e=>e.Path=="render/target"&&e.Class=="rRenderTargetTexture"),"Render-target class candidate");
  W(e2d,12,1);Check(ResourceReferences.ReadDetailed("test.mte2d",e2d).Edges.Count==0,"Incomplete candidate table not followed");
 }
 static void StageLocation(){
  const string stem="scr/st0100/etc/st0100";
  var tail=Encoding.ASCII.GetBytes("scr\\sdl\\root\0unknown\0rStartPos\0scr\\st0100\\etc\\st0100\0rLocationData\0scr\\st0100\\etc\\st0100\0UnknownClass\0scr\\st0100\\etc\\st0100\0");
  var sti=new byte[8+tail.Length];W(sti,0,0x00697473);W(sti,4,0x109);tail.CopyTo(sti,8);
  var edges=ResourceReferences.GroupForCollection(ResourceReferences.ReadDetailed("test.sti",sti).Edges).Where(e=>e.Path==stem).ToArray();
  Check(edges.Length==3,"Distinct same-stem class constraints and unknown occurrence retained");
  var pos=edges.Single(e=>e.TypeId==0x671f21dau);
  var location=edges.Single(e=>e.TypeId==0x68bfa317u);
  Check(location.Class=="rLocationData"&&location.Candidate&&location.TokenScan&&location.Extensions.Single()==".mtlcd"&&location.Offset>pos.Offset&&location.Length==22,"LocationData class and exact path span");
  Check(ResourceReferences.Matches(location,stem+".mtlcd",0x68bfa317u)&&!ResourceReferences.Matches(location,stem+".xfs",0x671f21dau)&&!ResourceReferences.Matches(location,stem+".mtlcd",0x2e11e10eu),"Original type wins over same stem or extension");
  Check(edges.Any(e=>!e.TypeId.HasValue&&e.Offset>location.Offset),"Unrecognised class remains unresolved");
 }
 internal static int StageLocationRetail(string archivePath,string manifest){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));var fixture=doc.RootElement;
  string Digest(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
  byte[] raw=File.ReadAllBytes(archivePath);Check(Digest(raw)==fixture.GetProperty("archiveSha256").GetString(),"Stage archive digest");
  var arc=new Arc(raw);string stem=fixture.GetProperty("stem").GetString();
  var src=arc.Entries[fixture.GetProperty("stiOrdinal").GetInt32()];
  Check(src.Type==0x2e11e10eu&&src.Path==stem,"Original STI entry identity");
  byte[] sti=arc.Read(src);Check(Digest(sti)==fixture.GetProperty("stiSha256").GetString(),"Original STI digest");
  var edges=ResourceReferences.GroupForCollection(ResourceReferences.ReadDetailed(stem+".sti",sti).Edges).Where(e=>e.Path==stem).ToArray();
  var graph=StageDefinitionSourceGraph.Build(sti);
  var expected=fixture.GetProperty("references");
  Check(edges.Length==expected.GetArrayLength(),"Same-stem references retain their separate exact types");
  foreach(var e in expected.EnumerateArray()){
   uint type=uint.Parse(e.GetProperty("typeId").GetString(),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
   var actual=edges.Single(x=>x.TypeId==type);
   Check(actual.Class==e.GetProperty("className").GetString()&&actual.Offset==e.GetProperty("pathOffset").GetInt32()&&actual.Length==e.GetProperty("pathLength").GetInt32(),"Original class/path source range");
   var field=graph.pathCandidates.Single(x=>x.offset==actual.Offset);
   Check(field.resourceClass==actual.Class&&field.length==actual.Length&&unchecked((uint)field.resourceTypeWordCandidate)==type,"Persistent original class/path identity");
   Check(field.classLength==actual.Class.Length+1&&field.classOffset+field.classLength==field.offset&&Encoding.ASCII.GetString(sti,field.classOffset,field.classLength-1)==actual.Class&&sti[field.offset-1]==0,"Persistent original class byte range");
   var matches=arc.Entries.Where(x=>x.Path==stem&&x.Type==type).ToArray();
   Check(matches.Length==1&&ReferenceEquals(matches[0],arc.Entries[e.GetProperty("targetOrdinal").GetInt32()]),"Exact ARC identity and original ordinal");
   var payload=arc.Read(matches[0]);
   Check(payload.Length==e.GetProperty("targetBytes").GetInt32()&&Digest(payload)==e.GetProperty("targetSha256").GetString(),"Original target digest");
   Check(ResourceReferences.Matches(actual,stem+Arc.Extension(payload,type),type),"Typed target collection eligibility");
  }
  Console.WriteLine("PASS original Mysree STI location and start-position references");return 0;
 }
 static void PlacementLinks(){
  var lot=new byte[208];Text(lot,0,"lot\0");W(lot,4,138);W(lot,96,2);W(lot,104,40);
  lot[135]=3;Text(lot,147,"om123456\0");W(lot,156,123456);W(lot,196,uint.MaxValue);W(lot,200,1);W(lot,204,99);
  var r=ResourceReferences.ReadDetailed("scr/st0322/etc/st0322_00m00n_s01.lot",lot);
  Check(r.Edges.Count==1&&r.Edges[0].Path=="obj/om/ompp/omp123456"&&r.Edges[0].TypeId==0x52650ba4u&&r.Edges[0].Offset==147&&r.Issues.Count==1,"Partial LOT retains typed object dependency");
  W(lot,156,123457);Check(ResourceReferences.ReadDetailed("test.lot",lot).Edges.Count==0,"Invalid object identity not traversed");
  var gpl=new byte[2221];Text(gpl,0,"gpl\0");W(gpl,4,70);W(gpl,8,512);
  W(gpl,24,0x80000000);W(gpl,2060,1);W(gpl,2064,2);W(gpl,2100,3);W(gpl,2104,2);
  W(gpl,2108,322);W(gpl,2112,11);
  W(gpl,2124,322);W(gpl,2128,12);W(gpl,2132,1);gpl[2146]=gpl[2147]=0xcd;
  r=ResourceReferences.ReadDetailed("scr/st0322/etc/st0322_p.gpl",gpl);
  Check(r.Edges.Count==2&&r.Edges[0].Path=="scr/st0322/etc/st0322_00m00n_p11"&&r.Edges[0].TypeId==0x15302ef4u&&r.Edges[0].Offset==2108&&!r.Edges[0].LookupOnly&&r.Issues.Count==0,"Corroborated zero split and region-scoped lookup");
  Check(r.Edges[1].LookupOnly&&r.Edges[1].Path=="scr/st0322/etc/st0322_00m01n_p12"&&r.Edges[1].AlternativePath==null&&r.Edges[1].GplChild&&r.Edges[1].GplStage==322&&r.Edges[1].SplitX==1&&r.Edges[1].SplitZ==0,"PC-verified Z-before-X orientation and scoped coordinates retained without unscoped collection");
  W(gpl,2068,1);r=ResourceReferences.ReadDetailed("scr/st0322/etc/st0322_p.gpl",gpl);
  Check(r.Edges.Count==2&&r.Edges.All(e=>e.LookupOnly&&!e.GplChild)&&r.Edges[1].AlternativePath=="scr/st0322/etc/st0322_01m00n_p12"&&r.Issues.Count>0,"Unframed prefix candidates retain both orientations and are never followed");
 }
 static void VegetationLinks(){
  var plt=new byte[68];Text(plt,0,"plt\0");W(plt,4,2);W(plt,8,2);
  W(plt,16,123456);W(plt,20,1);W(plt,60,123457);W(plt,64,1);
  var r=ResourceReferences.ReadDetailed("test.plt",plt);
  Check(r.Edges.Count==1&&r.Edges[0].Path=="obj/om/ompp/omp123456"&&r.Edges[0].TypeId==0x52650ba4u&&r.Edges[0].Offset==16&&r.Edges[0].Length==4&&r.Issues.Count==1,"Partial PLT source dependency");
  W(plt,16,0);Check(ResourceReferences.ReadDetailed("test.plt",plt).Edges.Count==0,"Invalid tree ID not traversed");
  byte[] grs=new byte[29+32];Text(grs,0,"GRS\0");W(grs,4,0x0fd0);W(grs,8,1);W(grs,17,8);
  Text(grs,29,"scr\\forest\\grass_BM\0");r=ResourceReferences.ReadDetailed("test.grs",grs);
  Check(r.Edges.Count==1&&r.Edges[0].Path=="scr/forest/grass_BM"&&r.Edges[0].TypeId==0x241f5debu&&r.Edges[0].Candidate&&r.Edges[0].Offset==29,"GRS texture source token");
  Check(ResourceReferences.ClassType("rRenderTargetTexture")==0x7808ea10u&&ResourceReferences.ClassType("rWeatherParamInfoTbl")==0x735d81fau&&ResourceReferences.ClassType("rUnknown")==null,"Typed class identities not guessed");
 }
 static void Grouping(){
  var weak=new ResourceReferences.Edge{Path="a",Candidate=true,Offset=4,Extensions=new[]{".tex"},TypeId=1};
  var strong=new ResourceReferences.Edge{Path="a",Candidate=false,Offset=12,Extensions=new[]{".tex"},TypeId=1};
  var other=new ResourceReferences.Edge{Path="a",Candidate=true,Offset=20,Extensions=new[]{".tex"},TypeId=2};
  var result=ResourceReferences.GroupForCollection(new[]{weak,strong,other}).ToArray();
  Check(result.Length==2&&result[0]==strong&&result[1]==other,"Collection grouping preserves strongest evidence and distinct type IDs");
  var caseDistinct=new ResourceReferences.Edge{Path="A",Candidate=true,Extensions=new[]{".tex"},TypeId=1};
  Check(ResourceReferences.GroupForCollection(new[]{strong,caseDistinct}).Count()==2,"Original path case preserved");
  strong.Length=64;
  var scan=new ResourceReferences.Edge{Path="a",Candidate=true,TokenScan=true,Offset=12,Length=2};
  var independent=new ResourceReferences.Edge{Path="a",Candidate=true,TokenScan=true,Offset=13,Length=2};
  Check(ResourceReferences.GroupForCollection(new[]{strong,scan,independent}).SequenceEqual(new[]{strong,independent}),"Only same-span duplicate scan suppressed");
  other.Offset=12;other.Length=64;
  Check(ResourceReferences.GroupForCollection(new[]{strong,other,scan}).Count()==3,"Conflicting typed interpretations do not suppress scan");
 }
 static void RegionSlots(){
  var r=new StageJoints.Region{Start=100,Model="",Collision=new string[6],Light="",Navigation="",
   Metadata="scr\\st0100\\etc\\st0100_ma005",Sound="sound\\etc\\st0100\\st0100_05",Effect="effect\\epv\\st\\st\\st0100\\p_ma005_00"};
  for(int i=0;i<6;i++)r.Collision[i]="";
  r.End=r.Start+9+r.Metadata.Length+1+r.Sound.Length+1+20+r.Effect.Length+1+85;
  var edges=ResourceReferences.SelectedRegion(r).ToArray();
  Check(edges.Length==3&&edges.All(e=>e.Candidate&&!e.TokenScan&&!e.LookupOnly&&e.Offset>=100),"Selected region only, candidate class evidence and exact spans");
  Check(edges[0].TypeId==0x3efa7724u&&edges[0].Extensions.Single()==".plt"&&edges[0].Offset==109,"Metadata source slot identity");
  Check(edges[1].TypeId==0x2243c1dcu&&edges[2].TypeId==0x12191ba1u&&edges[2].Offset==edges[1].Offset+edges[1].Length+20,"Sound/effect typed slots and gap");
  r.Metadata="scr\\st0100\\etc\\st0101_ma005";r.Sound="sound\\etc\\st0100\\wrong";r.Effect="effect\\epv\\unknown";
  Check(ResourceReferences.SelectedRegion(r).All(e=>!e.TypeId.HasValue&&!e.Candidate),"Uncorroborated paths retain original untyped resolution");
  Check(StageDefinitionSourceGraph.RegionSlotClass("Sound","scr/st0100/etc/st0100_ma005")==null,"Class candidate requires matching field role");
 }
 internal static int RegionSlotsRetail(string root,string manifest){
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));var f=doc.RootElement;
  using var source=ZipFile.OpenRead(Path.Combine(root,"ddon-research.zip"));
  using var targets=ZipFile.OpenRead(Path.Combine(root,"ddon-mysree-probe.zip"));
  Arc Read(ZipArchive zip,string member){using var ms=new MemoryStream();using(var stream=zip.GetEntry(member).Open())stream.CopyTo(ms);return new Arc(ms.ToArray());}
  string Digest(byte[] data)=>Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
  var arc=Read(source,f.GetProperty("sourceArchive").GetString());
  var entry=arc.Entries[f.GetProperty("sourceOrdinal").GetInt32()];var bytes=arc.Read(entry);
  Check(entry.Type==0x5d25e20au&&entry.Path==f.GetProperty("sourcePath").GetString()&&Digest(bytes)==f.GetProperty("sourceSha256").GetString(),"Original SJA identity");
  int index=f.GetProperty("region").GetInt32();var graph=StageDefinitionSourceGraph.Build(bytes);var joints=new StageJoints(bytes);
  Check(graph.complete&&graph.regions[index].complete,"Original SJA region framing");
  var edges=ResourceReferences.SelectedRegion(joints.Regions[index]).ToArray();
  foreach(var row in f.GetProperty("references").EnumerateArray()){
   var field=graph.regions[index].fields[row.GetProperty("slot").GetInt32()];
   string path=row.GetProperty("path").GetString();int offset=row.GetProperty("offset").GetInt32(),length=row.GetProperty("length").GetInt32();
   uint type=uint.Parse(row.GetProperty("type").GetString(),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
   Check(field.name==row.GetProperty("name").GetString()&&field.value.Replace('\\','/')==path&&field.offset==offset&&field.length==length&&field.slotTypeCandidate&&field.classOffset==-1&&unchecked((uint)field.resourceTypeWordCandidate)==type,"Persistent SJA class candidate and original span");
   var edge=edges.Single(e=>e.Offset==offset);
   Check(edge.Candidate&&edge.TypeId==type&&edge.Length==length&&edge.Path.Replace('\\','/')==path,"Collector shares original slot type and span");
   var targetArc=Read(targets,row.GetProperty("targetArchive").GetString());
   var target=targetArc.Entries[row.GetProperty("targetOrdinal").GetInt32()];var payload=targetArc.Read(target);
   Check(target.Path==path&&target.Type==type&&payload.Length==row.GetProperty("targetBytes").GetInt32()&&Digest(payload)==row.GetProperty("targetSha256").GetString(),"Exact original ARC target");
   string key=path+Arc.Extension(payload,type);
   Check(edge.Extensions.Single()==Path.GetExtension(key)&&ResourceReferences.Matches(edge,key,type)&&!ResourceReferences.Matches(edge,key,type^1),"Typed target rejects same-stem wrong class");
  }
  var options=new JsonSerializerOptions{IncludeFields=true};
  var restored=JsonSerializer.Deserialize<StageDefinitionSourceGraph>(JsonSerializer.Serialize(graph,options),options);
  Check(restored.regions[index].fields.Count(x=>x.slotTypeCandidate)==3,"SJA type candidates persist through serialization");
  Console.WriteLine("PASS original Mysree SJA region 05 typed metadata, sound and effect references");return 0;
 }
 internal static int Run(){RegionSlots();Materials();SchedulerKeys();StageAndEffect();StageLocation();PlacementLinks();VegetationLinks();Grouping();Console.WriteLine("PASS source resource reference collection and match constraints");return 0;}
}
