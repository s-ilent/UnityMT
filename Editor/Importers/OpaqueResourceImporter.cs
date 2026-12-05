using System.IO;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"mtres")] public sealed class OpaqueResourceImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){
   var bytes=File.ReadAllBytes(ctx.assetPath);var t=new SourceTree(bytes,"Unknown source resource");
   ArcResourceIdentity identity=null;
   t.Nodes[0].value=Path.GetFileNameWithoutExtension(ctx.assetPath);
   if(ArcAssetPath.TryOpaqueIdentity(ctx.assetPath,out _,out uint id)){
    identity=ArcResourceCatalogue.Lookup(id);
    t.Nodes[0].value=SourceTree.Hex(id)+"; "+(identity.classNameCandidate??"Unidentified resource type")+(identity.extensionCandidate==null?"":"; extension candidate "+identity.extensionCandidate)+"; "+identity.evidenceStatus;
    t.Nodes[0].integer=id;
    t.Nodes[0].name=identity.classNameCandidate??"Unknown source resource";
   }
   int prefix=System.Math.Min(4,bytes.Length);
   if(prefix>0)t.Add(0,"Signature bytes","opaque",0,prefix,"Opaque");
   if(bytes.Length>prefix)t.Add(0,"Unresolved payload","opaque",prefix,bytes.Length-prefix,"Opaque","Original bytes retained; no decoder registered");
   var asset=SourceDataAsset.Attach(ctx,t,"Unknown ARC resource",true);
   asset.arcIdentity=identity;
   // Retain the exact snapshot just like other structured source assets.
   asset.importedSourceBytes=bytes;
  }
 }
}
