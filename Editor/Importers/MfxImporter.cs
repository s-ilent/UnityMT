using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(13,"mfx",-300)] public sealed class MfxImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=ShaderPackageSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),"MFX",true);source.shaderPackageGraph=graph;}
 }
}
