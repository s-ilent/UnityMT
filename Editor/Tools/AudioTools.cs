using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
namespace UnityMT {
 internal static class AudioTools {
  [MenuItem("Tools/UnityMT/Extract audio clips from ARC...")] static void Extract(){string path=EditorUtility.OpenFilePanel("Select sound ARC",Directory.GetCurrentDirectory(),"arc");if(string.IsNullOrEmpty(path))return;try{var arc=new Arc(File.ReadAllBytes(path));var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);foreach(var e in arc.Entries){var b=arc.Read(e);if(Arc.Extension(b,e.Type)!=".mtwav")continue;resources.Add(e.Path+".mtwav",b);}ArchiveTools.WriteResources(resources,"Assets/DDON/nativePC/rom");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);Debug.Log($"UnityMT: extracted {resources.Count} WAVE resources; clips and sampler metadata only.");}catch(Exception ex){Debug.LogException(ex);}}
 }
}
