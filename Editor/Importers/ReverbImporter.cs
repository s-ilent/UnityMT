using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"mtrvr")] public sealed class ReverbImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=AudioSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);try{var s=new ReverbLibrary(bytes);var a=SpatialAssetBuilder.Create(ctx,"REVR v1");a.records=s.Presets.Select(p=>new SpatialResourceAsset.Record{id=p.Id,raw=p.Parameters,output=p.Output}).ToArray();SpatialAssetBuilder.Finish(ctx,a);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){ctx.SetMainObject(source);ctx.LogImportWarning("Audio source only: "+e.Message);}}
 }
}
