using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // The only automatic application path is an explicit external-remap action.
  // Preserve the MRL importer and its generated fallback/subasset identities.
  public static void RunLibraryPreviewBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   string policy=Arg("--preview-policy");Require(MaterialSurfaceAutoPreview.Supports(policy),"Explicit preview policy required");
   int uv=int.Parse(Arg("--preview-uv"),CultureInfo.InvariantCulture);
   Require(uv>=0&&uv<=3,"Explicit UV channel 0–3 required");
   GenerateLibraryPreview(Arg("--mfx"),Arg("--mrl-asset"),Arg("--graphlit-folder"),uv,args.Contains("--apply-remaps"),policy,NativeLightingArgs(args));
  }
  [Serializable] public sealed class PreviewMaterialState {
   public bool present,shaderPresent,shaderSupported,shaderHasErrors;
   public string assetPath,identity,name,shaderPath,shaderIdentity,shaderName;
  }
  [Serializable] public sealed class PreviewMaterialOutcome {
   public string hash,status,reason,generatedPath,sourceIdentityBefore,sourceIdentityAfter;
   public bool remapVerified;
   public PreviewMaterialState before,after;
  }
  [Serializable] public sealed class PreviewLibraryReport {
   public string assetPath,error,skippedReason;
   public List<PreviewMaterialOutcome> materials=new List<PreviewMaterialOutcome>();
  }
  [Serializable] public sealed class PreviewRendererSlot {
   public string hierarchyPath,hierarchyIndices,rendererType;
   public int rendererIndex,slot;
   public bool enabled,activeSelfChain;
   public PreviewMaterialState material;
  }
  [Serializable] public sealed class StagePreviewReport {
   public string stageAsset,policy,packageSha256;
   public int uv,generatedDependencies,verifiedAppliedSlots,unchangedSlots,unresolvedSlots,unusedAppliedMaterials;
   public List<string> assignmentIssues=new List<string>();
   public bool applyRemaps,prefabAvailableBefore,prefabAvailableAfter;
   public List<PreviewLibraryReport> libraries=new List<PreviewLibraryReport>();
   public List<PreviewRendererSlot> beforeSlots=new List<PreviewRendererSlot>(),afterSlots=new List<PreviewRendererSlot>();
   public int FailedLibraries=>libraries.Count(l=>!string.IsNullOrEmpty(l.error));
   public bool AssignmentComplete=>prefabAvailableBefore&&prefabAvailableAfter&&assignmentIssues.Count==0&&unresolvedSlots==0;
  }
  static string PreviewObjectIdentity(UnityEngine.Object obj){
   return obj&&AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string guid,out long id)&&!string.IsNullOrEmpty(guid)?guid+":"+id.ToString(CultureInfo.InvariantCulture):null;
  }
  static PreviewMaterialState CapturePreviewMaterial(Material material){
   var state=new PreviewMaterialState{present=material!=null};
   if(!material)return state;
   state.assetPath=AssetDatabase.GetAssetPath(material);state.identity=PreviewObjectIdentity(material);state.name=material.name;
   var shader=material.shader;state.shaderPresent=shader!=null;
   if(shader){
    state.shaderName=shader.name;state.shaderPath=AssetDatabase.GetAssetPath(shader);state.shaderIdentity=PreviewObjectIdentity(shader);
    state.shaderSupported=shader.isSupported;state.shaderHasErrors=ShaderUtil.ShaderHasError(shader);
   }
   return state;
  }
  static bool CapturePreviewSlots(string stage,List<PreviewRendererSlot> slots){
   var root=AssetDatabase.LoadAssetAtPath<GameObject>(stage);
   if(!root)return false;
   var cache=new Dictionary<Material,PreviewMaterialState>();
   foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)){
    var names=new List<string>();var indices=new List<string>();bool active=true;
    for(var t=renderer.transform;t!=null;t=t.parent){
     names.Add(t.name);active&=t.gameObject.activeSelf;
     if(t==root.transform)break;
     indices.Add(t.GetSiblingIndex().ToString(CultureInfo.InvariantCulture));
    }
    names.Reverse();indices.Reverse();
    string hierarchy=string.Join("/",names),indexPath=string.Join("/",indices);
    int rendererIndex=Array.IndexOf(renderer.GetComponents<Renderer>(),renderer);
    var materials=renderer.sharedMaterials;
    for(int i=0;i<materials.Length;i++){
     var material=materials[i];PreviewMaterialState state;
     if(!material)state=CapturePreviewMaterial(null);
     else if(!cache.TryGetValue(material,out state)){state=CapturePreviewMaterial(material);cache.Add(material,state);}
     slots.Add(new PreviewRendererSlot{hierarchyPath=hierarchy,hierarchyIndices=indexPath,rendererType=renderer.GetType().Name,rendererIndex=rendererIndex,slot=i,enabled=renderer.enabled,activeSelfChain=active,material=state});
    }
   }
   return true;
  }
  static ILookup<string,Material> PreviewSourceMaterials(string path)=>AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Where(m=>m&&AssetDatabase.IsSubAsset(m)).ToLookup(m=>m.name,StringComparer.Ordinal);
  static string PreviewSourceIdentity(ILookup<string,Material> materials,string hash){
   var matches=materials["material_"+hash];return matches.Count()==1?PreviewObjectIdentity(matches.First()):null;
  }
  static void CapturePreviewLibraryAfter(PreviewLibraryReport report){
   var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(report.assetPath);
   if(!lib||lib.entries==null)return;
   var entries=lib.entries.Where(e=>e!=null&&!string.IsNullOrEmpty(e.hash)).ToLookup(e=>e.hash,StringComparer.Ordinal);
   var sourceMaterials=PreviewSourceMaterials(report.assetPath);
   foreach(var outcome in report.materials){
    var matches=entries[outcome.hash];
    if(matches.Count()==1)outcome.after=CapturePreviewMaterial(matches.First().material);
    outcome.sourceIdentityAfter=PreviewSourceIdentity(sourceMaterials,outcome.hash);
   }
  }
  static string PreviewSlotKey(PreviewRendererSlot slot)=>slot.hierarchyIndices+"#"+slot.rendererIndex+":"+slot.slot;
  static bool SamePreviewMaterial(PreviewMaterialState a,PreviewMaterialState b){
   if(a==null||b==null||a.present!=b.present)return false;
   if(!a.present)return true;
   return !string.IsNullOrEmpty(a.identity)&&a.identity==b.identity&&a.shaderPresent==b.shaderPresent&&a.shaderName==b.shaderName&&a.shaderPath==b.shaderPath&&a.shaderIdentity==b.shaderIdentity;
  }
  static bool UsablePreviewShader(PreviewMaterialState state)=>state!=null&&state.present&&state.shaderPresent&&state.shaderSupported&&!state.shaderHasErrors&&state.shaderName!="Hidden/InternalErrorShader";
  static void VerifyPreviewAssignments(StagePreviewReport report){
   if(!report.prefabAvailableBefore||!report.prefabAvailableAfter){report.assignmentIssues.Add("Stage prefab unavailable before or after generation");return;}
   foreach(var library in report.libraries)foreach(var material in library.materials){
    if(string.IsNullOrEmpty(material.sourceIdentityBefore)||material.sourceIdentityBefore!=material.sourceIdentityAfter)
     report.assignmentIssues.Add("Missing or changed original material subasset: "+library.assetPath+":"+material.hash);
   }
   var applied=report.libraries.SelectMany(l=>l.materials).Where(m=>m.remapVerified).ToArray();
   var byOriginal=new Dictionary<string,PreviewMaterialOutcome>(StringComparer.Ordinal);
   var ambiguous=new HashSet<string>(StringComparer.Ordinal);
   var used=new HashSet<PreviewMaterialOutcome>();
   foreach(var material in applied){
    if(string.IsNullOrEmpty(material.before?.identity)||string.IsNullOrEmpty(material.after?.identity)||material.after.assetPath!=material.generatedPath||!UsablePreviewShader(material.after)){
     report.assignmentIssues.Add("Verified remap lacks valid persistent source/target shader identity: "+material.hash);continue;
    }
    if(byOriginal.ContainsKey(material.before.identity)){ambiguous.Add(material.before.identity);report.assignmentIssues.Add("Ambiguous original material identity: "+material.before.identity);}
    else byOriginal.Add(material.before.identity,material);
   }
   var after=report.afterSlots.ToDictionary(PreviewSlotKey,StringComparer.Ordinal);
   foreach(var before in report.beforeSlots){
    string key=PreviewSlotKey(before);
    if(!after.TryGetValue(key,out var current)){report.assignmentIssues.Add("Removed renderer slot: "+key+" "+before.hierarchyPath);continue;}
    after.Remove(key);
    if(current.hierarchyPath!=before.hierarchyPath||current.rendererType!=before.rendererType||current.enabled!=before.enabled||current.activeSelfChain!=before.activeSelfChain){
     report.assignmentIssues.Add("Renderer identity or activation changed: "+key);continue;
    }
    var old=before.material;var now=current.material;
    if(old.present&&string.IsNullOrEmpty(old.identity)){report.unresolvedSlots++;continue;}
    if(old.present&&ambiguous.Contains(old.identity)){report.unresolvedSlots++;continue;}
    if(old.present&&byOriginal.TryGetValue(old.identity,out var expected)){
     used.Add(expected);
     if(SamePreviewMaterial(expected.after,now)&&UsablePreviewShader(now))report.verifiedAppliedSlots++;
     else report.assignmentIssues.Add("Expected remap not assigned to slot: "+key+" "+before.hierarchyPath+" material "+expected.hash);
    }else if(SamePreviewMaterial(old,now)){
     report.unchangedSlots++;
     if(UsablePreviewShader(old)&&!UsablePreviewShader(now))report.assignmentIssues.Add("Unchanged material shader became unavailable: "+key);
    }else report.assignmentIssues.Add("Unexpected material/shader change outside verified remaps: "+key+" "+before.hierarchyPath);
   }
   foreach(var key in after.Keys)report.assignmentIssues.Add("Added renderer slot: "+key);
   report.unusedAppliedMaterials=applied.Count(m=>!used.Contains(m));
  }
  static bool IsPreviewFailure(Exception e)=>e is InvalidDataException||e is InvalidOperationException||e is IOException||e is ArgumentException||e is System.Reflection.TargetInvocationException||e is OverflowException||e is UnauthorizedAccessException;
  // CLI delegates to the same callable service. A report is new output,
  // never a rewrite of an original file or existing report.
  public static void RunStagePreviewBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   string reportPath=args.Contains("--preview-report")?Arg("--preview-report"):null;
   if(reportPath!=null)Require(!File.Exists(reportPath)&&!Directory.Exists(reportPath)&&Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(reportPath))),"Preview report requires a new file in an existing directory");
   if(args.Contains("--verify-report")){
    Require(reportPath!=null&&!args.Contains("--apply-remaps"),"Persistence verification requires a new --preview-report and no --apply-remaps");
    var prior=JsonUtility.FromJson<StagePreviewReport>(File.ReadAllText(Arg("--verify-report")));
    var verification=VerifyStagePreviewPersistence(Arg("--stage-asset"),prior);
    WritePreviewReport(reportPath,verification);
    Require(verification.issues.Count==0,"Stage material persistence verification failed; inspect report");
    return;
   }
   string policy=Arg("--preview-policy");int uv=int.Parse(Arg("--preview-uv"),CultureInfo.InvariantCulture);
   var report=GenerateStagePreview(Arg("--mfx"),Arg("--stage-asset"),Arg("--graphlit-folder"),uv,args.Contains("--apply-remaps"),policy,NativeLightingArgs(args));
   if(reportPath!=null)WritePreviewReport(reportPath,report);
   Require(report.FailedLibraries==0,"One or more stage libraries failed; successful generated assets/remaps retained");
   if(report.applyRemaps&&report.prefabAvailableBefore)Require(report.AssignmentComplete,"Stage material assignment incomplete; inspect report and retained remaps");
  }
  static void WritePreviewReport(string path,object report){
   using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
   using(var writer=new StreamWriter(stream))writer.Write(JsonUtility.ToJson(report,true));
  }
  [Serializable] public sealed class StagePersistenceReport {
   public string stageAsset;
   public int checkedSlots,checkedMaterials;
   public List<string> issues=new List<string>();
  }
  // Read-only check in a later Unity invocation, after the ordinary stage
  // import/reimport and matched rendering run. No generation or remap writes.
  static StagePersistenceReport VerifyStagePreviewPersistence(string stage,StagePreviewReport prior){
   Require(prior!=null&&prior.stageAsset==stage&&prior.applyRemaps&&prior.prefabAvailableAfter&&prior.afterSlots!=null&&prior.afterSlots.Count>0&&prior.libraries!=null,"Expected the applied preview report for this stage");
   Require(prior.FailedLibraries==0&&prior.AssignmentComplete&&prior.verifiedAppliedSlots>0,"Prior report must contain successful actual remapped slots");
   var report=new StagePersistenceReport{stageAsset=stage};
   var slots=new List<PreviewRendererSlot>();
   if(!CapturePreviewSlots(stage,slots)){report.issues.Add("Stage prefab unavailable");return report;}
   var current=slots.ToDictionary(PreviewSlotKey,StringComparer.Ordinal);
   foreach(var expected in prior.afterSlots){
    string key=PreviewSlotKey(expected);
    if(!current.TryGetValue(key,out var actual)){report.issues.Add("Missing renderer slot: "+key);continue;}
    current.Remove(key);
    if(actual.hierarchyPath!=expected.hierarchyPath||actual.rendererType!=expected.rendererType||actual.enabled!=expected.enabled||actual.activeSelfChain!=expected.activeSelfChain||!SamePreviewMaterial(expected.material,actual.material)||UsablePreviewShader(expected.material)&&!UsablePreviewShader(actual.material))
     report.issues.Add("Renderer slot changed after reimport: "+key+" "+expected.hierarchyPath);
    else report.checkedSlots++;
   }
   foreach(string key in current.Keys)report.issues.Add("Unexpected renderer slot: "+key);
   foreach(var library in prior.libraries){
    if(library.materials==null||library.materials.Count==0)continue;
    var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(library.assetPath);
    if(!lib||lib.entries==null){report.issues.Add("Library unavailable: "+library.assetPath);continue;}
    var source=PreviewSourceMaterials(library.assetPath);
    var entries=lib.entries.Where(e=>e!=null&&!string.IsNullOrEmpty(e.hash)).ToLookup(e=>e.hash,StringComparer.Ordinal);
    var importer=AssetImporter.GetAtPath(library.assetPath) as MrlImporter;
    if(!importer){report.issues.Add("Importer unavailable: "+library.assetPath);continue;}
    var remaps=importer.GetExternalObjectMap();
    foreach(var expected in library.materials){
     string label=library.assetPath+":"+expected.hash;
     var matches=entries[expected.hash];
     if(matches.Count()!=1||!SamePreviewMaterial(expected.after,CapturePreviewMaterial(matches.First().material))||string.IsNullOrEmpty(expected.sourceIdentityAfter)||expected.sourceIdentityAfter!=PreviewSourceIdentity(source,expected.hash)){
      report.issues.Add("Library material or original subasset changed: "+label);continue;
     }
     var material=matches.First().material;
     if(expected.remapVerified||expected.status=="ExistingOverride"){
      var key=new AssetImporter.SourceAssetIdentifier(typeof(Material),"material_"+expected.hash);
      if(!remaps.TryGetValue(key,out var mapped)||mapped!=material){report.issues.Add("Expected remap not retained: "+label);continue;}
     }
     if(UsablePreviewShader(expected.after)&&!UsablePreviewShader(CapturePreviewMaterial(material))){report.issues.Add("Library shader unavailable: "+label);continue;}
     report.checkedMaterials++;
    }
   }
   Debug.Log("UnityMT stage material persistence: "+report.checkedSlots+" unchanged slots, "+report.checkedMaterials+" unchanged library materials, "+report.issues.Count+" issues.");
   return report;
  }
  // Explicit editor action only, after stage assembly. No command-line state,
  // source-file writes, scene edits or changes to the user's renderer settings.
  // Library failures are returned alongside successful outcomes, not hidden.
  public static StagePreviewReport GenerateStagePreview(string mfxFile,string stage,string folder,int uv,bool applyRemaps,string policy,NativeLightingOptions native=null){
   return GenerateStagePreviewCore(mfxFile,stage,folder,uv,applyRemaps,policy,native,null);
  }
  static StagePreviewReport GenerateStagePreviewCore(string mfxFile,string stage,string folder,int uv,bool applyRemaps,string policy,NativeLightingOptions native,string sourceRoot){
   Require(MaterialSurfaceAutoPreview.Supports(policy),"Explicit preview policy required");
   Require(uv>=0&&uv<=3,"Explicit UV channel 0–3 required");
   Require(!string.IsNullOrEmpty(mfxFile)&&File.Exists(mfxFile),"Matching PC shader package file required");
   Require(!string.IsNullOrEmpty(stage)&&stage.StartsWith("Assets/",StringComparison.Ordinal)&&!stage.Contains("\\")&&!stage.Split('/').Any(x=>x==""||x=="."||x=="..")&&AssetDatabase.LoadMainAssetAtPath(stage),"Expected an existing imported stage asset");
   Require(!string.IsNullOrEmpty(folder),"Explicit graph output folder required");
   folder=folder.TrimEnd('/');CheckPath(folder+"/PreviewPathCheck.mat","PreviewPathCheck.mat");
   var libraries=AssetDatabase.GetDependencies(stage,true).Where(x=>(sourceRoot==null||x.StartsWith(sourceRoot,StringComparison.Ordinal))&&x.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)&&AssetImporter.GetAtPath(x) is MrlImporter).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   Require(libraries.Length>0&&libraries.Length<=4096,"No imported MRL dependencies or stage library budget exceeded");
   string packageSha=Hash(File.ReadAllBytes(mfxFile));
   var report=new StagePreviewReport{stageAsset=stage,policy=policy,packageSha256=packageSha,uv=uv,applyRemaps=applyRemaps};
   report.prefabAvailableBefore=CapturePreviewSlots(stage,report.beforeSlots);
   foreach(string library in libraries){
    var outcome=new PreviewLibraryReport{assetPath=library};report.libraries.Add(outcome);
    try{
     var importer=AssetImporter.GetAtPath(library) as MrlImporter;
     Require(importer,"Stage material importer unavailable");
     if(importer.defaultShader){outcome.skippedReason="Explicit default shader preserved";continue;}
     if(importer.shaderPackage&&importer.shaderPackage.sourceSha256!=packageSha){outcome.skippedReason="Existing different shader package preserved";continue;}
     GenerateLibraryPreviewCore(mfxFile,library,folder,uv,applyRemaps,policy,native,outcome);
    }
    catch(Exception e) when(IsPreviewFailure(e)){outcome.error=e.Message;Debug.LogWarning("UnityMT stage preview library failed: "+library+": "+e.Message);}
    finally{CapturePreviewLibraryAfter(outcome);}
   }
   // Reimport the stage after the MRL commits so the audit observes its published prefab.
   if(applyRemaps&&report.libraries.SelectMany(l=>l.materials).Any(m=>m.remapVerified)){
    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    AssetDatabase.ImportAsset(stage,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   }
   var dependencies=AssetDatabase.GetDependencies(stage,true);
   report.generatedDependencies=dependencies.Count(x=>x.StartsWith(folder+"/Preview_",StringComparison.Ordinal)&&x.EndsWith(".mat",StringComparison.Ordinal));
   report.prefabAvailableAfter=CapturePreviewSlots(stage,report.afterSlots);
   VerifyPreviewAssignments(report);
   foreach(string issue in report.assignmentIssues)Debug.LogWarning("UnityMT stage assignment: "+issue);
   if(report.unresolvedSlots>0)Debug.LogWarning("UnityMT stage assignment: "+report.unresolvedSlots+" slots lack a unique persistent original material identity");
   int generatedSlots=report.afterSlots.Count(x=>x.material.present&&x.material.assetPath!=null&&x.material.assetPath.StartsWith(folder+"/Preview_",StringComparison.Ordinal));
   Debug.Log("UnityMT stage preview: "+(libraries.Length-report.FailedLibraries)+"/"+libraries.Length+" library calls succeeded; "+report.FailedLibraries+" failed; "+report.generatedDependencies+" generated material dependencies; "+(report.prefabAvailableAfter?generatedSlots:-1)+"/"+(report.prefabAvailableAfter?report.afterSlots.Count:-1)+" renderer slots (negative means not a prefab-like asset). Visual parity not measured.");
   return report;
  }
  // Scene Browser contract. Invoked only by an explicit opt-in import after the
  // whole stage and its props are assembled. No changes to MRL preview settings.
  internal static string PrepareStageImportedMaterials(string stagePath,string rom,string destination,out bool incomplete){
   incomplete=true;
   Require(!string.IsNullOrEmpty(destination)&&destination.EndsWith("/",StringComparison.Ordinal)&&stagePath.StartsWith(destination,StringComparison.Ordinal),"Expected a stage inside the imported source tree");
   var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackagePath);
   Require(package!=null&&package.name=="com.z3y.graphlit"&&package.version==Version,"Install the documented Graphlit 2.7.5 revision first");
   string mfx=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(rom).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)),"usershader","DDOShaderPackage.mfx");
   Require(File.Exists(mfx)&&Hash(File.ReadAllBytes(mfx))==MaterialSurfaceAutoPreview.AuditedPackage,"Matching audited PC usershader/DDOShaderPackage.mfx required");
   string folder="Assets/DDON/Generated/Graphlit",parent="Assets";
   Require((File.GetAttributes(parent)&FileAttributes.ReparsePoint)==0,"Linked Assets folder refused");
   foreach(string part in new[]{"DDON","Generated","Graphlit"}){
    string next=parent+"/"+part;
    Require(!Directory.Exists(next)||(File.GetAttributes(next)&FileAttributes.ReparsePoint)==0,"Linked generated shader folder refused");
    if(!AssetDatabase.IsValidFolder(next)){
     Require(!Directory.Exists(next),"Unregistered generated shader folder");
     Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,part)),"Cannot create generated shader folder");
    }
    parent=next;
   }
   var report=GenerateStagePreviewCore(mfx,stagePath,folder,0,true,MaterialSurfaceAutoPreview.Policy,null,destination);
   incomplete=report.FailedLibraries>0||!report.AssignmentComplete;
   var outcomes=report.libraries.SelectMany(l=>l.materials).ToArray();
   var reasons=outcomes.Where(m=>m.status!="Generated").GroupBy(m=>m.status+": "+m.reason).OrderBy(g=>g.Key,StringComparer.Ordinal);
   return "Graphlit material preview: "+outcomes.Count(m=>m.remapVerified)+" verified new remaps, "+report.verifiedAppliedSlots+" verified changed renderer slots, "+report.unchangedSlots+" unchanged slots, "+report.unresolvedSlots+" unresolved slots, "+report.unusedAppliedMaterials+" applied materials not matched to a prior stage slot; "+report.FailedLibraries+" library failures, "+report.libraries.Count(l=>!string.IsNullOrEmpty(l.skippedReason))+" libraries with preserved settings. "+string.Join("; ",reasons.Select(g=>g.Key+"="+g.Count()))+(incomplete?"\nAssignment diagnostics incomplete: "+string.Join("; ",report.assignmentIssues.Take(16)):"")+". Visual parity not measured.";
  }
  static NativeLightingOptions NativeLightingArgs(string[] args)=>new NativeLightingOptions{vrcLightVolumes=args.Contains("--vrc-light-volumes"),bakedEmission=args.Contains("--baked-emission")};
  public static void GenerateLibraryPreview(string mfxFile,string mrlPath,string folder,int uv,bool applyRemaps,string policy=MaterialSurfaceAutoPreview.Policy,NativeLightingOptions native=null){
   GenerateLibraryPreviewCore(mfxFile,mrlPath,folder,uv,applyRemaps,policy,native,null);
  }
  static void GenerateLibraryPreviewCore(string mfxFile,string mrlPath,string folder,int uv,bool applyRemaps,string policy,NativeLightingOptions native,PreviewLibraryReport report){
   if(native!=null&&native.Enabled)Require(policy!=MaterialSurfaceAutoPreview.LegacyDiffusePolicy,"Native lighting options require a Lit preview policy");
   Require(MaterialSurfaceAutoPreview.Supports(policy),"Unsupported preview policy");
   Require(uv>=0&&uv<=3,"Explicit UV channel 0–3 required");
   Require(mrlPath.StartsWith("Assets/",StringComparison.Ordinal)&&mrlPath.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)&&!mrlPath.Contains("\\")&&!mrlPath.Split('/').Any(x=>x==""||x=="."||x==".."),"Expected an imported MRL asset path");
   var importer=AssetImporter.GetAtPath(mrlPath) as MrlImporter;
   var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(mrlPath);
   Require(importer&&lib&&lib.entries!=null,"Import the original MRL first");
   folder=folder.TrimEnd('/');CheckPath(folder+"/PreviewPathCheck.mat","PreviewPathCheck.mat");
   byte[] mfx=File.ReadAllBytes(mfxFile),mrl=File.ReadAllBytes(mrlPath);string packageSha=Hash(mfx),materialSha=Hash(mrl);
   var package=ShaderPackageSourceGraph.Build(mfx);var source=MaterialSourceGraph.Build(mrl);var strict=new MaterialData(mrl);
   Require(package.records.Length>0&&source.version==34&&source.records.Length==strict.Records.Length&&lib.entries.Length==strict.Records.Length&&source.records.Length<=4096,"Source/library framing mismatch");
   Require(strict.Records.Select(x=>x.Hash).Distinct().Count()==strict.Records.Length,"Duplicate material hash; remap identity ambiguous");
   source.BindShaderPackage(package,packageSha);
   var existing=importer.GetExternalObjectMap();
   var sourceMaterials=report==null?null:PreviewSourceMaterials(mrlPath);
   var additions=new List<(AssetImporter.SourceAssetIdentifier id,Material material,string hash,PreviewMaterialOutcome outcome)>();
   var shaders=new Dictionary<string,Shader>(StringComparer.Ordinal);
   var reasons=new SortedDictionary<string,int>(StringComparer.Ordinal);
   int generated=0,failed=0,skipped=0;
   void Count(string reason){reasons.TryGetValue(reason,out int n);reasons[reason]=n+1;}
   for(int i=0;i<source.records.Length;i++){
    var record=source.records[i];string hash=strict.Records[i].Hash.ToString("x8",CultureInfo.InvariantCulture),name="material_"+hash;
    var entry=lib.entries[i];var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),name);
    var outcome=report==null?null:new PreviewMaterialOutcome{hash=hash};
    if(outcome!=null)report.materials.Add(outcome);
    void Record(string status,string detail){if(outcome!=null){outcome.status=status;outcome.reason=detail;}}
    try{
     Require(MaterialPreviewPolicy.Matches(record,strict.Records[i],i)&&entry!=null&&entry.hash==hash&&entry.sourceName==name,"Original record/library identity mismatch");
     if(outcome!=null){outcome.before=CapturePreviewMaterial(entry.material);outcome.sourceIdentityBefore=PreviewSourceIdentity(sourceMaterials,hash);Require(!string.IsNullOrEmpty(outcome.sourceIdentityBefore),"Original material subasset identity unavailable");}
     if(existing.ContainsKey(id)){skipped++;Count("Existing external override preserved");Record("ExistingOverride","Existing external override preserved");continue;}
     Require(entry.material&&AssetDatabase.GetAssetPath(entry.material)==mrlPath,"Library material is not its original subasset");
     var graph=MaterialOperationGraph.Build(source,record,package,packageSha,MaterialSurfaceAutoPreview.NeedsProperties(policy));
     var sampling=MaterialSamplingBindings.Build(source,record,package,packageSha);
     var passes=MaterialSurfaceAudit.Build(source,record,package,packageSha);
     if(!MaterialSurfaceAutoPreview.TryBuild(record,graph,sampling,passes,uv,out var recipe,out string reason,policy,package)){skipped++;Count(reason);Record("Unsupported",reason);continue;}
     var plan=MaterialSurfacePlan.Compose(graph,sampling,recipe);
     // Only an explicitly bound emission output participates in a bake. Non-emissive
     // candidates keep ordinary GI behavior even when the stage requests baked emission.
     var materialNative=native==null?null:new NativeLightingOptions{vrcLightVolumes=native.vrcLightVolumes,bakedEmission=native.bakedEmission&&plan.outputs.Any(o=>o.port==9)};
     NativeLightingOptions.Validate(plan,materialNative);var lowered=LowerSurface(plan);
     var requests=lowered.textures.Values.GroupBy(o=>o.textureIndex).Select(group=>{
      var o=group.First();Require(group.All(x=>x.texturePath==o.texturePath),"Conflicting source texture paths");
      return new SurfaceTextureAssignment{textureIndex=o.textureIndex,sourcePath=o.texturePath,assetPath=ImportPaths.Resource(mrlPath,o.texturePath,".tex")};
     }).ToArray();
     foreach(var request in requests){
      var libPath=lib.texturePaths!=null&&request.textureIndex>=0&&request.textureIndex<lib.texturePaths.Length?lib.texturePaths[request.textureIndex]:null;var libTex=lib.textures!=null&&request.textureIndex>=0&&request.textureIndex<lib.textures.Length?lib.textures[request.textureIndex]:null;Require(lib.texturePaths!=null&&lib.textures!=null&&request.textureIndex>=0&&request.textureIndex<lib.texturePaths.Length&&request.textureIndex<lib.textures.Length&&libPath!=null&&libPath.Replace('\\','/')==request.sourcePath.Replace('\\','/')&&libTex!=null,"Imported library texture assignment mismatch: index="+request.textureIndex+" expected="+request.sourcePath+" library="+libPath+" textureAssigned="+(libTex!=null));
     }
     var textures=ResolveTextures(lowered,requests);
     ValidateNormalInputs(plan,lowered,textures,requests);
     string filename="Surface_"+plan.key+".graphlit",graphPath=folder+"/"+filename;
     string materialPath=folder+"/Preview_"+(policy==MaterialSurfaceAutoPreview.Policy?"":policy+"_")+materialSha+"_"+hash+(materialNative?.Suffix??"")+".mat";
     CheckPath(graphPath,filename);CheckPath(materialPath,Path.GetFileName(materialPath));
     if(!shaders.TryGetValue(plan.key,out var shader)){
      shader=ValidateGenerated(graphPath,filename,lowered.graph,m=>ApplySurface(m,lowered,textures,plan.surfaceMode,materialNative));
      shaders.Add(plan.key,shader);
     }
     WriteSurfaceMaterial(materialPath,shader,lowered,textures,plan.surfaceMode,materialNative);
     var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);Require(material&&material.shader==shader,"Generated material unavailable");
     additions.Add((id,material,hash,outcome));generated++;Count("Generated "+recipe.surfaceMode+" preview");Record("Generated",recipe.surfaceMode+" preview");if(outcome!=null)outcome.generatedPath=materialPath;
    }catch(Exception ex) when(ex is InvalidDataException||ex is InvalidOperationException||ex is IOException||ex is ArgumentException||ex is System.Reflection.TargetInvocationException||ex is OverflowException){
     failed++;Count("Generation/preflight failure");Record("Failed",ex.Message);Debug.LogWarning("UnityMT preview "+hash+": "+ex.Message);
    }
   }
   // Never overwrite a pre-existing remap. Apply as one explicit importer update
   // after the generation stage; do not mutate generated fallback materials.
   if(applyRemaps&&additions.Count>0){
    Require(Hash(File.ReadAllBytes(mrlPath))==materialSha,"MRL changed during generation");
    importer=AssetImporter.GetAtPath(mrlPath) as MrlImporter;Require(importer,"MRL importer unavailable");
    var current=importer.GetExternalObjectMap();Require(additions.All(a=>!current.ContainsKey(a.id)),"Remap changed during generation");
    var applied=new List<AssetImporter.SourceAssetIdentifier>();
    try{
     foreach(var a in additions){importer.AddRemap(a.id,a.material);applied.Add(a.id);}
     ImporterSettings.Commit(importer);
     var after=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(mrlPath);
     Require(after&&additions.All(a=>after.entries.Count(e=>e.hash==a.hash&&e.material==a.material)==1),"Library did not retain generated remaps");
     foreach(var a in additions)if(a.outcome!=null)a.outcome.remapVerified=true;
    }catch{
     importer=AssetImporter.GetAtPath(mrlPath) as MrlImporter;
     if(importer){foreach(var id in applied)importer.RemoveRemap(id);ImporterSettings.Commit(importer);}
     throw;
    }
   }
   Debug.Log("UnityMT library preview "+policy+": "+generated+" generated, "+skipped+" skipped, "+failed+" failed, "+shaders.Count+" shader keys, "+(applyRemaps?additions.Count:0)+" new remaps. "+string.Join("; ",reasons.Select(x=>x.Key+": "+x.Value)));
   Require(failed==0,"Some preview candidates failed generation; inspect log. Successful outputs are retained.");
  }
  // NormalAG is intentionally a preview only for the observed _NM BC3 encoding.
  static void ValidateNormalInputs(MaterialSurfacePlan plan,LoweredExpression lowered,Dictionary<string,Texture2D> textures,SurfaceTextureAssignment[] requests){
   foreach(var op in plan.operations.Where(o=>o.kind=="NormalAG"||o.kind=="NormalAGPC"||o.kind=="NormalAGPCFloor")){
    var sample=plan.operations[op.inputs.Single()];
    string key="_MTTex_"+unchecked((uint)sample.textureHandle).ToString("x8",CultureInfo.InvariantCulture);
    Require(textures.TryGetValue(key,out var texture),"Missing normal texture");
    var request=requests.Single(x=>x.textureIndex==sample.textureIndex);
    bool pc=op.kind!="NormalAG";
    Require((pc||sample.texturePath.EndsWith("_NM",StringComparison.OrdinalIgnoreCase))&&request.assetPath.EndsWith(".tex",StringComparison.OrdinalIgnoreCase)&&AssetImporter.GetAtPath(request.assetPath) is TexImporter,"AG preview requires original imported normal TEX");
    var original=new TextureData(File.ReadAllBytes(request.assetPath));
    Require(original.Faces==1&&(original.Format==0x1f||!pc&&original.Format==0x18)&&texture.format==TextureFormat.DXT5&&!UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat),"AG preview requires supported linear BC3 texture; PC options require original BCX_NM2 0x1f");
   }
  }
 }
}
