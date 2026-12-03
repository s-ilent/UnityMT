using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtsar")] public sealed class SoundAreaImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var s=new SoundArea(File.ReadAllBytes(ctx.assetPath));var a=SpatialAssetBuilder.Create(ctx,"SAR v17");a.stage=s.Stage;a.area=s.Area;a.bgmIds=s.Bgm;a.areaFlags=s.Flags;a.equalizerLengths=s.Eq;SpatialAssetBuilder.References(ctx,a,s.References);SpatialAssetBuilder.Finish(ctx,a);}
 }
}
