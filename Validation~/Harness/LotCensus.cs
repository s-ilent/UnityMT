using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace UnityMT.Validation {

// LOT structural coverage, independent of Layout.Supported (projection eligibility).
// Exact ARC ID filter is a census scope, not a new dispatch rule.
internal static class LotCensus {
  const uint LotType = 0x15302ef4;
  static bool DataError(Exception e) => e is InvalidDataException || e is IOException ||
    e is OverflowException || e is ArgumentException || e is IndexOutOfRangeException;
  static void Inc(Dictionary<string,long> m,string k,long n=1) {
    m[k]=m.TryGetValue(k,out long old)?old+n:n;
  }

  // Explain the shipped graph's stop at its existing boundary; never search ahead.
  internal static string Stop(byte[] bytes, PlacementSourceGraph g) {
    if(g.headerWords.Length!=25)return "unsupported-envelope";
    if(g.complete)return "complete";
    uint declared=unchecked((uint)g.declaredCountWord);
    int i=g.records.Length,o=g.sourceEnd;
    if((uint)i==declared)return "trailing-bytes";
    if(i>=30000)return "record-budget";
    if(o>bytes.Length-8)return "truncated-record-header";
    var b=new Bin(bytes);
    if(!Layout.ValidRecordId(b.U32(o),i==0?-1:g.records[i-1].index))return "invalid-placement-id-order";
    uint type=b.U32(o+4);
    if(!Layout.TrySourceRecordLayout(b,o,type,out int size,out int name,out int transform))
      return type==2?"invalid-npc-record-framing":"unknown-record-type";
    if(o>bytes.Length-size)return "truncated-known-record";
    if(!Layout.ValidSourceRecordIdentity(b,o,type,size,name,b.Text(o+name,Layout.SourceNameSize(type))))
      return "invalid-known-record-identity";
    return "unexplained-stop";
  }

  internal static int Run(Dictionary<string,List<string>> opt) {
    string root=Opts.Root(opt),output=Opts.Get(opt,"out",null),section=Opts.Get(opt,"section","all");
    int limit=Opts.Int(opt,"limit",0);
    if(string.IsNullOrWhiteSpace(output)||limit<0)throw new ArgumentException("Require --out and nonnegative --limit");
    if(!Directory.Exists(root))throw new DirectoryNotFoundException("Client root not found");
    var files=Corpus.Enumerate(root,section);
    int selected=limit==0?files.Count:Math.Min(files.Count,limit);
    Directory.CreateDirectory(output);
    long readable=0,empty=0,archiveFailures=0,entries=0,target=0,readFailures=0,wrongMagic=0,
      rejected=0,complete=0,partial=0,envelope=0,projectable=0,declared=0,recovered=0,opaqueTailBytes=0;
    var stops=new Dictionary<string,long>(StringComparer.Ordinal);
    var recordTypes=new Dictionary<string,long>(StringComparer.Ordinal);
    var headerSlots=new Dictionary<string,long>(StringComparer.Ordinal);
    var terminalCandidates=new Dictionary<string,long>(StringComparer.Ordinal);
    using(var writer=new StreamWriter(Path.Combine(output,"lot-census.jsonl"))) {
      void Emit(object row)=>writer.WriteLine(JsonSerializer.Serialize(row));
      for(int f=0;f<selected;f++) {
        string file=files[f],archive=Corpus.Relative(root,file);
        Arc arc;
        try {
          // Index-first: skip decompressing archives containing no target resource.
          if(new FileInfo(file).Length==0){empty++;continue;}
          var index=Arc.ReadIndex(file);
          entries+=index.Count;
          if(!index.Any(e=>e.Type==LotType)){readable++;continue;}
          arc=new Arc(File.ReadAllBytes(file));readable++;
        }catch(Exception e) when(DataError(e)){
          archiveFailures++;Emit(new{kind="archive-error",archive,error=e.Message});continue;
        }
        for(int ordinal=0;ordinal<arc.Entries.Count;ordinal++){
          var entry=arc.Entries[ordinal];if(entry.Type!=LotType)continue;target++;
          byte[] b;
          try{b=arc.Read(entry);}catch(Exception e) when(DataError(e)){
            readFailures++;Emit(new{kind="payload-error",archive,ordinal,path=entry.Path,error=e.Message});continue;
          }
          if(b.Length<4||b[0]!=108||b[1]!=111||b[2]!=116||b[3]!=0){
            wrongMagic++;Emit(new{kind="non-lot-signature",archive,ordinal,path=entry.Path,bytes=b.Length});continue;
          }
          PlacementSourceGraph g;
          try{g=PlacementSourceGraph.Build(b);}catch(Exception e) when(DataError(e)){
            rejected++;Emit(new{kind="graph-error",archive,ordinal,path=entry.Path,error=e.Message});continue;
          }
          if(g.headerWords.Length!=25)envelope++;else if(g.complete)complete++;else partial++;
          bool supported=false;string projectionError=null;
          try{supported=new Layout(b).Supported;}catch(Exception e) when(DataError(e)){projectionError=e.Message;}
          if(supported)projectable++;
          uint? count=g.headerWords.Length==25?unchecked((uint)g.declaredCountWord):(uint?)null;
          if(count.HasValue)declared+=count.Value;
          recovered+=g.records.Length;
          int? end=g.headerWords.Length==25?g.sourceEnd:(int?)null;
          int tail=end.HasValue?b.Length-end.Value:b.Length;opaqueTailBytes+=tail;
          string reason=Stop(b,g);
          uint? stopType=null,stopIndex=null;int? terminalBytes=null;
          if(!g.complete&&end.HasValue&&g.records.Length<count.GetValueOrDefault()&&end.Value<=b.Length-8){
            var bin=new Bin(b);stopIndex=bin.U32(end.Value);stopType=bin.U32(end.Value+4);
            // Only a final declared record has an EOF-bounded size candidate. This is
            // NOT a proven size (trailing data may exist), and cannot grant framing.
            if(g.terminalRecordCandidate){
              terminalBytes=tail;Inc(terminalCandidates,$"{stopType}:{tail}");
            }
          }
          Inc(stops,reason+(stopType.HasValue?":"+stopType.Value:""));
          var groups=g.records.GroupBy(r=>(r.type,r.length)).Select(v=>new{
            type=v.Key.type,length=v.Key.length,count=v.Count(),
            nonfinite=v.Count(r=>r.transformCandidate==null)}).ToArray();
          foreach(var v in groups)Inc(recordTypes,$"{v.type}:{v.length}",v.count);
          if(count.HasValue)for(int slot=0;slot<22;slot++){
            uint n=unchecked((uint)g.headerWords[2+slot]);if(n!=0)Inc(headerSlots,slot.ToString(),n);
          }
          Emit(new{kind="lot",archive,ordinal,path=entry.Path,bytes=b.Length,version=g.version,
            sha256=Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant(),headerWords=g.headerWords,
            declared=count,recovered=g.records.Length,sourceComplete=g.complete,sourceEnd=end,
            unresolvedTailBytes=tail,reason,stopType,stopIndex,terminalBytesCandidate=terminalBytes,
            projectionEligible=supported,projectionError,recordGroups=groups});
        }
        if((f+1)%1000==0)Console.Error.WriteLine($"LOT census: {f+1}/{selected} archives");
      }
    }
    var summary=new{section,limit,enumeratedArchives=files.Count,selectedArchives=selected,
      readableArchives=readable,emptyArchives=empty,archiveFailures,entries,target,readFailures,
      wrongMagic,rejected,envelope,complete,partial,projectable,declared,recovered,opaqueTailBytes,
      stops,recordTypes,headerSlots,terminalCandidates};
    File.WriteAllText(Path.Combine(output,"lot-census-summary.json"),JsonSerializer.Serialize(summary,
      new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"LOT type entries {target}; source complete {complete}; partial {partial}; projection eligible {projectable}");
    return archiveFailures!=0||readFailures!=0||rejected!=0?1:0;
  }
}
}
