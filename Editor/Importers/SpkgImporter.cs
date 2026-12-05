using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(4,"spkg",-300)] public sealed class SpkgImporter:ScriptedImporter {
  public SourceDataAsset shaderPackage;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=CompiledShaderPackage.Build(bytes);if(shaderPackage&&shaderPackage.shaderPackageGraph!=null&&graph.metadata!=null){var path=AssetDatabase.GetAssetPath(shaderPackage);if(!string.IsNullOrEmpty(path)){ctx.DependsOnArtifact(path);graph.metadata.Bind(shaderPackage.shaderPackageGraph,graph.packageIdentity,shaderPackage.sourceSha256);}}var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),"SPK",true);source.compiledShaderPackage=graph;}
 }
}
