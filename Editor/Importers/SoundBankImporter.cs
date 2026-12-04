using System;
using System.IO;
using System.Text;
using System.Linq;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"mtsbk")] public sealed class SoundBankImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=AudioSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);try{var bank=new SoundBank(bytes);var asset=ScriptableObject.CreateInstance<SoundBankAsset>();asset.name=Path.GetFileNameWithoutExtension(ctx.assetPath);
   asset.programs=bank.Programs.Select(p=>new SoundBankAsset.Program{id=p.Id,first=p.First,count=p.Count,packed=p.Packed.ToString("x8"),flags=p.Flags.ToString("x8")}).ToArray();
   asset.elements=bank.Elements.Select(e=>new SoundBankAsset.Element{resource=e.Path,type=e.Type.ToString("x8"),raw=e.Raw,clip=e.Path.Length>0&&e.Type==SoundResources.WaveType?ImportPaths.Resolve<AudioClip>(ctx,ImportPaths.Resource(ctx.assetPath,e.Path,".mtwav")):null}).ToArray();asset.buses=bank.Buses;ctx.AddObjectToAsset("bank",asset);ctx.SetMainObject(asset);
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){ctx.SetMainObject(source);ctx.LogImportWarning("Audio source only: "+e.Message);}}
 }
}
