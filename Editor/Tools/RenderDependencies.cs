using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace UnityMT {
 // Explicit browser dependency gate. Keep file writes and imports outside ScriptedImporters.
 internal static class RenderDependencies {
  // Stage imports already extract local ARC payloads. Follow missing exact typed
  // MRL/EFL textures and framed scoped GPL layout references without inferring
  // shader usage or gameplay semantics. Share one lazy directory index per import.
  internal sealed class DependencyResolver {
   const uint TextureType=0x241f5debu,LayoutType=0x15302ef4u,ModelType=0x58a15856u,MaterialType=0x2749c8a8u;
   const uint SchedulerType=0x4c0db839u,CollisionType=0x51fc779fu,PlantType=0x3efa7724u,GrassType=0x2739b57cu;
   readonly string rom,destination;
   HashedResourceIndex index;
   readonly HashSet<string> verified=new HashSet<string>(StringComparer.Ordinal);
   const long MaxResolvedBytes=512L*1024*1024;
   long resolvedBytes;
   readonly Dictionary<string,string> failed=new Dictionary<string,string>(StringComparer.Ordinal);
   readonly HashSet<string> reported=new HashSet<string>(StringComparer.Ordinal);
   readonly HashSet<string> affectedLibraries=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   readonly HashSet<string> pendingTextures=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   internal readonly List<string> Notes=new List<string>();
   internal readonly HashSet<string> Sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   internal bool Incomplete {get;private set;}
   internal DependencyResolver(string rom,string destination){this.rom=rom;this.destination=destination;}
   void BuildIndex(){
    if(index!=null)return;
    var pending=new HashedResourceIndex();
    int count=0;
    foreach(string archive in Directory.EnumerateFiles(rom,"*.arc",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal)){
     if((count++&255)==0)EditorUtility.DisplayProgressBar("UnityMT scene import","Indexing area dependencies ("+count+" archives)",0.8f);
     try{
      if(new FileInfo(archive).Length==0)continue;
      foreach(var entry in Arc.ReadIndex(archive))if(entry.Type==TextureType||entry.Type==LayoutType||entry.Type==ModelType||entry.Type==MaterialType||entry.Type==SchedulerType||entry.Type==CollisionType||entry.Type==PlantType||entry.Type==GrassType)pending.Add(entry.Path,entry.Type,archive);
     }catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException||ex is UnauthorizedAccessException){pending.MarkIncomplete();Notes.Add("Area dependency index skipped "+archive+": "+ex.Message);}
    }
    index=pending;
   }
   byte[] Resolve(string stem,uint type,string extension,out string reason){
    string identity=stem+extension;
    reason=null;
    byte[] payload=null;
    if(failed.TryGetValue(identity,out reason))return null;
    try{
     BuildIndex();
     if(!index.Complete)reason="incomplete ARC directory index";
     else{
      var hits=index.FindExactPath(stem,type);
      if(hits.Length==0)reason="no exact original "+extension+" identity";
      else{
       var status=HashedResourceIndex.VerifyCopies(hits,archive=>Arc.ReadExactCopies(archive,stem,type,256*1024*1024),out payload);
       if(status!=HashedResourceIndex.CopyStatus.Verified)reason="copy verification: "+status;
       else if(Arc.Extension(payload,type)!=extension)reason="original type has unexpected payload signature";
       else if(!verified.Contains(identity)&&resolvedBytes+payload.LongLength>MaxResolvedBytes)reason="cross-archive dependency extraction budget exceeded";
       else{if(verified.Add(identity))resolvedBytes+=payload.LongLength;Sources.UnionWith(hits.Select(h=>h.Archive));return payload;}
      }
     }
    }catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException||ex is UnauthorizedAccessException){reason=ex.Message;}
    failed.Add(identity,reason);return null;
   }
   void Report(string owner,string key,string detail,bool failure){
    Incomplete|=failure;
    string line=owner+" -> "+key+": "+detail;
    if(reported.Add(line))Notes.Add(line);
   }
   // Seed entries carry original ARC types independently of file extensions.
   // An existing project file is not proof that this installation supplies the
   // same identity; recover the original bytes and let WriteResources check it.
   internal byte[] StageResource(string owner,string key,uint type,Dictionary<string,byte[]> resources,Dictionary<string,uint> types,bool required){
    if(resources.TryGetValue(key,out var local)){
     if(types.TryGetValue(key,out uint actual)&&actual==type)return local;
     Report(owner,key,"collected resource case/type mismatch; no substitution",required);return null;
    }
    string extension=Path.GetExtension(key),stem;
    try{stem=ImportPaths.SafeRelative(key.Substring(0,key.Length-extension.Length));}
    catch(InvalidDataException ex){Report(owner,key,ex.Message,required);return null;}
    var payload=Resolve(stem,type,extension,out string reason);
    if(payload==null){Report(owner,key,reason,required);return null;}
    resources.Add(key,payload);types.Add(key,type);
    Report(owner,key,"verified exact typed cross-archive dependency",false);
    return payload;
   }
   internal void Complete(Dictionary<string,byte[]> resources,IEnumerable<string> existingLibraries=null){
    // Snapshot original references before adding TEX entries. EFL references
    // are retained for source inspection only; no effect projection is implied.
    bool IsLibrary(string key)=>key.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase);
    var libraries=resources.Where(p=>IsLibrary(p.Key)||p.Key.EndsWith(".mtefl",StringComparison.OrdinalIgnoreCase)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
    foreach(string key in existingLibraries??Array.Empty<string>()){
     if(libraries.ContainsKey(key))continue;
     string path=destination+key;if(File.Exists(path))libraries.Add(key,File.ReadAllBytes(path));
    }
    foreach(var pair in libraries.OrderBy(p=>p.Key,StringComparer.Ordinal)){
     bool sourceOnly=!IsLibrary(pair.Key);ResourceReferences.Result refs;
     try{refs=ResourceReferences.ReadDetailed(pair.Key,pair.Value);}
     catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException||ex is System.Text.DecoderFallbackException){Report(pair.Key,"source reference inspection",ex.Message,!sourceOnly);continue;}
     foreach(var issue in refs.Issues)Report(pair.Key,"source reference inspection",issue,!sourceOnly);
     foreach(var edge in refs.Edges.Where(e=>!e.Candidate&&!e.LookupOnly&&e.TypeId==TextureType&&!e.PathHash.HasValue)){
      string stem;
      try{stem=ImportPaths.SafeRelative(edge.Path);}catch(InvalidDataException ex){Report(pair.Key,edge.Path,ex.Message,!sourceOnly);continue;}
      string key=stem+".tex";
      // Local extracted payloads and existing project assets are not replaced.
      if(resources.ContainsKey(key)||File.Exists(destination+key)){
       if(!sourceOnly&&verified.Contains(key))affectedLibraries.Add(pair.Key);
       continue;
      }
      byte[] payload=Resolve(stem,TextureType,".tex",out string reason);
      if(payload==null){Report(pair.Key,key,(sourceOnly?"source-only effect reference; ":"")+reason,!sourceOnly);continue;}
      resources.Add(key,payload);
      pendingTextures.Add(key);if(!sourceOnly)affectedLibraries.Add(pair.Key);
      Report(pair.Key,key,(sourceOnly?"source-only effect reference; ":"")+"resolved exact typed cross-archive texture",false);
     }
    }
   }
   // Shared by props and trees. Local exact identities remain authoritative;
   // external recovery is only for missing entries, never ambiguous local ones.
   internal List<(Arc.Entry entry,byte[] bytes)> CompletePrimaryModel(ObjectParameters obj,IEnumerable<Arc.Entry> local){
    var added=new List<(Arc.Entry,byte[])>();
    var primary=obj.References[0];
    if(primary.Hash==0||primary.Type!=ModelType)return added;
    var entries=local.ToArray();
    var matches=ObjectModelIdentity.Local(obj,entries);
    if(matches.Length>1){Report(obj.ObjectId,"primary model","ambiguous local identity",true);return added;}
    string stem;
    if(matches.Length==1)stem=matches[0].Path;
    else{
     string reason=null;
     try{BuildIndex();stem=ObjectModelIdentity.External(obj,index,out reason);}
     catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException||ex is UnauthorizedAccessException){stem=null;reason=ex.Message;}
     if(stem==null){Report(obj.ObjectId,"primary model "+SourceTree.Hex(primary.Hash),reason,true);return added;}
     var model=Resolve(stem,ModelType,"."+Arc.ModelExtension,out reason);
     if(model==null){Report(obj.ObjectId,stem,reason,true);return added;}
     added.Add((new Arc.Entry{Path=stem,Type=ModelType,Size=model.Length},model));
     Report(obj.ObjectId,stem,"verified cross-archive primary MOD",false);
    }
    if(!entries.Any(e=>e.Type==MaterialType&&string.Equals(e.Path,stem,StringComparison.Ordinal))){
     var material=Resolve(stem,MaterialType,".mrl",out string reason);
     if(material!=null){added.Add((new Arc.Entry{Path=stem,Type=MaterialType,Size=material.Length},material));Report(obj.ObjectId,stem,"verified cross-archive sibling MRL",false);}
     else Report(obj.ObjectId,stem,"sibling MRL: "+reason,true);
    }
    return added;
   }
   // Follow only missing fully framed GPL targets scoped by the original SJA.
   // The caller supplies exact .lot identities from the existing source reader.
   // Do not grant closure using a stale or differently cased extracted asset.
   internal void CompleteLayouts(Dictionary<string,byte[]> resources,IEnumerable<string> missing){
    foreach(string key in missing.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal)){
     string stem;
     try{
      if(!key.EndsWith(".lot",StringComparison.Ordinal))throw new InvalidDataException("Expected LOT identity");
      stem=ImportPaths.SafeRelative(key.Substring(0,key.Length-4));
     }catch(InvalidDataException ex){Report("Scoped GPL",key,ex.Message,false);continue;}
     if(resources.ContainsKey(key)){
      Report("Scoped GPL",key,"case-differing collected identity; no replacement",false);continue;
     }
     byte[] payload=Resolve(stem,LayoutType,".lot",out string reason);
     if(payload==null){Report("Scoped GPL",key,reason,false);continue;}
     resources.Add(key,payload);
     Report("Scoped GPL",key,"resolved exact typed cross-archive LOT",false);
    }
   }
   // Explicit tool action, after extraction and synchronous Refresh. Existing
   // importer settings and external material overrides remain authoritative.
   // A missing native texture is reported instead of pretending a file is enough.
   internal void RefreshAffectedLibraries(){
    var sync=ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport;
    foreach(string key in pendingTextures.OrderBy(x=>x,StringComparer.Ordinal)){
     string path=destination+key;
     if(!AssetDatabase.LoadAssetAtPath<Texture>(path))AssetDatabase.ImportAsset(path,sync);
     if(!AssetDatabase.LoadAssetAtPath<Texture>(path))Report(key,"native texture","source extracted; native Texture unavailable",false);
    }
    pendingTextures.Clear();
    foreach(string key in affectedLibraries.OrderBy(x=>x,StringComparer.Ordinal)){
     string path=destination+key;
     if(!File.Exists(path))continue;
     AssetDatabase.ImportAsset(path,sync);
     string model=Path.ChangeExtension(path,"."+Arc.ModelExtension);
     if(File.Exists(model))AssetDatabase.ImportAsset(model,sync);
     if(!AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path))Report(key,"material library","source retained; native MRL unavailable",true);
    }
    affectedLibraries.Clear();
   }
   // Audit actual native slots after all dependencies and stage projection.
   // Standard's legacy binding is a narrow, established comparison, not a
   // claim that every original shader samples the same albedo register.
   internal void InspectStage(string stagePath){
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(stagePath);
    if(!prefab)return;
    var missing=new Dictionary<Material,int>();
    foreach(var renderer in prefab.GetComponentsInChildren<Renderer>(false)){
     if(!renderer.enabled)continue;
     foreach(var material in renderer.sharedMaterials){
      if(!material||!material.shader||material.shader.name!="Standard"||!material.HasProperty("_MainTex")||material.GetTexture("_MainTex"))continue;
      string path=AssetDatabase.GetAssetPath(material);
      if(!path.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase))continue;
      missing.TryGetValue(material,out int count);missing[material]=count+1;
     }
    }
    if(missing.Count==0)return;
    foreach(var group in missing.GroupBy(p=>AssetDatabase.GetAssetPath(p.Key)).OrderBy(g=>g.Key,StringComparer.Ordinal)){
     var library=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(group.Key);
     if(!library||library.entries==null)continue;
     MaterialData strict;
     try{strict=new MaterialData(File.ReadAllBytes(group.Key));}
     catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException){Report(group.Key,"Standard material slots","strict MRL unavailable: "+ex.Message,true);continue;}
     foreach(var item in group.OrderBy(p=>p.Key.name,StringComparer.Ordinal)){
      var entries=library.entries.Where(e=>e!=null&&e.material==item.Key).ToArray();
      if(entries.Length!=1||!uint.TryParse(entries[0].hash,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out uint hash))continue;
      var record=strict.Records.SingleOrDefault(r=>r.Hash==hash);if(record==null)continue;
      int[] indices=Enumerable.Range(0,record.Commands.Length/3).Where(i=>(record.Commands[i*3]&15)==3&&record.Commands[i*3]>>20==0x36du).Select(i=>(int)record.Commands[i*3+1]-1).ToArray();
      string owner=group.Key+" / "+entries[0].sourceName;
      string slots=item.Value+" active Standard slots without _MainTex; ";
      if(indices.Length==0){Report(owner,"legacy albedo",slots+"no 0x36d texture command; shader interpretation required",false);continue;}
      foreach(int index in indices.Distinct()){
       string texture=ImportPaths.Resource(group.Key,strict.Textures[index],".tex");
       string status=!File.Exists(texture)?"source TEX absent":!AssetDatabase.LoadAssetAtPath<Texture>(texture)?"source TEX present; native Texture unavailable":library.textures==null||index>=library.textures.Length||!library.textures[index]?"native Texture present; MRL binding unavailable":"native Texture and MRL binding present; material projection unavailable";
       Report(owner,texture,slots+status,true);
      }
     }
    }
   }
  }
  internal sealed class Plan {
   internal readonly List<string> Models=new List<string>(), ActiveModels=new List<string>(), Materials=new List<string>(), Grass=new List<string>(), Notes=new List<string>();
   internal readonly HashSet<string> Sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   internal bool Incomplete;
   internal string Report=>string.Join("\n",Notes);
  }
  internal static Plan Prepare(string renderKey,Dictionary<string,byte[]> resources,Dictionary<string,uint> types,string destination,DependencyResolver resolver,bool includeGrass){
   var p=new Plan();p.Notes.Add("Scheduler: "+renderKey);
   byte[] Find(string key,uint type,bool required=true)=>resolver.StageResource(renderKey,key,type,resources,types,required);
   try{
    var blob=Find(renderKey,0x4c0db839u);if(blob==null)throw new InvalidDataException("Render scheduler missing: "+renderKey);
    var d=new Scheduler(blob);var settings=AssetImporter.GetAtPath(destination+renderKey) as SdlImporter;bool special=settings!=null&&settings.includeSpecialDrawModels;
    foreach(var obj in d.Tracks.Where(t=>t.Kind==2)){
     var model=d.Property(obj,"mpModel");if(model?.Resource==null||model.ResourceType!=0x58a15856u)continue;
     string key=ImportPaths.SafeRelative(model.Resource)+"."+Arc.ModelExtension;var draw=d.Property(obj,"mDrawMode");bool active=d.PreviewModelActive(obj,special);
     p.Notes.Add($"Track {obj.Index}: {key}; draw mode {(draw==null?"unknown":draw.UInt.ToString())}; {(active?"active":"special/inactive")}");
     if(!p.Models.Contains(key))p.Models.Add(key);if(active&&!p.ActiveModels.Contains(key))p.ActiveModels.Add(key);
    }
    if(includeGrass)foreach(var obj in d.Tracks.Where(t=>t.Kind==2)){
     var track=d.Property(obj,"mpGrass");var draw=d.Property(obj,"Draw");
     if(track?.Resource==null||track.ResourceType!=0x2739b57cu||(draw!=null&&draw.UInt==0))continue;
     string key=ImportPaths.SafeRelative(track.Resource)+".grs";if(p.Grass.Contains(key,StringComparer.OrdinalIgnoreCase))continue;p.Grass.Add(key);if(Find(key,0x2739b57cu)==null)p.Notes.Add("Requested grass source missing: "+key);
    }
    if(p.Models.Count==0){foreach(var t in d.Tracks.Where(t=>t.Name=="mpModel"||t.ResourceType==0x58a15856u))p.Notes.Add($"Unresolved model track {t.Index}: {t.Name}; kind {t.Kind}; keys {t.Count}; path {t.Resource}");throw new InvalidDataException("Render scheduler has no supported static model bindings");}
    if(p.ActiveModels.Count==0)throw new InvalidDataException("All scenery model bindings are disabled special draw modes");
    foreach(string key in p.Models){var b=Find(key,0x58a15856u,p.ActiveModels.Contains(key));if(b==null){p.Notes.Add("Missing model payload: "+key);continue;}
     try{var m=new Model(b);p.Notes.Add($"MOD validated: {key}; {m.Groups.Length} groups, {m.Positions.Length/3} vertices");}
     catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){var h=new Bin(b);string header=b.Length>=12?$"version={h.U16(4)}, bones={h.U16(6)}, groups={h.U16(8)}":"short header";p.Notes.Add("MOD rejected: "+key+" ("+header+"): "+ex.Message);continue;}
     string mrl=Path.ChangeExtension(key,".mrl");var mb=Find(mrl,0x2749c8a8u,p.ActiveModels.Contains(key));if(mb==null){p.Notes.Add("Missing MRL (model can use fallback): "+mrl);continue;}
     try{new MaterialData(mb);if(!p.Materials.Contains(mrl))p.Materials.Add(mrl);}catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){p.Notes.Add("MRL rejected: "+mrl+": "+ex.Message);}
    }
    return p;
   }catch(Exception ex){throw new InvalidDataException(ex.Message+"\n"+p.Report,ex);}
  }
  static bool HasMeshes(GameObject go)=>go&&go.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.sharedMesh&&f.sharedMesh.vertexCount>0&&f.GetComponent<MeshRenderer>());
  internal static void Import(string renderKey,Plan plan,string destination){
   var sync=ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport;
   foreach(string key in plan.Materials){string path=destination+key;if(!AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path))AssetDatabase.ImportAsset(path,sync);}
   foreach(string key in plan.Models){string path=destination+key;if(File.Exists(path)&&!HasMeshes(AssetDatabase.LoadAssetAtPath<GameObject>(path)))AssetDatabase.ImportAsset(path,sync);plan.Notes.Add((HasMeshes(AssetDatabase.LoadAssetAtPath<GameObject>(path))?"Unity model ready: ":"Unity model unavailable: ")+key);}
   // Force scheduler reassembly after model artifacts exist, even when the SDL was already extracted.
   AssetDatabase.ImportAsset(destination+renderKey,sync);var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(destination+renderKey);
   int active=prefab?prefab.GetComponentsInChildren<MeshRenderer>(false).Count(r=>r.enabled&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh&&r.GetComponent<MeshFilter>().sharedMesh.vertexCount>0):0;
   plan.Notes.Add("Active render mesh groups in scheduler prefab: "+active);if(active==0)throw new InvalidDataException("Render scheduler produced no active scenery meshes. See render diagnostic for exact model failures.");
   plan.Incomplete=plan.ActiveModels.Any(k=>!HasMeshes(AssetDatabase.LoadAssetAtPath<GameObject>(destination+k)));
   if(plan.Incomplete)Debug.LogWarning("UnityMT: some active scenery models failed to import.\n"+plan.Report);
   else Debug.Log("UnityMT scenery import:\n"+plan.Report);
  }
 }
}
