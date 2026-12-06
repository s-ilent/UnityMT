using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace UnityMT.Validation {
 internal static class StageSourceClosure {
  const uint SjaType=0x5d25e20a;
  static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
  internal static int Run(Dictionary<string,List<string>> opt){
   string root=Opts.Root(opt),rom=Path.Combine(root,"rom"),stage=Opts.Get(opt,"stage",null),output=Opts.Get(opt,"out",null);
   Check(stage!=null&&stage.Length==6&&stage.StartsWith("st",StringComparison.Ordinal)&&stage.Skip(2).All(c=>c>='0'&&c<='9'),"Require --stage stNNNN");
   Check(!string.IsNullOrWhiteSpace(output),"Require --out");
   output=Path.GetFullPath(output);string relative=Path.GetRelativePath(root,output);
   Check(relative==".."||relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)||Path.IsPathRooted(relative),"Output must be outside client root");
   Check(!Directory.Exists(output)&&!File.Exists(output),"Output already exists");
   string main=Path.Combine(rom,"stage",stage,stage+".arc");
   Check(File.Exists(main)&&new FileInfo(main).Length<=512L*1024*1024,"Missing or oversized stage archive");
   var arc=new Arc(File.ReadAllBytes(main));
   var sja=arc.Entries.Where(e=>e.Type==SjaType&&e.Path=="scr/"+stage+"/etc/"+stage).ToArray();
   Check(sja.Length<=1,"Ambiguous SJA stage identity");
   Check(sja.Length>0||!arc.Entries.Any(e=>e.Type==SjaType),"Stage SJA identity unresolved");
   StageJoints joints=null;int region=0;string regionArg=Opts.Get(opt,"region",null);
   if(sja.Length!=0){
    Check(sja[0].Size<=256*1024*1024&&sja[0].Compressed>=0&&sja[0].Compressed<=256*1024*1024,"SJA payload budget");
    joints=new StageJoints(arc.Read(sja[0]));
    Check(regionArg!=null&&int.TryParse(regionArg,NumberStyles.None,CultureInfo.InvariantCulture,out region)&&region<joints.Regions.Length,"SJA stage requires valid --region N");
   }else Check(regionArg==null,"Region requires SJA stage");
   var seeds=StageSourceGraph.Seeds(rom,stage,joints,region);
   var result=StageSourceGraph.Collect(rom,seeds,new Dictionary<string,byte[]>(),joints==null?null:joints.Regions[region],Console.Error.WriteLine,joints==null?null:new StageSourceGraph.RegionScope(stage,joints,region));
   Check(result.Edges==result.Resolved+result.Unresolved+result.Ambiguous,"Reference accounting mismatch");
   Directory.CreateDirectory(output);
   int lots=0,completeLots=0,records=0,declaredRecords=0,gpls=0,completeGpls=0,extendedPrefixes=0,groups=0;
   using(var writer=new StreamWriter(new FileStream(Path.Combine(output,"resources.jsonl"),FileMode.CreateNew))){
    foreach(var pair in result.Resources.OrderBy(p=>p.Key,StringComparer.Ordinal)){
     object placement=null;
     if(pair.Key.EndsWith(".lot",StringComparison.OrdinalIgnoreCase)){
      var g=PlacementSourceGraph.Build(pair.Value);lots++;if(g.complete)completeLots++;records+=g.records.Length;
      // Do not count arbitrary corrupt header words as recoverable records.
      if(g.headerWords.Length==25&&g.declaredCountWord>=0&&g.declaredCountWord<=(pair.Value.Length-100)/8)declaredRecords+=g.declaredCountWord;
      placement=new{kind="LOT",g.complete,g.sourceEnd,g.declaredCountWord,recovered=g.records.Length,g.unresolvedRecordHeaderAvailable,g.unresolvedIndexWord,g.unresolvedTypeWord,g.unresolvedTailLength,g.terminalRecordCandidate};
     }else if(pair.Key.EndsWith(".gpl",StringComparison.OrdinalIgnoreCase)){
      gpls++;
      try{
       var g=GplSourceGraph.Build(OtherResources.Build(pair.Value));if(g.completeFramed)completeGpls++;if(g.firstGroupPrefixCandidate!=null)extendedPrefixes++;groups+=g.groups.Length;
       placement=new{kind="GPL",g.simpleFramed,g.completeFramed,g.sourceEnd,g.declaredGroupsWord,g.counterWords,groups=g.groups.Length,activationShapes=g.groups.Sum(v=>v.activationShapes.Length),lifeAreas=g.groups.Sum(v=>v.lifeAreas.Length),lifeShapes=g.groups.Sum(v=>v.lifeAreas.Sum(a=>a.shapes.Length)),killShapes=g.groups.Sum(v=>v.killShapes.Length),firstPrefixChildren=g.firstGroupPrefixCandidate?.children.Length};
      }catch(Exception e) when(e is InvalidDataException||e is OverflowException){placement=new{kind="GPL",error=e.Message};}
     }
     writer.WriteLine(JsonSerializer.Serialize(new{path=pair.Key,arcType=result.ResourceTypes.TryGetValue(pair.Key,out uint type)?type.ToString("x8"):null,bytes=pair.Value.Length,
      sha256=Convert.ToHexString(SHA256.HashData(pair.Value)).ToLowerInvariant(),placement}));
    }
   }
   var summary=new{stage,region=joints==null?(int?)null:region,seedArchives=seeds.Select(p=>Corpus.Relative(root,p)).OrderBy(p=>p,StringComparer.Ordinal).ToArray(),
    resources=result.Resources.Count,result.Opaque,result.Edges,result.Resolved,result.Unresolved,result.Ambiguous,result.CandidateMatches,result.HashLookups,result.HashCandidateReports,
    result.ArchiveReadFailures,result.EmptySeedArchives,result.DecoderIssues,result.VerifiedIdentities,result.IndexBuilt,result.IndexComplete,result.KnownEdgesClosed,
    result.PathCandidateReports,result.PathCandidateUnique,result.PathCandidateAmbiguous,result.PathCandidateMissing,
    result.RegionScoped,result.GplGlobal,result.GplGlobalResolved,result.GplSelected,result.GplSelectedResolved,result.GplOtherRegion,result.GplUnassigned,result.GplOtherStage,result.GplOutsideGrid,
    lots,completeLots,records,declaredRecords,gpls,completeGpls,extendedPrefixes,groups,
    scope="Top-level PC ARC directory; known-edge closure only, not complete stage decoding or Unity projection"};
   using(var writer=new StreamWriter(new FileStream(Path.Combine(output,"summary.json"),FileMode.CreateNew)))writer.WriteLine(JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
   using(var writer=new StreamWriter(new FileStream(Path.Combine(output,"references.txt"),FileMode.CreateNew)))writer.Write(result.Report.Replace(root,"<nativePC>",StringComparison.OrdinalIgnoreCase));
   Console.WriteLine(result.Summary);Console.WriteLine(result.RegionReport);
   return result.KnownEdgesClosed?0:1;
  }
  // Independently generated synthetic ARCC fixtures (standard Blowfish ECB,
  // little-endian words, zlib/Adler-32). No original game payloads.
  const string RootArc="QVJDQwcAAQBOIVSEhr2b+fI4OyfgQ48buLSA5ukWq4OMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbUCetH80W4BgKWtPm3d/Lh3gHhtnZwC1w3TsknHZ7YzQ8PbVK1Ob6JgwI6mdPPYW2ji5w0ix7j9wohiOhycaFx4rzg6FVcdgB";
  const string LotArc="QVJDQwcAAQBOIVSEhr2b+fI4OyfgQ48bb1/yWkH266wHuZH873OSQYyluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbtxiPHu/HKgbLD/9IqTOGaS/0nNTd7duTruTqQqVa+3N1LDSmQWdfSEif5uKqeM7AyiF1JclxVWFxtPiwDvyx5g==";
  const string ObjArc="QVJDQwcAAQBIkpB47cZg4a/V5J2IsRJ4Mg4/F5oLeG2MpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXb8J8DAb8tRptoGSrPM3XztkIGDXsEGtGdMmkSP7VzAx3P/JZ08X7S/ZNXS7B0HOapN53leVF41KE=";
  const string TexArc="QVJDQwcAAQBbhh53MbIW2N1uiG3iU8IRjKW5M0XnBduMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbLsxu1j25uEUhy9RvpSUL5p7RMWJnJC2HAP7wdrrx714=";
  const string ConflictArc="QVJDQwcAAQBbhh53MbIW2N1uiG3iU8IRjKW5M0XnBduMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbk4CSkQB8xPtcOaOs9IY5iI68osLFmnW8NMneTnT9aIFUoqg2U5sMVg==";
  const string MultiArc="QVJDQwcABABbhh53MbIW2N1uiG3iU8IRjKW5M0XnBduMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbLsxu1j25uEWyZoyNFXw+UluGHncxshbY3W6IbeJTwhGMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbjKW5M0XnBdv9wRjgWolLUnjkRFrk1RRnW4YedzGyFtjdboht4lPCEYyluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF2y7MbtY9ubhFeFm8NKYR2XYQX/zhRZW1Xd1uiG3iU8IRjKW5M0XnBduMpbkzRecF24yluTNF5wXbjKW5M0XnBduMpbkzRecF24yluTNF5wXbk4CSkQB8xPt0VLeUAvCUE57RMWJnJC2HAP7wdrrx715RaUdr1B/rinFzlJLIqjcEntExYmckLYcA/vB2uvHvXs+NOuCWQI5yUnA6qRnwwZ9+xRD3pggj1g==";
  internal static int SelfTest(){
   string dir=Path.Combine(Path.GetTempPath(),"unitymt-stage-closure-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(dir);
   try{
    string Write(string name,string content){string path=Path.Combine(dir,name+".arc");File.WriteAllBytes(path,Convert.FromBase64String(content));return path;}
    string multi=Write("multi",MultiArc);
    var full=new Arc(File.ReadAllBytes(multi));
    var copies=Arc.ReadExactCopies(multi,"tex/synthetic",0x241f5debu,1024).ToArray();
    Check(copies.Length==2&&copies.All(x=>x.SequenceEqual(new byte[]{84,69,88,0})),"Targeted read preserves duplicate exact typed copies");
    Check(full.Entries.Where(e=>e.Type==0x241f5debu&&e.Path=="tex/synthetic").Select(full.Read).Zip(copies,(x,y)=>x.SequenceEqual(y)).All(x=>x),"Whole and targeted read parity");
    Check(Arc.ReadExactCopies(multi,"tex/Synthetic",0x241f5debu,1024).Single().Length==9,"Case sibling not collapsed");
    Check(Arc.ReadExactCopies(multi,"tex/synthetic",0x2749c8a8u,1024).Single()[0]==77,"Type sibling not collapsed");
    Check(!Arc.ReadExactCopies(multi,"tex/SYNTHETIC",0x241f5debu,1024).Any(),"Absent exact identity");
    bool budget=false;try{Arc.ReadExactCopies(multi,"tex/synthetic",0x241f5debu,3).ToArray();}catch(InvalidDataException){budget=true;}Check(budget,"Targeted payload budget");
    var truncated=File.ReadAllBytes(multi);File.WriteAllBytes(multi,truncated.Take(truncated.Length-1).ToArray());
    bool shortArc=false;try{Arc.ReadExactCopies(multi,"tex/synthetic",0x241f5debu,1024).ToArray();}catch(InvalidDataException){shortArc=true;}Check(shortArc,"Incomplete archive directory cannot grant closure");
    File.Delete(multi);
    string seed=Write("root",RootArc);Write("lot",LotArc);Write("obj",ObjArc);string tex=Write("tex",TexArc);string duplicate=Write("copy",TexArc);
    StageSourceGraph.Result Collect()=>StageSourceGraph.Collect(dir,new[]{seed},new Dictionary<string,byte[]>(),null);
    var result=Collect();
    Check(result.KnownEdgesClosed&&result.Resources.Count==4&&result.Edges==3&&result.Resolved==3&&result.VerifiedIdentities==3,"GPL -> LOT -> OMPP -> TEX closure including equal duplicate");
    File.Delete(tex);File.Delete(duplicate);result=Collect();
    Check(!result.KnownEdgesClosed&&result.Unresolved==1&&result.Resources.Count==3,"Missing terminal dependency");
    Write("tex",TexArc);duplicate=Write("copy",ConflictArc);
    bool conflict=false;try{Collect();}catch(InvalidDataException){conflict=true;}Check(conflict,"Divergent copies reject closure");
    File.Delete(duplicate);string corrupt=Path.Combine(dir,"broken.arc");File.WriteAllBytes(corrupt,new byte[]{1,2,3});
    result=Collect();Check(!result.IndexComplete&&!result.KnownEdgesClosed&&result.Resources.Count==1,"Incomplete index never publishes target");
    Console.WriteLine("PASS targeted ARC reads and synthetic stage dependency chain, identical copies, missing target, conflicting copies and incomplete index");
    return 0;
   }finally{Directory.Delete(dir,true);}
  }
 }
}
