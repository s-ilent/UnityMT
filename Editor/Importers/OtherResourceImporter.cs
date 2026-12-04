using System;
using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(13,new[]{"nav","gpl","mtepv","mtefl","mtean","mtefs","mtwep","mtwsi","mtlmt","mtswm","mtcol","mtrbd","mtompp"})]
 public sealed class OtherResourceImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);string magic=bytes.Length>=4?new Bin(bytes).Text(0,4):"Unknown";try{SourceDataAsset.Attach(ctx,OtherResources.Build(bytes),magic,true);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is System.Text.DecoderFallbackException){SourceDataAsset.Unsupported(ctx,bytes,magic,e);}}
 }
}
