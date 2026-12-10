using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace UnityMT {
 internal static class PropBundleTools {
  private const string Menu="Assets/UnityMT/Import prop bundle for stage...";
  [MenuItem(Menu,true)] private static bool CanImport()=>AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(Selection.activeObject)) is StiImporter;
  [MenuItem(Menu)] private static void Import(){string stagePath=AssetDatabase.GetAssetPath(Selection.activeObject);if(!(AssetImporter.GetAtPath(stagePath) is StiImporter))return;string zip=EditorUtility.OpenFilePanel("Select DDON object ARC bundle (ZIP)","","zip");if(string.IsNullOrEmpty(zip))return;try{ImportBundle(stagePath,zip);}catch(Exception ex){Debug.LogException(ex);}}
  private sealed class Resource {internal Arc.Entry Entry;internal byte[] Bytes;internal string Magic=>Bytes.Length>=4?new Bin(Bytes).Text(0,4):"";}
  private static void ImportBundle(string stagePath,string zipPath){ImportObjects(stagePath,ObjectArchives.FromZip(zipPath));}
  internal sealed class ImportResult {
   internal int Layouts,Expected,Mapped,Rendered,Attached,LayoutRendered,RigidModels,MotionModels,MotionClips,EffectProviders,EffectEntries,EffectMatched,EffectRenderReferences,EffectRenderMatched,ObjectCollisionSources,AuxiliarySources;
   internal readonly List<string> MissingPlacements=new List<string>(),MaterialNotes=new List<string>();
   internal string Diagnostic=>string.Join("\n",MaterialNotes.Concat(MissingPlacements));
   internal string Summary=>$"Props: {Rendered}/{Expected} rendered placements; {Mapped} mapped; {Attached}/{Layouts} layouts attached."+(RigidModels>0?$" {RigidModels} rigid model assets; {MotionModels} motion assets ({MotionClips} clips).":"")+(AuxiliarySources>0?$" {AuxiliarySources} auxiliary authored references retained (source only).":"")+(ObjectCollisionSources>0?$" {ObjectCollisionSources} authored object collision references retained (source only).":"")+(EffectProviders>0?$" {EffectProviders} object effect providers; {EffectMatched}/{EffectEntries} effect-list references retained (source only); {EffectRenderMatched}/{EffectRenderReferences} local render references retained.":"");
  }
  internal static Dictionary<string,Layout> FindLayouts(string stagePath,List<string> notes=null,IEnumerable<string> currentPaths=null){
   var found=new Dictionary<string,Layout>(StringComparer.OrdinalIgnoreCase);
   string directory=Path.GetDirectoryName(stagePath),stem=Path.GetFileNameWithoutExtension(stagePath);
   foreach(string file in (currentPaths??Directory.GetFiles(directory,"*.lot")).Where(p=>string.Equals(Path.GetDirectoryName(p.Replace('\\','/')).Replace('\\','/'),directory.Replace('\\','/'),StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.Ordinal)){
    if(!Path.GetFileName(file).StartsWith(stem+"_",StringComparison.OrdinalIgnoreCase))continue;
    string path=file.Replace('\\','/');Layout layout;
    try{layout=new Layout(File.ReadAllBytes(path));}catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException){notes?.Add("LOT retained as source: "+path+": "+ex.Message);continue;}
    if(layout.Supported&&layout.Placements.Length>0)found.Add(path,layout);
    else if(!layout.Supported)notes?.Add("LOT projection unsupported: "+path+"; "+layout.DeclaredCount+" declared records; "+layout.DecodedPrefix.Count+" strict placement prefix records (not projected).");
   }
   return found;
  }
  static bool HasRenderMesh(GameObject go)=>go&&(go.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.sharedMesh&&f.sharedMesh.vertexCount>0&&f.GetComponent<MeshRenderer>())||go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r=>r.sharedMesh&&r.sharedMesh.vertexCount>0));
  internal static ImportResult ImportObjects(string stagePath,IEnumerable<KeyValuePair<string,byte[]>> archives,Dictionary<string,Layout> selectedLayouts=null,Func<Layout.Placement,bool> select=null,int region=-1)=>ImportObjectsWithRigidPreview(stagePath,archives,selectedLayouts,select,region,false);
  internal static ImportResult ImportObjectsWithRigidPreview(string stagePath,IEnumerable<KeyValuePair<string,byte[]>> archives,Dictionary<string,Layout> selectedLayouts=null,Func<Layout.Placement,bool> select=null,int region=-1,bool experimentalAnimatedProps=false,RenderDependencies.DependencyResolver textureResolver=null){
   string root=ImportPaths.Root(stagePath);
   var layouts=selectedLayouts??FindLayouts(stagePath);select=select??(_=>true);var wanted=new HashSet<string>(layouts.Values.SelectMany(l=>l.Placements).Where(select).Select(p=>p.ObjectId),StringComparer.Ordinal);
   var result=new ImportResult{Layouts=layouts.Count,Expected=layouts.Values.Sum(l=>l.Placements.Count(select))};
   if(layouts.Count==0){Debug.LogWarning("UnityMT: no supported sibling LOT layouts to populate at "+stagePath);return result;}
   var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);var modelPaths=new Dictionary<string,string>(StringComparer.Ordinal);var collisionPaths=new Dictionary<string,string[]>(StringComparer.Ordinal);var rigidPaths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var conflictingMotion=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var seen=new HashSet<string>();var skipped=new List<string>();
   void Add(Resource r){string p=ArcAssetPath.ForExtraction(r.Entry.Path,Arc.Extension(r.Bytes,r.Entry.Type));if(resources.TryGetValue(p,out var existing)){if(!ArchiveTools.Equal(existing,r.Bytes))throw new InvalidDataException("Conflicting shared resource: "+p);}else resources.Add(p,r.Bytes);}
   foreach(var member in archives){byte[] bytes=member.Value;Arc arc;Resource[] entries,ompp;ObjectParameters obj;
    try{
     arc=new Arc(bytes);entries=arc.Entries.Select(e=>new Resource{Entry=e,Bytes=arc.Read(e)}).ToArray();
     ompp=entries.Where(e=>e.Entry.Type==0x52650ba4u&&e.Magic=="OMPP").ToArray();
     if(ompp.Length!=1)throw new InvalidDataException("Expected one typed OMPP");
     obj=new ObjectParameters(ompp[0].Bytes);
    }catch(Exception ex) when(ex is InvalidDataException||ex is IOException||ex is OverflowException){
     skipped.Add(Path.GetFileNameWithoutExtension(member.Key)+": object archive rejected: "+ex.Message);continue;
    }
    string id=obj.ObjectId;if(!wanted.Contains(id))continue;if(!seen.Add(id))throw new InvalidDataException("Duplicate object ARC: "+id);Add(ompp[0]);
    // Model-less effect objects must retain their authored source dependencies too.
    var byEntry=entries.ToDictionary(e=>e.Entry);
    // Preserve the exact authored COL even if there is no primary model or no
    // supported COL projection. This is separate from the native H/E SBC path.
    var objectCollision=obj.ResolveObjectCollision(arc.Entries,e=>byEntry[e].Bytes,out string collisionNote);
    if(objectCollision!=null){Add(byEntry[objectCollision]);result.ObjectCollisionSources++;}
    else if(collisionNote!=null)skipped.Add(id+": "+collisionNote);
    var auxiliaryNotes=new List<string>();
    foreach(var source in obj.ResolveAuxiliarySources(arc.Entries,auxiliaryNotes)){Add(byEntry[source.entry]);result.AuxiliarySources++;}
    foreach(string note in auxiliaryNotes)skipped.Add(id+": "+note);
    var effects=ObjectEffectDependencies.Resolve(obj,arc.Entries,e=>byEntry[e].Bytes);
    foreach(var e in effects.Resources)Add(byEntry[e]);
    result.EffectProviders+=effects.Providers;result.EffectEntries+=effects.Entries;result.EffectMatched+=effects.Matched;
    foreach(string note in effects.Notes)skipped.Add(id+": "+note);
    var renderSources=ObjectEffectDependencies.ResolveRenderSources(effects.Resources.Where(e=>e.Type==ObjectEffectDependencies.ListType),arc.Entries,e=>byEntry[e].Bytes);
    foreach(var e in renderSources.Resources)Add(byEntry[e]);
    result.EffectRenderReferences+=renderSources.References;result.EffectRenderMatched+=renderSources.Matched;
    foreach(string note in renderSources.Notes.Distinct())skipped.Add(id+": "+note);

    if(obj.ModelHash==0){
     string other=string.Join(", ",obj.References.Where(x=>x.Hash!=0).Select(x=>x.Name+" "+SourceTree.Hex(x.Hash)+"/"+SourceTree.Hex(x.Type)));
     skipped.Add(id+": primary model hash zero; "+(other.Length==0?"no nonzero known resource references":"other authored references: "+other)+"; "+entries.Length+" archive entries. No primary mesh inferred.");continue;
    }
    if(textureResolver!=null)entries=entries.Concat(textureResolver.CompletePrimaryModel(obj,arc.Entries).Select(e=>new Resource{Entry=e.entry,Bytes=e.bytes})).ToArray();
    var candidates=entries.Where(e=>ObjectModelIdentity.Matches(obj,e.Entry)).ToArray();if(candidates.Length!=1||candidates[0].Magic!="MOD"){skipped.Add(id+": missing/ambiguous or invalid primary model; hash "+SourceTree.Hex(obj.ModelHash)+"; "+candidates.Length+" matching typed entries");continue;}var model=candidates[0];
    Add(model);if(model.Bytes.Length<8){skipped.Add(id+": truncated primary MOD header");continue;}
    bool skeletal=new Bin(model.Bytes).U16(6)!=0;RigidModel rigid=null;
    if(skeletal){Add(model);foreach(var dep in entries.Where(e=>e.Magic=="MRL"||e.Magic=="TEX"||e.Magic=="LMT"))Add(dep);if(!experimentalAnimatedProps){skipped.Add(id+": skeletal model source retained; opt-in rigid props disabled");continue;}try{rigid=new RigidModel(model.Bytes);}catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){skipped.Add(id+": rigid candidate rejected: "+ex.Message);continue;}}
    // Model geometry and material-library validity are independent. Preserve the
    // authored assets even if a native conversion is not available. Static MOD's
    // existing importer-owned fallback materials are used for unresolved hashes.
    Add(model);
    var mrl=entries.Where(e=>e.Entry.Type==0x2749c8a8u&&e.Magic=="MRL"&&e.Entry.Path==model.Entry.Path).ToArray();
    if(mrl.Length==1)Add(mrl[0]);
    foreach(var tex in entries.Where(e=>e.Magic=="TEX"))Add(tex);
    string[] names;
    try{names=skeletal?rigid.Names:new Model(model.Bytes).Names;}
    catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){skipped.Add(id+": MOD projection rejected: "+ex.Message);continue;}
    string materialIssue=null;
    if(mrl.Length!=1)materialIssue="missing/ambiguous sibling MRL ("+mrl.Length+" matches)";
    else try{
     var mats=new MaterialData(mrl[0].Bytes);
     var absent=names.Where(name=>!mats.Records.Any(r=>r.Hash==Bin.NameHash(name))).Distinct().ToArray();
     if(absent.Length>0)materialIssue="unresolved material hashes: "+string.Join(", ",absent);
    }catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){materialIssue="MRL projection rejected: "+ex.Message;}
    if(materialIssue!=null){
     // Do not broaden the opt-in rigid projection gate in this static change.
     if(skeletal){skipped.Add(id+": "+materialIssue);continue;}
     result.MaterialNotes.Add(id+" / "+model.Entry.Path+": "+materialIssue+"; validated static geometry retained with native material fallbacks where needed.");
    }
    string modelPath=root+ImportPaths.SafeRelative(model.Entry.Path)+"."+Arc.ModelExtension;
    if(skeletal){
     // Use the authored OMPP path/type pair, then require complete motion compatibility.
     // A missing or ambiguous reference must not select an unrelated compatible LMT.
     var referenced=entries.Where(e=>e.Magic=="LMT"&&obj.Motion.Matches(e.Entry.Path,e.Entry.Type)).ToArray();
     string motion=null;
     if(referenced.Length==1){var candidatesMotion=referenced.Select(e=>new KeyValuePair<string,byte[]>(ImportPaths.SafeRelative(e.Entry.Path),e.Bytes));motion=RigidMotion.SelectUnique(rigid,candidatesMotion,out _);}
     if(motion==null)skipped.Add(id+": OMPP motion reference "+SourceTree.Hex(obj.Motion.Hash)+" / "+SourceTree.Hex(obj.Motion.Type)+"; "+referenced.Length+" matching LMT resources, no compatible unique binding; rest preview only");
     if(rigidPaths.TryGetValue(modelPath,out var previous)&&!string.Equals(previous,motion,StringComparison.OrdinalIgnoreCase))conflictingMotion.Add(modelPath);
     else rigidPaths[modelPath]=motion;
    }
    var paths=new string[2];var hashes=new[]{obj.CollisionHHash,obj.CollisionEHash};for(int i=0;i<2;i++){if(hashes[i]==0)continue;var matches=entries.Where(e=>e.Bytes.Length>=4&&e.Bytes[0]==83&&e.Bytes[1]==66&&e.Bytes[2]==67&&e.Bytes[3]==255&&Bin.NameHash(e.Entry.Path.Replace('/','\\'))==hashes[i]).ToArray();if(matches.Length!=1){skipped.Add(id+": unresolved collision slot "+i);continue;}try{new Collision(matches[0].Bytes);Add(matches[0]);paths[i]=root+ImportPaths.SafeRelative(matches[0].Entry.Path)+".sbc";}catch(InvalidDataException ex){skipped.Add(id+": collision rejected: "+ex.Message);}}collisionPaths.Add(id,paths);
    modelPaths.Add(id,modelPath);
   }
   // All shared-path conflicts are checked before writing. No generated asset is written during import callbacks.
   textureResolver?.Complete(resources);
   ArchiveTools.WriteResources(resources,root);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   textureResolver?.RefreshAffectedLibraries();
   // Explicit synchronous imports for the generated dependency chain. Refresh alone is not
   // an acceptance gate for existing failed/stale importer artifacts.
   var sync=ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate;
   foreach(string path in modelPaths.Values.Distinct(StringComparer.OrdinalIgnoreCase)){
    if(rigidPaths.TryGetValue(path,out var motion)){
     string rigidMrl=Path.ChangeExtension(path,".mrl");if(File.Exists(rigidMrl))AssetDatabase.ImportAsset(rigidMrl,sync);
     var importer=AssetImporter.GetAtPath(path) as ModImporter;if(!importer){skipped.Add(path+": MOD importer missing");continue;}
     // Explicit selection and existing material/UV settings always win. Enabling this
     // option persists per-model settings; a later static import does not reset them.
     bool changed=!importer.experimentalRigidSkinPreview;importer.experimentalRigidSkinPreview=true;
     if(conflictingMotion.Contains(path)){skipped.Add(path+": conflicting archive motion candidates; no automatic choice");motion=null;}
     string automatic=motion??"";
     if(importer.experimentalAutoMotionResource!=automatic){importer.experimentalAutoMotionResource=automatic;changed=true;}
     // Import the source artifact before the model consumes it. Explicit motion
     // overrides are never replaced by the automatically discovered path.
     string selectedMotion=string.IsNullOrWhiteSpace(importer.experimentalMotionResource)?automatic:importer.experimentalMotionResource;
     if(!string.IsNullOrWhiteSpace(selectedMotion)){
      try{string motionPath=ImportPaths.Resource(path,selectedMotion,".mtlmt");if(File.Exists(motionPath))AssetDatabase.ImportAsset(motionPath,sync);}catch(InvalidDataException ex){skipped.Add(path+": "+ex.Message);}
     }
     if(changed)ImporterSettings.Commit(importer);else AssetDatabase.ImportAsset(path,sync);
     var rigidPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
     if(rigidPrefab&&rigidPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r=>r.sharedMesh&&r.sharedMesh.vertexCount>0)){
      result.RigidModels++;int clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Count(c=>c.name.StartsWith("motion_",StringComparison.Ordinal));if(clips>0){result.MotionModels++;result.MotionClips+=clips;}
     }else skipped.Add(path+": rigid projection unavailable after import");
     continue;
    }
    if(HasRenderMesh(AssetDatabase.LoadAssetAtPath<GameObject>(path)))continue;
    string mrl=Path.ChangeExtension(path,".mrl");if(File.Exists(mrl))AssetDatabase.ImportAsset(mrl,sync);
    AssetDatabase.ImportAsset(path,sync);
   }
   var stage=AssetImporter.GetAtPath(stagePath) as StiImporter;
   if(region<0&&!stage)throw new InvalidDataException("STI importer unavailable: "+stagePath);
   var attached=new HashSet<string>(region<0?stage.layoutResources??Array.Empty<string>():Array.Empty<string>(),StringComparer.Ordinal);
   foreach(var pair in layouts){
    var lot=AssetImporter.GetAtPath(pair.Key) as LotImporter;if(!lot)throw new InvalidDataException("LOT importer not available: "+pair.Key);
    var mappings=new List<LotImporter.PropMapping>(lot.props??Array.Empty<LotImporter.PropMapping>());
    foreach(string id in pair.Value.Placements.Where(select).Select(x=>x.ObjectId).Distinct()){
     if(!modelPaths.TryGetValue(id,out string path))continue;
     var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
     var mapping=mappings.FirstOrDefault(m=>m!=null&&m.objectId==id&&m.prefab)??mappings.FirstOrDefault(m=>m!=null&&m.objectId==id);
     if(mapping==null){mapping=new LotImporter.PropMapping{objectId=id};mappings.Add(mapping);}
     // Repair missing serialized references but never replace a nonempty user override.
     if(!mapping.prefab){mapping.sourceModelPath=path;if(HasRenderMesh(prefab))mapping.prefab=prefab;else skipped.Add(id+": Unity model import failed at "+path);}
     if(mapping.prefab==prefab&&prefab){mapping.sourceModelPath=path;if(collisionPaths.TryGetValue(id,out var paths)){
      if(!mapping.collisionH&&!string.IsNullOrEmpty(paths[0]))mapping.collisionH=AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
      if(!mapping.collisionE&&!string.IsNullOrEmpty(paths[1]))mapping.collisionE=AssetDatabase.LoadAssetAtPath<GameObject>(paths[1]);}}
    }
    lot.props=mappings.ToArray();ImporterSettings.Commit(lot);
    var savedLot=AssetImporter.GetAtPath(pair.Key) as LotImporter;
    if(!savedLot)throw new InvalidDataException("LOT importer missing after settings commit: "+pair.Key);
    // Count settings from the importer reloaded after the synchronous import, not the in-memory plan.
    var savedMappings=savedLot.props??Array.Empty<LotImporter.PropMapping>();
    var imported=AssetDatabase.LoadAssetAtPath<GameObject>(pair.Key);
    int CountRendered(GameObject prefab)=>prefab?pair.Value.Placements.Where(select).Count(p=>{var anchor=prefab.transform.Find(p.Index.ToString("D3")+"_"+p.ObjectId);return anchor&&HasRenderMesh(anchor.gameObject);}):0;
    int rendered=CountRendered(imported);
    if(rendered==0){AssetDatabase.ImportAsset(pair.Key,sync);imported=AssetDatabase.LoadAssetAtPath<GameObject>(pair.Key);rendered=CountRendered(imported);}
    result.Mapped+=pair.Value.Placements.Where(select).Count(p=>savedMappings.Any(m=>m!=null&&m.objectId==p.ObjectId&&(m.prefab||(!string.IsNullOrEmpty(m.sourceModelPath)&&HasRenderMesh(AssetDatabase.LoadAssetAtPath<GameObject>(m.sourceModelPath))))));
    result.LayoutRendered+=rendered;
    string detail=$"UnityMT: {Path.GetFileName(pair.Key)}: {rendered}/{pair.Value.Placements.Count(select)} rendered anchors; {savedMappings.Length} saved mappings.";
    if(rendered==0&&pair.Value.Placements.Where(select).Any(p=>modelPaths.ContainsKey(p.ObjectId)))Debug.LogWarning(detail);else Debug.Log(detail);
    attached.Add(pair.Key.Substring(root.Length,pair.Key.Length-root.Length-4));
   }
   foreach(string id in wanted.Except(seen))if(!skipped.Any(x=>x.StartsWith(id+":",StringComparison.Ordinal)))skipped.Add(id+": object archive absent or identity did not match");
   var reasonsById=skipped.Where(x=>x.Length>9&&x.StartsWith("om",StringComparison.Ordinal)&&x[8]==':').ToLookup(x=>x.Substring(0,8),StringComparer.Ordinal);
   // Verify exact expected anchors after final stage assembly. Distinguish
   // retained source-only records from failure to instantiate a mapped mesh.
   void InspectAssembled(Transform group){
    foreach(var pair in layouts){
     var child=group?group.Find("Layout_"+Path.GetFileNameWithoutExtension(pair.Key)):null;
     if(child)result.Attached++;else skipped.Add("Missing assembled layout: "+pair.Key);
     foreach(var p in pair.Value.Placements.Where(select)){
      var anchor=child?child.Find(p.Index.ToString("D3")+"_"+p.ObjectId):null;
      if(anchor&&HasRenderMesh(anchor.gameObject)){result.Rendered++;continue;}
      string model=modelPaths.TryGetValue(p.ObjectId,out string modelPath)?"; model "+modelPath:"";
      result.MissingPlacements.Add(pair.Key+" #"+p.Index+" "+p.ObjectId+model+"; "+(!child?"layout missing":!anchor?"anchor missing":"no mesh instantiated")+"; "+string.Join("; ",reasonsById[p.ObjectId].Distinct()));
     }
    }
   }
   if(region>=0){
    OutdoorProps.SetLayouts(stagePath,region,attached.OrderBy(x=>x,StringComparer.Ordinal).ToArray());var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(stagePath);var group=prefab?prefab.transform.Find("Region_"+region.ToString("D2")):null;
    InspectAssembled(group);
    Debug.Log("UnityMT outdoor: "+result.Summary+"\n"+string.Join("\n",skipped.Distinct())+"\n"+result.Diagnostic);return result;
   }
   stage=AssetImporter.GetAtPath(stagePath) as StiImporter;if(!stage)throw new InvalidDataException("STI importer disappeared: "+stagePath);
   var expectedLayouts=attached.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   stage.layoutResources=expectedLayouts;ImporterSettings.Commit(stage);
   var savedStage=AssetImporter.GetAtPath(stagePath) as StiImporter;
   if(!savedStage||!expectedLayouts.SequenceEqual(savedStage.layoutResources??Array.Empty<string>()))
    throw new InvalidDataException("STI layout settings did not persist: "+stagePath+"; expected "+expectedLayouts.Length+" references, got "+(savedStage?(savedStage.layoutResources??Array.Empty<string>()).Length:0));
   // Count actual instantiated render meshes under the stage's layout roots, not mapping records.
   var assembled=AssetDatabase.LoadAssetAtPath<GameObject>(stagePath);
   InspectAssembled(assembled?assembled.transform:null);
   if(result.Attached!=result.Layouts||result.Rendered<result.Mapped){
    skipped.Add("LOT prefab render anchors before STI assembly: "+result.LayoutRendered+"/"+result.Expected);
    skipped.Add("Saved STI layout references ("+(savedStage.layoutResources??Array.Empty<string>()).Length+"): "+string.Join(", ",savedStage.layoutResources??Array.Empty<string>()));
    if(assembled){var children=Enumerable.Range(0,assembled.transform.childCount).Select(i=>assembled.transform.GetChild(i).name);skipped.Add("Actual STI root children: "+string.Join(", ",children));}
    else skipped.Add("STI main GameObject unavailable after import: "+stagePath);
    var report=AssetDatabase.LoadAllAssetsAtPath(stagePath).OfType<TextAsset>().FirstOrDefault(t=>t.name=="Stage references");
    if(report)skipped.Add("STI import report:\n"+report.text);else skipped.Add("STI import report unavailable: "+stagePath);
   }
   string summary="UnityMT: "+result.Summary+" "+modelPaths.Count+" validated primary models. Existing explicit mappings preserved. "+(experimentalAnimatedProps?"Playback requires explicit per-model slot selection.":"Static preview only.")+"\n"+string.Join("\n",skipped.Distinct())+"\n"+result.Diagnostic;
   if(result.Rendered<result.Mapped||result.Rendered==0||result.Attached!=result.Layouts)Debug.LogWarning(summary);else Debug.Log(summary);
   return result;
  }
 }
}
