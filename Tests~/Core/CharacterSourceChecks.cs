using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class CharacterSourceChecks {
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 static void W(byte[] b,int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
 static byte[] Words(params uint[] words){var b=new byte[4*words.Length];for(int i=0;i<words.Length;i++)W(b,4*i,words[i]);return b;}
 static byte[] Join(params byte[][] parts)=>parts.SelectMany(x=>x).ToArray();
 static void Tables(){
  foreach(var spec in new (string ext,uint id,uint revision,int stride)[]{
   ("jex2",0x36c4af0b,3,32),("jnt_info",0x46c399c4,259,22),("mot_filter",0x5349c868,2,12),
   ("motparam",0x7f99f211,21,13),("edt_muscle",0x4b0c7373,256,36),("caip",0x6aff2211,15,32),
   ("edt_color_def",0x19581ab6,34,45),("edt_voice_pal",0x3642de00,34,22),("edt_mod_pal",0x52637ee3,34,28),
   ("edt_tex_pal",0x02c13f1d,34,28),("edt_pset_pal",0x5b5257e6,34,24)}){
   var b=Join(Words(spec.revision,2),Enumerable.Range(0,2*spec.stride).Select(x=>(byte)x).ToArray());
   var g=CharacterSourceGraph.Build(b,spec.ext);var s=g.sections.Single();
   Check(g.exactCandidateFraming&&s.offset==8&&s.count==2&&s.stride==spec.stride,"Fixed row candidate "+spec.ext);
   Check(g.RowBytes(b,0,1).SequenceEqual(b.Skip(8+spec.stride)),"Original row bytes");
   int p=0;foreach(var f in g.layouts[0].fields){Check(f.offset==p&&f.length>0,"Field continuity");p+=f.length;}
   Check(p==spec.stride,"Field coverage");
   Check(Arc.Extension(b,spec.id)==".mt"+spec.ext&&CharacterSourceGraph.Extension(b,0)==null,"Exact type dispatch");
   Check(!CharacterSourceGraph.Build(b.Take(b.Length-1).ToArray(),spec.ext).exactCandidateFraming,"Truncation");
   Check(g.Tree(b).Nodes.Count(x=>x.kind=="character candidate section")==1,"One indexed source section");
   var empty=CharacterSourceGraph.Build(Words(spec.revision,0),spec.ext);
   Check(empty.exactCandidateFraming&&empty.sections[0].count==0,"Empty table");
  }
 }
 static void RetailPaletteCandidates(){
  foreach(var spec in new (string ext,uint id,int stride)[]{("edt_mod_pal",0x52637ee3u,28),("edt_tex_pal",0x02c13f1du,28),("edt_pset_pal",0x5b5257e6u,24)}){
   var b=Join(Words(35,2),new byte[2*spec.stride]);
   var graph=CharacterSourceGraph.Build(b,spec.ext);
   Check(graph.exactCandidateFraming&&graph.versionWord==35&&graph.sections.Single().stride==spec.stride,"Retail palette candidate");
   Check(CharacterSourceGraph.Extension(b,spec.id)==".mt"+spec.ext&&CharacterSourceGraph.Extension(b,0)==null,"Exact palette type");
   Check(CharacterSourceGraph.Extension(b.Take(b.Length-1).ToArray(),spec.id)==null,"Retail palette truncation");
   Check(CharacterSourceGraph.Extension(Join(b,new byte[1]),spec.id)==null,"Retail palette extra tail");
   W(b,0,0x10023);Check(CharacterSourceGraph.Extension(b,spec.id)==null,"Full revision word required");
  }
  Check(!CharacterSourceGraph.Build(Join(Words(35,1),new byte[22]),"edt_voice_pal").exactCandidateFraming,"No blanket palette revision promotion");
 }
 static void Nested(){
  var order=Join(Words(3,2,3),new byte[]{255,1,1},Words(0));var g=CharacterSourceGraph.Build(order,"jnt_order");
  Check(g.exactCandidateFraming&&g.sections.Length==2&&g.sections[0].owner==0&&g.sections[1].count==0&&g.RowBytes(order,0,0)[0]==255,"Joint order retains original sentinel and duplicate");
  var ik=Join(Words(2),new byte[56],Words(2,1,2));g=CharacterSourceGraph.Build(ik,"ikctrl");
  Check(g.exactCandidateFraming&&g.sections.Length==2&&g.layouts[0].fields[4].classCandidate=="rFullbodyIKHuman2"&&g.sections[1].offset==64,"IK header and selectors");
  var swm=Join(Words(0x4d5753,0x12340000u|3805u,1),new byte[64],Words(3),new byte[]{1,2,3},new byte[12]);g=CharacterSourceGraph.Build(swm,"swm");
  Check(g.exactCandidateFraming&&g.sections[1].offset==80&&g.sections[2].offset==83&&g.sections[0].stride==64,"Swing ABI candidate and buffer");
  var dwm=Join(Words(0x4d5744,0x12000035),new byte[124],Words(0,2,1,0),new byte[4096],Words(3),new byte[]{97,98,99},Words(1,2,3,4,32,2,5,6,1,7,8));
  g=CharacterSourceGraph.Build(dwm,"dwm");
  Check(g.exactCandidateFraming&&g.declaredCountWord==0&&g.sections.Length==23,"DWM zero declared LOD branch");
  Check(g.sections[2].offset==148&&g.sections[2].count==32&&g.sections[2].stride==8&&g.sections.Count(s=>s.role.StartsWith("Tex",StringComparison.Ordinal))==14,"DWM texture sections");
  Check(g.sections.Single(s=>s.role=="TexFixJoint").stride==16&&g.sections.Single(s=>s.role=="SoftBodyVB").length==3,"DWM raw simulation buffers");
  var opts=new JsonSerializerOptions{IncludeFields=true};var round=JsonSerializer.Deserialize<CharacterSourceGraph>(JsonSerializer.Serialize(g,opts),opts);
  Check(round.sections[2].offset==g.sections[2].offset&&round.layouts[0].fields.Length==31,"DWM source serialization");
  foreach(var sample in new[]{(order,"jnt_order"),(ik,"ikctrl"),(swm,"swm"),(dwm,"dwm")}){
   for(int i=0;i<sample.Item1.Length;i++)Check(!CharacterSourceGraph.Build(sample.Item1.Take(i).ToArray(),sample.Item2).exactCandidateFraming,"Proper truncation");
   Check(!CharacterSourceGraph.Build(Join(sample.Item1,new byte[1]),sample.Item2).exactCandidateFraming,"Unexpected tail");
  }
  var edt=CharacterSourceGraph.Build(Words(0x544445,23,1234),"edt");
  Check(!edt.exactCandidateFraming&&edt.sourceEnd==8&&edt.sections.Length==0,"EDT is header only");
 }
 static void Motion(){
  // Two slots share a descriptor and one track table. A third is empty.
  var b=new byte[116];W(b,0,0x544d4c);W(b,4,0x00030043);W(b,8,20);W(b,12,20);
  W(b,20,80);W(b,24,1);W(b,28,1);W(b,32,uint.MaxValue);W(b,36,0x7fc01234);W(b,68,0x25430080);W(b,72,0x12345678);
  W(b,80,0x02000101);W(b,84,0x3f800000);W(b,96,0x3f800000);
  var tree=OtherResources.Build(b);var g=MotionSourceGraph.Build(tree.Nodes.ToArray());
  Check(g.slots.Length==3&&g.slots[2].descriptorNode==0&&g.slots[0].descriptorWords.Length==15,"Motion descriptor and empty slot");
  var slot=g.slots[0];Check(slot.loopFrameCandidate==-1&&slot.baseTranslationWords[0]==0x7fc01234&&slot.sequenceOffsetWord==0x12345678,"Raw native-declaration candidate words");
  Check(slot.tracks[0].descriptorWords.Length==9&&slot.tracks[0].encodingNameCandidate=="T_VECTOR3_CONST"&&slot.tracks[0].constantReferenceNode>0,"Constant track source identity");
  Check(g.sharedSpans.Length==2&&g.sharedSpans.All(x=>x.ownerNodes.Length==2),"Shared exact descriptor and track span");
 }
 internal static int Run(){Tables();RetailPaletteCandidates();Nested();Motion();Console.WriteLine("PASS character candidate and motion source checks");return 0;}
 internal static int RunRetail(string root,string manifest){
  int total=0,exact=0;
  foreach(string line in File.ReadLines(manifest)){
   using var doc=JsonDocument.Parse(line);var r=doc.RootElement;if(r.TryGetProperty("summary",out _))continue;
   string path=Path.GetFullPath(Path.Combine(root,r.GetProperty("file").GetString()));string rel=Path.GetRelativePath(Path.GetFullPath(root),path);
   Check(!Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(".."+Path.DirectorySeparatorChar),"Sample outside root");
   byte[] bytes=File.ReadAllBytes(path);
   Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant()==r.GetProperty("sha256").GetString(),"Original sample digest");
   var g=CharacterSourceGraph.Build(bytes,r.GetProperty("profile").GetString());bool expected=r.GetProperty("exact_candidate").GetBoolean();
   Check(g.exactCandidateFraming==expected,"Candidate framing parity: "+rel);
   var sections=r.GetProperty("sections");Check(g.sections.Length==sections.GetArrayLength(),"Section count parity");
   for(int i=0;i<g.sections.Length;i++){var s=g.sections[i];Check(new[]{s.offset,s.count,s.stride,s.owner}.SequenceEqual(sections[i].EnumerateArray().Select(x=>x.GetInt32())),"Section span parity: "+rel);}
   total++;if(expected)exact++;
  }
  Check(total>0,"No sample evidence");Console.WriteLine($"PASS framing comparison: {exact}/{total} exact candidates, not semantic validation");return 0;
 }
}
