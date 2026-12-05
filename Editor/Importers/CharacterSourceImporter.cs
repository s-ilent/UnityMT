using System;
using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,new[]{"mtjex2","mtjnt_info","mtjnt_order","mtmot_filter","mtmotparam","mtikctrl","mtedt_muscle","mtcaip","mtedt_color_def","mtedt_voice_pal","mtedt_mod_pal","mtedt_tex_pal","mtedt_pset_pal","mtdwm","mtswm","mtedt"})]
 public sealed class CharacterSourceImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){
   byte[] bytes=File.ReadAllBytes(ctx.assetPath);string profile=Path.GetExtension(ctx.assetPath).Substring(3).ToLowerInvariant();
   var graph=CharacterSourceGraph.Build(bytes,profile);
   var asset=SourceDataAsset.Attach(ctx,graph.Tree(bytes),profile,true);
   asset.characterGraph=graph;asset.importedSourceBytes=bytes;
   if(!graph.exactCandidateFraming)ctx.LogImportWarning(graph.status);
  }
 }
}
