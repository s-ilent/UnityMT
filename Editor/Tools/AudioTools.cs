using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
namespace UnityMT {
 internal static class AudioTools {
  [MenuItem("Tools/UnityMT/Extract audio clips and banks from ARC...")] static void Extract(){string path=EditorUtility.OpenFilePanel("Select sound ARC",Directory.GetCurrentDirectory(),"arc");if(string.IsNullOrEmpty(path))return;try{var arc=new Arc(File.ReadAllBytes(path));var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);foreach(var e in arc.Entries){var b=arc.Read(e);string ext=Arc.Extension(b,e.Type);if(ext!=".mtwav"&&ext!=".mtsbk"&&ext!=".mtsrq"&&ext!=".mtstq"&&ext!=".mtrvr"&&ext!=".mtsar"&&!(e.Path.StartsWith("sound/",StringComparison.OrdinalIgnoreCase)&&(ext==".zon"||ext==".xfs")))continue;resources.Add(e.Path+ext,b);}ArchiveTools.WriteResources(resources,"Assets/DDON/nativePC/rom");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);Debug.Log($"UnityMT: extracted {resources.Count} audio resources; clips, banks, requests and spatial metadata only. No emitters created.");}catch(Exception ex){Debug.LogException(ex);}}
 }
}
