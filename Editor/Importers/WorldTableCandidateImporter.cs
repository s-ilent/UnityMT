using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,new[]{"mtfmd","mtmsd","mtmsl","mtsts","mtwal","mtlcd","mtnmp","mtnci","mtncs","mtnsp","mtsta","mtomp","mtocc","mtali","mteli"})]
 public sealed class WorldTableCandidateImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){
   byte[] bytes=File.ReadAllBytes(ctx.assetPath);
   string profile=Path.GetExtension(ctx.assetPath).Substring(3).ToLowerInvariant();
   var graph=WorldTableSourceGraph.Build(bytes,profile);
   SourceDataAsset.Attach(ctx,graph.Tree(bytes),"World table candidate",true);
   if(!graph.exactCandidateFraming)ctx.LogImportWarning(graph.status);
  }
 }
}
