using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtsrq")] public sealed class SoundRequestImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var requests=new SoundRequest(File.ReadAllBytes(ctx.assetPath));var asset=ScriptableObject.CreateInstance<SoundRequestAsset>();asset.name=Path.GetFileNameWithoutExtension(ctx.assetPath);
   asset.records=requests.Records.Select(r=>new SoundRequestAsset.Record{requestId=new Bin(r).U16(0),raw=r}).ToArray();asset.banks=requests.Banks.Select(p=>new SoundRequestAsset.Bank{resource=p,asset=ImportPaths.Resolve<SoundBankAsset>(ctx,ImportPaths.Resource(ctx.assetPath,p,".mtsbk"))}).ToArray();ctx.AddObjectToAsset("requests",asset);ctx.SetMainObject(asset);
  }
 }
}
