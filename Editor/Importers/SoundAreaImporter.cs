using System;
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"mtsar")] public sealed class SoundAreaImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=AudioSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);try{var s=new SoundArea(bytes);var a=SpatialAssetBuilder.Create(ctx,"SAR v17");a.stage=s.Stage;a.area=s.Area;a.bgmIds=s.Bgm;a.areaFlags=s.Flags;a.equalizerLengths=s.Eq;SpatialAssetBuilder.References(ctx,a,s.References);SpatialAssetBuilder.Finish(ctx,a);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){ctx.SetMainObject(source);ctx.LogImportWarning("Audio source only: "+e.Message);}}
 }
}
