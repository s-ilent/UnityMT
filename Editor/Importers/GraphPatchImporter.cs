using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtgpt")]
 public sealed class GraphPatchImporter:ScriptedImporter {
  // Deliberate user selection. A little-endian v0x90428 header cannot
  // distinguish a PC resource from the known DDON PS4 writer profile.
  public GraphPatchProfile profile=GraphPatchProfile.Unspecified;
  public override void OnImportAsset(AssetImportContext ctx){
   var bytes=File.ReadAllBytes(ctx.assetPath);
   var graph=GraphPatchSourceGraph.Build(bytes,profile);
   SourceDataAsset.Attach(ctx,graph.Tree(bytes),"GPT",true);
  }
 }
}
