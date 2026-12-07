using System;
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(10,"zon")] public sealed class ZoneImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var b=File.ReadAllBytes(ctx.assetPath);ZoneEnvelope z;SourceTree tree;try{z=new ZoneEnvelope(b);tree=XfsValues.Build(b,z.Schema);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){SourceDataAsset.Unsupported(ctx,b,"ZON",e);return;}var a=SpatialAssetBuilder.Create(ctx,"ZON envelope");a.category=z.Category;a.categoryHash=z.CategoryHash.ToString("x8");a.layoutCount=z.LayoutCount;SpatialAssetBuilder.Schema(a,z.Schema);SpatialAssetBuilder.References(ctx,a,z.References);tree.Nodes[0].value=z.Category+"; declared layouts: "+z.LayoutCount;SourceDataAsset.Attach(ctx,tree,"ZON / XFS v15");SpatialAssetBuilder.Finish(ctx,a);}
 }
}
