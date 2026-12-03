using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using UnityMT;
static class ResearchChecks {
 static void Eq(bool value,string context){if(!value)throw new InvalidDataException(context);}
 static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
 static string S(JsonElement row,string key)=>row.GetProperty(key).GetString();
 static int I(JsonElement row,string key)=>row.GetProperty(key).GetInt32();
 internal static int Run(string zipPath,string expectedPath){using var zip=ZipFile.OpenRead(zipPath);using var expected=JsonDocument.Parse(File.ReadAllText(expectedPath));int count=0;
  foreach(var row in expected.RootElement.EnumerateArray()){string path=S(row,"path");var entry=zip.GetEntry(path);Eq(entry!=null,path);using var stream=entry.Open();using var ms=new MemoryStream();stream.CopyTo(ms);var bytes=ms.ToArray();Eq(Hash(bytes)==S(row,"sha256"),path+" source hash");switch(S(row,"kind")){
   case "MOD":var model=new Model(bytes);Eq(model.Positions.Length/3==I(row,"vertices")&&model.Indices.Length/3==I(row,"triangles"),path+" geometry");var groups=row.GetProperty("groups");Eq(model.Groups.Length==groups.GetArrayLength(),path+" group count");for(int i=0;i<model.Groups.Length;i++){var g=model.Groups[i];var e=groups[i];Eq(g.LayoutHash.ToString("x8")==S(e,"hash")&&g.Stride==I(e,"stride")&&g.Declaration==I(e,"declaration")&&g.UVOffset==I(e,"uv_offset")&&g.Count==I(e,"vertices"),path+" group layout");}var uv=new byte[model.UV.Length*4];Buffer.BlockCopy(model.UV,0,uv,0,uv.Length);Eq(Hash(uv)==S(row,"uv_sha256"),path+" UV hash");break;
   case "STI":var stage=new StageInfo(bytes);Eq(stage.Model==S(row,"model")&&stage.Filter==S(row,"filter")&&stage.Navigation==S(row,"navigation")&&stage.Occluder==S(row,"occluder")&&stage.Light==S(row,"light")&&stage.Collisions.SequenceEqual(row.GetProperty("collisions").EnumerateArray().Select(x=>x.GetString())),path+" stage references");break;
   case "TEX":var tex=new TextureData(bytes);Eq(tex.Width==I(row,"width")&&tex.Height==I(row,"height")&&tex.Faces==I(row,"faces")&&tex.Mips==I(row,"mips")&&tex.Format==I(row,"format"),path+" texture header");Eq(tex.Offsets.SequenceEqual(row.GetProperty("offsets").EnumerateArray().Select(x=>x.GetInt32()))&&tex.Sizes.SequenceEqual(row.GetProperty("sizes").EnumerateArray().Select(x=>x.GetInt32()))&&Hash(tex.Payload)==S(row,"payload_sha256"),path+" texture payload");break;
   default:throw new InvalidDataException("Unknown fixture kind");}Console.WriteLine("PASS "+path);count++;
  }Eq(count==18,"Research fixture count");return 0;
 }
}
