using System;
using System.IO;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"tex",-300)]
 public sealed class TexImporter : ScriptedImporter {
  public enum ColorSpaceMode { ByName, SRGB, Linear }
  public ColorSpaceMode colorSpace=ColorSpaceMode.ByName;
  public bool readable=false;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);if(bytes.Length>12&&bytes[12]!=1){ctx.LogImportWarning("Unsupported cubemap/array: original source retained; no Texture2D generated");var info=new TextAsset("Unsupported TEX face count: "+bytes[12]);ctx.AddObjectToAsset("unsupported",info);ctx.SetMainObject(info);return;}
   var t=new TextureData(bytes);string name=Path.GetFileNameWithoutExtension(ctx.assetPath);bool linear=colorSpace==ColorSpaceMode.Linear||(colorSpace==ColorSpaceMode.ByName&&!(name.EndsWith("_BM",StringComparison.OrdinalIgnoreCase)||name.EndsWith("_NUKI",StringComparison.OrdinalIgnoreCase)));
   var texture=new Texture2D(t.Width,t.Height,t.BC1?TextureFormat.DXT1:TextureFormat.DXT5,t.Mips,linear){name=name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};texture.LoadRawTextureData(t.Payload);texture.Apply(false,!readable);ctx.AddObjectToAsset("texture",texture);ctx.SetMainObject(texture);
  }
 }
}
