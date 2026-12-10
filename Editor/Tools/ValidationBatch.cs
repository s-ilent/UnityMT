using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityMT {
 // Headless validation of the shipped import path.
 //   Unity.exe -batchmode -nographics -quit -projectPath <project> \
 //     -executeMethod UnityMT.ValidationBatch.Run -- --install <dir> --out <dir> --stages st0322,st0330
 // Writes stage-unity.json and returns a non-zero exit code if a stage cannot be imported.
 public static class ValidationBatch {
  const string ValidationRoot="Assets/DDON/_Validation";

  [Serializable] internal sealed class Config {
   public string install;public string output;public string[] stages;public int region=5;public int collision=1;
   public bool props=true;public bool trees=true;public bool lights=true;public bool grass=false;public bool outdoorProps=false;public bool reimport=true;public string remapTest;public bool render=false;public bool doubleSided=false;public bool flat=false;public bool includeSpecial=false;public string rigidAsset;public bool projectionAudit=false;public string isolate;public string extractArcs;public string removeRemaps;public string weatherProbe;public string lightmapProbe;public string lightmapDiagnose;public bool animatedProps=false;public bool graphlitMaterials=false;public string motionTest;public bool resetRigid=false;public string particleAssets;public int renderWidth=1280;public int renderHeight=720;
  }

  public static void Run(){
   int exit=0;var report=new StringBuilder();string outDir="";var cfg=new Config{stages=new string[0]};string configPath=null;
   string[] argv=Environment.GetCommandLineArgs();int i=Array.IndexOf(argv,"--");
   if(i>=0)for(int j=i+1;j<argv.Length;j++){string a=argv[j];
    switch(a){
     case "--config":configPath=argv[++j];break;
     case "--install":cfg.install=argv[++j];break;
     case "--out":cfg.output=argv[++j];break;
     case "--stages":cfg.stages=argv[++j].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);break;
     case "--region":cfg.region=int.Parse(argv[++j],CultureInfo.InvariantCulture);break;
     case "--collision":cfg.collision=int.Parse(argv[++j],CultureInfo.InvariantCulture);break;
     case "--props":cfg.props=argv[++j]!="0";break;
     case "--trees":cfg.trees=argv[++j]!="0";break;
     case "--lights":cfg.lights=argv[++j]!="0";break;
     case "--grass":cfg.grass=argv[++j]!="0";break;
     case "--outdoor-props":cfg.outdoorProps=argv[++j]!="0";break;
     case "--double-sided":cfg.doubleSided=argv[++j]!="0";break;
     case "--flat":cfg.flat=argv[++j]!="0";break;
     case "--include-special":cfg.includeSpecial=argv[++j]!="0";break;
     case "--rigid-asset":cfg.rigidAsset=argv[++j];break;
     case "--projection-audit":cfg.projectionAudit=argv[++j]!="0";break;
     case "--animated-props":cfg.animatedProps=argv[++j]!="0";break;
     case "--graphlit-materials":cfg.graphlitMaterials=argv[++j]!="0";break;
     case "--motion-test":cfg.motionTest=argv[++j];break;
     case "--reset-rigid":cfg.resetRigid=argv[++j]!="0";break;
     case "--particle-assets":cfg.particleAssets=argv[++j];break;
     case "--extract-arcs":cfg.extractArcs=argv[++j];break;
     case "--isolate":cfg.isolate=argv[++j];break;
     case "--reimport":cfg.reimport=argv[++j]!="0";break;
     case "--render":cfg.render=argv[++j]!="0";break;
     case "--remove-remaps":cfg.removeRemaps=argv[++j];break;
     case "--weather-probe":cfg.weatherProbe=argv[++j];break;
     case "--lightmap-probe":cfg.lightmapProbe=argv[++j];break;
     case "--lightmap-diagnose":cfg.lightmapDiagnose=argv[++j];break;
     case "--remap-test":cfg.remapTest=argv[++j];break;
    }}
   // A config file sidesteps command-line quoting for install paths with spaces or apostrophes.
   if(configPath!=null)cfg=JsonUtility.FromJson<Config>(File.ReadAllText(configPath));
   outDir=cfg.output;
   if(string.IsNullOrEmpty(outDir))throw new ArgumentException("--out is required");
   Directory.CreateDirectory(outDir);
   if(!string.IsNullOrEmpty(cfg.extractArcs)){ExtractArcs(cfg,cfg.extractArcs);}
   if(!string.IsNullOrEmpty(cfg.removeRemaps)){RemoveGeneratedRemaps(cfg.removeRemaps);}
   if(!string.IsNullOrEmpty(cfg.weatherProbe)){WeatherImporterProbe(cfg.weatherProbe);}
   if(!string.IsNullOrEmpty(cfg.lightmapProbe)){LightmapModeProbe(cfg.lightmapProbe);}
   if(!string.IsNullOrEmpty(cfg.lightmapDiagnose)){LightmapUnwrapDiagnose(cfg.lightmapDiagnose);}
   Debug.Log($"UnityMT validation: install={cfg.install} stages={string.Join(",",cfg.stages??new string[0])} out={outDir}");
   var stages=new List<string>(cfg.stages??new string[0]);
   var entries=new List<string>();
   report.Append("{\n  \"unityVersion\": ").Append(J(Application.unityVersion))
     .Append(",\n  \"install\": ").Append(J(cfg.install))
     .Append(",\n  \"outdoorRegion\": ").Append(cfg.region)
     .Append(",\n  \"collisionPreview\": ").Append(cfg.collision)
     .Append(",\n  \"graphlitMaterials\": ").Append(cfg.graphlitMaterials?"true":"false")
     .Append(",\n  \"stages\": [\n");
   foreach(string stage in stages){
    var sw=System.Diagnostics.Stopwatch.StartNew();string path=null,message=null;bool outdoor=false;string error=null;
    try{path=SceneBrowser.ImportForValidation(cfg.install,stage,cfg.region,cfg.collision,cfg.props,cfg.trees,cfg.lights,cfg.grass,cfg.outdoorProps,cfg.animatedProps,out message,out outdoor,cfg.graphlitMaterials);}
    catch(Exception ex){error=ex.GetType().Name+": "+ex.Message;Debug.LogException(ex);}
    string entry;
    if(error==null){
     var first=Inspect(path,outdoor,cfg.region);
     string reimportJson="null";
     if(cfg.reimport){
      try{
       AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
       var second=Inspect(path,outdoor,cfg.region);bool stable=first.SameTopology(second);
       reimportJson="{\"stable\": "+(stable?"true":"false")+", \"renderedAfter\": "+second.Render.PopulatedRenderers+", \"meshesAfter\": "+second.Render.Meshes+", \"verticesAfter\": "+second.Render.Vertices+", \"inspectionAfter\": "+second.ToJson()+"}";
       if(!stable){exit=1;error="Stage topology changed during synchronous reimport";Debug.LogError(stage+": "+error);}
      }catch(Exception ex){exit=1;error="Stage reimport failed: "+ex.Message;reimportJson="{\"error\": "+J(ex.Message)+"}";Debug.LogException(ex);}
     }
     entry="    {\"id\": "+J(stage)+", \"outdoor\": "+(outdoor?"true":"false")+", \"path\": "+J(path)+", \"seconds\": "+sw.Elapsed.TotalSeconds.ToString("F1",CultureInfo.InvariantCulture)+", \"inspection\": "+first.ToJson()+", \"reimport\": "+reimportJson+", \"message\": "+J(message)+", \"error\": "+J(error)+"}";
    }else{
     entry="    {\"id\": "+J(stage)+", \"outdoor\": "+(outdoor?"true":"false")+", \"path\": null, \"seconds\": "+sw.Elapsed.TotalSeconds.ToString("F1",CultureInfo.InvariantCulture)+", \"inspection\": null, \"reimport\": null, \"message\": "+J(message)+", \"error\": "+J(error)+"}";
     exit=1;
    }
    entries.Add(entry);Debug.Log("UnityMT validation: "+stage+" -> "+(error??path));
   }
   if (cfg.resetRigid) {
    foreach (string stage in stages) {
     try { ResetRigidFlags(cfg, stage); }
     catch (Exception ex) { Debug.LogException(ex); exit = 1; }
    }
   }
   if (!string.IsNullOrEmpty(cfg.particleAssets)) {
    try { ParticleEntries(cfg.particleAssets, outDir); }
    catch (Exception ex) { Debug.LogException(ex); exit = 1; }
   }
   if (!string.IsNullOrEmpty(cfg.motionTest)) {
    try { MotionTest(cfg, cfg.motionTest, outDir); }
    catch (Exception ex) { Debug.LogException(ex); exit = 1; }
   }
   if (!string.IsNullOrEmpty(cfg.rigidAsset)) {
    try { RigidTest(cfg, cfg.rigidAsset, outDir); }
    catch (Exception ex) { Debug.LogException(ex); exit = 1; }
   }
   if (cfg.projectionAudit) {
    foreach (string stage in stages) {
     try { ProjectionAudit(cfg, stage, outDir); }
     catch (Exception ex) { Debug.LogException(ex); exit = 1; }
    }
   }
   if (cfg.render) {
    foreach (string stage in stages) {
     try { RenderStage(cfg, stage, outDir); }
     catch (Exception ex) { Debug.LogException(ex); exit = 1; }
    }
   }
   report.Append(string.Join(",\n",entries));
   string remapTarget=cfg.remapTest;
   // "auto" resolves to the smallest generated MRL, so the remap test needs no
   // caller-supplied path and always exercises a real imported material library.
   if(remapTarget=="auto"){
    string root=Path.Combine(Path.GetDirectoryName(Application.dataPath)??"","Assets/DDON/nativePC/rom").Replace('\\','/');
    if(Directory.Exists(root)){
     remapTarget=Directory.GetFiles(root,"*.mrl",SearchOption.AllDirectories)
       .OrderBy(p=>p.Length).Select(p=>p.Replace('\\','/'))
       .Select(p=>{int at=p.IndexOf("/Assets/",StringComparison.Ordinal);return at>=0?p.Substring(at+1):null;})
       .FirstOrDefault(p=>p!=null);
    }
   }
   report.Append("\n  ],\n  \"remapTest\": ").Append(string.IsNullOrEmpty(remapTarget)?"null":RemapSurvival(remapTarget))
     .Append(",\n  \"exitCode\": ").Append(exit).Append("\n}\n");
   File.WriteAllText(Path.Combine(outDir,"stage-unity.json"),report.ToString());
   Debug.Log("UnityMT validation complete: "+outDir+"/stage-unity.json");
   EditorApplication.Exit(exit);
  }

  // ---------------------------------------------------------------- inspect
  internal sealed class RenderStats {
   internal int Renderers,PopulatedRenderers,Meshes,Vertices,Triangles,NonFiniteVertices,NonFiniteNormals,NonFiniteUv,NonUnitNormals;
   internal int SkinnedProps,SkinnedRendered,SkinnedVertices,SkinnedFallbackMaterials;
   internal readonly HashSet<string> MotionClipSources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   internal int MotionClips;
   internal readonly List<string> Materials=new List<string>(),Shaders=new List<string>();
   internal int ExternalMaterials;
   internal string Bounds="-";
   internal void Add(Transform root){
    if(!root)return;
    foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){
     var mesh=filter.sharedMesh;if(!mesh)continue;
     Meshes++;Vertices+=mesh.vertexCount;Triangles+=mesh.triangles.Length/3;
     var renderer=filter.GetComponent<MeshRenderer>();if(!renderer)continue;
     // A prefab asset is not in a scene, so activeInHierarchy is always false here;
     // walk activeSelf up to the prefab root instead.
     Renderers++;if(renderer.enabled&&ActiveInPrefab(filter.transform))PopulatedRenderers++;
     var material=renderer.sharedMaterial;
     if(!material){Materials.Add("(null)");continue;}
     string materialPath=AssetDatabase.GetAssetPath(material);
     string label=material.name+(string.IsNullOrEmpty(materialPath)?"":" @ "+materialPath);
     if(!Materials.Contains(label))Materials.Add(label);
     if(!string.IsNullOrEmpty(materialPath)&&materialPath.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)&&!materialPath.Contains("_Validation"))ExternalMaterials++;
     string shader=material.shader?material.shader.name:"(missing shader)";if(!Shaders.Contains(shader))Shaders.Add(shader);
     if(mesh.vertexCount>0){
      var bounds=mesh.bounds;Bounds=bounds.center.ToString("F2")+" / "+bounds.extents.ToString("F2");
      NonFiniteVertices+=mesh.vertices.Count(v=>!Finite(v));
      var normals=mesh.normals;NonFiniteNormals+=normals.Count(v=>!Finite(v));NonUnitNormals+=normals.Count(v=>Mathf.Abs(v.magnitude-1f)>0.2f);
      NonFiniteUv+=mesh.uv.Count(v=>!Finite(v));
     }
    }
   
    foreach(var sk in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
     var skinnedMesh=sk.sharedMesh;if(!skinnedMesh)continue;
     SkinnedProps++;SkinnedVertices+=skinnedMesh.vertexCount;
     if(sk.enabled&&ActiveInPrefab(sk.transform))SkinnedRendered++;
     foreach(var m in sk.sharedMaterials)if(!m||m.name.StartsWith("fallback_"))SkinnedFallbackMaterials++;
    }
}
   static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
   static bool Finite(Vector2 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y);
   internal static bool ActiveInPrefab(Transform t){
    for(var cursor=t;cursor!=null;cursor=cursor.parent)if(!cursor.gameObject.activeSelf)return false;
    return true;
   }
  }

  internal sealed class LayoutStats { internal string Name; internal int Anchors,AnchorsWithMesh,PropInstances,MeshRenderers; }

  internal sealed class Inspection {
   internal string Path,Root;
   internal int Transforms,ChildCount;
   internal RenderStats Render=new RenderStats(),Props=new RenderStats(),Trees=new RenderStats(),Grass=new RenderStats(),CollisionMeshes=new RenderStats();
   internal readonly List<LayoutStats> Layouts=new List<LayoutStats>();
   internal readonly List<string> InactiveRenderObjects=new List<string>();
   internal int MeshColliders,EnabledMeshColliders,CollisionSlots,ActiveCollisionVertices,ActiveCollisionTriangles;
   internal readonly List<string> ActiveCollisionAssets=new List<string>();
   internal int LightCount,LightsEnabled;
   internal bool RenderSubtreePresent;

   static bool SameMeshes(RenderStats a,RenderStats b)=>a.Meshes==b.Meshes&&a.Vertices==b.Vertices&&a.Triangles==b.Triangles&&a.PopulatedRenderers==b.PopulatedRenderers&&a.SkinnedProps==b.SkinnedProps&&a.SkinnedRendered==b.SkinnedRendered&&a.SkinnedVertices==b.SkinnedVertices;
   internal bool SameTopology(Inspection other)=>RenderSubtreePresent&&other.RenderSubtreePresent
    &&SameMeshes(Render,other.Render)&&SameMeshes(Props,other.Props)&&SameMeshes(Trees,other.Trees)&&SameMeshes(Grass,other.Grass)
    &&Layouts.Count==other.Layouts.Count&&Layouts.Select(l=>l.Name+":"+l.Anchors+":"+l.AnchorsWithMesh).SequenceEqual(other.Layouts.Select(l=>l.Name+":"+l.Anchors+":"+l.AnchorsWithMesh))
    &&EnabledMeshColliders==other.EnabledMeshColliders&&ActiveCollisionVertices==other.ActiveCollisionVertices&&ActiveCollisionTriangles==other.ActiveCollisionTriangles&&ActiveCollisionAssets.SequenceEqual(other.ActiveCollisionAssets)
    &&LightCount==other.LightCount&&LightsEnabled==other.LightsEnabled;

   internal string ToJson(){
    var sb=new StringBuilder(1024);
    sb.Append("{\"root\": ").Append(J(Root)).Append(", \"transforms\": ").Append(Transforms).Append(", \"children\": ").Append(ChildCount);
    sb.Append(", \"renderSubtree\": ").Append(RenderSubtreePresent?"true":"false");
    sb.Append(", \"render\": ").Append(RenderJson(Render));
    sb.Append(", \"props\": ").Append(RenderJson(Props));
    sb.Append(", \"trees\": ").Append(RenderJson(Trees));
    sb.Append(", \"grass\": ").Append(RenderJson(Grass));
    sb.Append(", \"layouts\": [").Append(string.Join(", ",Layouts.Select(l=>"{\"name\": "+J(l.Name)+", \"anchors\": "+l.Anchors+", \"anchorsWithMesh\": "+l.AnchorsWithMesh+", \"propInstances\": "+l.PropInstances+", \"meshRenderers\": "+l.MeshRenderers+"}"))).Append(']');
    sb.Append(", \"collision\": {\"meshColliders\": ").Append(MeshColliders).Append(", \"enabled\": ").Append(EnabledMeshColliders).Append(", \"slots\": ").Append(CollisionSlots).Append(", \"activeVertices\": ").Append(ActiveCollisionVertices).Append(", \"activeTriangles\": ").Append(ActiveCollisionTriangles).Append(", \"activeAssets\": [").Append(string.Join(", ",ActiveCollisionAssets.Select(J))).Append("], \"meshes\": ").Append(RenderJson(CollisionMeshes)).Append('}');
    sb.Append(", \"lights\": {\"count\": ").Append(LightCount).Append(", \"enabled\": ").Append(LightsEnabled).Append('}');
    sb.Append(", \"inactiveRenderObjects\": [").Append(string.Join(", ",InactiveRenderObjects.Select(J))).Append(']');
    sb.Append('}');
    return sb.ToString();
   }

   static string RenderJson(RenderStats s)=> "{\"renderers\": "+s.Renderers+", \"populated\": "+s.PopulatedRenderers+", \"meshes\": "+s.Meshes+", \"vertices\": "+s.Vertices+", \"triangles\": "+s.Triangles+", \"skinnedProps\": "+s.SkinnedProps+", \"skinnedRendered\": "+s.SkinnedRendered+", \"skinnedVertices\": "+s.SkinnedVertices+", \"skinnedFallbackMaterials\": "+s.SkinnedFallbackMaterials+", \"motionClips\": "+s.MotionClips+", \"nonFiniteVertices\": "+s.NonFiniteVertices+", \"nonFiniteNormals\": "+s.NonFiniteNormals+", \"nonUnitNormals\": "+s.NonUnitNormals+", \"nonFiniteUv\": "+s.NonFiniteUv+", \"externalMaterials\": "+s.ExternalMaterials+", \"bounds\": "+J(s.Bounds)+", \"materials\": ["+string.Join(", ",s.Materials.Take(24).Select(J))+"]"+", \"shaders\": ["+string.Join(", ",s.Shaders.Select(J))+"]}";
  }

  // Direct children of the Render_ subtree that are inactive, with their mesh
  // counts. Separates "geometry failed to import" from "geometry imported but is
  // disabled", which the draw-mode rule and authored hierarchy can both cause.
  static void CollectInactive(Transform renderRoot,Inspection result){
   for(int i=0;i<renderRoot.childCount;i++){
    var child=renderRoot.GetChild(i);
    if(child.gameObject.activeSelf)continue;
    int meshes=child.GetComponentsInChildren<MeshFilter>(true).Count(f=>f.sharedMesh);
    result.InactiveRenderObjects.Add(child.name+" (meshes="+meshes+")");
   }
  }

  static Inspection Inspect(string path,bool outdoor,int region){   var result=new Inspection{Path=path};
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   if(!prefab)return result;
   result.Root=prefab.name;
   result.Transforms=prefab.GetComponentsInChildren<Transform>(true).Length;
   result.ChildCount=prefab.transform.childCount;
   Transform scope=prefab.transform;
   if(outdoor)scope=scope.Find("Region_"+region.ToString("D2"));
   if(scope){
    result.ChildCount=scope.childCount;
    for(int i=0;i<scope.childCount;i++){
     var child=scope.GetChild(i);
     if(child.name.StartsWith("Render_",StringComparison.Ordinal)){result.RenderSubtreePresent=true;result.Render.Add(child);CollectInactive(child,result);}
     else if(child.name.StartsWith("Layout_")){
      var stats=new LayoutStats{Name=child.name,Anchors=child.childCount};
      for(int a=0;a<child.childCount;a++){var anchor=child.GetChild(a);
       bool mesh=false;for(int c=0;c<anchor.childCount;c++){var prop=anchor.GetChild(c);var r=new RenderStats();r.Add(prop);result.Render.SkinnedProps+=r.SkinnedProps;foreach(var sk in prop.GetComponentsInChildren<SkinnedMeshRenderer>(true)){var sm=sk.sharedMesh;if(!sm)continue;string sp=AssetDatabase.GetAssetPath(sm);if(!string.IsNullOrEmpty(sp)&&result.Render.MotionClipSources.Add(sp))result.Render.MotionClips+=AssetDatabase.LoadAllAssetsAtPath(sp).OfType<AnimationClip>().Count();}result.Render.SkinnedRendered+=r.SkinnedRendered;result.Render.SkinnedVertices+=r.SkinnedVertices;result.Render.SkinnedFallbackMaterials+=r.SkinnedFallbackMaterials;if(r.Meshes>0||r.SkinnedProps>0){mesh=true;stats.PropInstances++;stats.MeshRenderers+=r.Renderers+r.SkinnedProps;result.Props.Add(prop);} }
       if(mesh)stats.AnchorsWithMesh++;
      }
      result.Layouts.Add(stats);
     }
     else if(child.name.StartsWith("Collision_")){result.CollisionSlots++;var stats=new RenderStats();stats.Add(child);result.CollisionMeshes.Meshes+=stats.Meshes;result.CollisionMeshes.Vertices+=stats.Vertices;result.CollisionMeshes.Renderers+=stats.Renderers;result.CollisionMeshes.PopulatedRenderers+=stats.PopulatedRenderers;}
     else if(child.name.StartsWith("Trees_")){result.Trees.Add(child);}
     else if(child.name.StartsWith("Grass_")){result.Grass.Add(child);}
    }
    if(!result.RenderSubtreePresent)result.Render.Add(scope);
   }
   result.MeshColliders=prefab.GetComponentsInChildren<MeshCollider>(true).Length;
   result.EnabledMeshColliders=prefab.GetComponentsInChildren<MeshCollider>(true).Count(c=>c.enabled&&c.sharedMesh&&RenderStats.ActiveInPrefab(c.transform));
   // SBC collision prefabs carry MeshColliders, not MeshFilters, so collect their
   // geometry separately; counting through RenderStats would report zero meshes.
   foreach(var collider in prefab.GetComponentsInChildren<MeshCollider>(true)){
    var mesh=collider.sharedMesh;if(!mesh)continue;
    result.CollisionMeshes.Meshes++;result.CollisionMeshes.Vertices+=mesh.vertexCount;result.CollisionMeshes.Triangles+=mesh.triangles.Length/3;
    if(collider.enabled&&RenderStats.ActiveInPrefab(collider.transform)){
     result.CollisionMeshes.PopulatedRenderers++;result.ActiveCollisionVertices+=mesh.vertexCount;result.ActiveCollisionTriangles+=mesh.triangles.Length/3;
     result.ActiveCollisionAssets.Add(AssetDatabase.GetAssetPath(mesh));
    }
    result.CollisionMeshes.Renderers++;
   }
   result.ActiveCollisionAssets.Sort(StringComparer.Ordinal);
   result.LightCount=prefab.GetComponentsInChildren<Light>(true).Length;
   result.LightsEnabled=prefab.GetComponentsInChildren<Light>(true).Count(l=>l.enabled&&RenderStats.ActiveInPrefab(l.transform));
   return result;
  }

  // ------------------------------------------------------------ remap test
  static string RemapSurvival(string mrlPath){
   var sb=new StringBuilder();sb.Append("{\"mrl\": ").Append(J(mrlPath));
   string copyPath=ValidationRoot+"/remap_probe.mat";
   try{
    var importer=AssetImporter.GetAtPath(mrlPath) as MrlImporter;
    if(!importer){sb.Append(", \"error\": \"MRL importer unavailable\"}");return sb.ToString();}
    var library=AssetDatabase.LoadAllAssetsAtPath(mrlPath).OfType<MaterialLibrary>().FirstOrDefault();
    if(library==null||library.entries==null||library.entries.Length==0){sb.Append(", \"error\": \"material library empty\"}");return sb.ToString();}
    var entry=library.entries.FirstOrDefault(e=>e!=null&&e.material);
    if(entry==null){sb.Append(", \"error\": \"no generated material\"}");return sb.ToString();}
    string key=entry.sourceName;
    if(!AssetDatabase.IsValidFolder(ValidationRoot)){AssetDatabase.CreateFolder("Assets/DDON","_Validation");}
    AssetDatabase.DeleteAsset(copyPath);
    var copy=new Material(entry.material){name="remap_probe"};
    AssetDatabase.CreateAsset(copy,copyPath);
    var identity=new AssetImporter.SourceAssetIdentifier(typeof(Material),key);
    importer.AddRemap(identity,copy);ImporterSettings.Commit(importer);
    var mapped=false;var resolved=new List<bool>();
    for(int pass=0;pass<2;pass++){
     AssetDatabase.ImportAsset(mrlPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
     var saved=AssetImporter.GetAtPath(mrlPath) as MrlImporter;
     bool present=saved&&saved.GetExternalObjectMap().TryGetValue(identity,out var obj)&&obj is Material m&&m==AssetDatabase.LoadAssetAtPath<Material>(copyPath);
     resolved.Add(present);
     var lib=AssetDatabase.LoadAllAssetsAtPath(mrlPath).OfType<MaterialLibrary>().FirstOrDefault();
     var savedEntry=lib?.entries?.FirstOrDefault(e=>e!=null&&e.hash==entry.hash);
     mapped|=savedEntry!=null&&savedEntry.material==AssetDatabase.LoadAssetAtPath<Material>(copyPath);
    }
    sb.Append(", \"key\": ").Append(J(key))
      .Append(", \"persistedPass1\": ").Append(resolved[0]?"true":"false")
      .Append(", \"persistedPass2\": ").Append(resolved[1]?"true":"false")
      .Append(", \"libraryUsesExternal\": ").Append(mapped?"true":"false");
    // cleanup: restore original importer state
    var cleanup=AssetImporter.GetAtPath(mrlPath) as MrlImporter;
    if(cleanup){cleanup.RemoveRemap(identity);ImporterSettings.Commit(cleanup);}
    AssetDatabase.DeleteAsset(copyPath);
    var restored=AssetImporter.GetAtPath(mrlPath) as MrlImporter;
    sb.Append(", \"cleanedUp\": ").Append(restored!=null&&!restored.GetExternalObjectMap().ContainsKey(identity)?"true":"false").Append('}');
   }catch(Exception ex){
    sb.Append(", \"error\": ").Append(J(ex.GetType().Name+": "+ex.Message)).Append('}');
    try{if(AssetDatabase.LoadAssetAtPath<Material>(copyPath))AssetDatabase.DeleteAsset(copyPath);}catch(Exception){}
   }
   return sb.ToString();
  }

  // Deterministic capture: fixed camera framing from prefab bounds, fixed sun and
  // ambient, fog off. Two views per stage so comparisons are reproducible.
  static void RenderStage(Config cfg,string stage,string outDir){
   string path=SceneBrowser.ImportForValidation(cfg.install,stage,cfg.region,cfg.collision,cfg.props,cfg.trees,cfg.lights,cfg.grass,cfg.outdoorProps,cfg.animatedProps,out var message,out _,cfg.graphlitMaterials);
   string specialSdl=null;
   if(cfg.includeSpecial){
    // Diagnostic: reimport this stage's render scheduler with special draw models enabled,
    // render, then restore the importer setting so project state is unchanged.
    try{
     if(path.EndsWith(".sti",StringComparison.OrdinalIgnoreCase)){
      var info=new StageInfo(File.ReadAllBytes(path));
      if(!string.IsNullOrEmpty(info.Model)){
       string root=ImportPaths.Root(path);
       string candidate=root+ImportPaths.SafeRelative(info.Model)+".sdl";
       var imp=AssetImporter.GetAtPath(candidate) as SdlImporter;
       if(imp){imp.includeSpecialDrawModels=true;ImporterSettings.Commit(imp);specialSdl=candidate;
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}
      }
     }
    }catch(Exception ex){Debug.LogWarning("special draw diagnostic failed: "+ex.Message);}
   }
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   if(!prefab)throw new InvalidDataException("prefab unavailable: "+path);
   var scene=UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
   var instance=UnityEngine.Object.Instantiate(prefab);
   instance.hideFlags=HideFlags.None;
   if(!string.IsNullOrEmpty(cfg.isolate)){
    var wanted=new HashSet<string>(cfg.isolate.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
    int kept=0;
    foreach(var f in instance.GetComponentsInChildren<MeshFilter>(true)){
     var mesh=f.sharedMesh;bool keep=mesh&&wanted.Contains(mesh.name);
     var r=f.GetComponent<Renderer>();if(r)r.enabled=keep;if(keep)kept++;
    }
    Debug.Log("UnityMT isolate: "+kept+" renderers match ["+cfg.isolate+"]");
   }
   var renderers=instance.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&r.gameObject.activeInHierarchy).ToArray();
   if(renderers.Length==0)throw new InvalidDataException("no enabled renderers in "+stage);
   if(cfg.flat){
    // Diagnostic only: untextured opaque material. Makes triangle visibility independent
    // of texture binding, alpha and shader mode.
    var flatShader=Shader.Find("Standard");
    if(flatShader){
     var flatMat=new Material(flatShader){color=Color.white};
     flatMat.SetFloat("_Mode",0f);flatMat.SetFloat("_Cull",0f);
     flatMat.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
     flatMat.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.Zero);
     flatMat.SetInt("_ZWrite",1);flatMat.renderQueue=-1;
     foreach(var r in renderers){var copies=new Material[r.sharedMaterials.Length];for(int i=0;i<copies.Length;i++)copies[i]=flatMat;r.sharedMaterials=copies;}
    }
   }
   if(cfg.doubleSided){
    // Diagnostic only: clone materials in the temporary scene and disable culling so
    // inverted winding shows as visible geometry. Nothing is saved to the project.
    foreach(var r in renderers){
     var mats=r.sharedMaterials;var copies=new Material[mats.Length];
     for(int i=0;i<mats.Length;i++){copies[i]=mats[i]?new Material(mats[i]):null;if(copies[i])copies[i].SetFloat("_Cull",0);}
     r.sharedMaterials=copies;
    }
   }
   var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
   var sun=new GameObject("ValidationSun");var light=sun.AddComponent<Light>();
   light.type=LightType.Directional;light.intensity=1.1f;light.color=new Color(1f,0.97f,0.92f);
   sun.transform.rotation=Quaternion.Euler(50f,35f,0f);
   RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
   RenderSettings.ambientLight=new Color(0.32f,0.34f,0.38f);
   RenderSettings.fog=false;RenderSettings.skybox=null;
   var camGo=new GameObject("ValidationCamera");var cam=camGo.AddComponent<Camera>();
   cam.fieldOfView=50f;cam.nearClipPlane=0.05f;cam.farClipPlane=Mathf.Max(500f,bounds.size.magnitude*8f);
   var rt=new RenderTexture(cfg.renderWidth,cfg.renderHeight,24,RenderTextureFormat.ARGB32);
   cam.targetTexture=rt;
   string safe=stage+"-region"+cfg.region+(cfg.outdoorProps?"-props":"")+(cfg.doubleSided?"-twosided":"")+(cfg.flat?"-flat":"")+(!string.IsNullOrEmpty(cfg.isolate)?"-iso":"");
   var meta=new System.Text.StringBuilder();
   meta.Append("{\"stage\":").Append(J(stage)).Append(",\"prefab\":").Append(J(path)).Append(",\"width\":").Append(cfg.renderWidth).Append(",\"height\":").Append(cfg.renderHeight);
   meta.Append(",\"boundsCenter\":").Append(J(bounds.center.ToString("F3"))).Append(",\"boundsSize\":").Append(J(bounds.size.ToString("F3")));
   meta.Append(",\"views\":[");
   for(int v=0;v<3;v++){
    float azimuth=v==0?45f:v==1?225f:0f;float elevation=v==0?28f:v==1?18f:2f;
    float radius=v==2?0f:bounds.extents.magnitude*2.6f;
    var dir=Quaternion.Euler(elevation,azimuth,0f)*Vector3.forward;
    if(v==2){
     // Interior view: stand inside the bounds and look at the far wall.
     cam.transform.position=bounds.center+Vector3.up*bounds.extents.y*0.1f;
     cam.transform.LookAt(bounds.center+new Vector3(bounds.extents.x*0.9f,bounds.extents.y*0.1f,bounds.extents.z*0.9f));
    }else{
     cam.transform.position=bounds.center-dir*radius;
     cam.transform.LookAt(bounds.center);
    }
    cam.Render();
    RenderTexture.active=rt;
    var tex=new Texture2D(cfg.renderWidth,cfg.renderHeight,TextureFormat.RGB24,false);
    tex.ReadPixels(new Rect(0,0,cfg.renderWidth,cfg.renderHeight),0,0);tex.Apply();
    string file=Path.Combine(outDir,safe+"-view"+v+".png");
    File.WriteAllBytes(file,tex.EncodeToPNG());
    UnityEngine.Object.DestroyImmediate(tex);
    meta.Append(v>0?",":"").Append("{\"file\":").Append(J(Path.GetFileName(file))).Append(",\"azimuth\":").Append(azimuth.ToString("F1")).Append(",\"elevation\":").Append(elevation.ToString("F1")).Append(",\"radius\":").Append(radius.ToString("F3")).Append(",\"position\":").Append(J(cam.transform.position.ToString("F3"))).Append("}");
   }
   meta.Append("]}");
   File.WriteAllText(Path.Combine(outDir,safe+"-render.json"),meta.ToString());
   RenderTexture.active=null;cam.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);
   UnityEngine.Object.DestroyImmediate(camGo);UnityEngine.Object.DestroyImmediate(sun);UnityEngine.Object.DestroyImmediate(instance);
   if(specialSdl!=null){var restore=AssetImporter.GetAtPath(specialSdl) as SdlImporter;if(restore){restore.includeSpecialDrawModels=false;ImporterSettings.Commit(restore);}AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}
   UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
   Debug.Log("UnityMT render: "+safe+" -> "+outDir);
  }

  // Experimental rigid preview test: enable the per-asset flag, import, inspect the
  // SkinnedMeshRenderer without assuming it is correct, render it, then restore the flag.
  static void RigidTest(Config cfg,string assetPath,string outDir){
   var importer=AssetImporter.GetAtPath(assetPath) as ModImporter;
   if(!importer)throw new InvalidDataException("ModImporter unavailable for "+assetPath);
   bool original=importer.experimentalRigidSkinPreview;
   importer.experimentalRigidSkinPreview=true;ImporterSettings.Commit(importer);
   try{
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
    if(!prefab)throw new InvalidDataException("prefab unavailable after rigid import");
    var skinned=prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
    var meshes=prefab.GetComponentsInChildren<MeshFilter>(true);
    int vertices=0,triangles=0,fallbackMaterials=0,libraryMaterials=0;var bones=new System.Collections.Generic.HashSet<Transform>();
    var bounds=new Bounds();bool first=true;var materialNames=new System.Collections.Generic.List<string>();
    foreach(var s in skinned){
     var m=s.sharedMesh;if(!m)continue;vertices+=m.vertexCount;triangles+=m.triangles.Length/3;
     if(first){bounds=m.bounds;first=false;}else bounds.Encapsulate(m.bounds);
     foreach(var b in s.bones)if(b)bones.Add(b);
     foreach(var mat in s.sharedMaterials){if(!mat){materialNames.Add("(null)");continue;}materialNames.Add(mat.name);
      if(AssetDatabase.GetAssetPath(mat).Length==0||mat.name.StartsWith("fallback_"))fallbackMaterials++;else libraryMaterials++;}
    }
    var sb=new System.Text.StringBuilder();
    sb.Append("{\"asset\":").Append(J(assetPath)).Append(",\"skinnedRenderers\":").Append(skinned.Length)
      .Append(",\"staticRenderers\":").Append(meshes.Length).Append(",\"vertices\":").Append(vertices)
      .Append(",\"triangles\":").Append(triangles).Append(",\"bones\":").Append(bones.Count)
      .Append(",\"libraryMaterials\":").Append(libraryMaterials).Append(",\"fallbackMaterials\":").Append(fallbackMaterials)
      .Append(",\"boundsCenter\":").Append(J(bounds.center.ToString("F3"))).Append(",\"boundsSize\":").Append(J(bounds.size.ToString("F3")))
      .Append(",\"materials\":[").Append(string.Join(",",materialNames.ConvertAll(n=>J(n)))).Append(']');
    // Bone rest transforms: root-relative position and rotation of every bone.
    var boneRows=new System.Collections.Generic.List<string>();
    foreach(var b in bones)boneRows.Add("{\"name\":"+J(b.name)+",\"localPosition\":"+J(b.localPosition.ToString("F3"))+",\"localRotation\":"+J(b.localRotation.eulerAngles.ToString("F2"))+"}");
    sb.Append(",\"boneTransforms\":[").Append(string.Join(",",boneRows)).Append(']');
    string imageName=Path.GetFileNameWithoutExtension(assetPath)+"-rigid";
    // The prefab asset is not in a scene, so it has no renderers to capture until cloned.
    var scene=UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
    var instance=UnityEngine.Object.Instantiate(prefab);
    sb.Append(",\"independentRoots\":").Append(IndependentRoots(instance));
    RenderViews(instance,bounds,imageName,cfg,outDir);
    UnityEngine.Object.DestroyImmediate(instance);
    sb.Append(",\"render\":").Append(J(imageName+"-view0.png")).Append('}');
    File.WriteAllText(Path.Combine(outDir,imageName+"-rigid.json"),sb.ToString());
    Debug.Log("UnityMT rigid test: "+imageName+" vertices="+vertices+" bones="+bones.Count+" fallback="+fallbackMaterials);
   }finally{
    var restore=AssetImporter.GetAtPath(assetPath) as ModImporter;
    if(restore){restore.experimentalRigidSkinPreview=original;ImporterSettings.Commit(restore);}
   }
  }

  // Shared deterministic view set used by stage captures and the rigid test.
  static void RenderViews(GameObject instance,Bounds bounds,string safe,Config cfg,string outDir){
   var sun=new GameObject("ValidationSun");var light=sun.AddComponent<Light>();
   light.type=LightType.Directional;light.intensity=1.1f;light.color=new Color(1f,0.97f,0.92f);
   sun.transform.rotation=Quaternion.Euler(50f,35f,0f);
   RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
   RenderSettings.ambientLight=new Color(0.32f,0.34f,0.38f);
   RenderSettings.fog=false;RenderSettings.skybox=null;
   var camGo=new GameObject("ValidationCamera");var cam=camGo.AddComponent<Camera>();
   cam.fieldOfView=50f;cam.nearClipPlane=0.05f;cam.farClipPlane=Mathf.Max(500f,bounds.size.magnitude*8f);
   var rt=new RenderTexture(cfg.renderWidth,cfg.renderHeight,24,RenderTextureFormat.ARGB32);
   cam.targetTexture=rt;
   var meta=new System.Text.StringBuilder();
   meta.Append("{\"width\":").Append(cfg.renderWidth).Append(",\"height\":").Append(cfg.renderHeight)
     .Append(",\"boundsCenter\":").Append(J(bounds.center.ToString("F3"))).Append(",\"boundsSize\":").Append(J(bounds.size.ToString("F3"))).Append(",\"views\":[");
   for(int v=0;v<2;v++){
    float azimuth=v==0?45f:225f;float elevation=v==0?28f:12f;
    float radius=bounds.extents.magnitude*2.6f;
    cam.transform.position=bounds.center-(Quaternion.Euler(elevation,azimuth,0f)*Vector3.forward)*radius;
    cam.transform.LookAt(bounds.center);
    cam.Render();
    RenderTexture.active=rt;
    var tex=new Texture2D(cfg.renderWidth,cfg.renderHeight,TextureFormat.RGB24,false);
    tex.ReadPixels(new Rect(0,0,cfg.renderWidth,cfg.renderHeight),0,0);tex.Apply();
    string file=Path.Combine(outDir,safe+"-view"+v+".png");
    File.WriteAllBytes(file,tex.EncodeToPNG());
    UnityEngine.Object.DestroyImmediate(tex);
    meta.Append(v>0?",":"").Append("{\"file\":").Append(J(Path.GetFileName(file))).Append(",\"position\":").Append(J(cam.transform.position.ToString("F3"))).Append("}");
   }
   meta.Append("]}");
   File.WriteAllText(Path.Combine(outDir,safe+"-render.json"),meta.ToString());
   RenderTexture.active=null;cam.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);
   UnityEngine.Object.DestroyImmediate(camGo);UnityEngine.Object.DestroyImmediate(sun);
  }

  // Move each rigid root bone in turn and verify that only its own vertices follow.
  // Aggregates across every SkinnedMeshRenderer because a rigid forest may split one
  // object into several submeshes, one per root.
  static string IndependentRoots(GameObject instance){
   var renderers=instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r&&r.sharedMesh).ToArray();
   if(renderers.Length==0)return "null";
   var allBones=new HashSet<Transform>();
   foreach(var r in renderers)foreach(var b in r.bones)if(b)allBones.Add(b);
   var roots=allBones.Where(b=>!allBones.Contains(b.parent)).ToList();
   var sb=new System.Text.StringBuilder();
   sb.Append("{\"renderers\":").Append(renderers.Length).Append(",\"roots\":").Append(roots.Count).Append(",\"moves\":[");
   var sets=new List<HashSet<long>>();var totals=new List<int>();
   var restVerts=new Vector3[renderers.Length][];
   for(int ri=0;ri<renderers.Length;ri++){var rest=new Mesh();renderers[ri].BakeMesh(rest);totals.Add(rest.vertexCount);restVerts[ri]=rest.vertices;UnityEngine.Object.DestroyImmediate(rest);}
   for(int r=0;r<roots.Count;r++){
    var bone=roots[r];var original=bone.localPosition;bone.localPosition=original+new Vector3(0f,1f,0f);
    var set=new HashSet<long>();float maxD=0f;int moved=0;
    for(int ri=0;ri<renderers.Length;ri++){
     var rr=renderers[ri];var after=new Mesh();rr.BakeMesh(after);var movedPos=after.vertices;var baseline=restVerts[ri];
     for(int i=0;i<Mathf.Min(baseline.Length,movedPos.Length);i++){float d=(movedPos[i]-baseline[i]).magnitude;if(d>0.001f){set.Add(((long)ri<<32)|(uint)i);moved++;}if(d>maxD)maxD=d;}
     UnityEngine.Object.DestroyImmediate(after);
    }
    bone.localPosition=original;sets.Add(set);
    if(r>0)sb.Append(',');
    sb.Append("{\"bone\":").Append(J(bone.name)).Append(",\"movedVertices\":").Append(moved).Append(",\"maxDisplacement\":").Append(maxD.ToString("F3",CultureInfo.InvariantCulture)).Append('}');
   }
   bool disjoint=true;for(int a=0;a<sets.Count;a++)for(int b=a+1;b<sets.Count;b++)if(sets[a].Overlaps(sets[b]))disjoint=false;
   sb.Append("],\"totalVertices\":").Append(totals.Sum()).Append(",\"disjoint\":").Append(disjoint?"true":"false").Append('}');
   return sb.ToString();
  }

  // DD76 inn geometry projection audit: compare every imported mesh against its
  // source group and report the three meshes under investigation explicitly.
  static void ProjectionAudit(Config cfg,string stage,string outDir){
   string path=SceneBrowser.ImportForValidation(cfg.install,stage,cfg.region,cfg.collision,cfg.props,cfg.trees,cfg.lights,cfg.grass,cfg.outdoorProps,cfg.animatedProps,out var message,out _,cfg.graphlitMaterials);
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   if(!prefab)throw new InvalidDataException("prefab unavailable: "+path);
   var mods=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var f in prefab.GetComponentsInChildren<MeshFilter>(true)){
    var mesh=f.sharedMesh;if(!mesh)continue;string asset=AssetDatabase.GetAssetPath(mesh);
    if(asset.EndsWith(".mtmod",StringComparison.OrdinalIgnoreCase))mods.Add(asset);
   }
   var sb=new System.Text.StringBuilder();
   foreach(string mod in mods){
    try { sb.AppendLine(ModelProjectionAudit.Audit(prefab,mod)); }
    catch(Exception ex){ sb.AppendLine("MOD projection audit failed: "+mod+" : "+ex.Message); }
   }
   string safe=stage+"-projection-audit.txt";
   File.WriteAllText(Path.Combine(outDir,safe),sb.ToString());
   foreach(string id in new[]{"mesh_0091","mesh_0016","mesh_0040"}){
    foreach(string line in sb.ToString().Split('\n')){
     if(line.TrimStart().StartsWith(id+":",StringComparison.Ordinal)||line.Contains(id+": "))
      Debug.Log("UnityMT DD76 "+stage+" "+line.Trim());
    }
   }
   Debug.Log("UnityMT projection audit: "+safe+" ("+mods.Count+" MOD assets)");
  }

  // Sample generated native motion clips: bindings, endpoint rotation angle and pivot
  // translation. Angles are measured from the sampled curves, not from the source LMT.
  static void MotionTest(Config cfg,string assets,string outDir){
   var rows=new System.Text.StringBuilder();rows.Append("[");
   bool firstAsset=true;
   foreach(string pair in assets.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){
    var parts=pair.Split(new[]{"::"},StringSplitOptions.None);
    string assetPath=parts[0];
    string motionPath=parts.Length>1?parts[1]:"";
    float frameRate=parts.Length>2?float.Parse(parts[2],CultureInfo.InvariantCulture):30f;
    var importer=AssetImporter.GetAtPath(assetPath) as ModImporter;
    if(!importer)throw new InvalidDataException("ModImporter unavailable for "+assetPath);
    bool original=importer.experimentalRigidSkinPreview;
    string originalMotion=importer.experimentalMotionResource;
    importer.experimentalRigidSkinPreview=true;
    if(!string.IsNullOrEmpty(motionPath))importer.experimentalMotionResource=motionPath;
    importer.experimentalMotionFrameRate=frameRate;
    ImporterSettings.Commit(importer);
    try{
     var clips=AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>().ToArray();
     if(!firstAsset)rows.Append(',');firstAsset=false;
     rows.Append("{\"asset\":").Append(J(assetPath)).Append(",\"clips\":[");
     for(int ci=0;ci<clips.Length;ci++){
      var clip=clips[ci];
      if(ci>0)rows.Append(',');
      rows.Append("{\"name\":").Append(J(clip.name)).Append(",\"length\":").Append(clip.length.ToString("F4",CultureInfo.InvariantCulture))
          .Append(",\"frameRate\":").Append(clip.frameRate.ToString("F2",CultureInfo.InvariantCulture))
          .Append(",\"curves\":").Append(AnimationUtility.GetCurveBindings(clip).Length).Append(",\"tracked\":[");
      var bindings=AnimationUtility.GetCurveBindings(clip);bool firstBind=true;
      foreach(var b in bindings){
       var curve=AnimationUtility.GetEditorCurve(clip,b);
       if(curve==null||curve.length==0)continue;
       float v0=curve.Evaluate(0f),v1=curve.Evaluate(clip.length);
       if(Mathf.Abs(v0-v1)<1e-4f)continue;
       if(!firstBind)rows.Append(',');firstBind=false;
       rows.Append("{\"path\":").Append(J(b.path)).Append(",\"property\":").Append(J(b.propertyName))
           .Append(",\"start\":").Append(v0.ToString("F4",CultureInfo.InvariantCulture))
           .Append(",\"end\":").Append(v1.ToString("F4",CultureInfo.InvariantCulture)).Append('}');
      }
      rows.Append("],\"endpointRotationAngle\":").Append(ClipEndpointAngle(clip).ToString("F2",CultureInfo.InvariantCulture)).Append('}');
     }
     rows.Append("]}");
    }finally{
     var restore=AssetImporter.GetAtPath(assetPath) as ModImporter;
     if(restore){restore.experimentalRigidSkinPreview=original;restore.experimentalMotionResource=originalMotion;ImporterSettings.Commit(restore);}
    }
   }
   rows.Append(']');
   File.WriteAllText(Path.Combine(outDir,"motion-test.json"),rows.ToString());
   Debug.Log("UnityMT motion test: "+Path.Combine(outDir,"motion-test.json"));
  }

  // Largest quaternion angle between the first and last key of the clip's rotation curves.
  static float ClipEndpointAngle(AnimationClip clip){
   float best=0f;
   foreach(var b in AnimationUtility.GetCurveBindings(clip)){
    if(b.type!=typeof(Transform)||!b.propertyName.StartsWith("m_LocalRotation",StringComparison.Ordinal))continue;
    var cx=AnimationUtility.GetEditorCurve(clip,EditorCurveBinding.FloatCurve(b.path,b.type,"m_LocalRotation.x"));
    var cy=AnimationUtility.GetEditorCurve(clip,EditorCurveBinding.FloatCurve(b.path,b.type,"m_LocalRotation.y"));
    var cz=AnimationUtility.GetEditorCurve(clip,EditorCurveBinding.FloatCurve(b.path,b.type,"m_LocalRotation.z"));
    var cw=AnimationUtility.GetEditorCurve(clip,EditorCurveBinding.FloatCurve(b.path,b.type,"m_LocalRotation.w"));
    if(cx==null||cy==null||cz==null||cw==null)continue;
    var q0=new Quaternion(cx.Evaluate(0f),cy.Evaluate(0f),cz.Evaluate(0f),cw.Evaluate(0f));
    var q1=new Quaternion(cx.Evaluate(clip.length),cy.Evaluate(clip.length),cz.Evaluate(clip.length),cw.Evaluate(clip.length));
    float a=Quaternion.Angle(q0,q1);if(a>best)best=a;
   }
   return best;
  }

  // Return every rigid prop asset of a stage to its non-experimental state and rebuild
  // the stage with the option off. Gives an honest disabled baseline in a dirty project.
  static void ResetRigidFlags(Config cfg,string stage){
   string path=SceneBrowser.ImportForValidation(cfg.install,stage,cfg.region,cfg.collision,cfg.props,cfg.trees,cfg.lights,cfg.grass,cfg.outdoorProps,cfg.animatedProps,out var message,out _,cfg.graphlitMaterials);
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   if(!prefab)throw new InvalidDataException("prefab unavailable: "+path);
   var assets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   // Rigid props are baked into the stage asset from their source MOD assets, so the
   // authoritative flags live on those MOD importers, not on nested prefab instances.
   foreach(var skinned in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
    var mesh=skinned.sharedMesh;if(!mesh)continue;
    string asset=AssetDatabase.GetAssetPath(mesh);
    if(!string.IsNullOrEmpty(asset))assets.Add(asset);
   }
   foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true)){
    var mesh=filter.sharedMesh;if(!mesh)continue;
    string asset=AssetDatabase.GetAssetPath(mesh);
    if(!string.IsNullOrEmpty(asset)&&asset.EndsWith(".mtmod",StringComparison.OrdinalIgnoreCase))assets.Add(asset);
   }
   int reset=0,flagsTrue=0,nonMod=0;
   foreach(string asset in assets){
    var importer=AssetImporter.GetAtPath(asset) as ModImporter;
    if(!importer){nonMod++;continue;}
    if(importer.experimentalRigidSkinPreview)flagsTrue++;
    if(importer.experimentalRigidSkinPreview||!string.IsNullOrEmpty(importer.experimentalMotionResource)){
     importer.experimentalRigidSkinPreview=false;importer.experimentalMotionResource="";ImporterSettings.Commit(importer);reset++;
    }
   }
   if(assets.Count>0){
    AssetDatabase.StartAssetEditing();
    try{foreach(string asset in assets)AssetDatabase.ImportAsset(asset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}
    finally{AssetDatabase.StopAssetEditing();}
   }
   string stagePath=SceneBrowser.ImportForValidation(cfg.install,stage,cfg.region,cfg.collision,cfg.props,cfg.trees,cfg.lights,cfg.grass,cfg.outdoorProps,false,out message,out _,cfg.graphlitMaterials);
   // Force the stage asset itself to rebuild; its own settings are unchanged, so the
   // normal import path would otherwise skip regeneration.
   if(!string.IsNullOrEmpty(stagePath))AssetDatabase.ImportAsset(stagePath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   Debug.Log("UnityMT reset rigid flags: "+stage+" assets="+assets.Count+" flagsTrue="+flagsTrue+" reset="+reset+" nonMod="+nonMod);
  }

  // Parse EFL entries with the authoring preview reader and report the fields the
  // editor exposes, including the nominal timing eligibility decision.
  static void ParticleEntries(string files,string outDir){
   var rows=new System.Text.StringBuilder();rows.Append("[");bool firstFile=true;
   foreach(string file in files.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){
    var entries=ParticlePreviewEntry.Read(File.ReadAllBytes(file));
    if(!firstFile)rows.Append(',');firstFile=false;
    rows.Append("{\"file\":").Append(J(Path.GetFileName(file))).Append(",\"entries\":[");
    for(int i=0;i<entries.Count;i++){
     var e=entries[i];if(i>0)rows.Append(',');
     bool nominal=e.TryNominalTiming(30f,out float delay,out float life);
     bool bounds=e.TryTimingBounds(30f,out float delayMin,out float delayMax,out float lifeMin,out float lifeMax);
     rows.Append("{\"index\":").Append(e.Index).Append(",\"type\":").Append(e.ParticleType)
         .Append(",\"generator\":").Append(e.GeneratorType).Append(",\"life\":").Append(e.LifeType)
         .Append(",\"move\":").Append(e.MoveType).Append(",\"joint\":").Append(e.JointIndex)
         .Append(",\"limit\":").Append(e.ParticleLimit).Append(",\"set\":").Append(e.SetCount)
         .Append(",\"loop\":").Append(e.LoopCount).Append(",\"appear\":").Append(e.Appear).Append(",\"keep\":").Append(e.Keep).Append(",\"vanish\":").Append(e.Vanish)
         .Append(",\"setFrame\":").Append(e.SetFrame).Append(",\"intervalFrame\":").Append(e.IntervalFrame)
         .Append(",\"lifeFlags\":").Append(e.LifeFlags).Append(",\"resource\":").Append(J(e.ResourcePath??""))
         .Append(",\"nominal\":").Append(nominal?"true":"false")
         .Append(",\"nominalDelay\":").Append(delay.ToString("F4",CultureInfo.InvariantCulture))
         .Append(",\"nominalLife\":").Append(life.ToString("F4",CultureInfo.InvariantCulture))
         .Append(",\"bounds\":").Append(bounds?"true":"false")
         .Append(",\"delayMax\":").Append(delayMax.ToString("F4",CultureInfo.InvariantCulture))
         .Append(",\"lifeMax\":").Append(lifeMax.ToString("F4",CultureInfo.InvariantCulture))
         .Append(",\"loopCount\":").Append(e.LoopCount).Append(",\"loopRange\":").Append(e.LoopRange)
         .Append(",\"setFrameRange\":").Append(e.SetFrameRange).Append(",\"intervalRange\":").Append(e.IntervalFrameRange).Append('}');
    }
    rows.Append("]}");
   }
   rows.Append(']');
   File.WriteAllText(Path.Combine(outDir,"particle-entries.json"),rows.ToString());
   Debug.Log("UnityMT particle entries: "+Path.Combine(outDir,"particle-entries.json"));
  }

  // Remove only generated Preview_* remaps from one MRL and verify the library
  // falls back to its own subasset materials.
  static void RemoveGeneratedRemaps(string mrlAsset){
   var importer=AssetImporter.GetAtPath(mrlAsset) as MrlImporter;
   if(!importer)throw new InvalidDataException("MRL importer unavailable: "+mrlAsset);
   var map=importer.GetExternalObjectMap();int removed=0;
   foreach(var pair in map.ToArray()){
    var material=pair.Value as Material;if(!material)continue;
    string asset=AssetDatabase.GetAssetPath(material);
    if(!asset.StartsWith("Assets/UnityMTGenerated/Preview_",StringComparison.Ordinal))continue;
    importer.RemoveRemap(pair.Key);removed++;
   }
   if(removed>0){ImporterSettings.Commit(importer);AssetDatabase.ImportAsset(mrlAsset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}
   var lib=AssetDatabase.LoadAssetAtPath<MaterialLibrary>(mrlAsset);
   int restored=lib?lib.entries.Count(e=>e!=null&&e.material&&AssetDatabase.GetAssetPath(e.material)==mrlAsset):0;
   Debug.Log($"UnityMT remap removal: {removed} removed, {restored}/{lib?.entries?.Length ?? 0} library entries restored to subassets");
  }

  // Validation-only: exercise every MOD lightmap mode on a real imported MOD.
  // PackUV1 keeps the original primary xy and stores the original secondary in
  // zw, so the probe verifies xy preservation, zw provenance and the moved or
  // generated lightmap channel per layout mode instead of requiring UV0 byte
  // identity in generating modes.
  static void LightmapModeProbe(string modAsset){
   var modes=new[]{ModLightmapMode.Preserve,ModLightmapMode.GenerateIfFree,ModLightmapMode.GenerateWithPackedUVs,ModLightmapMode.ProbeOnly};
   var stagePath="Assets/DDON/nativePC/rom/scr/st0322/etc/st0322.sti";
   var sb=new StringBuilder();
   var imp0=AssetImporter.GetAtPath(modAsset) as ModImporter;
   imp0.lightmapMode=ModLightmapMode.Preserve;ImporterSettings.Commit(imp0);
   AssetDatabase.ImportAsset(modAsset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   var baseMeshes=AssetDatabase.LoadAllAssetsAtPath(modAsset).Where(a=>a is Mesh).Cast<Mesh>().ToArray();
   var ids=baseMeshes.Select(m=>m.name).ToArray();
   var uv0=baseMeshes.Select(m=>{var l=new List<Vector4>();m.GetUVs(0,l);return l.ToArray();}).ToArray();
   var uv1=baseMeshes.Select(m=>{var l=new List<Vector4>();m.GetUVs(1,l);return l.ToArray();}).ToArray();
   foreach(var mode in modes){
    var imp=AssetImporter.GetAtPath(modAsset) as ModImporter;
    imp.lightmapMode=mode;ImporterSettings.Commit(imp);
    AssetDatabase.ImportAsset(modAsset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
    var after=AssetDatabase.LoadAllAssetsAtPath(modAsset).Where(a=>a is Mesh).Cast<Mesh>().ToArray();
    bool sameIds=after.Length==ids.Length&&after.Select(m=>m.name).SequenceEqual(ids);
    int xyChanged=0,zwFromSecondary=0,uv1Changed=0,checkedZw=0;
    for(int i=0;i<after.Length&&i<uv0.Length;i++){
     var m=after[i];var now0=new List<Vector4>();m.GetUVs(0,now0);
     if(now0.Count==uv0[i].Length){for(int v=0;v<now0.Count;v++){if(now0[v].x!=uv0[i][v].x||now0[v].y!=uv0[i][v].y){xyChanged++;break;}}}
     else xyChanged++;
     var now1=new List<Vector4>();m.GetUVs(1,now1);
     if(uv1[i].Length==0){if(now1.Count>0&&mode==ModLightmapMode.GenerateIfFree)uv1Changed++;}
     else if(now1.Count!=uv1[i].Length||!now1.Select(v=>new UnityEngine.Vector2(v.x,v.y)).SequenceEqual(uv1[i].Select(v=>new UnityEngine.Vector2(v.x,v.y))))uv1Changed++;
     if(now0.Count==uv0[i].Length&&uv1[i].Length==now0.Count){
      checkedZw++;
      bool ok=true;
      for(int v=0;v<now0.Count;v++)if(now0[v].z!=uv1[i][v].x||now0[v].w!=uv1[i][v].y)ok=false;
      if(ok)zwFromSecondary++;
     }
    }
    var stage=AssetDatabase.LoadAssetAtPath<GameObject>(stagePath);
    int slots=-1,bound=-1;
    if(stage){var mats=stage.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();slots=mats.Length;bound=mats.Count(m=>m!=null);}
    string line=$"mode={mode}; meshes={after.Length}; idsStable={sameIds}; uv0xyChangedMeshes={xyChanged}; secondaryPreservedInZw={zwFromSecondary}/{checkedZw}; uv1ChangedMeshes={uv1Changed}; stageSlots={slots}; bound={bound}; lightingStatus={string.Join("|",after.Select(m=>AssetDatabase.LoadAllAssetsAtPath(modAsset).OfType<BakeMeshProjection>().Where(p=>p.mesh==m).Select(p=>p.layout.mode+"/"+p.status).Distinct()).SelectMany(x=>x).Distinct())}";
    sb.AppendLine(line);
    Debug.Log("UnityMT lightmap probe "+line);
   }
   var dir=Path.GetDirectoryName(Path.GetFullPath(modAsset));
   if(dir!=null)File.WriteAllText(Path.Combine(dir,"lightmap-probe.txt"),sb.ToString());
  }

  // Validation-only: determine whether a lightmap-unwrap rejection is a genuine
  // attribute change or only vertex splitting / triangle reordering. Mirrors the
  // importer path, then names the failing attribute per corner.
  static void LightmapUnwrapDiagnose(string modAsset){
   var imp0=AssetImporter.GetAtPath(modAsset) as ModImporter;
   imp0.lightmapMode=ModLightmapMode.Preserve;ImporterSettings.Commit(imp0);
   AssetDatabase.ImportAsset(modAsset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   var meshes=AssetDatabase.LoadAllAssetsAtPath(modAsset).Where(a=>a is Mesh).Cast<Mesh>().ToArray();
   var sb=new StringBuilder();int accepted=0,rejected=0,split=0,orderBroken=0;
   foreach(var src in meshes){
    Mesh dst=null;
    try{dst=BakeMeshBuilder.BuildBakeMesh(src,out var layout,0);}
    catch(Exception e) when(e is InvalidDataException||e is ArgumentException||e is InvalidOperationException||e is UnityException||e is OverflowException){
     rejected++;
     // Reproduce the unwrap directly to inspect the attribute that differs.
     string detail=e.Message;
     try{
      var clone=UnityEngine.Object.Instantiate(src);
      var before=new List<Vector4>[8];for(int c=0;c<8;c++){before[c]=new List<Vector4>();clone.GetUVs(c,before[c]);}
      clone.SetUVs(1,new List<Vector2>());
      if(Unwrapping.GenerateSecondaryUVSet(clone)){
       var si=src.GetIndices(0,true);var di=clone.GetIndices(0,true);
       var sv=src.vertices;var dv=clone.vertices;
       var sn=src.normals;var dn=clone.normals;
       var st=src.tangents;var dt=clone.tangents;
       var sc=src.colors;var dc=clone.colors;
       int posDiff=0,normDiff=0,tanDiff=0,colDiff=0,indexDiff=0,cornerDiff=0;
       int n=Math.Min(si.Length,di.Length);
       if(si.Length!=di.Length)indexDiff=si.Length-di.Length;
       for(int i=0;i<n;i++){
        int x=si[i],y=di[i];
        if(x<0||x>=sv.Length||y>=dv.Length)continue;
        if(!sv[x].Equals(dv[y]))posDiff++;
        if(sn.Length>0&&dn.Length>0&&!sn[x].Equals(dn[y]))normDiff++;
        if(st.Length>0&&dt.Length>0&&!st[x].Equals(dt[y]))tanDiff++;
        if(sc.Length>0&&dc.Length>0&&!sc[x].Equals(dc[y]))colDiff++;
       }
       // Which UV channel differs at matched corners?
       int uvDiff=0;
       for(int c=0;c<8;c++){
        if(before[c].Count==0)continue;
        var afterC=new List<Vector4>();clone.GetUVs(c,afterC);
        if(afterC.Count==0){uvDiff=-1;break;}
        for(int i=0;i<n;i++){
         int x=si[i],y=di[i];
         if(x<before[c].Count&&y<afterC.Count&&!before[c][x].Equals(afterC[y])){uvDiff++;break;}
        }
       }
       detail=$"{e.Message}; srcVerts={sv.Length} dstVerts={dv.Length} idx={si.Length}/{di.Length} posDiff={posDiff} normDiff={normDiff} tanDiff={tanDiff} colDiff={colDiff} uvChannelDiff={uvDiff}";
      }
      UnityEngine.Object.DestroyImmediate(clone);
     }catch(Exception inner){detail=e.Message+"; inspect failed "+inner.Message;}
     sb.AppendLine($"{src.name}: REJECTED {detail}");
     continue;
    }
    try{
     accepted++;
     var sv=src.vertices;var dv=dst.vertices;
     if(sv.Length!=dv.Length)split++;
     var si=src.GetIndices(0,true);var di=dst.GetIndices(0,true);
     bool orderSame=si.Length==di.Length;
     if(orderSame){for(int i=0;i<si.Length&&orderSame;i++){if(!dv[di[i]].Equals(sv[si[i]]))orderSame=false;}}
     if(!orderSame)orderBroken++;
    }finally{UnityEngine.Object.DestroyImmediate(dst);}
   }
   var dir=Path.GetDirectoryName(Path.GetFullPath(modAsset));
   string report=$"meshes={meshes.Length} accepted={accepted} rejected={rejected} vertexCountChanged={split} indexOrderBroken={orderBroken}";
   Debug.Log("UnityMT lightmap diagnose "+report);
   if(dir!=null)File.WriteAllText(Path.Combine(dir,"lightmap-diagnose.txt"),report+"\n"+sb.ToString());
  }

  // Validation-only: confirm restored weather ScriptedImporter registrations
  // actually produce structured SourceDataAssets. Parser acceptance alone is not
  // evidence that Unity assigned the importer.
  static void WeatherImporterProbe(string folder){
   var sb=new StringBuilder();
   int files=0,imported=0,structured=0,empty=0,failed=0;
   foreach(var path in AssetDatabase.FindAssets("t:Object",new[]{folder}).Select(AssetDatabase.GUIDToAssetPath).Where(x=>!string.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x,StringComparer.Ordinal)){
    string ext=Path.GetExtension(path).ToLowerInvariant();
    if(ext!=".wta"&&ext!=".wtl"&&ext!=".wte"&&ext!=".wtf"&&ext!=".wsky"&&ext!=".mtsky"&&ext!=".mtwta"&&ext!=".mtwtl")continue;
    files++;
    var importer=AssetImporter.GetAtPath(path);
    var asset=AssetDatabase.LoadMainAssetAtPath(path) as SourceDataAsset;
    string type=importer==null?"null":importer.GetType().Name;
    int nodes=asset?.nodes?.Length??0;
    string format=asset?.sourceFormat??"-";
    if(asset==null){failed++;sb.AppendLine($"{Path.GetFileName(path)}: importer={type} asset=NULL");continue;}
    imported++;
    if(nodes>0)structured++;else empty++;
    sb.AppendLine($"{Path.GetFileName(path)}: importer={type} asset=SourceDataAsset format={format} nodes={nodes} bytes={asset.sourceLength}");
   }
   string report=$"files={files} imported={imported} structured={structured} empty={empty} failed={failed}";
   Debug.Log("UnityMT weather importer probe "+report);
   File.WriteAllText(Path.Combine("Assets","weather-importer-probe.txt"),report+"\n"+sb.ToString());
  }

  // Validation-only: populate the isolated project from explicit ARC files.
  // Uses the package extractor so extension and path mapping stay authoritative.
  static void ExtractArcs(Config cfg,string listPath){
   string nativePc=Directory.Exists(Path.Combine(cfg.install,"nativePC"))?Path.Combine(cfg.install,"nativePC"):cfg.install;
   string root="Assets/DDON/nativePC/rom";
   int arcs=0;
   foreach(string raw in File.ReadAllLines(listPath)){
    string line=raw.Trim();
    if(line.Length==0||line.StartsWith("#",StringComparison.Ordinal))continue;
    string source=Path.IsPathRooted(line)?line:Path.Combine(nativePc,line.Replace('/',Path.DirectorySeparatorChar));
    if(!File.Exists(source))throw new FileNotFoundException("ARC not found",source);
    ArchiveTools.ExtractTo(source,root);arcs++;
   }
   AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   Debug.Log($"UnityMT extract: {arcs} archives into {root}");
  }

  static string J(string s){
   if(s==null)return "null";
   var sb=new StringBuilder(s.Length+8);sb.Append('"');
   foreach(char c in s){
    if(c=='"'||c=='\\')sb.Append('\\').Append(c);
    else if(c=='\n')sb.Append("\\n");
    else if(c=='\r')sb.Append("\\r");
    else if(c=='\t')sb.Append("\\t");
    else if(c<0x20)sb.Append("\\u").Append(((int)c).ToString("x4"));
    else sb.Append(c);
   }
   sb.Append('"');return sb.ToString();
  }
 }
}
