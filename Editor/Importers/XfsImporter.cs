using System;
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(4,"xfs")] public sealed class XfsImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var b=File.ReadAllBytes(ctx.assetPath);XfsSchema s;SourceTree tree;try{s=new XfsSchema(b);tree=XfsValues.Build(b,s);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){SourceDataAsset.Unsupported(ctx,b,"XFS",e);return;}var a=SpatialAssetBuilder.Create(ctx,"XFS v15");SpatialAssetBuilder.Schema(a,s);SpatialAssetBuilder.References(ctx,a,SoundReference.Scan(b,s.DataOffset));SourceDataAsset.Attach(ctx,tree,"XFS v15");SpatialAssetBuilder.Finish(ctx,a);}
 }
}
