using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class WorldSourceGraphChecks {
 static void Check(bool value,string name){if(!value)throw new InvalidDataException(name);}
 static void W(byte[] bytes,int at,uint value){for(int i=0;i<4;i++)bytes[at+i]=(byte)(value>>(8*i));}
 static void Gpl(){
  var b=new byte[2221];W(b,0,0x006c7067);W(b,4,70);W(b,8,512);
  W(b,24,0x80000000);W(b,2060,1);W(b,2064,2);
  W(b,2100,3u|(42u<<9)|(1u<<27)|(1u<<30));W(b,2104,2);
  W(b,2108,322);W(b,2112,11);W(b,2116,0xffffffff);W(b,2120,4);
  W(b,2124,322);W(b,2128,12);b[2146]=0xcd;b[2147]=0xcd;
  var t=OtherResources.Build(b);var g=GplSourceGraph.Build(t);
  Check(g.simpleFramed&&g.sourceEnd==b.Length&&g.groups.Length==1&&g.slotWords[3]==int.MinValue,"GPL typed table");
  var row=g.groups.Single();Check(row.slot==3&&row.priorityCandidate==42&&row.disableSplitCandidate&&row.unknownHighBits==1&&row.children.Length==2,"GPL raw/flag view");
  Check(row.children[0].stageWord==322&&row.children[0].splitXWord==-1&&row.children[1].groupWord==12&&row.suffixLength==81,"GPL child records and suffix");
  W(b,2068,1);g=GplSourceGraph.Build(OtherResources.Build(b));Check(!g.simpleFramed&&g.groups.Length==0&&g.counterWords[1]==1&&g.firstGroupPrefixCandidate?.children.Length==2&&g.sourceEnd==2140,"GPL extended bounded prefix only");
  Check(g.firstGroupPrefixCandidate.children[1].groupWord==12&&g.firstGroupPrefixCandidate.suffixLength==0,"Extended child words without suffix inference");
  W(b,2104,uint.MaxValue);g=GplSourceGraph.Build(OtherResources.Build(b));
  Check(g.firstGroupPrefixCandidate==null&&g.sourceEnd==2100,"Extended invalid count remains opaque");
  var empty=new byte[2064];W(empty,0,0x006c7067);W(empty,4,70);W(empty,8,512);
  g=GplSourceGraph.Build(OtherResources.Build(empty));Check(g.simpleFramed&&g.groups.Length==0&&g.sourceEnd==2064,"Exact zero-group GPL");
  var ex=new byte[2576];Array.Copy(b,ex,2140);
  W(ex,2104,2);W(ex,2068,1);W(ex,2072,3);W(ex,2076,3);
  int p=2140;ex[p+6]=ex[p+7]=0xcd;p+=45;
  int Shape(){int start=p;W(ex,p+15,1);W(ex,p+19,0x3f800000);W(ex,p+24,0x42c80000);W(ex,p+28,0x41200000);W(ex,p+32,0x7fc00000);ex[p+112]=1;p+=117;return start;}
  W(ex,p,1);p+=4;int first=Shape();p+=20;
  W(ex,p,1);p+=4;W(ex,p,1);p+=4;Shape();
  W(ex,p,1);p+=4;W(ex,p,1);p+=4;Shape();
  Check(p==ex.Length,"Extended synthetic fixture length");
  var xt=OtherResources.Build(ex);g=GplSourceGraph.Build(xt);
  Check(g.completeFramed&&!g.simpleFramed&&g.sourceEnd==ex.Length&&g.groups.Length==1&&g.firstGroupPrefixCandidate==null,"Extended groups complete");
  row=g.groups.Single();Check(row.children.Length==2&&row.suffixLength==436&&row.activationShapes.Length==1&&row.lifeAreas.Length==1&&row.lifeAreas[0].shapes.Length==1&&row.killShapes.Length==1&&row.killTypeWord==1,"Nested shape lists and dynamic suffix");
  var shape=row.activationShapes[0];Check(shape.offset==first&&shape.payloadOffset==first+19&&shape.length==117&&shape.tag==1&&shape.heightWord==0x42c80000&&shape.bottomWord==0x41200000&&shape.vertexWords.Length==16&&shape.vertexWords[0]==0x7fc00000&&shape.crossPointWords.Length==4&&shape.convexFlag==1,"Original unaligned geometry words retained");
  var opt=new JsonSerializerOptions{IncludeFields=true};var saved=JsonSerializer.Deserialize<GplSourceGraph>(JsonSerializer.Serialize(g,opt),opt);
  Check(saved.completeFramed&&saved.groups[0].lifeAreas[0].shapes.Length==1&&saved.groups[0].activationShapes[0].vertexWords[0]==0x7fc00000,"Extended GPL round trip");
  for(int cut=2100;cut<ex.Length;cut++){
   var partial=GplSourceGraph.Build(OtherResources.Build(ex.Take(cut).ToArray()));
   Check(!partial.completeFramed&&partial.groups.Length==0,"Truncated GPL group must not be published");
  }
  foreach(int off in new[]{2064,2068,2072,2076,2080,first+15}){
   var bad=(byte[])ex.Clone();W(bad,off,99);
   var partial=GplSourceGraph.Build(OtherResources.Build(bad));
   Check(!partial.completeFramed&&partial.groups.Length==0,"Corrupt count or shape tag must not be published");
  }

 }
 static void Nav(){
  using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
  w.Write(0x0056414eu);w.Write(33u);w.Write(0u);w.Write(0u);
  w.Write(1u);w.Write((byte)65);w.Write((byte)0);
  w.Write(4u);w.Write(2u);w.Write(0xdeadbeefu);w.Write((byte)1);
  for(int i=0;i<4;i++){w.Write((float)i);w.Write(0f);w.Write(1f);w.Write(new byte[]{1,2,3});}
  for(int i=0;i<2;i++){
   w.Write((uint)i);w.Write(1u);w.Write(0x12345678u);w.Write((byte)7);for(int j=0;j<4;j++)w.Write(0x7fc01234u);
   w.Write((byte)1);w.Write(0xdeadbeefu);w.Write(3u);w.Write(i==0?0u:1u);w.Write(i==0?1u:0u);w.Write(i==0?2u:3u);
   w.Write(i==0?1u:0u);if(i==0){w.Write(1u);w.Write(9u);w.Write(0u);w.Write(1f);w.Write(0x11223344u);w.Write(0x55667788u);}
  }
  int end=(int)stream.Length;w.Write(new byte[]{9,8,7});w.Flush();var b=stream.ToArray();
  var t=NavigationTree.Build(b);var g=NavigationSourceGraph.Build(t);Check(g.geometryFramed&&g.sourceEnd==end&&g.vertexCount==4&&g.vertexStride==15&&g.Vertex(b,0)[14]==3,"NAV vertex window and tail");
  var triangle=g.triangles[0];var link=triangle.links.Single();
  Check(triangle.attributeWords.Single()==0x12345678&&triangle.areaWords.Single()==unchecked((int)0xdeadbeef)&&triangle.flagFloatWords[0]==0x7fc01234,"NAV original words");
  Check(link.targetNode==g.triangles[1].node&&link.sharedEdgeCandidate&&link.word4==0x11223344&&link.word5==0x55667788,"NAV link target and payload");
 }
 static void Zones(){
  for(int mode=0;mode<=2;mode++){
   int start=25,desc=20+8+8+(mode==1?8:0)+(mode==2?8:0),schema=start+desc;
   var b=new byte[schema+24];W(b,0,0x006e6f7a);W(b,4,2016020100);W(b,8,(uint)mode);W(b,12,1);b[16]=65;
   W(b,17,0x12345678);W(b,21,0xabcdef01);W(b,start,2);W(b,start+4,4);W(b,start+8,99);W(b,start+12,1);
   int p=start+16;W(b,p,2);W(b,p+4,3);p+=8;
   if(mode==1){W(b,p,4);W(b,p+4,5);p+=8;}
   W(b,p,6);W(b,p+4,7);W(b,p+8,8);p+=12;
   if(mode==2){W(b,p,9);W(b,p+4,10);p+=8;}
   Check(p==schema,"Synthetic ZON boundary");
   var g=ZoneHeaderSourceGraph.Build(b,schema);
   Check(g.exactDescriptionCandidate&&g.descriptionEnd==schema&&g.shapeTags.SequenceEqual(new[]{4,99})&&g.groups.Length==1,"ZON description and unknown tag retention");
   Check(g.groups[0].gridCountsAvailable==(mode==1)&&g.globalGridCountsAvailable==(mode==2)&&g.contentsCountWord==6,"ZON mode-specific counts");
   Check(!ZoneHeaderSourceGraph.Build(b,schema-1).exactDescriptionCandidate,"ZON candidate must end at schema");
  }
 }
 static void Windows(){
  var b=Enumerable.Range(0,16).Select(x=>(byte)x).ToArray();
  Check(SourceRecordWindowRules.TryLength(16,4,3,4,out int length)&&length==12,"Exact shared row range");
  Check(SourceRecordWindowRules.TryLength(16,16,0,4,out length)&&length==0,"Empty table at EOF");
  Check(!SourceRecordWindowRules.TryLength(16,4,long.MaxValue,4,out _)&&!SourceRecordWindowRules.TryLength(16,-1,1,4,out _)&&!SourceRecordWindowRules.TryLength(16,4,1,0,out _),"Overflow, negative start, zero stride");
  Check(SourceRecordWindowRules.Field(b,4,3,4,1,1,2).SequenceEqual(new byte[]{9,10}),"Original field slice");
  bool Reject(Action a){try{a();return false;}catch(Exception ex) when(ex is InvalidDataException||ex is ArgumentOutOfRangeException){return true;}}
  Check(Reject(()=>SourceRecordWindowRules.Field(b,4,3,4,0,3,2))&&Reject(()=>SourceRecordWindowRules.Row(b,4,4,4,0))&&Reject(()=>SourceRecordWindowRules.Row(b,4,3,4,3)),"Cross-row, truncated section and invalid row rejected");
 }
 static void Tables(){
  foreach(var f in new (string profile,uint id,uint magic,uint version,int stride,bool half)[]{
   ("fmd",0x34ff7212,0x00646d66,18,41,false),("msd",0x71b58247,0x0064736d,0,25,false),("msl",0x531bbe21,0x006c736d,0,4,false),
   ("sts",0x2e244717,0,0,9,false),("wal",0x334f284d,0,352,29,false),("lcd",0x68bfa317,0x0064636c,16,33,false),
   ("nmp",0x52b0ad9a,0,0,12,false),("nci",0x1d572fed,0,2,8,false),("ncs",0x4758ba86,0,5,22,false),
   ("nsp",0x1855d631,0,1,9,false),("sta",0x55b04125,0,0,4,false),("omp",0x51980bff,0x004c4254,56,351,true),
   ("occ",0x6a5cdd23,0x0043434f,3411,65,true),("ali",0x5957ff9c,0x004c4254,1,44,true),("eli",0x1da085fe,0,3,32,false)}){
   int header=f.magic==0?8:12;var b=new byte[header+2*f.stride];
   if(f.magic!=0)W(b,0,f.magic);
   W(b,f.magic==0?0:4,f.version|(f.half?0xabcd0000u:0));W(b,header-4,2);
   for(int j=header;j<b.Length;j++)b[j]=(byte)j;
   var g=WorldTableSourceGraph.Build(b,f.profile);
   Check(g.exactCandidateFraming&&g.sections.Single().count==2&&g.layouts.Single().stride==f.stride,"Candidate profile "+f.profile);
   Check(Arc.Extension(b,f.id)==".mt"+f.profile&&WorldTableSourceGraph.Extension(b,0)==null,"Exact ARC type dispatch");
   var l=g.layouts[0];int p=0;for(int j=0;j<l.fields.Length;j++){
    var field=l.fields[j];Check(field.offset==p&&g.FieldBytes(b,0,1,j).SequenceEqual(b.Skip(header+f.stride+p).Take(field.width)),"Original candidate field bytes");p+=field.width;
   }Check(p==f.stride,"Field coverage");
   Check(!WorldTableSourceGraph.Build(b.Take(b.Length-1).ToArray(),f.profile).exactCandidateFraming,"Candidate truncation");
   Check(g.Tree(b).Nodes.Count(n=>n.kind=="world candidate table")==1,"Candidate source only tree");
  }
  foreach(var f in new (string profile,uint id,uint revision,int stride)[]{
   ("ach",0x7f92d75bu,3u,4),
   ("acv",0x37336731u,2u,14),
   ("alp",0x4e5da7ffu,5u,804),
   ("amr",0x6fce0d46u,4u,9),
   ("blow_save",0x5e9971c1u,2u,8),
   ("cda",0x7bea8828u,1u,8),
   ("cdarate",0x5ac4b200u,1u,8),
   ("cdl",0x3b5b24bbu,17u,26),
   ("cdl_pawn",0x0e17edebu,2u,12),
   ("damage_save",0x7a201f35u,2u,16),
   ("damage_spadj",0x353bb82bu,2u,4),
   ("dja",0x18aaf296u,9u,64),
   ("dja_pawn",0x6ea2e537u,2u,16),
   ("ero_addtime",0x2a4169e6u,1u,8),
   ("sbv",0x2979ff46u,2u,24),
   ("crs",0x4083fa81u,65u,324),
   ("fng",0x7f65a700u,1u,13),
   ("fni",0x027bc061u,1u,12),
   ("fnl",0x032417b3u,1u,14),
   ("csl",0x65b7b85bu,1u,16),
   ("slm",0x231009fdu,2u,12),
   ("ir_adj",0x575e584au,1u,8),
   ("ir_adj_pl",0x2af779f8u,1u,8),
   ("osp",0x7f9fe4e7u,23u,30),
   ("wpn_ofs",0x30e3be3au,3u,132),
   ("equip_preset",0x7106d076u,7u,4),
   ("fedt_jntpreset",0x06b6711au,256u,40),
   ("tco",0x5fc0f1e5u,272u,20),
   ("hmpre",0x11e53b6bu,7u,19),
   ("hmeq",0x1f533df3u,3u,44),
   ("hmeparam",0x49da82cau,10u,92),
   ("osp",0x7f9fe4e7u,37u,30)}){
   var b=new byte[8+2*f.stride];W(b,0,f.revision);W(b,4,2);
   for(int j=8;j<b.Length;j++)b[j]=unchecked((byte)j);
   var candidateGraph=WorldTableSourceGraph.Build(b,f.profile);
   Check(candidateGraph.exactCandidateFraming&&candidateGraph.sections.Single().count==2&&candidateGraph.layouts.Single().stride==f.stride,"Fixed candidate "+f.profile);
   Check(Arc.Extension(b,f.id)==".mt"+f.profile&&WorldTableSourceGraph.Extension(b,0)==null,"Exact new ARC dispatch");
   var l=candidateGraph.layouts[0];int offset=0;
   for(int j=0;j<l.fields.Length;j++){
    var field=l.fields[j];Check(field.offset==offset&&field.width>0&&candidateGraph.FieldBytes(b,0,1,j).SequenceEqual(b.Skip(8+f.stride+offset).Take(field.width)),"Original candidate bytes");offset+=field.width;
   }
   Check(offset==f.stride,"Complete candidate row coverage");
   if(f.profile=="osp"&&f.revision==37)Check(l.fields.Single().kind=="opaque","Retail OSP fields not promoted");
   foreach(var invalid in new[]{b.Take(b.Length-1).ToArray(),b.Concat(new byte[1]).ToArray()}){
    Check(!WorldTableSourceGraph.Build(invalid,f.profile).exactCandidateFraming&&WorldTableSourceGraph.Extension(invalid,f.id)==null,"New profile exact EOF");
   }
   W(b,4,uint.MaxValue);Check(WorldTableSourceGraph.Extension(b,f.id)==null&&!WorldTableSourceGraph.Build(b,f.profile).exactCandidateFraming,"Count overflow guard");
   W(b,4,2);W(b,0,f.revision|0x10000u);Check(WorldTableSourceGraph.Extension(b,f.id)==null&&!WorldTableSourceGraph.Build(b,f.profile).exactCandidateFraming,"Full revision word");
  }
  var wal=new byte[74];W(wal,0,353);W(wal,4,2);wal[41]=0xa5;
  var retailWal=WorldTableSourceGraph.Build(wal,"wal");
  Check(retailWal.exactCandidateFraming&&retailWal.versionCandidate==353&&retailWal.layouts[0].stride==33&&retailWal.layouts[0].fields.Single().kind=="opaque","WAL v353 row framing without semantic promotion");
  Check(retailWal.FieldBytes(wal,0,1,0)[0]==0xa5&&Arc.Extension(wal,0x334f284d)==".mtwal","WAL original row and exact ARC dispatch");
  Check(!WorldTableSourceGraph.Build(wal.Take(66).ToArray(),"wal").exactCandidateFraming,"WAL v353 must not reuse v352 row width");
  // COL: one index, two nodes (one geometry and zero geometry), one opaque attack row.
  using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
  void Root(uint n){w.Write(110u);w.Write(n);}
  w.Write(0x004c4f43u);w.Write((ushort)110);w.Write((ushort)0xabcd);
  Root(1);w.Write(new byte[7]);Root(2);Root(1);w.Write(new byte[73+16]);Root(0);w.Write(new byte[16]);Root(1);w.Write(new byte[275]);w.Flush();
  var c=stream.ToArray();var graph=WorldTableSourceGraph.Build(c,"col");
  Check(graph.exactCandidateFraming&&graph.sections.Length==7&&graph.sections[2].ownerIndex==0&&graph.sections[4].count==0&&graph.sections[6].count==1,"Nested COL candidate");
  Check(graph.layouts[1].fields.Last().offset==72&&graph.layouts[3].fields.Single().kind=="opaque","COL source row and opaque attack boundary");
  for(int i=0;i<c.Length;i++)Check(!WorldTableSourceGraph.Build(c.Take(i).ToArray(),"col").exactCandidateFraming,"COL proper truncation");
  var opts=new JsonSerializerOptions{IncludeFields=true};var restored=JsonSerializer.Deserialize<WorldTableSourceGraph>(JsonSerializer.Serialize(graph,opts),opts);
  Check(restored.sections[2].offset==graph.sections[2].offset&&restored.layouts[1].fields.Length==graph.layouts[1].fields.Length,"Candidate graph round trip");
 }
 internal static int Run(){Windows();Gpl();Nav();Zones();Tables();Console.WriteLine("PASS world source graphs: GPL, NAV, ZON descriptions and fixed/nested table candidates");return 0;}
 internal static int RunRetail(string root,string manifest){
  int samples=0,matched=0;
  foreach(string line in File.ReadLines(manifest)){
   using var doc=JsonDocument.Parse(line);var r=doc.RootElement;if(r.TryGetProperty("summary",out _))continue;
   string path=Path.GetFullPath(Path.Combine(root,r.GetProperty("file").GetString()));string rel=Path.GetRelativePath(Path.GetFullPath(root),path);
   Check(!Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(".."+Path.DirectorySeparatorChar),"Sample outside root");
   var b=File.ReadAllBytes(path);
   Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b)).ToLowerInvariant()==r.GetProperty("sha256").GetString(),"Original sample digest");
   var g=WorldTableSourceGraph.Build(b,r.GetProperty("profile").GetString());
   Check(g.exactCandidateFraming==r.GetProperty("exact_candidate").GetBoolean(),"Candidate status parity: "+rel);
   var sections=r.GetProperty("sections");Check(sections.GetArrayLength()==g.sections.Length,"Section count parity");
   for(int i=0;i<g.sections.Length;i++){
    var s=g.sections[i];int stride=s.layoutIndex<0?0:g.layouts[s.layoutIndex].stride;int[] a={s.layoutIndex,s.ownerIndex,s.headerOffset,s.headerLength,s.offset,s.count,stride};
    Check(a.SequenceEqual(sections[i].EnumerateArray().Select(x=>x.GetInt32())),"Section range parity: "+rel);
   }
   samples++;if(g.exactCandidateFraming)matched++;
  }
  Check(samples>0,"No sample evidence");Console.WriteLine($"PASS candidate comparison parity: {matched}/{samples} exact profiles (not semantic validation)");return 0;
 }
}
