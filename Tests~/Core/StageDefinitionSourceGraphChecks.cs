using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Linq;
using UnityMT;
static class StageDefinitionSourceGraphChecks {
 static void Check(bool v,string name){if(!v)throw new InvalidDataException(name);}
 static void W(byte[] b,int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
 internal static int Run(){
  var sti=Encoding.ASCII.GetBytes("sti\0\x09\x01\0\0scr\\model\0"+new string('\0',9)+"rStartPos\0scr\\tail\0");
  var g=StageDefinitionSourceGraph.Build(sti);Check(g.signature=="sti"&&g.fields.Length==11&&g.pathCandidates.Length==2&&!g.complete,"STI prefix and token retention");var stiTree=g.Tree(sti);
  var tail=g.pathCandidates.Single(f=>f.resourceClass=="rStartPos");
  Check(tail.classLength=="rStartPos".Length+1&&tail.classOffset+tail.classLength==tail.offset&&unchecked((uint)tail.resourceTypeWordCandidate)==0x671f21dau,"STI adjacent class source span and type");
  Check(g.pathCandidates.Count(f=>f.classOffset==-1)==1,"Unclassified path remains untyped");
  Check(stiTree.Nodes.Any(n=>n.kind=="resource class candidate"&&n.offset==tail.classOffset&&n.length==tail.classLength&&n.integer==0x671f21daL),"STI source tree retains class bytes");
  var stiOptions=new JsonSerializerOptions{IncludeFields=true};var stiCopy=JsonSerializer.Deserialize<StageDefinitionSourceGraph>(JsonSerializer.Serialize(g,stiOptions),stiOptions);
  Check(stiCopy.pathCandidates.Any(f=>f.classOffset==tail.classOffset&&f.classLength==tail.classLength&&f.resourceTypeWordCandidate==tail.resourceTypeWordCandidate&&f.resourceClass==tail.resourceClass),"STI typed candidate serialization");
  // Two 117-byte empty regions, one declared. Preserve invalid grid and neighbour values.
  var sja=new byte[32+2+4+234];Encoding.ASCII.GetBytes("sja").CopyTo(sja,0);W(sja,4,19);W(sja,8,0x7fc01234);W(sja,16,0x3f800000);W(sja,20,0x3f800000);W(sja,24,2);W(sja,28,1);sja[32]=128;sja[33]=1;W(sja,34,1);
  for(int r=0;r<2;r++){int p=38+117*r;for(int i=0;i<16;i++)sja[p+11+i]=255;W(sja,p+27,0xdeadbeef);}
  g=StageDefinitionSourceGraph.Build(sja);Check(g.complete&&g.regions.Length==2&&g.regions[1].additional&&g.GridCell(sja,0)==-128&&g.coordinateWords[0]==0x7fc01234&&g.regions[0].unknownWord==0xdeadbeef,"SJA source independent of projection validation");g.Tree(sja);
  Check(g.gridByteCounts[128]==1&&g.unresolvedGridCells==1&&g.regions[1].gridCellCount==1&&g.regions[0].emptyNeighbourCount==16,"Grid and relationship candidate counts");
  sja[49]=1;sja[50]=1;sja[51]=0;sja[52]=200;
  g=StageDefinitionSourceGraph.Build(sja);
  Check(g.regions[0].neighbourRegionCandidates[0]==1&&g.regions[0].duplicateNeighbourCount==1&&g.regions[0].selfNeighbourCount==1&&g.regions[0].unresolvedNeighbourCount==1,"Neighbour identities retain duplicates and invalid values");
  var options=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<StageDefinitionSourceGraph>(JsonSerializer.Serialize(g,options),options);Check(copy.GridCell(sja,1)==1&&copy.regions[1].fields.Length==12&&copy.regions[1].neighbours.Length==16,"Stage graph serialization");
  Array.Resize(ref sja,sja.Length-1);g=StageDefinitionSourceGraph.Build(sja);Check(!g.complete&&g.regions.Length==2&&g.regions[0].complete&&!g.regions[1].complete,"SJA truncated final region preserves prefix");g.Tree(sja);
  // Test the same policy used by the actual importer. The six paths below
  // are synthetic, with a deliberately shuffled H/E order.
  string[] paths={"sample/sector_e02","sample/sector_h00","sample/sector_e00","sample/sector_h02","sample/sector_h01","sample/sector_e01"};
  var h=StageCollisionPreviewPolicy.Select(paths,1,out bool paired);
  Check(paired&&h.SequenceEqual(new[]{false,true,false,true,true,false}),"H family selection");
  var e=StageCollisionPreviewPolicy.Select(paths,2,out paired);
  Check(paired&&e.SequenceEqual(h.Select(x=>!x)),"E family selection");
  Check(!StageCollisionPreviewPolicy.Select(paths,0,out paired).Any(x=>x)&&paired,"None selection");
  paths[5]="sample/sector_e00";
  Check(StageCollisionPreviewPolicy.Select(paths,1,out paired).SequenceEqual(new[]{true,false,false,false,false,false})&&!paired,"Duplicate rejects paired interpretation");
  paths[5]="sample/sector_e99";
  Check(StageCollisionPreviewPolicy.Select(paths,2,out paired).SequenceEqual(new[]{false,true,false,false,false,false})&&!paired,"Unmatched pair rejects profile");
  paths[5]="sample/sector_other";
  Check(!StageCollisionPreviewPolicy.Select(paths,0,out paired).Any(x=>x)&&!paired,"Unknown profile none");
  var sparse=new[]{"","sample\\sector_e01","sample/sector_h01","sample/sector_e00","sample/sector_h00",""};
  Check(StageCollisionPreviewPolicy.Select(sparse,1,out paired).SequenceEqual(new[]{false,false,true,false,true,false})&&paired,"Empty slots and path separators");
  Check(!StageCollisionPreviewPolicy.Select(new[]{"","other"},1,out paired).Any(x=>x)&&!paired,"Legacy empty selected slot");
  Console.WriteLine("PASS stage definition source graph, invalid cells, partial framing, serialization and collision selection policy");return 0;
 }
}
