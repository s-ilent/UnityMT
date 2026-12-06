using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
namespace UnityMT {
 // Opt-in collection of source resources, not an assertion that the game graph is fully understood.
 internal static class StageSourceGraph {
  internal sealed class Result {
   internal readonly Dictionary<string,byte[]> Resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
   internal readonly HashSet<string> Archives=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   internal readonly List<string> Notes=new List<string>();
   internal int Edges,Resolved,Unresolved,Ambiguous,CandidateMatches,Opaque,HashLookups,HashCandidateReports;
   internal string Summary=>$"Source graph: {Resources.Count} resources; {Opaque} opaque; {Resolved}/{Edges} reference groups have a unique collected match ({CandidateMatches} candidate); {Unresolved} unresolved; {Ambiguous} ambiguous. {HashLookups} hash lookups; {HashCandidateReports} candidate-only reports. {Archives.Count} archives read.";
   internal string Report=>Summary+"\n"+string.Join("\n",Notes);
  }
  // Limit transient memory and runaway dependency chains. No files are written by this pass.
  const int MaxResources=20000;const long MaxBytes=1024L*1024*1024;
  internal static Result Collect(string rom,IEnumerable<string> seedArchives,Dictionary<string,byte[]> existing,StageJoints.Region region){
   var result=new Result();var queue=new Queue<string>();var processed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var indexed=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);var stems=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);var conflicts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var arcTypes=new Dictionary<string,uint>(StringComparer.OrdinalIgnoreCase);long bytes=0;
   string Stem(string key){string s=key.Substring(0,key.Length-Path.GetExtension(key).Length);int i=s.LastIndexOf(".res_",StringComparison.OrdinalIgnoreCase);return key.EndsWith(".mtres",StringComparison.OrdinalIgnoreCase)&&i>=0?s.Substring(0,i):s;}
   void Register(string key,byte[] data,uint? arcType=null){key=ImportPaths.SafeRelative(key);if(arcType.HasValue){if(arcTypes.TryGetValue(key,out uint priorType)&&priorType!=arcType.Value){conflicts.Add(key);result.Notes.Add("Conflicting ARC type IDs: "+key);}else arcTypes[key]=arcType.Value;}if(result.Resources.TryGetValue(key,out var prior)){if(!ArchiveTools.Equal(prior,data)){conflicts.Add(key);result.Notes.Add("Conflicting payload: "+key);}return;}if(result.Resources.Count>=MaxResources||bytes+data.LongLength>MaxBytes)throw new InvalidOperationException("Source graph resource/memory budget exceeded; no additional resources written.");result.Resources.Add(key,data);bytes+=data.LongLength;queue.Enqueue(key);string stem=Stem(key);if(!stems.TryGetValue(stem,out var list))stems[stem]=list=new List<string>();list.Add(key);if(key.EndsWith(".mtres",StringComparison.OrdinalIgnoreCase))result.Opaque++;}
   bool Expected(Exception e)=>e is IOException||e is InvalidDataException||e is OverflowException||e is System.Text.DecoderFallbackException||e is UnauthorizedAccessException;
   void Progress(string message){if(EditorUtility.DisplayCancelableProgressBar("UnityMT source graph",message,0.5f))throw new OperationCanceledException("Source graph collection cancelled; no additional resources written.");}
   bool ReadArchive(string path,string onlyStem=null){
    try{if(!File.Exists(path)||new FileInfo(path).Length==0)return false;
     var a=new Arc(File.ReadAllBytes(path));result.Archives.Add(path);bool found=false;
     foreach(var e in a.Entries){
      if(onlyStem!=null&&!string.Equals(e.Path,onlyStem,StringComparison.OrdinalIgnoreCase))continue;
      found=true;var data=a.Read(e);string ext=Arc.Extension(data,e.Type);Register(e.Path+ext+(ext.StartsWith(".res_",StringComparison.Ordinal)?".mtres":""),data,e.Type);
     }
     return found;
    }catch(Exception e) when(Expected(e)){result.Notes.Add("Archive collection issue: "+path+": "+e.Message);return false;}
   }
   // This reader must not register or queue anything. The hash caller first
   // proves every indexed occurrence is available and byte-identical.
   IEnumerable<byte[]> ReadHashCopies(string path,string stem,uint type){
    var info=new FileInfo(path);
    if(!info.Exists||info.Length==0)throw new InvalidDataException("Indexed hash archive missing or empty");
    if(info.Length>512L*1024*1024)throw new InvalidDataException("Hash archive budget exceeded");
    var arc=new Arc(File.ReadAllBytes(path));result.Archives.Add(path);
    foreach(var e in arc.Entries){
     if(e.Type!=type||!string.Equals(e.Path,stem,StringComparison.Ordinal))continue;
     if(e.Size>256*1024*1024||e.Compressed<0||e.Compressed>256*1024*1024)throw new InvalidDataException("Hash payload budget exceeded");
     yield return arc.Read(e);
    }
   }
   // Index directory tables lazily; a later hash request can require a second pass.
   bool built=false,hashBuilt=false;var hashIndex=new HashedResourceIndex();
   void BuildIndex(bool hashes=false){
    if(built&&(!hashes||hashBuilt))return;
    bool paths=!built,addHashes=hashes&&!hashBuilt;int i=0;
    foreach(var file in Directory.EnumerateFiles(rom,"*.arc",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
     if((i++&127)==0)Progress((addHashes?"Indexing typed archive hashes (":"Indexing archive directories (")+i+")");
     try{
      if(new FileInfo(file).Length==0)continue;
      foreach(var entry in Arc.ReadIndex(file)){
       if(paths){if(!indexed.TryGetValue(entry.Path,out var list))indexed[entry.Path]=list=new List<string>();if(!list.Contains(file))list.Add(file);}
       if(addHashes)hashIndex.Add(entry.Path,entry.Type,file);
      }
     }catch(Exception e) when(Expected(e)){if(addHashes)hashIndex.MarkIncomplete();result.Notes.Add("Index skipped: "+file+": "+e.Message);}
    }
    built=true;if(addHashes){if(hashIndex.Count==0)hashIndex.MarkIncomplete();hashBuilt=true;}
   }
   var searched=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   string[] Matches(string stem,ResourceReferences.Edge edge)=>stems.TryGetValue(stem,out var list)?list.Where(k=>!conflicts.Contains(k)&&ResourceReferences.Matches(edge,k,arcTypes.TryGetValue(k,out uint id)?(uint?)id:null)).OrderBy(k=>k,StringComparer.OrdinalIgnoreCase).ToArray():Array.Empty<string>();
   var hashReads=new Dictionary<(uint hash,uint type),bool>();
   void ResolveHash(string from,ResourceReferences.Edge edge){
    result.HashLookups++;
    string evidence=edge.Reason+"; source 0x"+edge.Offset.ToString("x")+"+"+edge.Length+"; hash "+SourceTree.Hex(edge.PathHash.Value)+"; type "+(edge.TypeId.HasValue?SourceTree.Hex(edge.TypeId.Value):"unresolved");
    if(edge.LookupOnly)result.HashCandidateReports++;else result.Edges++;
    void Report(string message){result.Notes.Add((edge.LookupOnly?"Candidate-only hash: ":"Hash reference: ")+from+" → "+message+" ("+evidence+")");}
    if(!edge.TypeId.HasValue||edge.PathHash.Value==0){if(!edge.LookupOnly)result.Unresolved++;Report("unresolved pair");return;}
    BuildIndex(true);
    var hits=hashIndex.Find(edge.PathHash.Value,edge.TypeId.Value);var paths=HashedResourceIndex.DistinctPaths(hits);
    if(paths.Length>1){if(!edge.LookupOnly)result.Ambiguous++;Report("ambiguous: "+string.Join(", ",paths.Take(8))+(paths.Length>8?" (more matches)":""));return;}
    if(!hashIndex.Complete||paths.Length==0){if(!edge.LookupOnly)result.Unresolved++;Report(!hashIndex.Complete?"incomplete archive hash index; no target followed":"no exact type/hash match");return;}
    if(edge.LookupOnly){Report(paths[0]+" (unique indexed candidate; not collected)");return;}
    // Check all occurrences of this exact stem/type. The existing conflict
    // guard refuses differing payloads; do not pick a preferred archive.
    var pair=(edge.PathHash.Value,edge.TypeId.Value);
    if(!hashReads.TryGetValue(pair,out bool complete)){
     complete=false;
     try{
      var status=HashedResourceIndex.VerifyCopies(hits,archive=>{
       Progress("Following typed hash: "+paths[0]);
       return ReadHashCopies(archive,paths[0],edge.TypeId.Value);
      },out var canonical);
      if(status==HashedResourceIndex.CopyStatus.ConflictingPayload)
       conflicts.Add(paths[0]+" (same hash/type, different payload)");
      if(status==HashedResourceIndex.CopyStatus.Verified){
       string ext=Arc.Extension(canonical,edge.TypeId.Value);
       Register(paths[0]+ext+(ext.StartsWith(".res_",StringComparison.Ordinal)?".mtres":""),canonical,edge.TypeId.Value);
       complete=true;
      }else Report("copy verification: "+status);
     }catch(Exception e) when(Expected(e)){Report("copy verification failed: "+e.Message);}
     hashReads[pair]=complete;
    }
    if(!complete){result.Unresolved++;Report("one or more indexed copies unavailable: "+paths[0]);return;}
    result.Resolved++;Report(paths[0]+" (unique indexed stem; all copies read)");
   }
   void Resolve(string from,ResourceReferences.Edge edge){if(edge.PathHash.HasValue){ResolveHash(from,edge);return;}string stem;try{stem=ImportPaths.SafeRelative(edge.Path);}catch(InvalidDataException e){result.Notes.Add("Invalid reference from "+from+": "+e.Message);return;}result.Edges++;var hits=Matches(stem,edge);if(hits.Length==0){if(searched.Add(stem)){string direct=Path.Combine(rom,stem+".arc");ReadArchive(direct,stem);BuildIndex();if(indexed.TryGetValue(stem,out var files))foreach(string f in files)if(!string.Equals(f,direct,StringComparison.OrdinalIgnoreCase))ReadArchive(f,stem);}hits=Matches(stem,edge);}
    string evidence=edge.Reason+(edge.Offset>=0?$"; source 0x{edge.Offset:x}+{edge.Length}":"")+(edge.TypeId.HasValue?"; type "+SourceTree.Hex(edge.TypeId.Value):"");
    if(hits.Length==0){result.Unresolved++;result.Notes.Add($"Unresolved {(edge.Candidate?"candidate":"reference")}: {from} → {stem} ({evidence})");}
    else if(hits.Length>1){result.Ambiguous++;result.Notes.Add($"Ambiguous collected matches: {from} → {string.Join(", ",hits)} ({evidence})");}
    else{result.Resolved++;bool candidate=edge.Candidate||edge.TypeId.HasValue&&!arcTypes.ContainsKey(hits[0]);if(candidate)result.CandidateMatches++;result.Notes.Add($"{(candidate?"Candidate match":"Reference match")}: {from} → {hits[0]} ({evidence})");}}
   foreach(var p in existing)Register(p.Key,p.Value);
   foreach(var archive in seedArchives.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){Progress(Path.GetFileName(archive));ReadArchive(archive);}
   if(region!=null){void Seed(string path,string ext){if(!string.IsNullOrEmpty(path))Resolve("Selected SJA region",new ResourceReferences.Edge{Path=path,Reason="Region field",Extensions=string.IsNullOrEmpty(ext)?Array.Empty<string>():new[]{ext}});}Seed(region.Model,".sdl");Seed(region.Light,".sdl");Seed(region.Navigation,".nav");Seed(region.Metadata,null);Seed(region.Sound,null);Seed(region.Effect,null);foreach(var p in region.Collision)Seed(p,".sbc");}
   int count=0;while(queue.Count>0){string key=queue.Dequeue();if(!processed.Add(key)||conflicts.Contains(key))continue;if((count++&63)==0)Progress("Following references: "+count+" / "+result.Resources.Count);ResourceReferences.Result refs;try{refs=ResourceReferences.ReadDetailed(key,result.Resources[key]);}catch(Exception e) when(Expected(e)){result.Notes.Add("Decoder incomplete: "+key+": "+e.Message);continue;}foreach(var issue in refs.Issues)result.Notes.Add("Decoder incomplete: "+key+": "+issue);foreach(var edge in ResourceReferences.GroupForCollection(refs.Edges))Resolve(key,edge);}
   if(conflicts.Count>0)throw new InvalidDataException("Source graph contains conflicting resource payloads: "+string.Join(", ",conflicts.Take(8))+". No additional resources written.");return result;
  }
 }
}
