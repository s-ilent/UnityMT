using System;
using System.IO;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(4,"tex",-300)]
 public sealed class TexImporter : ScriptedImporter {
  public enum ColorSpaceMode { ByName, SRGB, Linear }
  public ColorSpaceMode colorSpace=ColorSpaceMode.ByName;
  public bool readable=false;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var source=SourceDataAsset.Attach(ctx,TextureSourceGraph.Build(bytes).Tree(bytes),"TEX");TextureData t;try{t=new TextureData(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.SetMainObject(source);ctx.LogImportWarning("TEX source only: "+e.Message);return;}
   string name=Path.GetFileNameWithoutExtension(ctx.assetPath);bool linear=t.Format==0x0e||colorSpace==ColorSpaceMode.Linear||(colorSpace==ColorSpaceMode.ByName&&t.Format!=0x2b&&!(name.EndsWith("_BM",StringComparison.OrdinalIgnoreCase)||name.EndsWith("_NUKI",StringComparison.OrdinalIgnoreCase)));
   var fmt=t.BC1?TextureFormat.DXT1:t.Format==0x28?TextureFormat.BGRA32:t.Format==0x0e?TextureFormat.RFloat:TextureFormat.DXT5;
   if(t.Faces==1){var texture=new Texture2D(t.Width,t.Height,fmt,t.Mips,linear){name=name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};texture.LoadRawTextureData(t.Payload);texture.Apply(false,!readable);ctx.AddObjectToAsset("texture",texture);ctx.SetMainObject(texture);}
   else {var cube=new Cubemap(t.Width,fmt,t.Mips){name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};for(int face=0;face<6;face++)for(int mip=0;mip<t.Mips;mip++)cube.SetPixelData(t.Payload,mip,(CubemapFace)face,t.Offsets[face*t.Mips+mip]-t.PayloadOffset);cube.Apply(false,!readable);ctx.AddObjectToAsset("texture",cube);ctx.SetMainObject(cube);ctx.LogImportWarning("Cubemap preview: face orientation and colour space need Unity visual validation; source face/mip bytes preserved.");}
   if(t.Format==0x2b||t.Format==0x28)ctx.LogImportWarning("TEX format mapping from related MT Framework format table; PC channel/colour interpretation requires visual confirmation.");
  }
 }
}
