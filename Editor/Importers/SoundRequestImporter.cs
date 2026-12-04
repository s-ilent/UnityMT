using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"mtsrq")] public sealed class SoundRequestImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=AudioSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);try{var requests=new SoundRequest(bytes);var asset=ScriptableObject.CreateInstance<SoundRequestAsset>();asset.name=Path.GetFileNameWithoutExtension(ctx.assetPath);
   asset.records=requests.Records.Select(r=>new SoundRequestAsset.Record{requestId=new Bin(r).U16(0),raw=r}).ToArray();asset.banks=requests.Banks.Select(p=>new SoundRequestAsset.Bank{resource=p,asset=ImportPaths.Resolve<SoundBankAsset>(ctx,ImportPaths.Resource(ctx.assetPath,p,".mtsbk"))}).ToArray();ctx.AddObjectToAsset("requests",asset);ctx.SetMainObject(asset);
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){ctx.SetMainObject(source);ctx.LogImportWarning("Audio source only: "+e.Message);}}
 }
}
