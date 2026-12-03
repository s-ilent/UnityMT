using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace UnityMT {
 internal static class OutdoorBundleTools {
  [MenuItem("Tools/UnityMT/Extract outdoor probe bundle...")] static void Extract(){string path=EditorUtility.OpenFilePanel("Select outdoor probe ZIP","","zip");if(string.IsNullOrEmpty(path))return;try{var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);using(var zip=ZipFile.OpenRead(path))foreach(var m in zip.Entries){if(!m.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))continue;if(m.Length>256L*1024*1024)throw new InvalidDataException("ARC too large: "+m.Name);byte[] blob;using(var ms=new MemoryStream()){using(var s=m.Open())s.CopyTo(ms);blob=ms.ToArray();}var arc=new Arc(blob);foreach(var e in arc.Entries){var b=arc.Read(e);string ext=Arc.Extension(b,e.Type);bool effect=e.Path.StartsWith("effect/",StringComparison.OrdinalIgnoreCase);if(effect||!(ext==".mtmod"||ext==".mrl"||ext==".tex"||ext==".sbc"||ext==".sdl"||ext==".plt"||ext==".grs"||ext==".lot"||ext==".sja"))continue;string key=e.Path+ext;if(resources.TryGetValue(key,out var old)){if(!ArchiveTools.Equal(old,b))throw new InvalidDataException("Conflicting resource "+key);}else resources.Add(key,b);}}ArchiveTools.WriteResources(resources,"Assets/DDON/nativePC/rom");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);}catch(Exception ex){Debug.LogException(ex);}}
 }
}
