using System.IO;
using System.Linq;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtstq")] public sealed class StreamRequestImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var s=new StreamRequests(File.ReadAllBytes(ctx.assetPath));var a=SpatialAssetBuilder.Create(ctx,"STQR v2");a.records=s.Waves.Select((w,i)=>new SpatialResourceAsset.Record{id=i,path=w.Path,raw=w.Record}).ToArray();a.secondaryRecords=s.Requests.Select((r,i)=>new SpatialResourceAsset.Record{id=i,raw=r}).ToArray();SpatialAssetBuilder.Finish(ctx,a);}
 }
}
