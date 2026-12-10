using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // Shared graph files are prepared outside import callbacks; the MRL
  // importer can then own its material subassets instead of external remaps.
  static bool PreviewFailure(Exception ex)=>ex is InvalidDataException||ex is InvalidOperationException||ex is IOException||ex is ArgumentException||ex is System.Reflection.TargetInvocationException||ex is OverflowException||ex is UnauthorizedAccessException;
  static MaterialSurfacePlan ImportedPlan(MaterialSourceGraph source,MaterialSourceRecord record,MaterialData.Record strict,int index,ShaderPackageSourceGraph package,string sha,out string reason){
   reason="Source record or shader package mismatch";
   if(package==null||source.shaderPackageSha256!=sha||!MaterialPreviewPolicy.Matches(record,strict,index))return null;
   var graph=MaterialOperationGraph.Build(source,record,package,sha,true);
   var samples=MaterialSamplingBindings.Build(source,record,package,sha);
   var passes=MaterialSurfaceAudit.Build(source,record,package,sha);
   if(!MaterialSurfaceAutoPreview.TryBuild(record,graph,samples,passes,0,out var recipe,out reason,MaterialSurfaceAutoPreview.ModulatedPolicy,package))return null;
   return MaterialSurfacePlan.Compose(graph,samples,recipe);
  }
  static Dictionary<string,Texture2D> ImportedTextures(string mrlPath,MaterialLibrary library,MaterialSurfacePlan plan,LoweredExpression lowered){
   var requests=lowered.textures.Values.GroupBy(o=>o.textureIndex).Select(group=>{
    var op=group.First();Require(group.All(o=>o.texturePath==op.texturePath),"Conflicting texture-table paths");
    return new SurfaceTextureAssignment{textureIndex=op.textureIndex,sourcePath=op.texturePath,assetPath=ImportPaths.Resource(mrlPath,op.texturePath,".tex")};
   }).ToArray();
   var textures=new Dictionary<string,Texture2D>(StringComparer.Ordinal);
   foreach(var pair in lowered.textures){
    var op=pair.Value;int i=op.textureIndex;
    Require(library.texturePaths!=null&&library.textures!=null&&i>=0&&i<library.texturePaths.Length&&i<library.textures.Length&&library.texturePaths[i]?.Replace('\\','/')==op.texturePath?.Replace('\\','/')&&library.textures[i] is Texture2D,"Imported texture table mismatch: "+op.texturePath);
    var texture=(Texture2D)library.textures[i];
    Require(texture&&AssetDatabase.GetAssetPath(texture)==requests.Single(x=>x.textureIndex==i).assetPath,"Imported texture artifact path mismatch");
    textures.Add(pair.Key,texture);
   }
   ValidateNormalInputs(plan,lowered,textures,requests);
   return textures;
  }
  static bool SupportedGraphlit(){
   var p=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackagePath);
   return p!=null&&p.name=="com.z3y.graphlit"&&p.version==Version;
  }
  // Read-only projection inside ScriptedImporter. Never import a graph, write
  // files, create an external material or modify another importer here.
  internal static bool TryImportedPreview(UnityEditor.AssetImporters.AssetImportContext ctx,MaterialSourceGraph source,MaterialSourceRecord record,MaterialData.Record strict,int index,MaterialLibrary library,SourceDataAsset shaderPackage,string folder,string name,out Material result,out string reason){
   result=null;reason="Assign the audited MFX and prepared Graphlit shader folder";
   if(!shaderPackage||shaderPackage.shaderPackageGraph==null||string.IsNullOrEmpty(folder))return false;
   try{
    if(!SupportedGraphlit()){reason="Graphlit 2.7.5 not installed";return false;}
    var plan=ImportedPlan(source,record,strict,index,shaderPackage.shaderPackageGraph,shaderPackage.sourceSha256,out reason);
    if(plan==null)return false;
    var lowered=LowerSurface(plan);string filename="Surface_"+plan.key+".graphlit",path=folder.TrimEnd('/')+"/"+filename;
    Require(path.StartsWith("Assets/",StringComparison.Ordinal)&&!path.Contains("\\")&&!path.Split('/').Any(x=>x==""||x=="."||x==".."),"Invalid prepared graph path");
    // An unprepared/nonexistent folder has no source artifact to register.
    // Normal stage preparation explicitly reimports the MRL after creating graphs.
    // Keep the missing-file dependency for an existing registered folder only.
    if(!AssetDatabase.IsValidFolder(folder.TrimEnd('/'))){reason="Shared graph not prepared: folder unavailable";return false;}
    ctx.DependsOnSourceAsset(path);
    if(!File.Exists(path)){reason="Shared graph not prepared";return false;}
    CheckPath(path,filename);
    Require(new FileInfo(path).Length<=8*1024*1024&&File.ReadAllText(path)==JsonUtility.ToJson(lowered.graph,true)+"\n","Prepared graph differs from source plan");
    ctx.DependsOnArtifact(path);
    var shader=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Shader>().SingleOrDefault();
    Require(shader&&shader.name==lowered.graph.data.shaderName,"Prepared shader artifact missing");
    var textures=ImportedTextures(ctx.assetPath,library,plan,lowered);
    result=new Material(shader){name=name};ApplySurface(result,lowered,textures,plan.surfaceMode);
    reason="Graphlit Lit: "+MaterialSurfaceAutoPreview.ModulatedPolicy;return true;
   }catch(Exception ex) when(PreviewFailure(ex)){
    if(result)UnityEngine.Object.DestroyImmediate(result);result=null;reason=ex.Message;return false;
   }
  }
  // Inspect actual prefab slots, rather than treating candidate counts as
  // attachment or visual evidence. Indices distinguish duplicate node names.
  sealed class StageMaterialSlot {
   internal string materialId,label,shader,ownership,status;
  }
  static string MaterialIdentity(Material material){
   if(!material)return "(null)";
   return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(material,out string guid,out long id)&&!string.IsNullOrEmpty(guid)?guid+":"+id.ToString(CultureInfo.InvariantCulture):"(nonpersistent)";
  }
  static string MaterialOwnership(Material material){
   if(!material)return "Missing";
   string path=AssetDatabase.GetAssetPath(material);
   if(path.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)&&AssetImporter.GetAtPath(path) is MrlImporter)return "MRL subasset";
   if(path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))return "External material";
   return string.IsNullOrEmpty(path)?"Nonpersistent":"Other asset";
  }
  static bool IsGeneratedSurface(string shader)=>!string.IsNullOrEmpty(shader)&&shader.StartsWith("UnityMT/Generated/Surface_",StringComparison.Ordinal);
  static SortedDictionary<string,StageMaterialSlot> SnapshotStageMaterials(string stage){
   var root=AssetDatabase.LoadAssetAtPath<GameObject>(stage);Require(root,"Stage prefab unavailable for material audit");
   var statusByMaterial=new Dictionary<Material,HashSet<string>>();
   foreach(var path in AssetDatabase.GetDependencies(stage,true).Where(x=>x.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.Ordinal)){
    var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path);
    if(!lib||lib.entries==null)continue;
    foreach(var entry in lib.entries){
     if(entry==null||!entry.material)continue;
     if(!statusByMaterial.TryGetValue(entry.material,out var statuses))statusByMaterial.Add(entry.material,statuses=new HashSet<string>(StringComparer.Ordinal));
     statuses.Add(entry.projectionStatus??"No projection status");
    }
   }
   var slots=new SortedDictionary<string,StageMaterialSlot>(StringComparer.Ordinal);
   foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)){
    var indices=new List<int>();for(var t=renderer.transform;t!=root.transform;t=t.parent)indices.Add(t.GetSiblingIndex());
    indices.Reverse();
    string key=string.Join("/",indices)+"#"+Array.IndexOf(renderer.GetComponents<Renderer>(),renderer);
    var materials=renderer.sharedMaterials;
    for(int i=0;i<materials.Length;i++){
     var material=materials[i];string status="No direct library entry";
     if(material&&statusByMaterial.TryGetValue(material,out var statuses))status=string.Join(" | ",statuses.OrderBy(x=>x,StringComparer.Ordinal));
     slots.Add(key+":"+i,new StageMaterialSlot{materialId=MaterialIdentity(material),label=material?AssetDatabase.GetAssetPath(material)+":"+material.name:"(null)",shader=material&&material.shader?material.shader.name:"(null)",ownership=MaterialOwnership(material),status=status});
    }
   }
   return slots;
  }
  static string DescribeStageMaterialChanges(SortedDictionary<string,StageMaterialSlot> before,SortedDictionary<string,StageMaterialSlot> after){
   int matched=0,changed=0,newGraphlit=0,identityChanges=0;
   foreach(var pair in after){
    if(!before.TryGetValue(pair.Key,out var old))continue;
    matched++;var current=pair.Value;
    if(old.shader!=current.shader)changed++;
    if(old.materialId!=current.materialId)identityChanges++;
    if(!IsGeneratedSurface(old.shader)&&IsGeneratedSurface(current.shader))newGraphlit++;
   }
   var ownership=after.Values.GroupBy(s=>s.ownership+" / "+(IsGeneratedSurface(s.shader)?"Graphlit surface":"Other shader")).OrderBy(g=>g.Key,StringComparer.Ordinal);
   var reasons=after.Values.GroupBy(s=>s.status).OrderBy(g=>g.Key,StringComparer.Ordinal);
   var materialRows=after.Select(p=>{
    before.TryGetValue(p.Key,out var old);
    return new{oldShader=old?.shader??"(new slot)",p.Value.label,p.Value.shader,p.Value.ownership,p.Value.status};
   }).GroupBy(x=>x).OrderBy(g=>g.Key.label,StringComparer.Ordinal).ThenBy(g=>g.Key.oldShader,StringComparer.Ordinal).ToArray();
   Debug.Log("UnityMT stage material slot inventory ("+materialRows.Length+" distinct rows; first 256):\n"+string.Join("\n",materialRows.Take(256).Select(g=>g.Count()+" slots: "+g.Key.label+" | "+g.Key.oldShader+" -> "+g.Key.shader+" | "+g.Key.ownership+" | "+g.Key.status)));
   return "Material slots: "+before.Count+" before, "+after.Count+" after, "+matched+" matched by hierarchy/renderer/slot, "+changed+" shader changes, "+newGraphlit+" newly Graphlit, "+identityChanges+" material identity changes. Ownership: "+string.Join("; ",ownership.Select(g=>g.Key+"="+g.Count()))+". Projection status: "+string.Join("; ",reasons.Select(g=>g.Key+"="+g.Count()))+". Visual parity not measured.";
  }
  // Explain rejected records using the original bound commands, not guesses
  // based on texture suffixes or the appearance of the fallback shader.
  static string RejectedMaterialEvidence(MaterialSourceRecord record,MaterialData.Record strict,int index,MaterialLibrary lib,string reason){
   if(!MaterialPreviewPolicy.Matches(record,strict,index))return reason+"; source record mismatch";
   int count=lib.texturePaths?.Length??0;
   int albedo=MaterialPreviewPolicy.FindTexture(record,"tAlbedoMap",0x36d,count);
   string binding=albedo==-1?"no named albedo binding":albedo==-2?"unresolved/conflicting albedo binding":
    lib.texturePaths[albedo]+" (imported="+(lib.textures!=null&&albedo<lib.textures.Length&&lib.textures[albedo]!=null)+")";
   var selections=record.commands.Where(c=>c.kind==0&&(c.pcShaderObjectName=="FAlbedoMap"||c.pcShaderObjectName=="FUVAlbedoMap")).Select(c=>c.pcShaderObjectName+"="+(c.pcFunctionSelectionName??"(unresolved)")).Distinct().ToArray();
   var tex=record.commands.Where(c=>c.kind==3).Select(c=>{
    int n=c.textureIndex;string name=n>=0&&n<count?lib.texturePaths[n]:"(unresolved texture index)";
    bool imported=lib.textures!=null&&n>=0&&n<lib.textures.Length&&lib.textures[n]!=null;
    return "0x"+c.slot.ToString("x")+":"+(c.pcShaderObjectName??"(unresolved)")+"="+name+" (imported="+imported+")";
   }).ToArray();
   return reason+"; tAlbedoMap: "+binding+"; selections: "+string.Join(", ",selections.Take(16))+"; authored alpha policy: "+MaterialPreviewPolicy.SelectAlpha(record.drawFields,out _)+"; texture commands ("+tex.Length+", first 16): "+string.Join(", ",tex.Take(16));
  }
  // Part of the explicit stage import, never a ScriptedImporter callback.
  internal static string PrepareStageImportedMaterials(string stagePath,string rom,string destination,out bool incomplete){
   incomplete=true;
   var before=SnapshotStageMaterials(stagePath);
   Require(SupportedGraphlit(),"Install the documented Graphlit 2.7.5 revision first");
   var libraries=AssetDatabase.GetDependencies(stagePath,true).Where(x=>x.StartsWith(destination,StringComparison.Ordinal)&&x.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)&&AssetImporter.GetAtPath(x) is MrlImporter).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   Require(libraries.Length>0&&libraries.Length<=4096,"No stage material dependencies or stage library budget exceeded");
   string mfx=Path.Combine(Path.GetDirectoryName(rom),"usershader","DDOShaderPackage.mfx");
   Require(File.Exists(mfx),"Original usershader/DDOShaderPackage.mfx not found");
   var bytes=File.ReadAllBytes(mfx);string sha=Hash(bytes);
   Require(sha==MaterialSurfaceAutoPreview.AuditedPackage,"Unsupported MFX package revision");
   const string mfxRelative="usershader/DDOShaderPackage.mfx";
   ArchiveTools.WriteResources(new Dictionary<string,byte[]>{{mfxRelative,bytes}},destination);
   string mfxPath=destination+mfxRelative;
   AssetDatabase.ImportAsset(mfxPath,ImportAssetOptions.ForceSynchronousImport);
   var packageAsset=AssetDatabase.LoadAssetAtPath<SourceDataAsset>(mfxPath);
   Require(packageAsset&&packageAsset.shaderPackageGraph!=null&&packageAsset.sourceSha256==sha,"Imported MFX source graph unavailable");
   const string folder="Assets/DDON/Generated/Graphlit";
   string parent="Assets";
   Require((File.GetAttributes(parent)&FileAttributes.ReparsePoint)==0,"Linked Assets folder refused");
   foreach(string part in new[]{"DDON","Generated","Graphlit"}){
    string next=parent+"/"+part;
    Require(!Directory.Exists(next)||(File.GetAttributes(next)&FileAttributes.ReparsePoint)==0,"Linked generated shader folder refused");
    if(!AssetDatabase.IsValidFolder(next)){Require(!Directory.Exists(next),"Unregistered generated shader folder");Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,part)),"Cannot create generated shader folder");}
    parent=next;
   }
   var shaders=new Dictionary<string,Shader>(StringComparer.Ordinal);
   var verifiedMaterials=new Dictionary<string,string>(StringComparer.Ordinal);
   var rejected=new Dictionary<string,string>(StringComparer.Ordinal);
   var skippedLibraries=new Dictionary<string,string>(StringComparer.Ordinal);
   int configured=0,reusedLibraries=0,reusedGraphs=0,skipped=0,prepared=0,failed=0,verified=0,projectionFailures=0;
   foreach(string path in libraries){
    var importer=AssetImporter.GetAtPath(path) as MrlImporter;var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path);
    string skipReason=!importer||!lib?"Material importer/library unavailable":importer.defaultShader?"Explicit default shader":importer.shaderPackage&&importer.shaderPackage!=packageAsset?"Different shader package":!string.IsNullOrEmpty(importer.graphlitShaderFolder)&&importer.graphlitShaderFolder!=folder?"Different configured graph folder":null;
    if(skipReason!=null){skippedLibraries.Add(path,skipReason);skipped++;continue;}
    try{
     byte[] raw=File.ReadAllBytes(path);var source=MaterialSourceGraph.Build(raw);var strict=new MaterialData(raw);
     Require(source.version==34&&source.records.Length==strict.Records.Length&&lib.entries.Length==strict.Records.Length&&strict.Records.Length<=4096&&strict.Records.Select(x=>x.Hash).Distinct().Count()==strict.Records.Length,"Material library framing or identity mismatch");
     source.BindShaderPackage(packageAsset.shaderPackageGraph,sha);
     var remaps=importer.GetExternalObjectMap();
     var expected=new Dictionary<string,(MaterialSurfacePlan plan,string id)>(StringComparer.Ordinal);
     for(int i=0;i<source.records.Length;i++){
      string key="material_"+strict.Records[i].Hash.ToString("x8",CultureInfo.InvariantCulture);
      if(remaps.ContainsKey(new AssetImporter.SourceAssetIdentifier(typeof(Material),key))){rejected[path+":"+key]="Existing external override preserved";continue;}
      try{
       var plan=ImportedPlan(source,source.records[i],strict.Records[i],i,packageAsset.shaderPackageGraph,sha,out string reason);
       if(plan==null){rejected[path+":"+key]=RejectedMaterialEvidence(source.records[i],strict.Records[i],i,lib,reason);continue;}
       var lowered=LowerSurface(plan);var textures=ImportedTextures(path,lib,plan,lowered);
       if(!shaders.ContainsKey(plan.key)){
        string file="Surface_"+plan.key+".graphlit";
        shaders.Add(plan.key,PrepareImportedGraph(folder+"/"+file,file,lowered.graph,mat=>ApplySurface(mat,lowered,textures,plan.surfaceMode),out bool reused));
        if(reused)reusedGraphs++;
       }
       var entry=lib.entries[i];Require(entry!=null&&entry.sourceName==key&&entry.material&&AssetDatabase.GetAssetPath(entry.material)==path,"Expected original material subasset");
       expected.Add(key,(plan,MaterialIdentity(entry.material)));prepared++;
      }catch(Exception ex) when(PreviewFailure(ex)){failed++;rejected[path+":"+key]="Preparation failed: "+ex.Message;Debug.LogWarning("UnityMT material preparation: "+path+":"+key+": "+ex.Message);}
     }
     if(expected.Count==0){skipped++;continue;}
     importer=AssetImporter.GetAtPath(path) as MrlImporter;
     Require(importer,"Material importer unavailable after graph preparation");
     // Recheck the current settings after graph preparation, which can import
     // dependent assets. Never overwrite a newly assigned user configuration.
     Require(!importer.defaultShader&&(!importer.shaderPackage||importer.shaderPackage==packageAsset)&&(string.IsNullOrEmpty(importer.graphlitShaderFolder)||importer.graphlitShaderFolder==folder),"Material settings changed during preparation");
     var currentRemaps=importer.GetExternalObjectMap();
     Require(expected.Keys.All(key=>!currentRemaps.ContainsKey(new AssetImporter.SourceAssetIdentifier(typeof(Material),key))),"External override changed during preparation");
     bool CanReuseLibrary(){
      if(!importer.experimentalGraphlitPreview||importer.shaderPackage!=packageAsset||importer.graphlitShaderFolder!=folder)return false;
      var current=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path);
      if(!current||current.entries==null||current.entries.Length!=strict.Records.Length)return false;
      try{
       foreach(var entry in current.entries){
        if(entry==null||!entry.material||!entry.material.shader)return false;
        if(currentRemaps.ContainsKey(new AssetImporter.SourceAssetIdentifier(typeof(Material),entry.sourceName)))continue;
        if(!expected.TryGetValue(entry.sourceName,out var candidate)){
         // A formerly supported material must not keep a stale projection.
         if(IsGeneratedSurface(entry.material.shader.name))return false;
         continue;
        }
        if(entry.material.shader!=shaders[candidate.plan.key]||AssetDatabase.GetAssetPath(entry.material)!=path||MaterialIdentity(entry.material)!=candidate.id||entry.projectionStatus!="Graphlit Lit: "+MaterialSurfaceAutoPreview.ModulatedPolicy)return false;
        var lowered=LowerSurface(candidate.plan);var textures=ImportedTextures(path,current,candidate.plan,lowered);
        CheckSurface(entry.material,lowered,textures,candidate.plan.surfaceMode);
       }
       // Ensure every prepared identity was present exactly once.
       return expected.Keys.All(key=>current.entries.Count(e=>e.sourceName==key)==1);
      }catch(Exception ex) when(PreviewFailure(ex)){return false;}
     }
     if(CanReuseLibrary())reusedLibraries++;
     else{
      importer.shaderPackage=packageAsset;importer.graphlitShaderFolder=folder;importer.experimentalGraphlitPreview=true;ImporterSettings.Commit(importer);configured++;
     }
     // Re-read and verify the published library even on the reuse path.
     var published=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path);
     foreach(var pair in expected){
      try{
       Require(published&&published.entries!=null,"Published material library unavailable");
       var entry=published.entries.SingleOrDefault(e=>e!=null&&e.sourceName==pair.Key);
       var plan=pair.Value.plan;
       Require(entry!=null&&entry.material&&entry.material.shader==shaders[plan.key]&&AssetDatabase.GetAssetPath(entry.material)==path,"Prepared candidate not projected: "+(entry?.projectionStatus??"Missing library entry"));
       Require(pair.Value.id!="(nonpersistent)"&&MaterialIdentity(entry.material)==pair.Value.id,"Material subasset identity changed");
       var lowered=LowerSurface(plan);var textures=ImportedTextures(path,published,plan,lowered);
       CheckSurface(entry.material,lowered,textures,plan.surfaceMode);
       verifiedMaterials.Add(pair.Value.id,entry.material.shader.name);verified++;
      }catch(Exception ex) when(PreviewFailure(ex)){projectionFailures++;rejected[path+":"+pair.Key]="Projection failed: "+ex.Message;Debug.LogWarning("UnityMT material projection: "+path+":"+pair.Key+": "+ex.Message);}
     }
    }catch(Exception ex) when(PreviewFailure(ex)){failed++;Debug.LogWarning("UnityMT library preparation: "+path+": "+ex.Message);}
   }
   AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   AssetDatabase.ImportAsset(stagePath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   var after=SnapshotStageMaterials(stagePath);
   int graphlit=after.Values.Count(s=>IsGeneratedSurface(s.shader));
   int verifiedSlots=0,staleSlots=0;
   foreach(var pair in after){
    if(!before.TryGetValue(pair.Key,out var old))continue;
    if(old.materialId!=pair.Value.materialId||old.label!=pair.Value.label){
     staleSlots++;Debug.LogWarning("UnityMT renderer slot material identity changed: "+pair.Key+" "+old.label+" -> "+pair.Value.label);continue;
    }
    if(!verifiedMaterials.TryGetValue(old.materialId,out var expectedShader)){
     if(old.shader!=pair.Value.shader){staleSlots++;Debug.LogWarning("UnityMT unverified renderer shader change: "+pair.Key+" "+old.shader+" -> "+pair.Value.shader);}
     continue;
    }
    if(pair.Value.shader==expectedShader)verifiedSlots++;
    else{staleSlots++;Debug.LogWarning("UnityMT renderer slot shader mismatch: "+pair.Key+" "+pair.Value.label+" expected "+expectedShader+" actual "+pair.Value.shader);}
   }
   // Show only actual stage fallback slots, including libraries where no
   // record was eligible and no importer configuration change took place.
   var fallback=after.Values.Where(x=>!IsGeneratedSurface(x.shader)).GroupBy(x=>new{x.label,x.status,x.shader}).OrderBy(x=>x.Key.label,StringComparer.Ordinal).ToArray();
   string Explain(string label,string status){
    if(rejected.TryGetValue(label,out string evidence))return evidence;
    int colon=label.LastIndexOf(':');
    if(colon>=0&&skippedLibraries.TryGetValue(label.Substring(0,colon),out string skippedReason))return skippedReason;
    return status;
   }
   if(fallback.Length>0)Debug.Log("UnityMT actual fallback slot evidence ("+fallback.Length+" distinct rows; first 256):\n"+string.Join("\n",fallback.Take(256).Select(g=>g.Count()+" slots: "+g.Key.label+" | "+g.Key.shader+" | "+Explain(g.Key.label,g.Key.status))));
   incomplete=failed>0||projectionFailures>0||verified!=prepared||graphlit==0||staleSlots>0||!before.Keys.SequenceEqual(after.Keys)||(prepared>0&&verifiedSlots==0);
   return "Graphlit material preview: "+configured+" libraries configured, "+reusedLibraries+" verified existing libraries reused, "+skipped+" skipped, "+prepared+" candidates prepared, "+verified+" published materials verified, "+shaders.Count+" shared shaders ("+reusedGraphs+" existing artifacts reused), "+failed+" preparation failures, "+projectionFailures+" projection failures; "+graphlit+"/"+after.Count+" renderer slots use generated shaders, "+verifiedSlots+" slots reference verified imported materials, "+staleSlots+" slots have a mismatched shader.\n"+DescribeStageMaterialChanges(before,after);
  }
  // Validation only: explicitly select one prepared MRL in a disposable
  // project. Never remove generated graphs, original files or external remaps.
  public static void RunImportedFallbackBatch(){
   var args=Environment.GetCommandLineArgs();
   Require(args.Contains("--isolated-validation"),"Use a disposable validation project and explicitly pass --isolated-validation");
   int arg=Array.IndexOf(args,"--mrl-asset");Require(arg>=0&&arg+1<args.Length,"Missing --mrl-asset");
   string path=args[arg+1];
   int caseArg=Array.IndexOf(args,"--fallback-case");
   string selectedCase=caseArg<0?"all":caseArg+1<args.Length?args[caseArg+1]:"";
   Require(new[]{"all","disabled","missing","missing-file","custom"}.Contains(selectedCase),"Expected --fallback-case all, disabled, missing, missing-file, or custom");
   Require(path.StartsWith("Assets/DDON/nativePC/rom/",StringComparison.Ordinal)&&path.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)&&!path.Contains("\\")&&!path.Split('/').Any(x=>x==""||x=="."||x==".."),"Expected an imported validation MRL");
   MrlImporter LoadImporter(){var i=AssetImporter.GetAtPath(path) as MrlImporter;Require(i,"MRL importer missing");return i;}
   var importer=LoadImporter();
   Require(importer.experimentalGraphlitPreview&&!importer.defaultShader&&importer.shaderPackage&&!string.IsNullOrEmpty(importer.graphlitShaderFolder)&&SupportedGraphlit(),"Expected prepared Graphlit MRL with no explicit default shader");
   string folder=importer.graphlitShaderFolder;
   string missing=folder+"/__UnityMTMissing_"+Guid.NewGuid().ToString("N");
   Require(!Directory.Exists(missing)&&!AssetDatabase.IsValidFolder(missing),"Missing-folder probe path already exists");
   string emptyFolder=null;
   if(selectedCase=="missing-file"){
    int emptyArg=Array.IndexOf(args,"--empty-graph-folder");Require(emptyArg>=0&&emptyArg+1<args.Length,"Specify an existing empty Assets folder with --empty-graph-folder");
    emptyFolder=args[emptyArg+1].TrimEnd('/');
    Require(emptyFolder.StartsWith("Assets/",StringComparison.Ordinal)&&!emptyFolder.Contains("\\")&&!emptyFolder.Split('/').Any(x=>x==""||x=="."||x=="..")&&AssetDatabase.IsValidFolder(emptyFolder)&&Directory.Exists(emptyFolder),"Expected a registered project folder");
    string current=emptyFolder;
    while(!string.IsNullOrEmpty(current)){
     Require((File.GetAttributes(current)&FileAttributes.ReparsePoint)==0,"Linked empty graph folder refused");
     current=Path.GetDirectoryName(current);
    }
    Require(!Directory.EnumerateFileSystemEntries(emptyFolder).Any(),"Graph test folder must be empty");
   }
   var standard=Shader.Find("Standard");Require(standard,"Standard shader missing");
   SortedDictionary<string,(string id,string shader,string status,string selected)> Snapshot(){
    var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path);Require(lib&&lib.entries!=null&&lib.entries.Length>0,"Published material library missing");
    var originals=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Where(x=>x&&AssetDatabase.IsSubAsset(x)).ToLookup(x=>x.name,StringComparer.Ordinal);
    var result=new SortedDictionary<string,(string id,string shader,string status,string selected)>(StringComparer.Ordinal);
    foreach(var entry in lib.entries){
     Require(entry!=null&&entry.material&&entry.material.shader,"Published material or shader missing");
     var matches=originals[entry.sourceName];Require(matches.Count()==1,"Original material identity ambiguous: "+entry.sourceName);
     var material=matches.Single();Require(material.shader,"Original material shader missing");
     string id=MaterialIdentity(material),selected=MaterialIdentity(entry.material);
     Require(id!="(nonpersistent)"&&selected!="(nonpersistent)","Nonpersistent material: "+entry.sourceName);
     result.Add(entry.sourceName,(id,material.shader.name,entry.projectionStatus??"",selected));
    }
    return result;
   }
   var before=Snapshot();int graphlit=before.Values.Count(x=>IsGeneratedSurface(x.shader));Require(graphlit>0,"No prepared Graphlit materials to exercise");
   var originalRemaps=importer.GetExternalObjectMap().ToDictionary(x=>x.Key,x=>x.Value is Material mat?MaterialIdentity(mat):null);
   void CheckIdentity(SortedDictionary<string,(string id,string shader,string status,string selected)> state){
    Require(before.Keys.SequenceEqual(state.Keys),"Library entry keys changed");
    foreach(var pair in state)Require(pair.Value.id==before[pair.Key].id&&pair.Value.selected==before[pair.Key].selected,"Material or external override identity changed: "+pair.Key);
    var current=LoadImporter().GetExternalObjectMap();
    Require(current.Count==originalRemaps.Count&&originalRemaps.All(x=>current.TryGetValue(x.Key,out var obj)&&(obj is Material mat?MaterialIdentity(mat):null)==x.Value),"External remap changed");
   }
   string sourceGuid=AssetDatabase.AssetPathToGUID(path);Require(!string.IsNullOrEmpty(sourceGuid),"MRL source GUID unavailable");
   void Set(string step,bool enabled,string graphFolder,Shader defaultShader){
    Debug.Log("UnityMT fallback step BEGIN: "+step+"; path="+path+"; guid="+sourceGuid);
    Require(File.Exists(path)&&File.Exists(path+".meta")&&AssetDatabase.AssetPathToGUID(path)==sourceGuid,"Refusing to change settings for missing or changed source identity before "+step);
    var i=LoadImporter();i.experimentalGraphlitPreview=enabled;i.graphlitShaderFolder=graphFolder;i.defaultShader=defaultShader;ImporterSettings.Commit(i);
    Require(File.Exists(path)&&File.Exists(path+".meta")&&AssetDatabase.AssetPathToGUID(path)==sourceGuid,"MRL source identity unavailable after "+step);
    LoadImporter();Debug.Log("UnityMT fallback step IMPORTED: "+step);
   }
   Exception failure=null;
   try{
    if(selectedCase=="all"||selectedCase=="disabled"){
     Set("disabled",false,folder,null);
     var disabled=Snapshot();CheckIdentity(disabled);
     Require(disabled.Values.All(x=>x.shader==standard.name),"Disabling did not restore Standard fallback");
     Debug.Log("UnityMT fallback step PASS: disabled");
     if(selectedCase=="all"){
      Set("restore before missing graph",true,folder,null);
      var restored=Snapshot();CheckIdentity(restored);
      foreach(var pair in restored)Require(pair.Value.shader==before[pair.Key].shader&&pair.Value.status==before[pair.Key].status,"Intermediate restore differs: "+pair.Key);
     }
    }
    if(selectedCase=="all"||selectedCase=="missing"||selectedCase=="missing-file"){
     // Missing-folder and missing-file runs start directly from the prepared
     // projection, without first passing through the disabled state.
     string target=selectedCase=="missing-file"?emptyFolder:missing;
     string reason=selectedCase=="missing-file"?"Shared graph not prepared":"Shared graph not prepared: folder unavailable";
     Set(selectedCase=="missing-file"?"missing file":"missing folder",true,target,null);
     var absent=Snapshot();CheckIdentity(absent);
     Require(absent.Values.All(x=>x.shader==standard.name),"Missing graph did not retain Standard fallback");
     foreach(var key in before.Keys.Where(k=>IsGeneratedSurface(before[k].shader)))Require(absent[key].status.EndsWith(reason,StringComparison.Ordinal),"Expected missing graph reason absent: "+key);
     Debug.Log("UnityMT fallback step PASS: "+(selectedCase=="missing-file"?"missing file":"missing folder"));
    }
    if(selectedCase=="all"||selectedCase=="custom"){
     Set("explicit default shader",true,folder,standard);
     var custom=Snapshot();CheckIdentity(custom);
     Require(custom.Values.All(x=>x.shader==standard.name),"Explicit default shader did not win");
     Debug.Log("UnityMT fallback step PASS: explicit default shader");
    }
   }catch(Exception ex){failure=ex;Debug.LogException(ex);throw;}
   finally{
    // Do not let a failed restore replace the original failing-step exception.
    // Never regenerate a lost .meta or assign a different source identity.
    try{
     Set("restore",true,folder,null);
     var restored=Snapshot();CheckIdentity(restored);
     foreach(var pair in restored)Require(pair.Value.shader==before[pair.Key].shader&&pair.Value.status==before[pair.Key].status,"Restored Graphlit projection differs: "+pair.Key);
     Debug.Log("UnityMT imported fallback probe: original settings, shader projection and external remaps restored.");
    }catch(Exception restore){
     Debug.LogError("UnityMT fallback restore failed; stop using this disposable project for acceptance: "+restore);
     if(failure==null)throw;
    }
   }
   Debug.Log("UnityMT imported fallback probe PASS: "+selectedCase+"; "+graphlit+" Graphlit originals, "+before.Count+" stable material identities.");
  }
  public static void RunLibraryPreviewBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   string policy=Arg("--preview-policy");Require(MaterialSurfaceAutoPreview.Supports(policy),"Explicit preview policy required");
   int uv=int.Parse(Arg("--preview-uv"),CultureInfo.InvariantCulture);
   Require(uv>=0&&uv<=3,"Explicit UV channel 0–3 required");
   GenerateLibraryPreview(Arg("--mfx"),Arg("--mrl-asset"),Arg("--graphlit-folder"),uv,args.Contains("--apply-remaps"),policy,NativeLightingArgs(args));
  }
  // Dependency-based stage discovery uses the already-imported Unity graph.
  // It does not invent an MRL list from resource names or open/save a user scene.
  public static void RunStagePreviewBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   string policy=Arg("--preview-policy");Require(MaterialSurfaceAutoPreview.Supports(policy),"Explicit preview policy required");
   int uv=int.Parse(Arg("--preview-uv"),CultureInfo.InvariantCulture);
   Require(uv>=0&&uv<=3,"Explicit UV channel 0–3 required");
   string stage=Arg("--stage-asset"),folder=Arg("--graphlit-folder").TrimEnd('/');
   Require(stage.StartsWith("Assets/",StringComparison.Ordinal)&&!stage.Contains("\\")&&!stage.Split('/').Any(x=>x==""||x=="."||x=="..")&&AssetDatabase.LoadMainAssetAtPath(stage),"Expected an existing imported stage asset");
   var libraries=AssetDatabase.GetDependencies(stage,true).Where(x=>x.EndsWith(".mrl",StringComparison.OrdinalIgnoreCase)&&AssetImporter.GetAtPath(x) is MrlImporter).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   Require(libraries.Length>0&&libraries.Length<=4096,"No imported MRL dependencies or stage library budget exceeded");
   var before=SnapshotStageMaterials(stage);
   bool apply=args.Contains("--apply-remaps");var native=NativeLightingArgs(args);
   int succeeded=0,failed=0;
   foreach(string library in libraries){
    try{GenerateLibraryPreview(Arg("--mfx"),library,folder,uv,apply,policy,native);succeeded++;}
    catch(Exception e) when(e is InvalidDataException||e is InvalidOperationException||e is IOException||e is ArgumentException||e is System.Reflection.TargetInvocationException||e is OverflowException){failed++;Debug.LogWarning("UnityMT stage preview library failed: "+library+": "+e.Message);}
   }
   // Resolve dependencies again after the explicit MRL reimports. Prefab-like
   // assets can also be inspected without opening a scene or modifying objects.
   var dependencies=AssetDatabase.GetDependencies(stage,true);
   int generatedDependencies=dependencies.Count(x=>x.StartsWith(folder+"/Preview_",StringComparison.Ordinal)&&x.EndsWith(".mat",StringComparison.Ordinal));
   var root=AssetDatabase.LoadAssetAtPath<GameObject>(stage);
   int slots=-1,generatedSlots=-1;
   if(root){
    var materials=root.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();
    slots=materials.Length;generatedSlots=materials.Count(m=>m&&AssetDatabase.GetAssetPath(m).StartsWith(folder+"/Preview_",StringComparison.Ordinal));
   }
   Debug.Log("UnityMT stage preview: "+succeeded+"/"+libraries.Length+" library calls succeeded; "+failed+" failed; "+generatedDependencies+" generated material dependencies; "+generatedSlots+"/"+slots+" renderer slots (negative means not a prefab-like asset). Visual parity not measured.");
   Debug.Log(DescribeStageMaterialChanges(before,SnapshotStageMaterials(stage)));
   Require(failed==0,"One or more stage libraries failed; successful generated assets/remaps retained");
  }
  static NativeLightingOptions NativeLightingArgs(string[] args)=>new NativeLightingOptions{vrcLightVolumes=args.Contains("--vrc-light-volumes"),bakedEmission=args.Contains("--baked-emission")};
  public static void GenerateLibraryPreview(string mfxFile,string mrlPath,string folder,int uv,bool applyRemaps,string policy=MaterialSurfaceAutoPreview.Policy,NativeLightingOptions native=null){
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
   var additions=new List<(AssetImporter.SourceAssetIdentifier id,Material material,string hash)>();
   var shaders=new Dictionary<string,Shader>(StringComparer.Ordinal);
   var reasons=new SortedDictionary<string,int>(StringComparer.Ordinal);
   int generated=0,failed=0,skipped=0;
   void Count(string reason){reasons.TryGetValue(reason,out int n);reasons[reason]=n+1;}
   for(int i=0;i<source.records.Length;i++){
    var record=source.records[i];string hash=strict.Records[i].Hash.ToString("x8",CultureInfo.InvariantCulture),name="material_"+hash;
    var entry=lib.entries[i];var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),name);
    try{
     Require(MaterialPreviewPolicy.Matches(record,strict.Records[i],i)&&entry!=null&&entry.hash==hash&&entry.sourceName==name,"Original record/library identity mismatch");
     if(existing.ContainsKey(id)){skipped++;Count("Existing external override preserved");continue;}
     Require(entry.material&&AssetDatabase.GetAssetPath(entry.material)==mrlPath,"Library material is not its original subasset");
     var graph=MaterialOperationGraph.Build(source,record,package,packageSha,MaterialSurfaceAutoPreview.NeedsProperties(policy));
     var sampling=MaterialSamplingBindings.Build(source,record,package,packageSha);
     var passes=MaterialSurfaceAudit.Build(source,record,package,packageSha);
     if(!MaterialSurfaceAutoPreview.TryBuild(record,graph,sampling,passes,uv,out var recipe,out string reason,policy,package)){skipped++;Count(reason);continue;}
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
      var libPath=lib.texturePaths!=null&&request.textureIndex>=0&&request.textureIndex<lib.texturePaths.Length?lib.texturePaths[request.textureIndex]:null;var libTex=lib.textures!=null&&request.textureIndex>=0&&request.textureIndex<lib.textures.Length?lib.textures[request.textureIndex]:null;Require(lib.texturePaths!=null&&lib.textures!=null&&request.textureIndex>=0&&request.textureIndex<lib.texturePaths.Length&&request.textureIndex<lib.textures.Length&&libPath.Replace('\\','/')==request.sourcePath.Replace('\\','/')&&libTex!=null,"Imported library texture assignment mismatch: index="+request.textureIndex+" expected="+request.sourcePath+" library="+libPath+" textureAssigned="+(libTex!=null));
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
     additions.Add((id,material,hash));generated++;Count("Generated "+recipe.surfaceMode+" preview");
    }catch(Exception ex) when(ex is InvalidDataException||ex is InvalidOperationException||ex is IOException||ex is ArgumentException||ex is System.Reflection.TargetInvocationException||ex is OverflowException){
     failed++;Count("Generation/preflight failure");Debug.LogWarning("UnityMT preview "+hash+": "+ex.Message);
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
