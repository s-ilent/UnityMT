using System.IO;
using System.Linq;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtrvr")] public sealed class ReverbImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var s=new ReverbLibrary(File.ReadAllBytes(ctx.assetPath));var a=SpatialAssetBuilder.Create(ctx,"REVR v1");a.records=s.Presets.Select(p=>new SpatialResourceAsset.Record{id=p.Id,raw=p.Parameters,output=p.Output}).ToArray();SpatialAssetBuilder.Finish(ctx,a);}
 }
}
