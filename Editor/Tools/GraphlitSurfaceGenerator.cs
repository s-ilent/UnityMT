using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // This command is intentionally an explicit outside-importer conversion. A
  // recipe is a modern Lit approximation chosen by the caller; no claim of
  // original active pass, color-space conversion or sampler parity is made.
  [Serializable] public sealed class SurfaceTextureAssignment {
   public int textureIndex;public string sourcePath,assetPath;
  }
  [Serializable] public sealed class SurfaceGenerationRequest {
   public int materialIndex;
   public string packageSha256,materialSha256;
   public MaterialSurfaceRecipe recipe;
   public SurfaceTextureAssignment[] textures=Array.Empty<SurfaceTextureAssignment>();
  }
  static string Hash(byte[] bytes){using(var sha=SHA256.Create())return string.Concat(sha.ComputeHash(bytes).Select(b=>b.ToString("x2",CultureInfo.InvariantCulture)));}
  static LoweredExpression LowerSurface(MaterialSurfacePlan plan)=>LowerOperations(plan.operations,plan.outputs,plan.key,"UnityMT/Generated/Surface_"+plan.key);
  static Dictionary<string,Texture2D> ResolveTextures(LoweredExpression lowered,SurfaceTextureAssignment[] requests){
   Require(requests!=null&&requests.All(x=>x!=null)&&requests.Select(x=>x.textureIndex).Distinct().Count()==requests.Length,"Duplicate or invalid texture assignments");
   var result=new Dictionary<string,Texture2D>(StringComparer.Ordinal);var used=new HashSet<int>();
   foreach(var pair in lowered.textures){
    var op=pair.Value;var request=requests.SingleOrDefault(x=>x.textureIndex==op.textureIndex);
    Require(request!=null&&request.sourcePath==op.texturePath&&!string.IsNullOrEmpty(request.assetPath)&&request.assetPath.StartsWith("Assets/",StringComparison.Ordinal)&&!request.assetPath.Contains("\\")&&!request.assetPath.Split('/').Any(x=>x==""||x=="."||x==".."),"Missing exact texture-table assignment: "+op.texturePath);
    var candidates=AssetDatabase.LoadAllAssetsAtPath(request.assetPath).OfType<Texture2D>().ToArray();
    Require(candidates.Length==1&&EditorUtility.IsPersistent(candidates[0]),"Expected one persistent Texture2D at "+request.assetPath);
    result.Add(pair.Key,candidates[0]);used.Add(request.textureIndex);
   }
   Require(used.Count==requests.Length,"Unused texture assignments");return result;
  }
  static Vector4 VectorWords(int[] w){
   var v=Vector4.zero;for(int i=0;i<w.Length;i++)v[i]=FloatWord(w[i]);return v;
  }
  static void ApplySurface(Material m,LoweredExpression lowered,Dictionary<string,Texture2D> textures,string mode){
   foreach(var p in lowered.assignments){
    Require(m.HasProperty(p.Key),"Missing authored property "+p.Key);
    if(p.Value.Length==1)m.SetFloat(p.Key,FloatWord(p.Value[0]));else m.SetVector(p.Key,VectorWords(p.Value));
   }
   foreach(var p in textures){Require(m.HasProperty(p.Key),"Missing texture property "+p.Key);m.SetTexture(p.Key,p.Value);}
   foreach(string prop in new[]{"_Surface","_Blend","_AlphaClip","_TransClipping","_BlendModePreserveSpecular","_AlphaToMask","_ZWrite","_SrcBlend","_DstBlend","_Cull"})Require(m.HasProperty(prop),"Missing Graphlit state property "+prop);
   m.SetFloat("_Surface",mode=="TransparentAlpha"?1:0);m.SetFloat("_Blend",0);m.SetFloat("_AlphaClip",mode=="Cutout"?1:0);m.SetFloat("_TransClipping",0);m.SetFloat("_BlendModePreserveSpecular",0);m.SetFloat("_Cull",(float)CullMode.Back);
   // Use the pinned Graphlit's own material-state setup instead of maintaining
   // a parallel keyword/render-queue policy. No compile-time dependency.
   var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Graphlit.ShaderInspector",false)).FirstOrDefault(x=>x!=null);
   var setup=type?.GetMethod("SetupSurfaceType",BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(Material)},null);
   Require(setup!=null,"Graphlit material state setup missing");setup.Invoke(null,new object[]{m});
   CheckSurface(m,lowered,textures,mode);
  }
  static void CheckSurface(Material m,LoweredExpression lowered,Dictionary<string,Texture2D> textures,string mode){
   bool transparent=mode=="TransparentAlpha",cutout=mode=="Cutout";
   foreach(var p in lowered.assignments){
    Require(m.HasProperty(p.Key),"Missing authored property "+p.Key);
    if(p.Value.Length==1)Require(m.GetFloat(p.Key)==FloatWord(p.Value[0]),"Authored scalar mismatch "+p.Key);
    else Require(m.GetVector(p.Key).Equals(VectorWords(p.Value)),"Authored vector mismatch "+p.Key);
   }
   foreach(var p in textures)Require(m.HasProperty(p.Key)&&m.GetTexture(p.Key)==p.Value,"Texture assignment mismatch "+p.Key);
   Require(m.GetFloat("_Surface")== (transparent?1:0)&&m.GetFloat("_Blend")==0&&m.GetFloat("_AlphaClip")== (cutout?1:0)&&m.GetFloat("_TransClipping")==0&&m.GetFloat("_BlendModePreserveSpecular")==0&&m.GetFloat("_Cull")== (float)CullMode.Back,"Surface property mismatch");
   Require(m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")==transparent&&m.IsKeywordEnabled("_ALPHATEST_ON")==cutout&&m.GetFloat("_ZWrite")== (transparent?0:1)&&m.GetFloat("_AlphaToMask")== (cutout?1:0),"Graphlit surface keyword/depth mismatch");
   Require(m.GetFloat("_SrcBlend")== (float)(transparent?UnityEngine.Rendering.BlendMode.SrcAlpha:UnityEngine.Rendering.BlendMode.One)&&m.GetFloat("_DstBlend")== (float)(transparent?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.Zero),"Graphlit blend state mismatch");
   Require(m.renderQueue==(int)(transparent?RenderQueue.Transparent:cutout?RenderQueue.AlphaTest:RenderQueue.Geometry)&&m.GetTag("RenderType",false)==(transparent?"Transparent":cutout?"TransparentCutout":"Opaque"),"Graphlit render queue/tag mismatch");
  }
  static void WriteSurfaceMaterial(string path,Shader shader,LoweredExpression lowered,Dictionary<string,Texture2D> textures,string mode){
   Require(path.EndsWith(".mat",StringComparison.Ordinal),"Explicit .mat destination required");string full=CheckPath(path,Path.GetFileName(path));
   if(File.Exists(full)){
    var existing=AssetDatabase.LoadAssetAtPath<Material>(path);Require(existing!=null&&existing.shader==shader,"Existing material differs; refusing overwrite");
    CheckSurface(existing,lowered,textures,mode);return; // never edit an existing asset
   }
   Require(AssetDatabase.LoadMainAssetAtPath(path)==null,"Destination already registered");
   var m=new Material(shader);
   try{
    m.name=Path.GetFileNameWithoutExtension(path);ApplySurface(m,lowered,textures,mode);
    AssetDatabase.CreateAsset(m,path);AssetDatabase.SaveAssetIfDirty(m);
    Require(AssetDatabase.LoadAssetAtPath<Material>(path)==m&&EditorUtility.IsPersistent(m),"Material asset creation failed");
    CheckSurface(m,lowered,textures,mode);
   }finally{if(!EditorUtility.IsPersistent(m))UnityEngine.Object.DestroyImmediate(m);}
  }
  public static void GenerateSurface(string mfxFile,string mrlFile,string requestFile,string outputFolder,string materialPath){
   byte[] mfx=File.ReadAllBytes(mfxFile),mrl=File.ReadAllBytes(mrlFile);
   var request=JsonUtility.FromJson<SurfaceGenerationRequest>(File.ReadAllText(requestFile));
   string sha=Hash(mfx);Require(request!=null&&request.packageSha256==sha&&request.materialSha256==Hash(mrl),"Recipe source SHA-256 mismatch");
   var package=ShaderPackageSourceGraph.Build(mfx);var source=MaterialSourceGraph.Build(mrl);
   Require(package.records.Length>0&&source.version==34&&request.materialIndex>=0&&request.materialIndex<source.records.Length,"Unsupported source framing/material index");
   source.BindShaderPackage(package,sha);var record=source.records[request.materialIndex];
   var graph=MaterialOperationGraph.Build(source,record,package,sha);
   var sampling=MaterialSamplingBindings.Build(source,record,package,sha);
   var plan=MaterialSurfacePlan.Compose(graph,sampling,request.recipe);var lowered=LowerSurface(plan);
   var textures=ResolveTextures(lowered,request.textures);
   string filename="Surface_"+plan.key+".graphlit",graphPath=outputFolder.TrimEnd('/')+"/"+filename;
   // Preflight both outputs before graph generation; external inputs are never modified.
   CheckPath(graphPath,filename);Require(materialPath.EndsWith(".mat",StringComparison.Ordinal),"Explicit .mat destination required");CheckPath(materialPath,Path.GetFileName(materialPath));
   var shader=ValidateGenerated(graphPath,filename,lowered.graph,m=>ApplySurface(m,lowered,textures,plan.surfaceMode));
   WriteSurfaceMaterial(materialPath,shader,lowered,textures,plan.surfaceMode);
   Debug.Log("UnityMT explicit modern surface generated: "+graphPath+"; "+materialPath+"; "+plan.operations.Length+" operations. Original lighting/sampler parity not asserted.");
  }
  public static void RunSurfaceBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   GenerateSurface(Arg("--mfx"),Arg("--mrl"),Arg("--surface-recipe"),Arg("--graphlit-folder"),Arg("--material-output"));
  }
 }
}
