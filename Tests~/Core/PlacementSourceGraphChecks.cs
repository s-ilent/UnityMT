using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UnityMT;
static class PlacementSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void CandidateLayouts(){
  // Synthetic spans exercise all already framed record layouts, not new PC semantics.
  int[] types={1,3,4,5,6,7,8,40};
  int[] lengths={82,86,109,104,193,109,104,100};
  int[] names={29,8,56,51,140,56,51,47};
  for(int j=0;j<types.Length;j++){
   int type=types[j],length=lengths[j],name=names[j];var layout=PlacementCandidateLayout.Build(type);
   Check(layout.type==type&&layout.recordLength==length,"Candidate layout identity");
   var record=new PlacementSourceRecord{type=type,offset=100,length=length};var bytes=new byte[100+length];
   for(int k=0;k<length;k++)bytes[100+k]=(byte)(k+1);
   int previous=8;
   foreach(var f in layout.fields){
    Check(f.relativeOffset>=previous&&f.relativeOffset+f.width<=length,"Candidate spans bounded/nonoverlapping");
    Check(f.relativeOffset+f.width<=name||f.relativeOffset>=name+(type==3?22:9),"Candidate never covers name bytes");
    uint expected=0;for(int k=0;k<f.width;k++)expected|=(uint)bytes[100+f.relativeOffset+k]<<(8*k);
    Check(f.ReadWord(bytes,record)==expected,"Unaligned original word parity");
    previous=f.relativeOffset+f.width;
   }
   var unit=layout.fields.Single(f=>f.name=="mUnitID");
   Check(unit.relativeOffset==name+(type==3?22:9),"Coordinate candidate starts after name");
   Check(layout.fields.Single(f=>f.name=="mAreaHitNo").relativeOffset==(type==3?70:length-4),"Area candidate at original guard");
   if(type==1||type==6)Check(layout.fields.Length==11&&layout.fields[0]==unit,"Changed prefixes remain opaque");
   else if(type==3)Check(layout.fields.Length==14&&layout.fields.Single(f=>f.name=="mRadius").relativeOffset==74,"General point suffix");
   else Check(layout.fields.Single(f=>f.name=="mBreakKind").relativeOffset==name-12,"Original guard byte within candidate field");
  }
  Check(PlacementCandidateLayout.Build(2)==null&&PlacementCandidateLayout.Build(99)==null,"No new record layouts");
  var bad=new PlacementFieldCandidate{relativeOffset=99,width=4};bool reject=false;
  try{bad.ReadWord(new byte[100],new PlacementSourceRecord{offset=0,length=100});}catch(InvalidDataException){reject=true;}
  Check(reject,"Out of record candidate rejected");
 }
 internal static int Run(){
  CandidateLayouts();
  void W(byte[] b,int o,uint v){for(int j=0;j<4;j++)b[o+j]=(byte)(v>>(j*8));}
  var obj=new byte[406];Encoding.ASCII.GetBytes("OMPP").CopyTo(obj,0);W(obj,4,69);W(obj,8,0);W(obj,28,0xdeadbeef);W(obj,32,0x76820d81);W(obj,337,0x80000000);W(obj,341,0x51fc779f);
  var og=ObjectSourceGraph.Build(obj);Check(og.references.Length==13&&og.references[2].hashWord==unchecked((int)0xdeadbeef)&&og.references[11].offset==337,"Unaligned and invalid-ID source references");Check(OtherResources.Build(obj).Nodes.Count(n=>n.kind=="resource hash pair")==13,"Invalid ID remains inspectable");
  W(obj,120,0x11111111);W(obj,124,0x69a5c538);W(obj,168,0x22222222);W(obj,172,0x1b520b68);
  og=ObjectSourceGraph.Build(obj);
  Check(og.candidateReferences.Length==5&&og.candidateReferences[0].typeMatchesCandidate&&og.candidateReferences[2].typeMatchesCandidate&&og.references.Length==13,"Candidate OMPP pairs do not enter canonical slots");
  Check(OtherResources.Build(obj).Nodes.Count(n=>n.kind=="candidate hash pair")==5,"Candidate pair source nodes");
  bool reject=false;try{new ObjectParameters(obj);}catch(InvalidDataException){reject=true;}Check(reject,"Strict object ID unchanged");
  var b=new byte[300];Encoding.ASCII.GetBytes("lot\0").CopyTo(b,0);W(b,4,138);W(b,20,2);W(b,96,2);
  for(int i=0;i<2;i++){int p=100+i*100;W(b,p,(uint)i);W(b,p+4,40);b[p+35]=3;Encoding.ASCII.GetBytes("om123456\0").CopyTo(b,p+47);W(b,p+56,123456);W(b,p+96,uint.MaxValue);}
  W(b,160,0x7fc00000);var g=PlacementSourceGraph.Build(b);Check(g.complete&&g.records.Length==2&&g.records[0].transformCandidate==null&&g.records[0].transformWords[0]==0x7fc00000&&g.records[1].transformCandidate.Length==9&&g.records[1].numericIdWord==123456&&g.records[1].identityKindByte==3,"Nonfinite first record and following record retained");
  reject=false;try{reject=!new Layout(b).Supported;}catch(InvalidDataException){reject=true;}Check(reject,"Nonfinite record does not authorize projection");
  var tree=PlacementGraphTree.Build(b,g,false);Check(tree.Nodes.Count(n=>n.kind=="layout record")==2&&tree.Nodes.Count(n=>n.name.StartsWith("Component bits"))==18,"Graph inspection");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<PlacementSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.complete&&copy.records[0].transformWords[0]==0x7fc00000,"LOT graph round trip");Check(copy.candidateLayouts.Length==1&&copy.candidateLayouts[0].type==40&&copy.candidateLayouts[0].fields.Length==31,"Shared candidate layout round trip");var oc=JsonSerializer.Deserialize<ObjectSourceGraph>(JsonSerializer.Serialize(og,opt),opt);Check(oc.references[11].hashWord==int.MinValue,"OMPP graph round trip");
  W(b,204,99);g=PlacementSourceGraph.Build(b);Check(!g.complete&&g.sourceEnd==200&&g.records.Length==1,"Unknown framing stops at exact boundary");
  Check(g.unresolvedRecordHeaderAvailable&&g.unresolvedRecordOffset==200&&g.unresolvedIndexWord==1&&g.unresolvedTypeWord==99&&g.unresolvedTailLength==100&&g.terminalRecordCandidate,"Terminal candidate preserves original header and EOF extent without claiming framing");
  W(b,204,40);W(b,96,uint.MaxValue);g=PlacementSourceGraph.Build(b);Check(!g.complete&&g.records.Length==2&&g.declaredCountWord==-1,"Oversized declared count retained");
  // Authored identity is distinct from ordinal. A nonzero start and a gap
  // must not stop either source framing or the existing projection profile.
  W(b,96,2);W(b,160,0);W(b,100,4);W(b,200,9);
  g=PlacementSourceGraph.Build(b);
  Check(g.complete&&g.records[0].index==4&&g.records[0].ordinal==0&&g.records[1].index==9&&g.records[1].ordinal==1,"Sparse authored IDs retained separately from ordinal");
  var sparseLayout=new Layout(b);
  Check(sparseLayout.Supported&&sparseLayout.Placements.Length==2&&sparseLayout.Placements[0].Index==4&&sparseLayout.Placements[1].Index==9,"Sparse IDs drive existing projection");
  tree=PlacementGraphTree.Build(b,g,true);
  Check(tree.Nodes.Count(n=>n.kind=="layout record"&&(n.objectId==4||n.objectId==9))==2,"Source object identity follows authored ID");
  W(b,204,99);g=PlacementSourceGraph.Build(b);
  Check(!g.complete&&g.sourceEnd==200&&g.terminalRecordCandidate&&g.unresolvedIndexWord==9,"Sparse terminal candidate keeps authored ID");
  W(b,204,40);
  foreach(uint badId in new uint[]{4,3,uint.MaxValue}){
   W(b,200,badId);g=PlacementSourceGraph.Build(b);
   Check(!g.complete&&g.records.Length==1&&g.sourceEnd==200&&!g.terminalRecordCandidate&&!new Layout(b).Supported,"Duplicate, decreasing or negative ID rejected");
  }
  W(b,200,9);W(b,20,1);
  Check(PlacementSourceGraph.Build(b).complete&&!new Layout(b).Supported,"Projection allocation count guard unchanged");
  // Synthetic NPC profiles: empty and different-length script paths,
  // followed by the observed 27-byte prefix and coordinate tail.
  foreach(string script in new[]{"","event\\st0100\\ev020\\fsm\\n0504","event\\st0100\\ev020\\fsm\\n0504b"}){
   int name=40+script.Length,len=name+48;
   var npc=new byte[100+len];Encoding.ASCII.GetBytes("lot\0").CopyTo(npc,0);W(npc,4,138);W(npc,12,1);W(npc,96,1);
   W(npc,100,4);W(npc,104,2);W(npc,108,1407);
   Encoding.ASCII.GetBytes(script).CopyTo(npc,112);Encoding.ASCII.GetBytes("Npc\0").CopyTo(npc,100+name);
   W(npc,100+len-4,uint.MaxValue);
   var ng=PlacementSourceGraph.Build(npc);
   Check(ng.complete&&ng.records.Length==1&&ng.records[0].length==len&&ng.records[0].npcIdWord==1407&&ng.records[0].npcScriptPath==script&&ng.records[0].npcScriptLength==script.Length+1&&ng.records[0].transformOffset==100+name+8&&!ng.records[0].environmentalObjectCandidate,"Variable NPC framing and original identity");
   Check(ng.candidateLayouts.Length==0&&!new Layout(npc).Supported,"NPC source only, no fixed candidate descriptor");
   Check(PlacementGraphTree.Build(npc,ng,false).Nodes.Any(n=>n.name=="Event script path"),"NPC path inspection");
   for(int cut=100;cut<npc.Length;cut++)Check(!PlacementSourceGraph.Build(npc.Take(cut).ToArray()).complete,"Truncated NPC");
   npc[100+name]=(byte)'X';Check(!PlacementSourceGraph.Build(npc).complete,"Wrong coordinate name rejected");
  }
  foreach(int type in new[]{19,20}){
   int len=type==19?112:104,name=type==19?59:51;
   var extra=new byte[100+len];Encoding.ASCII.GetBytes("lot\0").CopyTo(extra,0);W(extra,4,138);W(extra,96,1);W(extra,104,(uint)type);
   W(extra,type==19?72:60,1);
   extra[100+name-12]=3;Encoding.ASCII.GetBytes("om522640\0").CopyTo(extra,100+name);W(extra,100+name+9,522640);W(extra,extra.Length-4,uint.MaxValue);
   var eg=PlacementSourceGraph.Build(extra);
   Check(eg.complete&&eg.records[0].environmentalObjectCandidate&&eg.records[0].numericIdWord==522640&&eg.candidateLayouts[0].fields.Length==(type==19?34:32)&&!new Layout(extra).Supported,"Extra environment source profile remains nonprojected");
   Check(eg.candidateLayouts[0].fields[0].name==(type==19?"mNavOBBExtent.x":"mHealType")&&eg.candidateLayouts[0].fields[0].relativeOffset==8,"Cross-version prefix candidate");
  }
  Console.WriteLine("PASS placement/object source graphs, invalid ID, nonfinite words, unknown framing, count and round trips");return 0;
 }
}
