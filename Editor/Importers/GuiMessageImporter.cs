using System;
using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtgmd")] public sealed class GuiMessageImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){
   var bytes=File.ReadAllBytes(ctx.assetPath);
   try{SourceDataAsset.Attach(ctx,GuiMessageSource.Build(bytes),"GMD",true);}
   catch(Exception e) when(e is InvalidDataException||e is OverflowException){SourceDataAsset.Unsupported(ctx,bytes,"GMD",e);}
  }
 }
}
