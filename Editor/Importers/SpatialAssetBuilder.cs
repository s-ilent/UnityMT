using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 internal static class SpatialAssetBuilder {
  internal static SpatialResourceAsset Create(AssetImportContext ctx,string format){var a=ScriptableObject.CreateInstance<SpatialResourceAsset>();a.name=Path.GetFileNameWithoutExtension(ctx.assetPath);a.format=format;return a;}
  internal static void Schema(SpatialResourceAsset a,XfsSchema s){a.schemaOffset=s.Offset;a.valueOffset=s.DataOffset;a.flags=s.Flags;a.declaredCount=s.DeclaredCount.ToString();a.schema=s.Types.Select(t=>new SpatialResourceAsset.SchemaType{hash=t.Hash.ToString("x8"),fields=t.Fields.Select(f=>new SpatialResourceAsset.Field{name=f.Name,descriptor=f.Descriptor,nameOffset=f.NameOffset,nameLength=f.NameLength,nameUtf8=f.NameUtf8}).ToArray()}).ToArray();}
  internal static void References(AssetImportContext ctx,SpatialResourceAsset a,List<SoundReference> refs){a.references=refs.Select(r=>{string path=ImportPaths.Resource(ctx.assetPath,r.Path,SoundReference.Extension(r.Class));return new SpatialResourceAsset.Reference{resourceClass=r.Class,path=r.Path,byteOffset=r.Offset,asset=path==ctx.assetPath?null:ImportPaths.Resolve<UnityEngine.Object>(ctx,path)};}).ToArray();}
  internal static void Finish(AssetImportContext ctx,SpatialResourceAsset a){ctx.AddObjectToAsset("metadata",a);ctx.SetMainObject(a);}
 }
}
