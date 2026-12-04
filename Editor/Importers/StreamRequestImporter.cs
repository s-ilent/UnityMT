using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"mtstq")] public sealed class StreamRequestImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=AudioSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);try{var s=new StreamRequests(bytes);var a=SpatialAssetBuilder.Create(ctx,"STQR v2");a.records=s.Waves.Select((w,i)=>new SpatialResourceAsset.Record{id=i,path=w.Path,raw=w.Record}).ToArray();a.secondaryRecords=s.Requests.Select((r,i)=>new SpatialResourceAsset.Record{id=i,raw=r}).ToArray();SpatialAssetBuilder.Finish(ctx,a);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){ctx.SetMainObject(source);ctx.LogImportWarning("Audio source only: "+e.Message);}}
 }
}
