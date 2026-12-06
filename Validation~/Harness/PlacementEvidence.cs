using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace UnityMT.Validation {
 // Read-only targeted placement acquisition. Payload exports, when explicitly
 // requested, remain local and are named by digest, never by archive paths.
 internal static class PlacementEvidence {
  const uint LotType=0x15302ef4,GplType=0x2a37242d;
  const int MaxSamples=512,MaxPayload=8*1024*1024;
  const long MaxSampleBytes=32L*1024*1024,MaxArchive=512L*1024*1024;
  static bool DataError(Exception e)=>e is InvalidDataException||e is IOException||e is OverflowException||e is ArgumentException||e is UnauthorizedAccessException;
  static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
  internal static int Run(Dictionary<string,List<string>> opt){
   string root=Opts.Root(opt),output=Opts.Get(opt,"out",null),section=Opts.Get(opt,"section","rom/stage");
   int perBucket=Opts.Int(opt,"samples-per-bucket",3),limit=Opts.Int(opt,"limit",0);
   bool export=opt.ContainsKey("payloads");
   if(string.IsNullOrWhiteSpace(output)||perBucket<1||perBucket>10||limit<0)throw new ArgumentException("Require --out, --samples-per-bucket 1..10, nonnegative --limit");
   output=Path.GetFullPath(output);string relative=Path.GetRelativePath(root,output);
   if(relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!Path.IsPathRooted(relative))throw new ArgumentException("Output must be outside client root");
   if(Directory.Exists(output)||File.Exists(output))throw new IOException("Output already exists");
   var files=Corpus.Enumerate(root,section);int selected=limit==0?files.Count:Math.Min(limit,files.Count);
   Directory.CreateDirectory(output);if(export)Directory.CreateDirectory(Path.Combine(output,"samples"));
   long lotEntries=0,gplEntries=0,completeLots=0,completeGpls=0,archiveFailures=0,payloadFailures=0,emptyArchives=0,sampleBytes=0;
   int sampled=0;var seen=new HashSet<string>(StringComparer.Ordinal);var buckets=new SortedDictionary<string,int>(StringComparer.Ordinal);
   var sampleCounts=new SortedDictionary<string,int>(StringComparer.Ordinal);
   var samples=new List<object>();var errors=new List<object>();
   void Error(string archive,string stage,Exception e){if(errors.Count<200)errors.Add(new{archive,stage,error=e.Message});}
   using(var report=new StreamWriter(new FileStream(Path.Combine(output,"placement-evidence.jsonl"),FileMode.CreateNew))){
    for(int f=0;f<selected;f++){
     string path=files[f],archive=Corpus.Relative(root,path);Arc arc;
     try{
      var info=new FileInfo(path);if(info.Length==0){emptyArchives++;continue;}
      if(!Arc.ReadIndex(path).Any(e=>e.Type==LotType||e.Type==GplType))continue;
      if(info.Length>MaxArchive)throw new InvalidDataException("Archive budget");
      arc=new Arc(File.ReadAllBytes(path));
     }catch(Exception e) when(DataError(e)){archiveFailures++;Error(archive,"directory",e);continue;}
     for(int i=0;i<arc.Entries.Count;i++){
      var entry=arc.Entries[i];bool lot=entry.Type==LotType;if(!lot&&entry.Type!=GplType)continue;
      if(lot)lotEntries++;else gplEntries++;
      byte[] bytes;try{
       if(entry.Size>MaxPayload||entry.Compressed<0||entry.Compressed>MaxPayload)throw new InvalidDataException("Placement payload budget");
       bytes=arc.Read(entry);
      }catch(Exception e) when(DataError(e)){payloadFailures++;Error(archive,"payload",e);continue;}
      object detail;string bucket=null;bool complete=false;
      try{
       if(lot){
        var g=PlacementSourceGraph.Build(bytes);complete=g.complete;if(complete)completeLots++;
        var reason=LotCensus.Stop(bytes,g);
        string type=g.unresolvedRecordHeaderAvailable?unchecked((uint)g.unresolvedTypeWord).ToString():"none";
        string terminal=g.terminalRecordCandidate?":"+g.unresolvedTailLength:"";
        if(!complete)bucket="LOT:"+reason+":"+type+terminal;
        detail=new{g.version,g.headerWords,g.declaredCountWord,recovered=g.records.Length,g.sourceEnd,g.unresolvedRecordHeaderAvailable,g.unresolvedIndexWord,g.unresolvedTypeWord,g.unresolvedTailLength,g.terminalRecordCandidate,reason};
       }else{
        var g=GplSourceGraph.Build(OtherResources.Build(bytes));complete=g.completeFramed;if(complete)completeGpls++;
        int mask=0;for(int j=1;j<g.counterWords.Length;j++)if(g.counterWords[j]!=0)mask|=1<<(j-1);
        string groupClass=g.declaredGroupsWord<=1?"0-1":g.declaredGroupsWord<=8?"2-8":"9+";
        if(!complete)bucket="GPL:"+mask.ToString("x2")+":"+groupClass+":"+(g.firstGroupPrefixCandidate!=null?"prefix":"unframed");
        detail=new{g.version,g.declaredGroupsWord,g.counterWords,g.sourceEnd,groups=g.groups.Length,firstPrefixChildren=g.firstGroupPrefixCandidate?.children.Length,firstPrefixSlot=g.firstGroupPrefixCandidate?.slot};
       }
      }catch(Exception e) when(DataError(e)){bucket=(lot?"LOT":"GPL")+":graph-error";detail=new{error=e.Message};}
      // Always report every occurrence, even duplicate digests and rejected samples.
      string digest=Digest(bytes);string samplePath=null;
      if(bucket!=null){
       buckets[bucket]=buckets.TryGetValue(bucket,out int n)?n+1:1;
       sampleCounts.TryGetValue(bucket,out int count);
       if(count<perBucket&&sampled<MaxSamples&&bytes.LongLength<=MaxSampleBytes-sampleBytes&&seen.Add(digest)){
        sampled++;sampleBytes+=bytes.Length;sampleCounts[bucket]=count+1;
        if(export){samplePath="samples/"+digest+(lot?".lot":".gpl");using(var fs=new FileStream(Path.Combine(output,samplePath),FileMode.CreateNew))fs.Write(bytes,0,bytes.Length);}
        samples.Add(new{archive,ordinal=i,path=entry.Path,arcType=entry.Type.ToString("x8"),bytes=bytes.Length,sha256=digest,bucket,samplePath,detail});
       }
      }
      report.WriteLine(JsonSerializer.Serialize(new{archive,ordinal=i,path=entry.Path,arcType=entry.Type.ToString("x8"),bytes=bytes.Length,sha256=digest,complete,bucket,detail}));
     }
     if((f+1)%1000==0)Console.Error.WriteLine($"Placement evidence: {f+1}/{selected} archives; {sampled} distinct samples");
    }
   }
   var summary=new{section,limit,enumeratedArchives=files.Count,selectedArchives=selected,emptyArchives,archiveFailures,payloadFailures,lotEntries,gplEntries,completeLots,completeGpls,
    unresolvedLots=lotEntries-completeLots,unresolvedGpls=gplEntries-completeGpls,buckets,sampleCounts,sampled,sampleBytes,export,
    unsampledBuckets=buckets.Keys.Where(k=>!sampleCounts.ContainsKey(k)).ToArray(),errors,
    scopeComplete=selected==files.Count&&selected>0&&archiveFailures==0&&payloadFailures==0,
    budgets=new{MaxSamples,MaxSampleBytes,MaxArchive,MaxPayload,perBucket}};
   using(var w=new StreamWriter(new FileStream(Path.Combine(output,"summary.json"),FileMode.CreateNew)))w.WriteLine(JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
   using(var w=new StreamWriter(new FileStream(Path.Combine(output,"sample-manifest.json"),FileMode.CreateNew)))w.WriteLine(JsonSerializer.Serialize(samples,new JsonSerializerOptions{WriteIndented=true}));
   Console.WriteLine($"LOT {completeLots}/{lotEntries} complete; GPL {completeGpls}/{gplEntries} complete; {sampled} distinct unresolved samples; {sampleBytes} bytes");
   return archiveFailures==0&&payloadFailures==0?0:1;
  }
 }
}
