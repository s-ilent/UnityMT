using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace UnityMT.Validation {
 // Metadata-only top-level ARC directory hash census, with exact OMPP samples.
 internal static class ResourceHashCensus {
  const uint OmppType=0x52650ba4u;
  const long MaxArchiveBytes=512L*1024*1024;
  static bool Expected(Exception e)=>e is IOException||e is InvalidDataException||e is OverflowException||e is UnauthorizedAccessException;
  static string Hex(uint n)=>"0x"+n.ToString("x8");
  internal static int Run(Dictionary<string,List<string>> opt){
   string root=Opts.Root(opt),output=Opts.Get(opt,"out",null);
   int limit=Opts.Int(opt,"limit",0);
   if(string.IsNullOrWhiteSpace(output)||limit<0)throw new ArgumentException("--out and nonnegative --limit required");
   if(!Directory.Exists(root))throw new DirectoryNotFoundException("Client root not found");
   output=Path.GetFullPath(output);
   string rel=Path.GetRelativePath(root,output);
   if(!Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new ArgumentException("Report must be outside client root");
   var files=Corpus.Enumerate(root,"all");int selected=limit==0?files.Count:Math.Min(files.Count,limit);
   var index=new HashedResourceIndex();if(selected!=files.Count||selected==0)index.MarkIncomplete();
   var targets=new List<string>();int empty=0,indexErrors=0,readable=0,sourceErrors=0,sourceExcluded=0,framed=0;
   long entries=0,omppEntries=0,seenOmpp=0;
   var counts=new SortedDictionary<string,long>(StringComparer.Ordinal);
   void Inc(string status){counts[status]=counts.TryGetValue(status,out long n)?n+1:1;}
   Directory.CreateDirectory(output);
   using var stream=new FileStream(Path.Combine(output,"resource-hash-census.jsonl"),FileMode.CreateNew,FileAccess.Write);
   using var writer=new StreamWriter(stream);
   void Emit(object row)=>writer.WriteLine(JsonSerializer.Serialize(row));
   for(int i=0;i<selected;i++){
    string file=files[i],archive=Corpus.Relative(root,file);
    try{
     if(new FileInfo(file).Length==0){empty++;continue;}
     var list=Arc.ReadIndex(file);readable++;entries+=list.Count;
     foreach(var e in list)index.Add(e.Path,e.Type,archive);
     int n=list.Count(e=>e.Type==OmppType);
     if(n>0){targets.Add(file);omppEntries+=n;}
    }catch(Exception e) when(Expected(e)){indexErrors++;index.MarkIncomplete();Emit(new{kind="index-error",archive,error=e.GetType().Name});}
    if((i+1)%500==0)Console.Error.WriteLine($"Hash index {i+1}/{selected}");
   }
   foreach(string file in targets){
    string archive=Corpus.Relative(root,file);
    try{
     if(new FileInfo(file).Length>MaxArchiveBytes){sourceExcluded++;Emit(new{kind="archive-budget",archive});continue;}
     var arc=new Arc(File.ReadAllBytes(file));
     for(int ordinal=0;ordinal<arc.Entries.Count;ordinal++){
      var e=arc.Entries[ordinal];if(e.Type!=OmppType)continue;seenOmpp++;
      if(e.Size!=406||e.Compressed>65536){sourceExcluded++;Emit(new{kind="unsupported-ompp-size-or-budget",archive,ordinal,path=e.Path,bytes=e.Size});continue;}
      ObjectSourceGraph g;
      try{g=ObjectSourceGraph.Build(arc.Read(e));}catch(Exception ex) when(Expected(ex)){sourceErrors++;Emit(new{kind="payload-error",archive,ordinal,path=e.Path,error=ex.GetType().Name});continue;}
      if(g.references.Length!=13){sourceExcluded++;Emit(new{kind="unframed-ompp",archive,ordinal,path=e.Path});continue;}
      framed++;
      void Pair(ObjectSourceReference pair,bool candidate){
       uint hash=unchecked((uint)pair.hashWord),type=unchecked((uint)pair.typeWord);
       var hits=index.Find(hash,type);var paths=HashedResourceIndex.DistinctPaths(hits);
       string status=hash==0?"null":candidate&&!pair.typeMatchesCandidate?"candidate-type-mismatch":
        paths.Length>1?"ambiguous":!index.Complete?"incomplete-index":paths.Length==1?"unique-indexed-stem":"unresolved";
       Inc((candidate?"candidate:":"canonical:")+status);
       Emit(new{kind="pair",archive,ordinal,path=e.Path,objectId=g.idWord,sourceOffset=pair.offset,field=pair.name,hash=Hex(hash),type=Hex(type),
        candidate,expectedType=candidate?Hex(unchecked((uint)pair.expectedTypeWordCandidate)):null,status,distinctStems=paths.Length,archiveOccurrences=hits.Length,matchingStems=paths.Take(8).ToArray()});
      }
      foreach(var pair in g.references)Pair(pair,false);
      foreach(var pair in g.candidateReferences)Pair(pair,true);
     }
    }catch(Exception e) when(Expected(e)){sourceErrors++;Emit(new{kind="archive-error",archive,error=e.GetType().Name});}
   }
   bool sourceComplete=seenOmpp==omppEntries&&sourceErrors==0&&sourceExcluded==0;
   Emit(new{kind="summary",enumeratedArchives=files.Count,selectedArchives=selected,empty,readable,indexErrors,entries,indexedRows=index.Count,indexComplete=index.Complete,
    typedCollisionGroups=index.CollisionGroups,omppEntries,seenOmpp,framed,sourceErrors,sourceExcluded,sourceComplete,counts});
   Console.WriteLine($"Indexed {index.Count}/{entries} rows, {index.CollisionGroups} typed collision groups; OMPP {framed}/{omppEntries} framed; index complete {index.Complete}, source complete {sourceComplete}");
   return index.Complete&&sourceComplete?0:1;
  }
 }
}
