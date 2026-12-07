using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,new[]{"mtfmd","mtmsd","mtmsl","mtsts","mtwal","mtlcd","mtnmp","mtnci","mtncs","mtnsp","mtsta","mtomp","mtocc","mtali","mteli",
  "mtach","mtacv","mtalp","mtamr","mtblow_save","mtcda","mtcdarate","mtcdl","mtcdl_pawn","mtdamage_save","mtdamage_spadj","mtdja","mtdja_pawn","mtero_addtime","mtsbv","mtcrs","mtfng","mtfni","mtfnl","mtcsl","mtslm","mtir_adj","mtir_adj_pl","mtosp","mtwpn_ofs","mtequip_preset","mtfedt_jntpreset","mttco","mthmpre","mthmeq","mthmeparam"})]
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
