using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 public sealed class SourceDataAsset:ScriptableObject {
  public string sourceFormat,sourceSha256;
  public int sourceLength;
  public SourceNode[] nodes;
  internal static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  internal static SourceDataAsset Attach(AssetImportContext ctx,SourceTree tree,string format,bool main=false){var asset=CreateInstance<SourceDataAsset>();asset.name="Source data";asset.sourceFormat=format;asset.sourceLength=tree.Bytes.Length;asset.sourceSha256=Hash(tree.Bytes);asset.nodes=tree.Nodes.ToArray();ctx.AddObjectToAsset("source-data",asset);if(main)ctx.SetMainObject(asset);return asset;}
  internal static void Unsupported(AssetImportContext ctx,byte[] bytes,string format,Exception e){var tree=new SourceTree(bytes,"Source data");tree.Add(0,"Unresolved resource","opaque",0,bytes.Length,"Opaque",e.Message);Attach(ctx,tree,format,true);ctx.LogImportWarning(format+" metadata only: "+e.Message);}
 }
}
