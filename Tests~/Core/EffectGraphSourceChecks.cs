using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UnityMT;
static class EffectGraphSourceChecks {
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 static void W(byte[] b,int p,uint v,bool big=false){for(int i=0;i<4;i++)b[p+(big?3-i:i)]=(byte)(v>>(8*i));}
 static readonly (uint id,int ps3,int ps4,int category)[] Classes={
  (1632550757u,60,104,5),(1362405146u,144,144,2),(768196274u,300,264,1),(1907578731u,96,112,4),
  (1579648072u,200,192,3),(2067756403u,200,192,3),(171955726u,200,192,3),(519784870u,200,192,3),
  (718548405u,140,168,4),(1754168572u,144,152,6)
 };
 static byte[] Gpt(bool ps4,int[] classes,uint[][] links){
  int Width(int i)=>ps4?Classes[i].ps4:Classes[i].ps3;
  var b=new byte[16+classes.Sum(i=>4+Width(i))+16*links.Length];
  void Put(int p,uint x)=>W(b,p,x,!ps4);
  Put(0,0x00545047);Put(4,0x90428);Put(8,(uint)classes.Length);Put(12,(uint)links.Length);
  int p=16;for(int i=0;i<classes.Length;i++){
   var c=Classes[classes[i]];Put(p,c.id);Put(p+4+(ps4?12:8),(uint)c.category);Put(p+4+(ps4?56:32),(uint)(i+1));
   if(ps4&&classes[i]==3){Put(p+4+60,2);Put(p+4+64,0x7fc01234);}
   if(ps4&&classes[i]==8){Put(p+4+64,3);Put(p+4+68,0x3f800000);b[p+4+64+32]=255;Put(p+4+64+40,0x7fc01234);}
   p+=4+Width(classes[i]);
  }
  foreach(var link in links){foreach(uint v in link){Put(p,v);p+=4;}}
  return b;
 }
 static void Graphs(){
  foreach(bool ps4 in new[]{false,true}){
   var profile=ps4?GraphPatchProfile.DdonPs4Mtf09:GraphPatchProfile.Ps3Mtf02;
   var wrong=ps4?GraphPatchProfile.Ps3Mtf02:GraphPatchProfile.DdonPs4Mtf09;
   var b=Gpt(ps4,Enumerable.Range(0,10).ToArray(),new[]{new uint[]{2,439374411,4,4064460207}});
   var g=GraphPatchSourceGraph.Build(b,profile);
   Check(g.exactCandidateFraming&&g.edgeCountAgrees&&g.components.Length==10&&g.components.Sum(x=>x.ports.Length)==23&&g.outputCount==1,"GPT class and port inventory");
   Check(g.components.All(x=>x.canonicalListId&&x.categoryAgrees),"GPT native candidate IDs and categories");
   var link=g.connections.Single();
   Check(link.edgeComponent==0&&link.consumerComponent==1&&link.producerComponent==3&&link.directionsAgree&&link.topologyEligible,"GPT original endpoint direction");
   var tree=g.Tree(b);Check(tree.Nodes.Count(n=>n.kind=="graph patch endpoint"&&n.targetNode>0)==2,"Graph endpoint navigation");
   if(ps4){
    Check(g.components[3].variableCandidate&&g.components[3].variableTagWord==2&&g.components[3].variableValueWord==0x7fc01234,"Variable original bits");
    Check(g.components[8].oscillator.modeWord==3&&g.components[8].oscillator.enableByte==255&&g.components[8].oscillator.currentEnvelopeTimeWord==0x7fc01234,"Oscillator original words and flags");
   }else Check(!g.components[3].variableCandidate&&g.components[8].oscillator==null,"No PS4 offsets on PS3");
   Check(Arc.Extension(b,0x6143e1bd)==".mtgpt"&&Arc.Extension(b,0)!= ".mtgpt","GPT exact resource type");
   Check(GraphPatchSourceGraph.Build(b,GraphPatchProfile.Unspecified).components.Length==0&&!GraphPatchSourceGraph.Build(b,wrong).exactCandidateFraming,"Explicit profile required");
   for(int i=0;i<b.Length;i++)Check(!GraphPatchSourceGraph.Build(b.Take(i).ToArray(),profile).exactCandidateFraming,"GPT proper truncation");
   var opts=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<GraphPatchSourceGraph>(JsonSerializer.Serialize(g,opts),opts);
   Check(copy.connections[0].consumerPortWord==439374411&&copy.components[9].ports.Length==2,"GPT serialization");
   var bad=(byte[])b.Clone();W(bad,16,0,!ps4);Check(!GraphPatchSourceGraph.Build(bad,profile).exactCandidateFraming,"Unknown DTI stops");
   W(bad,16,Classes[0].id,!ps4);W(bad,bad.Length-12,4064460207,!ps4);
   Check(!GraphPatchSourceGraph.Build(bad,profile).connections[0].topologyEligible,"Unknown or reversed port excluded");
   W(bad,bad.Length-12,439374411,!ps4);W(bad,g.components[3].offset+(ps4?56:32),2,!ps4);
   var dup=GraphPatchSourceGraph.Build(bad,profile);Check(dup.duplicateIdCount==1&&!dup.connections[0].topologyEligible,"Duplicate object ID not resolved");
  }
  var cycle=Gpt(true,new[]{4,0},new[]{new uint[]{1,4113193215,1,4064460207}});
  var cg=GraphPatchSourceGraph.Build(cycle,GraphPatchProfile.DdonPs4Mtf09);
  Check(cg.connections[0].topologyEligible&&cg.cycleOrDownstreamCandidates.SequenceEqual(new[]{0}),"Iterative cycle detection");
  var conflict=Gpt(true,new[]{3,1,1,0,0},new[]{new uint[]{2,439374411,1,4064460207},new uint[]{3,439374411,1,4064460207}});
  cg=GraphPatchSourceGraph.Build(conflict,GraphPatchProfile.DdonPs4Mtf09);
  Check(cg.connections.All(x=>x.portConflict&&!x.topologyEligible),"Repeated single-port binding not accepted");
  var empty=Gpt(true,new[]{0},new[]{new uint[4]});
  cg=GraphPatchSourceGraph.Build(empty,GraphPatchProfile.DdonPs4Mtf09);Check(cg.connections[0].empty&&!cg.connections[0].topologyEligible,"Unbound edge");
 }
 static void E2d(){
  var b=new byte[704];W(b,0,0x00443245);W(b,4,0x20120306);W(b,8,672);W(b,12,2);
  W(b,480,480u<<8);W(b,484,592u<<8);W(b,496,480u<<8);W(b,500,592u<<8);
  W(b,512+8,15);W(b,624+40,0x7fc01234);
  b[96]=0xff;b[97]=0;
  var g=Effect2dSourceGraph.Build(b);var t=g.Tree(b);
  Check(g.spanCandidatesFramed&&g.entries.Length==2&&g.blocks.Length==2&&g.layouts.Length==8,"E2D unit and index candidate");
  Check(g.blocks[0].offset==512&&g.blocks[0].length==112&&g.blocks[0].layoutIndex==0&&g.blocks[1].layoutIndex==1,"E2D bounded field prefixes");
  Check(g.entries[0].blockNodes[0]==g.entries[1].blockNodes[0]&&g.entries[0].blockNodes[2]==0&&g.blocks[0].referenceCount==2,"E2D canonical shared target and null slot");
  Check(g.unitPaths[0].terminated&&!g.unitPaths[0].utf8&&g.unitPaths[1].utf8,"E2D path encoding retention");
  Check(g.FieldBytes(b,0,2).SequenceEqual(new byte[]{15,0,0,0})&&t.Nodes.Count(n=>n.kind=="effect2d offset"&&n.targetNode>0)==4,"E2D original field and links");
  Check(Arc.Extension(b,0x276de8b7)==".mte2d"&&Arc.Extension(b,0)!=".mte2d","E2D exact type dispatch");
  W(b,500,480u<<8);g=Effect2dSourceGraph.Build(b);
  Check(g.blocks[0].roleMask==3&&g.blocks[0].layoutIndex==-1,"Mixed E2D roles stay opaque");
  W(b,500,1u<<8);g=Effect2dSourceGraph.Build(b);Check(g.descriptorTableFramed&&!g.spanCandidatesFramed&&g.blocks.Length==0,"Invalid E2D offset suppresses spans");
  W(b,500,592u<<8);
  for(int i=0;i<b.Length;i++)Check(!Effect2dSourceGraph.Build(b.Take(i).ToArray()).spanCandidatesFramed,"E2D proper truncation");
 }
 static byte[] Efl(){
  var b=new byte[432];W(b,0,0x004c4645);W(b,4,0x20120306);W(b,8,384);W(b,12,0x41f00000);W(b,16,0x00010001);
  W(b,20,0x123);W(b,32,32);W(b,48,32u<<8);W(b,52,(224u<<8)|255);W(b,56,(240u<<8)|17);W(b,60,256u<<8);W(b,64,272);
  return b;
 }
 static void Effects(){
  var b=Efl();var tree=OtherResources.Build(b);var nodes=tree.Nodes.ToArray();var old=EffectSourceGraph.Build(nodes);var g=EffectRecordGraph.Build(b,nodes,"EFL",old);
  Check(g.sourceTreeFramed&&g.indices.Length==1&&g.blocks.Length==5&&g.secondaryWords[0]==272,"EFL typed canonical block inventory");
  Check(g.indices[0].typeWords.SequenceEqual(new[]{1,255,1,0})&&g.headerReferences[0].targetNode==old.entries[0].generatorNode&&g.unitGeneratorTypeCandidate==3,"EFL original descriptors and header candidate");
  Check(g.blocks[0].fieldNodes.Length>0&&g.blocks[0].incomingNodes.Length==1,"EFL typed fields and incoming records");
  W(b,60,240u<<8);tree=OtherResources.Build(b);nodes=tree.Nodes.ToArray();old=EffectSourceGraph.Build(nodes);g=EffectRecordGraph.Build(b,nodes,"EFL",old);
  var shared=g.blocks.Single(x=>x.node==old.entries[0].lifeNode);
  Check(old.entries[0].lifeNode==old.entries[0].moveNode&&shared.incomingNodes.Length==2&&shared.schemaNodes.Length==0,"Ambiguous EFL role stays opaque");
  W(b,60,uint.MaxValue);tree=new SourceTree(b,"Opaque fallback");tree.Add(0,"Unresolved bytes","opaque",0,b.Length,"Opaque");
  nodes=tree.Nodes.ToArray();g=EffectRecordGraph.Build(b,nodes,"EFL",EffectSourceGraph.Build(nodes));
  Check(g.tableFramed&&!g.sourceTreeFramed&&g.indices[0].rawWords[3]==-1&&g.blocks.Length==0,"Raw EFL descriptor survives failed strict walk");
  // Synthetic bounded scalar stream through the shipped field reader, not a
  // claim that this synthetic buffer represents a complete retail EFL.
  b=Efl();W(b,80,0x00000202);W(b,84,1);W(b,88,0x3f800000);W(b,96,2);W(b,100,0x40000000);
  tree=new SourceTree(b,"Scalar stream");int block=tree.Add(0,"Block","parameter block",80,28,"Opaque");
  EffectParameterTrees.MovementKeys(tree,block,80,28,1);nodes=tree.Nodes.ToArray();g=EffectRecordGraph.Build(b,nodes,"EFL",EffectSourceGraph.Build(nodes));
  var curve=g.curves.Single();Check(curve.count==2&&curve.singleParameter&&curve.keys[1].frameWord==2&&curve.keys[1].payloadWords[0]==0x40000000,"EFL raw key record and flags");
  using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
  w.Write(0x00767065u);w.Write(22u);w.Write(2u);w.Write(0u);w.Write(1u);w.Write(0x2020u);w.Write(Encoding.ASCII.GetBytes("effect\\efl\\fixture\0"));
  var parameters=new byte[226];W(parameters,32,0x7fc01234);w.Write(parameters);w.Write(new byte[8]);w.Flush();b=stream.ToArray();
  tree=OtherResources.Build(b);g=EffectRecordGraph.Build(b,tree.Nodes.ToArray(),"epv");
  Check(g.sourceTreeFramed&&g.providerGroups.Length==2&&g.providerGroups[0].entries.Length==0&&g.providerGroups[1].entries[0].parameterLength==226&&g.providerGroups[1].entries[0].positionWords[0]==0x7fc01234&&g.unresolvedTailLength==8,"EPV exact provider ranges and raw nonfinite position");
  b=new byte[96];W(b,0,0x004e4145);W(b,4,0x20120224);W(b,8,80);W(b,12,1);W(b,16,32);W(b,20,2);W(b,48+8,0x7fc01234);W(b,72,0x12345678);
  tree=OtherResources.Build(b);g=EffectRecordGraph.Build(b,tree.Nodes.ToArray(),"EAN");
  Check(g.sourceTreeFramed&&g.atlasEntries.Single().recordNodes.Length==2&&g.AtlasWords(b,0,0)[2]==0x7fc01234&&g.AtlasWords(b,0,1)[0]==0x12345678,"EAN original ordered rectangles");
  b=new byte[40];W(b,0,0x00534645);W(b,4,0x20080912);W(b,8,8);W(b,16,2);W(b,20,3);W(b,24,4);W(b,28,5);
  tree=OtherResources.Build(b);g=EffectRecordGraph.Build(b,tree.Nodes.ToArray(),"EFS");
  Check(g.envelopeMatches&&!g.sourceTreeFramed&&g.stripPartsWord==2&&g.stripJointsWord==3&&g.stripVerticesWord==4&&g.stripIndicesWord==5&&g.unresolvedTailLength==8,"EFS header candidate only");
 }
 internal static int Run(){Graphs();E2d();Effects();Console.WriteLine("PASS GPT/2D and EFL/EPV/EAN/EFS source graph checks");return 0;}
 internal static int RunRetail(string root,string manifest){
  int files=0,exact=0;
  foreach(string line in File.ReadLines(manifest)){
   using var doc=JsonDocument.Parse(line);var r=doc.RootElement;if(r.TryGetProperty("summary",out _))continue;
   string path=Path.GetFullPath(Path.Combine(root,r.GetProperty("file").GetString())),rel=Path.GetRelativePath(Path.GetFullPath(root),path);
   Check(!Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(".."+Path.DirectorySeparatorChar),"Sample outside root");
   var bytes=File.ReadAllBytes(path);
   Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant()==r.GetProperty("sha256").GetString(),"Original source digest");
   string profile=r.GetProperty("profile").GetString();bool expected=r.GetProperty("exact_candidate").GetBoolean();
   if(profile=="e2d"){
    var g=Effect2dSourceGraph.Build(bytes);Check(g.spanCandidatesFramed==expected,"E2D framing parity: "+rel);
    if(expected){
     var entries=r.GetProperty("entries");var spans=r.GetProperty("spans");
     Check(entries.GetArrayLength()==g.entries.Length&&spans.GetArrayLength()==g.blocks.Length,"E2D count parity");
     for(int i=0;i<g.entries.Length;i++){var e=g.entries[i];uint[] row={(uint)e.offset,unchecked((uint)e.rawWords[0]),unchecked((uint)e.rawWords[1]),unchecked((uint)e.rawWords[2]),unchecked((uint)e.rawWords[3])};
      Check(row.SequenceEqual(entries[i].EnumerateArray().Select(x=>x.GetUInt32())),"E2D descriptor parity");}
     for(int i=0;i<g.blocks.Length;i++)Check(spans[i][0].GetInt32()==g.blocks[i].offset&&spans[i][1].GetInt32()==g.blocks[i].length,"E2D span parity");
    }
   }else{
    Check(profile=="ps3"||profile=="ps4","Unknown manifest profile");
    var g=GraphPatchSourceGraph.Build(bytes,profile=="ps3"?GraphPatchProfile.Ps3Mtf02:GraphPatchProfile.DdonPs4Mtf09);
    Check(g.exactCandidateFraming==expected,"GPT framing parity: "+rel);
    if(expected){
     var components=r.GetProperty("components");var connections=r.GetProperty("connections");
     Check(components.GetArrayLength()==g.components.Length&&connections.GetArrayLength()==g.connections.Length&&g.edgeCountAgrees==r.GetProperty("edge_count_agrees").GetBoolean(),"GPT count parity");
     for(int i=0;i<g.components.Length;i++){var c=g.components[i];Check(components[i][0].GetInt32()==c.typeOffset&&components[i][1].GetInt32()==c.length&&components[i][2].GetUInt32()==unchecked((uint)c.typeIdWord),"GPT component span parity");}
     for(int i=0;i<g.connections.Length;i++){var c=g.connections[i];uint[] row={(uint)c.offset,unchecked((uint)c.consumerIdWord),unchecked((uint)c.consumerPortWord),unchecked((uint)c.producerIdWord),unchecked((uint)c.producerPortWord)};
      Check(row.SequenceEqual(connections[i].EnumerateArray().Select(x=>x.GetUInt32())),"GPT original connection words");}
    }
   }
   files++;if(expected)exact++;
  }
  Check(files>0,"No sample evidence");Console.WriteLine($"PASS source candidate span parity: {exact}/{files} exact profiles; not semantic validation");return 0;
 }
}
