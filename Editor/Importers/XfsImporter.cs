using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"xfs")] public sealed class XfsImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var b=File.ReadAllBytes(ctx.assetPath);var s=new XfsSchema(b);var a=SpatialAssetBuilder.Create(ctx,"XFS v15 schema");SpatialAssetBuilder.Schema(a,s);SpatialAssetBuilder.References(ctx,a,SoundReference.Scan(b,s.DataOffset));SpatialAssetBuilder.Finish(ctx,a);}
 }
}
