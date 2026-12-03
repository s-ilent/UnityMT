using System;
using System.IO;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(3,"tex",-300)]
 public sealed class TexImporter : ScriptedImporter {
  public enum ColorSpaceMode { ByName, SRGB, Linear }
  public ColorSpaceMode colorSpace=ColorSpaceMode.ByName;
  public bool readable=false;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);TextureData t;try{t=new TextureData(bytes);}catch(InvalidDataException e){SourceDataAsset.Unsupported(ctx,bytes,"TEX",e);return;}
   string name=Path.GetFileNameWithoutExtension(ctx.assetPath);bool linear=t.Format==0x0e||colorSpace==ColorSpaceMode.Linear||(colorSpace==ColorSpaceMode.ByName&&t.Format!=0x2b&&!(name.EndsWith("_BM",StringComparison.OrdinalIgnoreCase)||name.EndsWith("_NUKI",StringComparison.OrdinalIgnoreCase)));
   var fmt=t.BC1?TextureFormat.DXT1:t.Format==0x28?TextureFormat.BGRA32:t.Format==0x0e?TextureFormat.RFloat:TextureFormat.DXT5;
   var tree=new SourceTree(bytes,"Source data");tree.Add(0,"Header","header",0,16,"Decoded",$"{t.Width}x{t.Height}; format 0x{t.Format:X2}; {t.Faces} faces; {t.Mips} mips");if(t.Faces==6)tree.Add(0,"Cubemap metadata","opaque",16,108,"Opaque","27 float-sized words; meaning not verified");tree.Add(0,"Offset table","table",t.TableOffset,t.Offsets.Length*4);
   for(int face=0;face<t.Faces;face++){int f=tree.Add(0,"Face "+face,"face",t.Offsets[face*t.Mips],t.Offsets[(face+1)*t.Mips-1]+t.Sizes[(face+1)*t.Mips-1]-t.Offsets[face*t.Mips],"Partial","Source face order");for(int mip=0;mip<t.Mips;mip++){int i=face*t.Mips+mip;tree.Add(f,"Mip "+mip,"pixel payload",t.Offsets[i],t.Sizes[i],"Decoded",fmt.ToString());}}
   SourceDataAsset.Attach(ctx,tree,"TEX");
   if(t.Faces==1){var texture=new Texture2D(t.Width,t.Height,fmt,t.Mips,linear){name=name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};texture.LoadRawTextureData(t.Payload);texture.Apply(false,!readable);ctx.AddObjectToAsset("texture",texture);ctx.SetMainObject(texture);}
   else {var cube=new Cubemap(t.Width,fmt,t.Mips){name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};for(int face=0;face<6;face++)for(int mip=0;mip<t.Mips;mip++)cube.SetPixelData(t.Payload,mip,(CubemapFace)face,t.Offsets[face*t.Mips+mip]-t.PayloadOffset);cube.Apply(false,!readable);ctx.AddObjectToAsset("texture",cube);ctx.SetMainObject(cube);ctx.LogImportWarning("Cubemap preview: face orientation and colour space need Unity visual validation; source face/mip bytes preserved.");}
   if(t.Format==0x2b||t.Format==0x28)ctx.LogImportWarning("TEX format mapping from related MT Framework format table; PC channel/colour interpretation requires visual confirmation.");
  }
 }
}
