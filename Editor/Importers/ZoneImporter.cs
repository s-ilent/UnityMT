using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"zon")] public sealed class ZoneImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var z=new ZoneEnvelope(File.ReadAllBytes(ctx.assetPath));var a=SpatialAssetBuilder.Create(ctx,"ZON envelope");a.category=z.Category;a.categoryHash=z.CategoryHash.ToString("x8");a.layoutCount=z.LayoutCount;SpatialAssetBuilder.Schema(a,z.Schema);SpatialAssetBuilder.References(ctx,a,z.References);SpatialAssetBuilder.Finish(ctx,a);}
 }
}
