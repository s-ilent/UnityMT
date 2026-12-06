using System;
using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(36,new[]{"nav","gpl","mtepv","mtefl","mtean","mtefs","mte2d","mtwep","mtwsi","mtlmt","mtswm","mtcol","mtrbd","mtompp"})]
 public sealed class OtherResourceImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);if(Path.GetExtension(ctx.assetPath).Equals(".mte2d",StringComparison.OrdinalIgnoreCase)){var graph=Effect2dSourceGraph.Build(bytes);SourceDataAsset.Attach(ctx,graph.Tree(bytes),"E2D",true);return;}if(Path.GetExtension(ctx.assetPath).Equals(".mtswm",StringComparison.OrdinalIgnoreCase)){var graph=CharacterSourceGraph.Build(bytes,"swm");var asset=SourceDataAsset.Attach(ctx,graph.Tree(bytes),"SWM",true);asset.characterGraph=graph;asset.importedSourceBytes=bytes;return;}string magic=bytes.Length>=4?new Bin(bytes).Text(0,4):"Unknown";if(Path.GetExtension(ctx.assetPath).Equals(".mtompp",StringComparison.OrdinalIgnoreCase)&&magic!="OMPP"){SourceDataAsset.Unsupported(ctx,bytes,"OMPP",new InvalidDataException("Unexpected OMPP magic"));return;}try{SourceDataAsset.Attach(ctx,OtherResources.Build(bytes),magic,true);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is System.Text.DecoderFallbackException){SourceDataAsset.Unsupported(ctx,bytes,magic,e);}}
 }
}
