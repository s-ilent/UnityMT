using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityMT {
 // Opt-in collection of source resources, not an assertion that the game graph is fully understood.
 internal static class StageSourceGraph {
  internal enum GplScope { Global, SelectedCell, OtherRegion, UnassignedCell, OutsideGrid, OtherStage }
  // Source grid is the authority for spatial subdivision ownership. (0,0)
  // is the observed global-layout sentinel, not a cell test. No inferred
  // activation-volume intersection or position-based pruning of global records.
  internal sealed class RegionScope {
   internal readonly int Stage,Region;
   internal readonly StageJoints Joints;
   internal RegionScope(string stage,StageJoints joints,int region){
    if(stage==null||stage.Length!=6||!stage.StartsWith("st",StringComparison.Ordinal)||
     !int.TryParse(stage.Substring(2),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int id))throw new ArgumentException("Expected stNNNN stage ID");
    if(joints==null||region<0||region>=joints.Regions.Length||joints.Diagnostics.Count!=0)throw new ArgumentException("Region scope requires a valid SJA grid");
    Stage=id;Region=region;Joints=joints;
   }
   internal GplScope Classify(int stage,int x,int z){
    if(stage!=Stage)return GplScope.OtherStage;
    if(x==0&&z==0)return GplScope.Global;
    if(x<0||z<0||x>=Joints.Width||z>=Joints.Height)return GplScope.OutsideGrid;
    int cell=Joints.Grid[z*Joints.Width+x];
    if(cell==-1)return GplScope.UnassignedCell;
    if(cell==Region)return GplScope.SelectedCell;
    return GplScope.OtherRegion;
   }
  }
  internal sealed class Result {
   internal readonly Dictionary<string,byte[]> Resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
   internal readonly Dictionary<string,uint> ResourceTypes=new Dictionary<string,uint>(StringComparer.OrdinalIgnoreCase);
   internal readonly HashSet<string> Archives=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   internal readonly List<string> Notes=new List<string>();
   internal int Edges,Resolved,Unresolved,Ambiguous,CandidateMatches,Opaque,HashLookups,HashCandidateReports,ArchiveReadFailures,DecoderIssues,VerifiedIdentities,EmptySeedArchives,PathCandidateReports,PathCandidateUnique,PathCandidateAmbiguous,PathCandidateMissing;
   internal bool IndexBuilt,IndexComplete;
   internal int GplGlobal,GplGlobalResolved,GplSelected,GplSelectedResolved,GplOtherRegion,GplUnassigned,GplOtherStage,GplOutsideGrid;
   internal bool RegionScoped;
   internal bool KnownEdgesClosed=>IndexBuilt&&IndexComplete&&Unresolved==0&&Ambiguous==0&&ArchiveReadFailures==0&&DecoderIssues==0;
   internal string Summary=>$"Source graph: {Resources.Count} resources; {Opaque} opaque; {Resolved}/{Edges} reference groups have a unique collected match ({CandidateMatches} candidate); {Unresolved} unresolved; {Ambiguous} ambiguous. {HashLookups} hash lookups; {HashCandidateReports} hash candidate-only reports; {PathCandidateReports} path candidate-only reports ({PathCandidateUnique} unique, {PathCandidateAmbiguous} ambiguous, {PathCandidateMissing} unavailable). {Archives.Count} archives read; {VerifiedIdentities} verified dependency identities; {EmptySeedArchives} empty seed archives; {ArchiveReadFailures} seed archive failures; {DecoderIssues} decoder issues. Directory index: {(IndexBuilt?(IndexComplete?"complete":"incomplete"):"not required")}. Known-edge closure: {(KnownEdgesClosed?"verified":"not established")}. This is not proof of full stage coverage.";
   internal string RegionReport=>RegionScoped?$"GPL scoped identities: {GplGlobalResolved}/{GplGlobal} global and {GplSelectedResolved}/{GplSelected} selected cell links resolved; {GplOtherRegion} other-region, {GplUnassigned} unassigned-cell, {GplOtherStage} other-stage links not followed; {GplOutsideGrid} outside-grid links unresolved.":"No explicit SJA region scope; nonzero GPL child links remain lookup-only.";
   internal string Report=>Summary+"\n"+RegionReport+"\n"+string.Join("\n",Notes);
  }
  // Stage and region selection is shared by Unity and the read-only CLI.
  // No expansion to other regions merely because a GPL exists in the main archive.
  internal static HashSet<string> Seeds(string rom,string stage,StageJoints joints,int region){
   if(stage==null||stage.Length!=6||!stage.StartsWith("st",StringComparison.Ordinal)||stage.Skip(2).Any(c=>c<'0'||c>'9'))throw new ArgumentException("Expected stNNNN stage ID");
   if(joints!=null&&(region<0||region>=joints.Regions.Length))throw new ArgumentOutOfRangeException(nameof(region));
   string folder=Path.Combine(rom,"stage",stage);
   var seeds=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   void Add(string path){if(File.Exists(path))seeds.Add(path);}
   foreach(string prefix in joints==null?new[]{stage}:new[]{stage,stage+"_"+region.ToString("D2",System.Globalization.CultureInfo.InvariantCulture)})
    foreach(string suffix in new[]{".arc","_nonfreq.arc","_sbc.arc","_sound.arc","_effect.arc"})Add(Path.Combine(folder,prefix+suffix));
   string lots=Path.Combine(folder,"lot");
   if(Directory.Exists(lots)){
    if(joints==null){foreach(string path in Directory.GetFiles(lots,stage+"_*.arc"))Add(path);}
    else{
     Add(Path.Combine(lots,stage+"_00m00n.arc"));
     for(int i=0;i<joints.Grid.Length;i++)if(joints.Grid[i]==region)
      Add(Path.Combine(lots,stage+"_"+(i/joints.Width).ToString("D2",System.Globalization.CultureInfo.InvariantCulture)+"m"+(i%joints.Width).ToString("D2",System.Globalization.CultureInfo.InvariantCulture)+"n.arc"));
    }
   }
   return seeds;
  }
  // Limit transient memory and runaway dependency chains. No files are written by this pass.
  const int MaxResources=20000;const long MaxBytes=1024L*1024*1024;
  internal static Result Collect(string rom,IEnumerable<string> seedArchives,Dictionary<string,byte[]> existing,StageJoints.Region region,Action<string> progress=null,RegionScope scope=null){
   if(scope!=null&&!ReferenceEquals(region,scope.Joints.Regions[scope.Region]))throw new ArgumentException("SJA region scope differs from selected region fields");
   var result=new Result{RegionScoped=scope!=null};var queue=new Queue<string>();var processed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var originalKeys=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var conflicts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var arcTypes=result.ResourceTypes;long bytes=0;
   void Register(string key,byte[] data,uint? arcType=null){key=SourceResourcePath.SafeRelative(key);if(arcType.HasValue){if(arcTypes.TryGetValue(key,out uint priorType)&&priorType!=arcType.Value){conflicts.Add(key);result.Notes.Add("Conflicting ARC type IDs: "+key);}else arcTypes[key]=arcType.Value;}if(result.Resources.TryGetValue(key,out var prior)){if(arcType.HasValue&&originalKeys.TryGetValue(key,out var original)&&original!=key){conflicts.Add(key);result.Notes.Add("Case-distinct original paths share an extraction destination: "+original+" / "+key);}if(!prior.SequenceEqual(data)){conflicts.Add(key);result.Notes.Add("Conflicting payload: "+key);}return;}if(result.Resources.Count>=MaxResources||bytes+data.LongLength>MaxBytes)throw new InvalidOperationException("Source graph resource/memory budget exceeded; no additional resources written.");result.Resources.Add(key,data);originalKeys[key]=key;bytes+=data.LongLength;queue.Enqueue(key);if(key.EndsWith(".mtres",StringComparison.OrdinalIgnoreCase))result.Opaque++;}
   bool Expected(Exception e)=>e is IOException||e is InvalidDataException||e is OverflowException||e is System.Text.DecoderFallbackException||e is UnauthorizedAccessException;
   void Progress(string message)=>progress?.Invoke(message);
   bool ReadArchive(string path,string onlyStem=null){
    try{if(!File.Exists(path))return false;
     if(new FileInfo(path).Length==0){result.EmptySeedArchives++;result.Notes.Add("Empty seed archive: "+path);return true;}
     if(new FileInfo(path).Length>512L*1024*1024)throw new InvalidDataException("Seed archive budget exceeded");
     var a=new Arc(File.ReadAllBytes(path));result.Archives.Add(path);bool found=false;
     foreach(var e in a.Entries){
      if(onlyStem!=null&&!string.Equals(e.Path,onlyStem,StringComparison.OrdinalIgnoreCase))continue;
      found=true;if(e.Size>256*1024*1024||e.Compressed<0||e.Compressed>256*1024*1024)throw new InvalidDataException("Seed payload budget exceeded");var data=a.Read(e);string ext=Arc.Extension(data,e.Type);Register(e.Path+ext+(ext.StartsWith(".res_",StringComparison.Ordinal)?".mtres":""),data,e.Type);
     }
     return onlyStem==null||found;
    }catch(Exception e) when(Expected(e)){result.Notes.Add("Archive collection issue: "+path+": "+e.Message);return false;}
   }
   // This reader must not register or queue anything. The hash caller first
   // proves every indexed occurrence is available and byte-identical.
   IEnumerable<byte[]> ReadHashCopies(string path,string stem,uint type){
    var info=new FileInfo(path);
    if(!info.Exists||info.Length==0)throw new InvalidDataException("Indexed archive missing or empty");
    result.Archives.Add(path);
    foreach(var data in Arc.ReadExactCopies(path,stem,type,256*1024*1024))yield return data;
   }
   // One bounded directory scan serves exact path and hash references.
   var hashIndex=new HashedResourceIndex();
   void BuildIndex(){
    if(result.IndexBuilt)return;int i=0;
    foreach(var file in Directory.EnumerateFiles(rom,"*.arc",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
     if((i++&127)==0)Progress("Indexing original ARC identities ("+i+")");
     try{
      if(new FileInfo(file).Length==0)continue;
      foreach(var entry in Arc.ReadIndex(file))hashIndex.Add(entry.Path,entry.Type,file);
     }catch(Exception e) when(Expected(e)){hashIndex.MarkIncomplete();result.Notes.Add("Index skipped: "+file+": "+e.Message);}
    }
    if(hashIndex.Count==0)hashIndex.MarkIncomplete();
    result.IndexBuilt=true;result.IndexComplete=hashIndex.Complete;
   }
   // Reuse verified payloads already registered, not unverified seed copies.
   var verified=new Dictionary<(string path,uint type),string>();
   var failed=new HashSet<(string path,uint type)>();
   bool VerifyTarget(string stem,uint type,HashedResourceIndex.Location[] hits,out string key,out byte[] data){
    key=null;data=null;var identity=(stem,type);
    if(verified.TryGetValue(identity,out key)){data=result.Resources[key];return true;}
    if(failed.Contains(identity))return false;
    try{
     var status=HashedResourceIndex.VerifyCopies(hits,archive=>{
      Progress("Verifying typed resource: "+stem);return ReadHashCopies(archive,stem,type);
     },out data);
     if(status==HashedResourceIndex.CopyStatus.ConflictingPayload)conflicts.Add(stem+" (same identity, different payload)");
     if(status!=HashedResourceIndex.CopyStatus.Verified){failed.Add(identity);result.Notes.Add("Copy verification: "+stem+": "+status);return false;}
     string ext=Arc.Extension(data,type);key=stem+ext+(ext.StartsWith(".res_",StringComparison.Ordinal)?".mtres":"");
     return true;
    }catch(Exception e) when(Expected(e)){failed.Add(identity);result.Notes.Add("Copy verification failed: "+stem+": "+e.Message);return false;}
   }
   void Publish(string stem,uint type,string key,byte[] data){Register(key,data,type);verified[(stem,type)]=SourceResourcePath.SafeRelative(key);result.VerifiedIdentities=verified.Count;}
   void ResolveHash(string from,ResourceReferences.Edge edge){
    result.HashLookups++;
    string evidence=edge.Reason+"; source 0x"+edge.Offset.ToString("x")+"+"+edge.Length+"; hash "+SourceTree.Hex(edge.PathHash.Value)+"; type "+(edge.TypeId.HasValue?SourceTree.Hex(edge.TypeId.Value):"unresolved");
    if(edge.LookupOnly)result.HashCandidateReports++;else result.Edges++;
    void Report(string message){result.Notes.Add((edge.LookupOnly?"Candidate-only hash: ":"Hash reference: ")+from+" → "+message+" ("+evidence+")");}
    if(!edge.TypeId.HasValue||edge.PathHash.Value==0){if(!edge.LookupOnly)result.Unresolved++;Report("unresolved pair");return;}
    BuildIndex();
    var hits=hashIndex.Find(edge.PathHash.Value,edge.TypeId.Value);var paths=HashedResourceIndex.DistinctPaths(hits);
    if(paths.Length>1){if(!edge.LookupOnly)result.Ambiguous++;Report("ambiguous: "+string.Join(", ",paths.Take(8))+(paths.Length>8?" (more matches)":""));return;}
    if(!hashIndex.Complete||paths.Length==0){if(!edge.LookupOnly)result.Unresolved++;Report(!hashIndex.Complete?"incomplete archive hash index; no target followed":"no exact type/hash match");return;}
    if(edge.LookupOnly){Report(paths[0]+" (unique indexed candidate; not collected)");return;}
    if(!VerifyTarget(paths[0],edge.TypeId.Value,hits,out string key,out byte[] data)){result.Unresolved++;Report("one or more indexed copies unavailable: "+paths[0]);return;}
    Publish(paths[0],edge.TypeId.Value,key,data);
    result.Resolved++;Report(paths[0]+" (unique indexed stem; all copies verified)");
   }
   void ReportPathCandidate(string from,ResourceReferences.Edge edge){
    result.PathCandidateReports++;
    BuildIndex();
    string[] alternatives=new[]{edge.Path,edge.AlternativePath}.Where(p=>!string.IsNullOrEmpty(p)).Distinct(StringComparer.Ordinal).ToArray();
    var matches=alternatives.Where(p=>edge.TypeId.HasValue&&hashIndex.FindExactPath(p,edge.TypeId.Value).Length!=0).ToArray();
    string status;
    if(!hashIndex.Complete||matches.Length==0){result.PathCandidateMissing++;status=hashIndex.Complete?"no exact indexed path":"incomplete directory index";}
    else if(matches.Length>1){result.PathCandidateAmbiguous++;status="both orientations indexed";}
    else{result.PathCandidateUnique++;status="unique indexed candidate (not proof of split semantics)";}
    result.Notes.Add("Candidate-only path: "+from+" → "+string.Join(" / ",alternatives)+"; "+status+
     "; matches "+string.Join(", ",matches.Select(p=>p+(result.ResourceTypes.TryGetValue(p+".lot",out uint id)&&id==edge.TypeId.Value?" [already collected]":"")))+
     "; source 0x"+edge.Offset.ToString("x")+"+"+edge.Length+"; "+edge.Reason+"; no target followed");
   }
   void Resolve(string from,ResourceReferences.Edge edge){
    if(scope!=null&&edge.GplChild){
     var kind=scope.Classify(edge.GplStage,edge.SplitX,edge.SplitZ);
     void Skip(string why)=>result.Notes.Add("Scoped GPL link: "+from+" → "+edge.Path+"; "+why+"; source 0x"+edge.Offset.ToString("x")+"+"+edge.Length+"; no target followed");
     switch(kind){
      case GplScope.OtherRegion:result.GplOtherRegion++;Skip("other SJA region");return;
      case GplScope.UnassignedCell:result.GplUnassigned++;Skip("unassigned SJA cell");return;
      case GplScope.OtherStage:result.GplOtherStage++;Skip("outside selected stage");return;
      case GplScope.OutsideGrid:result.GplOutsideGrid++;result.Edges++;result.Unresolved++;Skip("outside original SJA grid");return;
     }
     int before=result.Resolved;
     // Fully framed and same-stage, selected-cell links are required typed
     // identities. Use the same exact directory/copy verification as globals.
     // GroupForCollection returned a per-read edge; no persisted source data changes.
     edge.LookupOnly=false;
     if(kind==GplScope.Global)result.GplGlobal++;else result.GplSelected++;
     ResolvePath(from,edge);
     if(result.Resolved>before){if(kind==GplScope.Global)result.GplGlobalResolved++;else result.GplSelectedResolved++;}
     return;
    }
    ResolvePath(from,edge);
   }
   void ResolvePath(string from,ResourceReferences.Edge edge){
    if(edge.PathHash.HasValue){ResolveHash(from,edge);return;}
    if(edge.LookupOnly){ReportPathCandidate(from,edge);return;}
    result.Edges++;string stem;
    try{stem=SourceResourcePath.SafeRelative(edge.Path);}catch(InvalidDataException e){result.Unresolved++;result.Notes.Add("Invalid reference from "+from+": "+e.Message);return;}
    string evidence=edge.Reason+(edge.Offset>=0?$"; source 0x{edge.Offset:x}+{edge.Length}":"")+(edge.TypeId.HasValue?"; type "+SourceTree.Hex(edge.TypeId.Value):"");
    void Report(string status)=>result.Notes.Add(status+": "+from+" → "+stem+" ("+evidence+")");
    BuildIndex();
    if(!hashIndex.Complete){result.Unresolved++;Report("Incomplete directory index; no target followed");return;}
    var types=edge.TypeId.HasValue?new[]{edge.TypeId.Value}:hashIndex.TypesAtPath(stem);
    string selectedKey=null;byte[] selectedData=null;uint selectedType=0;
    var matches=new List<string>();
    foreach(uint type in types){
     var hits=hashIndex.FindExactPath(stem,type);if(hits.Length==0)continue;
     if(!VerifyTarget(stem,type,hits,out string key,out byte[] data)){result.Unresolved++;Report("Unverified original copies");return;}
     if(!ResourceReferences.Matches(edge,key,type))continue;
     matches.Add(SourceTree.Hex(type)+" "+key);
     if(selectedKey==null){selectedKey=key;selectedData=data;selectedType=type;}
    }
    if(matches.Count>1){result.Ambiguous++;Report("Multiple typed matches; no target published: "+string.Join("; ",matches));return;}
    if(selectedKey==null){result.Unresolved++;Report("No exact original ARC match");return;}
    // LOT identity is an authored ID plus an observed path convention. Check
    // the corresponding OMPP header ID before following its dependencies.
    if(edge.Class=="rOmParamPart"&&(edge.Reason.StartsWith("LOT object ",StringComparison.Ordinal)||edge.Reason.StartsWith("PLT object ",StringComparison.Ordinal))){
     var graph=ObjectSourceGraph.Build(selectedData);
     if(graph.references.Length==0||!string.Equals(stem,"obj/om/ompp/omp"+graph.idWord.ToString(System.Globalization.CultureInfo.InvariantCulture),StringComparison.Ordinal)){
      result.Unresolved++;Report("Placement object ID disagrees with OMPP payload");return;
     }
    }
    Publish(stem,selectedType,selectedKey,selectedData);
    result.Resolved++;if(edge.Candidate)result.CandidateMatches++;
    Report(edge.Candidate?"Verified candidate match":"Verified reference match");
   }
   foreach(var p in existing)Register(p.Key,p.Value);
   foreach(var archive in seedArchives.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){Progress(Path.GetFileName(archive));if(!ReadArchive(archive)){result.ArchiveReadFailures++;result.Notes.Add("Seed archive incomplete or unavailable: "+archive);}}
   if(region!=null){void Seed(string path,string ext,string cls=null){if(!string.IsNullOrEmpty(path))Resolve("Selected SJA region",new ResourceReferences.Edge{Path=path,Reason="Region field",Class=cls,TypeId=ResourceReferences.ClassType(cls),Extensions=string.IsNullOrEmpty(ext)?Array.Empty<string>():new[]{ext}});}Seed(region.Model,".sdl","rScheduler");Seed(region.Light,".sdl","rScheduler");Seed(region.Navigation,".nav","rNavigationMesh");Seed(region.Metadata,null);Seed(region.Sound,null);Seed(region.Effect,null);foreach(var p in region.Collision)Seed(p,".sbc","rCollision");}
   int count=0;while(queue.Count>0){string key=queue.Dequeue();if(!processed.Add(key)||conflicts.Contains(key))continue;if((count++&63)==0)Progress("Following references: "+count+" / "+result.Resources.Count);ResourceReferences.Result refs;try{refs=ResourceReferences.ReadDetailed(key,result.Resources[key]);}catch(Exception e) when(Expected(e)){result.DecoderIssues++;result.Notes.Add("Decoder incomplete: "+key+": "+e.Message);continue;}foreach(var issue in refs.Issues){result.DecoderIssues++;result.Notes.Add("Decoder incomplete: "+key+": "+issue);}foreach(var edge in ResourceReferences.GroupForCollection(refs.Edges))Resolve(key,edge);}
   if(conflicts.Count>0)throw new InvalidDataException("Source graph contains conflicting resource payloads: "+string.Join(", ",conflicts.Take(8))+". No additional resources written.");return result;
  }
 }
}
