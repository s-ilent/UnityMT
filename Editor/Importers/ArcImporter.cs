using System.IO;
using System.Linq;
using UnityEditor.AssetImporters;
using UnityEngine;
namespace UnityMT {
 [ScriptedImporter(1,"arc")]
 public sealed class ArcImporter : ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var a=new Arc(File.ReadAllBytes(ctx.assetPath));var info=new TextAsset(string.Join("\n",a.Entries.Select(e=>e.Path+"\t"+e.Type.ToString("x8")+"\t"+e.Size)));info.name=Path.GetFileNameWithoutExtension(ctx.assetPath);ctx.AddObjectToAsset("index",info);ctx.SetMainObject(info);}
 }
}
