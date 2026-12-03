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
   public bool props=true;public bool trees=true;public bool lights=true;public bool grass=false;public bool outdoorProps=false;public bool reimport=true;public string remapTest;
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
     case "--reimport":cfg.reimport=argv[++j]!="0";break;
     case "--remap-test":cfg.remapTest=argv[++j];break;
    }}
   // A config file sidesteps command-line quoting for install paths with spaces or apostrophes.
   if(configPath!=null)cfg=JsonUtility.FromJson<Config>(File.ReadAllText(configPath));
   outDir=cfg.output;
   if(string.IsNullOrEmpty(outDir))throw new ArgumentException("--out is required");
   Directory.CreateDirectory(outDir);
   Debug.Log($"UnityMT validation: install={cfg.install} stages={string.Join(",",cfg.stages??new string[0])} out={outDir}");
   var stages=new List<string>(cfg.stages??new string[0]);
   var entries=new List<string>();
   report.Append("{\n  \"unityVersion\": ").Append(J(Application.unityVersion))
     .Append(",\n  \"install\": ").Append(J(cfg.install))
     .Append(",\n  \"outdoorRegion\": ").Append(cfg.region)
     .Append(",\n  \"collisionPreview\": ").Append(cfg.collision)
     .Append(",\n  \"stages\": [\n");
   foreach(string stage in stages){
    var sw=System.Diagnostics.Stopwatch.StartNew();string path=null,message=null;bool outdoor=false;string error=null;
    try{path=SceneBrowser.ImportForValidation(cfg.install,stage,cfg.region,cfg.collision,cfg.props,cfg.trees,cfg.lights,cfg.grass,cfg.outdoorProps,out message,out outdoor);}
    catch(Exception ex){error=ex.GetType().Name+": "+ex.Message;Debug.LogException(ex);}
    string entry;
    if(error==null){
     var first=Inspect(path,outdoor,cfg.region);
     string reimportJson="null";
     if(cfg.reimport){try{AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);var second=Inspect(path,outdoor,cfg.region);reimportJson="{\"stable\": "+(first.SameTopology(second)?"true":"false")+", \"renderedAfter\": "+second.Render.PopulatedRenderers+", \"meshesAfter\": "+second.Render.Meshes+", \"verticesAfter\": "+second.Render.Vertices+"}";}catch(Exception ex){reimportJson="{\"error\": "+J(ex.Message)+"}";}}
     entry="    {\"id\": "+J(stage)+", \"outdoor\": "+(outdoor?"true":"false")+", \"path\": "+J(path)+", \"seconds\": "+sw.Elapsed.TotalSeconds.ToString("F1",CultureInfo.InvariantCulture)+", \"inspection\": "+first.ToJson()+", \"reimport\": "+reimportJson+", \"message\": "+J(message)+", \"error\": null}";
    }else{
     entry="    {\"id\": "+J(stage)+", \"outdoor\": "+(outdoor?"true":"false")+", \"path\": null, \"seconds\": "+sw.Elapsed.TotalSeconds.ToString("F1",CultureInfo.InvariantCulture)+", \"inspection\": null, \"reimport\": null, \"message\": "+J(message)+", \"error\": "+J(error)+"}";
     exit=1;
    }
    entries.Add(entry);Debug.Log("UnityMT validation: "+stage+" -> "+(error??path));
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
   report.Append("\n  ],\n  \"remapTest\": ").Append(string.IsNullOrEmpty(remapTarget)?"null":RemapSurvival(remapTarget)).Append("\n}\n");
   File.WriteAllText(Path.Combine(outDir,"stage-unity.json"),report.ToString());
   Debug.Log("UnityMT validation complete: "+outDir+"/stage-unity.json");
   EditorApplication.Exit(exit);
  }

  // ---------------------------------------------------------------- inspect
  internal sealed class RenderStats {
   internal int Renderers,PopulatedRenderers,Meshes,Vertices,Triangles,NonFiniteVertices,NonFiniteNormals,NonFiniteUv,NonUnitNormals;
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
   internal int MeshColliders,EnabledMeshColliders,CollisionSlots;
   internal int LightCount,LightsEnabled;
   internal bool RenderSubtreePresent;

   internal bool SameTopology(Inspection other)=>Render.Meshes==other.Render.Meshes&&Render.Vertices==other.Render.Vertices&&Render.PopulatedRenderers==other.Render.PopulatedRenderers;

   internal string ToJson(){
    var sb=new StringBuilder(1024);
    sb.Append("{\"root\": ").Append(J(Root)).Append(", \"transforms\": ").Append(Transforms).Append(", \"children\": ").Append(ChildCount);
    sb.Append(", \"renderSubtree\": ").Append(RenderSubtreePresent?"true":"false");
    sb.Append(", \"render\": ").Append(RenderJson(Render));
    sb.Append(", \"props\": ").Append(RenderJson(Props));
    sb.Append(", \"trees\": ").Append(RenderJson(Trees));
    sb.Append(", \"grass\": ").Append(RenderJson(Grass));
    sb.Append(", \"layouts\": [").Append(string.Join(", ",Layouts.Select(l=>"{\"name\": "+J(l.Name)+", \"anchors\": "+l.Anchors+", \"anchorsWithMesh\": "+l.AnchorsWithMesh+", \"propInstances\": "+l.PropInstances+", \"meshRenderers\": "+l.MeshRenderers+"}"))).Append(']');
    sb.Append(", \"collision\": {\"meshColliders\": ").Append(MeshColliders).Append(", \"enabled\": ").Append(EnabledMeshColliders).Append(", \"slots\": ").Append(CollisionSlots).Append(", \"meshes\": ").Append(RenderJson(CollisionMeshes)).Append('}');
    sb.Append(", \"lights\": {\"count\": ").Append(LightCount).Append(", \"enabled\": ").Append(LightsEnabled).Append('}');
    sb.Append(", \"inactiveRenderObjects\": [").Append(string.Join(", ",InactiveRenderObjects.Select(J))).Append(']');
    sb.Append('}');
    return sb.ToString();
   }

   static string RenderJson(RenderStats s)=> "{\"renderers\": "+s.Renderers+", \"populated\": "+s.PopulatedRenderers+", \"meshes\": "+s.Meshes+", \"vertices\": "+s.Vertices+", \"triangles\": "+s.Triangles+", \"nonFiniteVertices\": "+s.NonFiniteVertices+", \"nonFiniteNormals\": "+s.NonFiniteNormals+", \"nonUnitNormals\": "+s.NonUnitNormals+", \"nonFiniteUv\": "+s.NonFiniteUv+", \"externalMaterials\": "+s.ExternalMaterials+", \"bounds\": "+J(s.Bounds)+", \"materials\": ["+string.Join(", ",s.Materials.Take(24).Select(J))+"]"+", \"shaders\": ["+string.Join(", ",s.Shaders.Select(J))+"]}";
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
       bool mesh=false;for(int c=0;c<anchor.childCount;c++){var prop=anchor.GetChild(c);var r=new RenderStats();r.Add(prop);if(r.Meshes>0){mesh=true;stats.PropInstances++;stats.MeshRenderers+=r.Meshes;result.Props.Add(prop);} }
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
   result.EnabledMeshColliders=prefab.GetComponentsInChildren<MeshCollider>(true).Count(c=>c.enabled&&c.sharedMesh);
   // SBC collision prefabs carry MeshColliders, not MeshFilters, so collect their
   // geometry separately; counting through RenderStats would report zero meshes.
   foreach(var collider in prefab.GetComponentsInChildren<MeshCollider>(true)){
    var mesh=collider.sharedMesh;if(!mesh)continue;
    result.CollisionMeshes.Meshes++;result.CollisionMeshes.Vertices+=mesh.vertexCount;result.CollisionMeshes.Triangles+=mesh.triangles.Length/3;
    if(ValidationBatch.RenderStats.ActiveInPrefab(collider.transform))result.CollisionMeshes.PopulatedRenderers++;
    result.CollisionMeshes.Renderers++;
   }
   result.LightCount=prefab.GetComponentsInChildren<Light>(true).Length;
   result.LightsEnabled=prefab.GetComponentsInChildren<Light>(true).Count(l=>l.enabled);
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
