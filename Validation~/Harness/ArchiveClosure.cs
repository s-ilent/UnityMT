using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace UnityMT.Validation {

// Read-only closure of supported archive containers. No extraction or new wire codec.
internal static class ArchiveClosure {
  const uint ArchiveType=0x73850d05;
  const long MiB=1024L*1024;
  const long MaxRootBytes=512*MiB, MaxLiveEstimate=1024*MiB;
  const long MaxPayloadBytes=256*MiB, MaxWorkPerRoot=4096*MiB;
  const int MaxEntriesPerRoot=1000000, MaxDepth=8;
  sealed class Counts {
    public long entries,declaredArchiveType,examined,unexamined,readFailures,archiveSignatures,nonArchive,unresolved;
  }
  static readonly JsonSerializerOptions Json=new JsonSerializerOptions{IncludeFields=true};
  static bool DataError(Exception e)=>e is IOException||e is InvalidDataException||
    e is OverflowException||e is ArgumentException||e is IndexOutOfRangeException;
  static string Type(uint x)=>"0x"+x.ToString("x8");
  static string Magic(byte[] b){
    if(b.Length<4||b[0]!=65||b[1]!=82||b[2]!=67)return null;
    return b[3]==67?"ARCC":b[3]==83?"ARCS":b[3]==0?"ARC":null;
  }
  static int? Version(byte[] b)=>b.Length>=6?b[4]|b[5]<<8:(int?)null;
  static int? Count(byte[] b)=>b.Length>=8?b[6]|b[7]<<8:(int?)null;
  static string HeaderStatus(byte[] b){
    string magic=Magic(b);
    if(magic==null)return "not-archive-signature";
    if(b.Length<8)return "truncated-header";
    if(magic!="ARCC"||Version(b)!=7)return "unsupported-profile";
    return "supported-profile";
  }
  // Synthetic header guards only; no claim of encrypted payload parity.
  internal static int SelfTest(){
    void Check(bool pass,string label){if(!pass)throw new InvalidDataException(label);}
    byte[] empty={65,82,67,67,7,0,0,0};
    Check(HeaderStatus(empty)=="supported-profile"&&new Arc(empty).Entries.Count==0,"Empty encrypted archive");
    var bad=(byte[])empty.Clone();bad[6]=1;
    bool rejected=false;try{new Arc(bad);}catch(InvalidDataException){rejected=true;}
    Check(rejected,"Truncated table rejected");
    bad=(byte[])empty.Clone();bad[4]=8;Check(HeaderStatus(bad)=="unsupported-profile","Other revision");
    bad=(byte[])empty.Clone();bad[3]=0;Check(HeaderStatus(bad)=="unsupported-profile","Plain archive");
    bad[3]=83;Check(HeaderStatus(bad)=="unsupported-profile","ARCS archive");
    Check(HeaderStatus(new byte[]{65,82,67,67})=="truncated-header","Truncated header");
    Check(Magic(new byte[]{0,65,82,67,67})==null,"No embedded signature scan");
    Console.WriteLine("PASS archive header classification and empty/truncated ARCC guards");
    return 0;
  }

  internal static int Run(Dictionary<string,List<string>> opt){
    string root=Opts.Root(opt),output=Opts.Get(opt,"out",null),section=Opts.Get(opt,"section","all");
    string mode=Opts.Get(opt,"mode","all");
    int limit=Opts.Int(opt,"limit",0);
    if(string.IsNullOrWhiteSpace(output)||limit<0||(mode!="all"&&mode!="typed"))
      throw new ArgumentException("Require --out, nonnegative --limit, --mode all or typed");
    if(!Directory.Exists(root))throw new DirectoryNotFoundException("Client root not found");
    var files=Corpus.Enumerate(root,section);
    int selected=limit==0?files.Count:Math.Min(limit,files.Count);
    Directory.CreateDirectory(output);
    var counts=new SortedDictionary<(int depth,uint type),Counts>();
    var statuses=new SortedDictionary<string,long>(StringComparer.Ordinal);
    var signatures=new SortedDictionary<string,long>(StringComparer.Ordinal);
    var digests=new HashSet<string>(StringComparer.Ordinal);
    long readable=0,empty=0,rootRejected=0,rootBudget=0,nestedOpened=0,nestedRejected=0,
      nestedUnsupported=0,nestedBudget=0,typedMismatch=0,readFailures=0,unexamined=0,
      rootEntries=0,nestedEntries=0,expandedBytes=0;
    int deepest=0;
    void Inc(IDictionary<string,long> map,string k){map[k]=map.TryGetValue(k,out long v)?v+1:1;}
    using(var writer=new StreamWriter(Path.Combine(output,"archive-closure.jsonl"))){
      void Emit(object row)=>writer.WriteLine(JsonSerializer.Serialize(row,Json));
      for(int f=0;f<selected;f++){
        string path=files[f],archive=Corpus.Relative(root,path);
        long work=0;int indexed=0;
        void Walk(Arc arc,int depth,int[] chain,long ancestors){
          indexed+=arc.Entries.Count;deepest=Math.Max(deepest,depth);
          if(depth==0)rootEntries+=arc.Entries.Count;else nestedEntries+=arc.Entries.Count;
          for(int ordinal=0;ordinal<arc.Entries.Count;ordinal++){
            var e=arc.Entries[ordinal];
            var key=(depth,e.Type);
            if(!counts.TryGetValue(key,out var stats))counts.Add(key,stats=new Counts());
            stats.entries++;
            bool typed=e.Type==ArchiveType;if(typed)stats.declaredArchiveType++;
            int[] child=chain.Append(ordinal).ToArray();
            // Ordinal chain identifies occurrences, even when paths or bytes repeat.
            void Row(string status,string magic=null,int? version=null,int? declared=null,string digest=null,string error=null){
              Inc(statuses,status);
              Emit(new{archive,ordinals=child,depth=depth+1,path=e.Path,arcType=Type(e.Type),
                offset=e.Offset,compressedBytes=e.Compressed,declaredBytes=e.Size,
                status,magic,version,declaredEntries=declared,sha256=digest,error});
            }
            if(mode=="typed"&&depth==0&&!typed){stats.unexamined++;unexamined++;continue;}
            // Bound allocation estimate (ancestor snapshots plus the two compressed buffers
            // and output), and cumulative work. Not a measured peak process RSS.
            long cost=2L*e.Compressed+e.Size;
            if(e.Size>MaxPayloadBytes||cost>MaxLiveEstimate-ancestors||cost>MaxWorkPerRoot-work){
              stats.unexamined++;unexamined++;Row("payload-budget");continue;
            }
            work+=cost;
            byte[] b;
            try{b=arc.Read(e);}catch(Exception ex) when(DataError(ex)){
              stats.readFailures++;readFailures++;Row("payload-read-failed",error:ex.GetType().Name);continue;
            }
            stats.examined++;expandedBytes+=b.Length;
            string magic=Magic(b);
            if(magic==null){
              stats.nonArchive++;
              if(typed){typedMismatch++;stats.unresolved++;Row("declared-archive-without-signature");}
              else if(depth>0)Row("leaf");
              continue;
            }
            stats.archiveSignatures++;Inc(signatures,magic);
            string digest=Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
            digests.Add(digest);
            int? version=Version(b),declared=Count(b);
            string status=HeaderStatus(b);
            if(status=="truncated-header"){
              nestedRejected++;stats.unresolved++;Row(status,magic,version,declared,digest);continue;
            }
            if(status!="supported-profile"){
              nestedUnsupported++;stats.unresolved++;Row(status,magic,version,declared,digest);continue;
            }
            if(depth>=MaxDepth||declared.GetValueOrDefault()>MaxEntriesPerRoot-indexed){
              nestedBudget++;stats.unresolved++;Row("container-budget",magic,version,declared,digest);continue;
            }
            Arc nested;
            try{nested=new Arc(b);}catch(Exception ex) when(DataError(ex)){
              nestedRejected++;stats.unresolved++;Row("directory-rejected",magic,version,declared,digest,ex.GetType().Name);continue;
            }
            nestedOpened++;Row("container-opened",magic,version,declared,digest);
            Walk(nested,depth+1,child,ancestors+b.Length);
          }
        }
        try{
          long length=new FileInfo(path).Length;
          if(length==0){empty++;continue;}
          if(length>MaxRootBytes){rootBudget++;Emit(new{archive,status="root-budget",bytes=length});continue;}
          byte[] b=File.ReadAllBytes(path);
          if(b.LongLength>MaxRootBytes){rootBudget++;Emit(new{archive,status="root-budget",bytes=b.LongLength});continue;}
          if(HeaderStatus(b)!="supported-profile"){
            rootRejected++;Emit(new{archive,status="root-profile-rejected",magic=Magic(b),version=Version(b),declaredEntries=Count(b)});continue;
          }
          Arc arc;
          try{arc=new Arc(b);}catch(Exception ex) when(DataError(ex)){
            rootRejected++;Emit(new{archive,status="root-directory-rejected",error=ex.GetType().Name});continue;
          }
          readable++;
          Walk(arc,0,Array.Empty<int>(),b.LongLength);
        }catch(IOException ex){
          // Root file access failures; traversal errors above are handled per payload.
          rootRejected++;Emit(new{archive,status="root-io-failed",error=ex.GetType().Name});
        }catch(UnauthorizedAccessException ex){
          rootRejected++;Emit(new{archive,status="root-io-failed",error=ex.GetType().Name});
        }
        if((f+1)%500==0)Console.Error.WriteLine($"Archive closure: {f+1}/{selected} roots");
      }
    }
    var rows=counts.Select(k=>new{depth=k.Key.depth,arcType=Type(k.Key.type),counts=k.Value}).ToArray();
    Bin.Require(selected==readable+empty+rootRejected+rootBudget,"Root accounting mismatch");
    foreach(var row in rows){
      var v=row.counts;
      Bin.Require(v.entries==v.examined+v.unexamined+v.readFailures&&
        v.examined==v.archiveSignatures+v.nonArchive,"Entry accounting mismatch");
    }
    Bin.Require(rootEntries+nestedEntries==rows.Sum(r=>r.counts.entries),"Depth accounting mismatch");
    Bin.Require(rows.Sum(r=>r.counts.archiveSignatures)==nestedOpened+nestedRejected+nestedUnsupported+nestedBudget,"Container accounting mismatch");
    bool selectedScopeClosed=mode=="all"&&rootRejected==0&&rootBudget==0&&readFailures==0&&unexamined==0&&
      nestedRejected==0&&nestedUnsupported==0&&nestedBudget==0&&typedMismatch==0;
    var summary=new{section,mode,limit,enumeratedArchives=files.Count,selectedArchives=selected,
      readableArchives=readable,emptyArchives=empty,rootRejected,rootBudget,rootEntries,nestedEntries,
      nestedOpened,nestedRejected,nestedUnsupported,nestedBudget,typedMismatch,readFailures,unexamined,
      deepestOpenedDepth=deepest,expandedBytes,uniqueArchiveSignatureDigests=digests.Count,
      selectedScopeClosed,signatures,statuses,
      budgets=new{MaxRootBytes,MaxPayloadBytes,MaxLiveEstimate,MaxWorkPerRoot,MaxEntriesPerRoot,MaxDepth},
      types=rows};
    File.WriteAllText(Path.Combine(output,"archive-closure-summary.json"),JsonSerializer.Serialize(summary,
      new JsonSerializerOptions{IncludeFields=true,WriteIndented=true}));
    Console.WriteLine($"Root entries {rootEntries}; nested entries {nestedEntries}; opened {nestedOpened}; unresolved {nestedRejected+nestedUnsupported+nestedBudget}; selected scope closed {selectedScopeClosed}");
    return rootRejected!=0||readFailures!=0||nestedRejected!=0?1:0;
  }
}
}
