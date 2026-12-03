using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
namespace UnityMT {
 internal static class ImportPaths {
  internal static string Root(string path){int i=path.LastIndexOf("/rom/",StringComparison.OrdinalIgnoreCase);if(i<0)throw new InvalidDataException("Extract resources under a /rom/ directory, preserving their resource paths");return path.Substring(0,i+5);}
  internal static string Resource(string importerPath,string resource,string extension){return Root(importerPath)+SafeRelative(resource)+extension;}
  internal static string SafeRelative(string s){s=s.Replace('\\','/');foreach(string p in s.Split('/'))if(string.IsNullOrEmpty(p)||p=="."||p==".."||p.IndexOfAny(new[]{':','*','?','<','>','|','"','\0'})>=0||p.EndsWith(".")||p.EndsWith(" ")||p.EndsWith(".meta",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe resource path: "+s);return s;}
  internal static T Resolve<T>(AssetImportContext ctx,string path) where T:UnityEngine.Object {
   ctx.DependsOnSourceAsset(path);if(!File.Exists(path)){ctx.LogImportWarning("Missing dependency: "+path);return null;}
   ctx.DependsOnArtifact(path);var result=AssetDatabase.LoadAssetAtPath<T>(path);if(!result)ctx.LogImportWarning("Dependency not imported: "+path);return result;
  }
 }
}
