using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(20,"mrl",-200)]
 public sealed class MrlImporter : ScriptedImporter {
  public Shader defaultShader;
  public SourceDataAsset shaderPackage;
  [Tooltip("Experimental Standard preview using named source texture bindings and supported authored alpha state. Unsupported cases retain the legacy approximation.")]
  public bool experimentalSourceMaterialPreview=false;
  [Tooltip("Experimental native Lit projection using prepared Graphlit shaders. Missing or unsupported graphs retain the existing preview.")]
  public bool experimentalGraphlitPreview=false;
  public string graphlitShaderFolder;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=MaterialSourceGraph.Build(bytes);if(shaderPackage&&shaderPackage.shaderPackageGraph!=null){string shaderPackagePath=AssetDatabase.GetAssetPath(shaderPackage);if(!string.IsNullOrEmpty(shaderPackagePath)){ctx.DependsOnArtifact(shaderPackagePath);graph.BindShaderPackage(shaderPackage.shaderPackageGraph,shaderPackage.sourceSha256);}}SourceTree tree;try{tree=MaterialSourceTree.Build(bytes,graph);}catch(InvalidDataException e){tree=new SourceTree(bytes,"Material source");tree.Add(0,"Source tree expansion unavailable","opaque",0,bytes.Length,"Opaque",e.Message);}var source=SourceDataAsset.Attach(ctx,tree,graph.version==34?"MRL v34":"MRL",false,graph);MaterialData d;string[] textureAssets;try{d=new MaterialData(bytes);textureAssets=d.Textures.Select(p=>ImportPaths.Resource(ctx.assetPath,p,".tex")).ToArray();}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.SetMainObject(source);ctx.LogImportWarning("MRL metadata only: "+e.Message);return;}var lib=ScriptableObject.CreateInstance<MaterialLibrary>();lib.name=Path.GetFileNameWithoutExtension(ctx.assetPath);lib.texturePaths=d.Textures;lib.textures=textureAssets.Select(p=>ImportPaths.Resolve<Texture>(ctx,p)).ToArray();lib.entries=new MaterialLibrary.Entry[d.Records.Length];var map=GetExternalObjectMap();var shader=defaultShader?defaultShader:Shader.Find("Standard");if(!shader){DestroyImmediate(lib);ctx.SetMainObject(source);ctx.LogImportWarning("MRL metadata only: assign a compatible default shader");return;}if(defaultShader){
   string path=AssetDatabase.GetAssetPath(defaultShader);
   // Built-in shaders have Unity pseudo-paths (e.g. Resources/unity_builtin_extra),
   // not imported source artifacts. Register dependencies only on actual project
   // or package shader assets. The serialized shader reference remains unchanged.
   if(!string.IsNullOrEmpty(path)&&(path.StartsWith("Assets/",StringComparison.Ordinal)||path.StartsWith("Packages/",StringComparison.Ordinal)))ctx.DependsOnArtifact(path);
  }
   for(int i=0;i<d.Records.Length;i++){var r=d.Records[i];string h=r.Hash.ToString("x8"),key="material_"+h;var m=new Material(shader){name=key};string projection="Legacy preview";if(experimentalSourceMaterialPreview&&IsStandard(m)){var sr=i<graph.records.Length?graph.records[i]:null;projection=ApplySourcePreview(m,r,sr,i,lib,shaderPackage?shaderPackage.shaderPackageGraph:null);}else{ApplyPreviewBindings(m,r,lib);if(experimentalSourceMaterialPreview)projection="Legacy bindings: custom shader";}if(experimentalGraphlitPreview&&defaultShader)projection+="; Graphlit skipped: explicit default shader";
    else if(experimentalGraphlitPreview){
     var sr=i<graph.records.Length?graph.records[i]:null;
     if(GraphlitProbe.TryImportedPreview(ctx,graph,sr,r,i,lib,shaderPackage,graphlitShaderFolder,key,out var reconstructed,out string reason)){
      DestroyImmediate(m);m=reconstructed;projection=reason;
     }else projection+="; Graphlit unavailable: "+reason;
    }
    ctx.AddObjectToAsset(key,m);var chosen=m;if(map.TryGetValue(new AssetImporter.SourceAssetIdentifier(typeof(Material),key),out var obj)&&obj is Material replacement&&replacement){chosen=replacement;string path=AssetDatabase.GetAssetPath(chosen);if(!string.IsNullOrEmpty(path))ctx.DependsOnArtifact(path);}
    lib.entries[i]=new MaterialLibrary.Entry{hash=h,sourceName=key,headerWords=r.Header.Select(x=>x.ToString("x8")).ToArray(),commandWords=r.Commands.Select(x=>x.ToString("x8")).ToArray(),material=chosen,projectionStatus=chosen==m?projection:"External override; generated fallback: "+projection};}
   ctx.AddObjectToAsset("library",lib);ctx.SetMainObject(lib);
  }
  static bool IsStandard(Material m)=>m.shader.name=="Standard"||m.shader.name=="Standard (Specular setup)";
  static string ApplySourcePreview(Material m,MaterialData.Record strict,MaterialSourceRecord source,int index,MaterialLibrary lib,ShaderPackageSourceGraph package){
   if(!MaterialPreviewPolicy.Matches(source,strict,index)){ApplyPreviewBindings(m,strict,lib);return "Legacy: source record mismatch";}
   int albedo=MaterialPreviewPolicy.FindTexture(source,"tAlbedoMap",0x36d,lib.textures.Length),normal=MaterialPreviewPolicy.FindTexture(source,"tNormalMap",0x370,lib.textures.Length);
   if(albedo==-2||normal==-2){ApplyPreviewBindings(m,strict,lib);return "Legacy: unresolved or conflicting named texture binding";}
   bool hasNormal=normal>=0&&lib.textures[normal]&&m.HasProperty("_BumpMap");
   if(albedo>=0&&lib.textures[albedo]&&m.HasProperty("_MainTex"))m.SetTexture("_MainTex",lib.textures[albedo]);
   if(hasNormal){m.SetTexture("_BumpMap",lib.textures[normal]);m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",1f);}
   var alpha=MaterialPreviewPolicy.SelectAlpha(source.drawFields,out float cutoff);
   bool cutout=alpha==MaterialPreviewPolicy.AlphaMode.Cutout||(alpha==MaterialPreviewPolicy.AlphaMode.Legacy&&albedo>=0&&lib.texturePaths[albedo].EndsWith("_NUKI",StringComparison.OrdinalIgnoreCase));
   if(cutout)ApplyCutout(m,cutoff);
   string status=alpha==MaterialPreviewPolicy.AlphaMode.Legacy?"Legacy alpha heuristic (unsupported authored pass/test)":alpha==MaterialPreviewPolicy.AlphaMode.Cutout?"Authored alpha reference; Standard clip approximation":"Authored opaque preview";
   // A direct authored emission RGB is projected only for supported solid/mask previews.
   string emissionStatus="Emission: unsupported pass or property";
   if(alpha!=MaterialPreviewPolicy.AlphaMode.Legacy&&m.HasProperty("_EmissionColor")){
    if(MaterialPreviewPolicy.TryDirectRgb(source,package,"FEmission","fEmissionColor",out var rgb,out emissionStatus)){
     m.SetColor("_EmissionColor",new Color(rgb[0],rgb[1],rgb[2],1));if(rgb[0]>0||rgb[1]>0||rgb[2]>0)m.EnableKeyword("_EMISSION");else m.DisableKeyword("_EMISSION");
     // Do not infer original baked/realtime GI or alter global lighting settings.
     emissionStatus+="; Standard emission approximation";
    }
   }
   return "Named textures: albedo="+albedo+(albedo>=0&&!lib.textures[albedo]?" missing":"")+", normal="+normal+(normal>=0&&!lib.textures[normal]?" missing":"")+"; "+status+"; "+emissionStatus;
  }
  // DDON's observed primary albedo and normal slots. Other bindings remain in source metadata.
  static void ApplyPreviewBindings(Material m,MaterialData.Record r,MaterialLibrary lib){
   bool cutout=false,normal=false;
   for(int j=0;j<r.Commands.Length;j+=3){
    uint tag=r.Commands[j];if((tag&15)!=3)continue;
    int index=(int)r.Commands[j+1]-1;uint slot=tag>>20;
    Texture texture=lib.textures[index];string path=lib.texturePaths[index];
    if(slot==0x36d){
     cutout=path.EndsWith("_NUKI",StringComparison.OrdinalIgnoreCase);
     if(texture&&m.HasProperty("_MainTex"))m.SetTexture("_MainTex",texture);
    }else if(slot==0x370&&texture&&m.HasProperty("_BumpMap")){
     // The audited DDON BC3 normals store XY in AG, with R/B=1. Keep the original mip chain.
     m.SetTexture("_BumpMap",texture);normal=true;
    }
   }
   // Do not force render states on user-selected custom shaders or external material overrides.
   if(!IsStandard(m))return;
   if(normal){m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",1f);}
   if(cutout)ApplyCutout(m,0.5f);
  }
  static void ApplyCutout(Material m,float cutoff){
    m.SetFloat("_Mode",1f);m.SetFloat("_Cutoff",cutoff);
    m.SetOverrideTag("RenderType","TransparentCutout");
    m.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
    m.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.Zero);
    m.SetInt("_ZWrite",1);m.EnableKeyword("_ALPHATEST_ON");
    m.DisableKeyword("_ALPHABLEND_ON");m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
    m.renderQueue=(int)UnityEngine.Rendering.RenderQueue.AlphaTest;
  }

 }
}
