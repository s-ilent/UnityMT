using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(11,"mrl",-200)]
 public sealed class MrlImporter : ScriptedImporter {
  public Shader defaultShader;
  public SourceDataAsset shaderPackage;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=MaterialSourceGraph.Build(bytes);if(shaderPackage&&shaderPackage.shaderPackageGraph!=null){string shaderPackagePath=AssetDatabase.GetAssetPath(shaderPackage);if(!string.IsNullOrEmpty(shaderPackagePath)){ctx.DependsOnArtifact(shaderPackagePath);graph.BindShaderPackage(shaderPackage.shaderPackageGraph,shaderPackage.sourceSha256);}}SourceTree tree;try{tree=MaterialSourceTree.Build(bytes,graph);}catch(InvalidDataException e){tree=new SourceTree(bytes,"Material source");tree.Add(0,"Source tree expansion unavailable","opaque",0,bytes.Length,"Opaque",e.Message);}var source=SourceDataAsset.Attach(ctx,tree,graph.version==34?"MRL v34":"MRL",false,graph);MaterialData d;string[] textureAssets;try{d=new MaterialData(bytes);textureAssets=d.Textures.Select(p=>ImportPaths.Resource(ctx.assetPath,p,".tex")).ToArray();}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.SetMainObject(source);ctx.LogImportWarning("MRL metadata only: "+e.Message);return;}var lib=ScriptableObject.CreateInstance<MaterialLibrary>();lib.name=Path.GetFileNameWithoutExtension(ctx.assetPath);lib.texturePaths=d.Textures;lib.textures=textureAssets.Select(p=>ImportPaths.Resolve<Texture>(ctx,p)).ToArray();lib.entries=new MaterialLibrary.Entry[d.Records.Length];var map=GetExternalObjectMap();var shader=defaultShader?defaultShader:Shader.Find("Standard");if(!shader){DestroyImmediate(lib);ctx.SetMainObject(source);ctx.LogImportWarning("MRL metadata only: assign a compatible default shader");return;}if(defaultShader){string path=AssetDatabase.GetAssetPath(defaultShader);if(!string.IsNullOrEmpty(path))ctx.DependsOnArtifact(path);}
   for(int i=0;i<d.Records.Length;i++){var r=d.Records[i];string h=r.Hash.ToString("x8"),key="material_"+h;var m=new Material(shader){name=key};ApplyPreviewBindings(m,r,lib);ctx.AddObjectToAsset(key,m);var chosen=m;if(map.TryGetValue(new AssetImporter.SourceAssetIdentifier(typeof(Material),key),out var obj)&&obj is Material replacement&&replacement){chosen=replacement;string path=AssetDatabase.GetAssetPath(chosen);if(!string.IsNullOrEmpty(path))ctx.DependsOnArtifact(path);}
    lib.entries[i]=new MaterialLibrary.Entry{hash=h,sourceName=key,headerWords=r.Header.Select(x=>x.ToString("x8")).ToArray(),commandWords=r.Commands.Select(x=>x.ToString("x8")).ToArray(),material=chosen};}
   ctx.AddObjectToAsset("library",lib);ctx.SetMainObject(lib);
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
   if(m.shader.name!="Standard"&&m.shader.name!="Standard (Specular setup)")return;
   if(normal){m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",1f);}
   if(cutout){
    m.SetFloat("_Mode",1f);m.SetFloat("_Cutoff",0.5f);
    m.SetOverrideTag("RenderType","TransparentCutout");
    m.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
    m.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.Zero);
    m.SetInt("_ZWrite",1);m.EnableKeyword("_ALPHATEST_ON");
    m.DisableKeyword("_ALPHABLEND_ON");m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
    m.renderQueue=(int)UnityEngine.Rendering.RenderQueue.AlphaTest;
   }
  }

 }
}
