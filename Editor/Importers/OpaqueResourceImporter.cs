using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtres")] public sealed class OpaqueResourceImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var t=new SourceTree(bytes,"Unknown source resource");string type=Path.GetFileNameWithoutExtension(ctx.assetPath);t.Nodes[0].value=type;int prefix=System.Math.Min(4,bytes.Length);if(prefix>0)t.Add(0,"Signature bytes","opaque",0,prefix,"Opaque");if(bytes.Length>prefix)t.Add(0,"Unresolved payload","opaque",prefix,bytes.Length-prefix,"Opaque","Original bytes retained; no decoder registered");SourceDataAsset.Attach(ctx,t,"Unknown ARC resource",true);}
 }
}
