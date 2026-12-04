using System;
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(3,"xfs")] public sealed class XfsImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var b=File.ReadAllBytes(ctx.assetPath);XfsSchema s;try{s=new XfsSchema(b);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){SourceDataAsset.Unsupported(ctx,b,"XFS",e);return;}var a=SpatialAssetBuilder.Create(ctx,"XFS v15");SpatialAssetBuilder.Schema(a,s);SpatialAssetBuilder.References(ctx,a,SoundReference.Scan(b,s.DataOffset));SourceDataAsset.Attach(ctx,XfsValues.Build(b,s),"XFS v15");SpatialAssetBuilder.Finish(ctx,a);}
 }
}
