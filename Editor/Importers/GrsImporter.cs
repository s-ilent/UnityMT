using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"grs",-100)] public sealed class GrsImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var d=new Grass(File.ReadAllBytes(ctx.assetPath));var report=new TextAsset($"GRS: {d.VertexCount/4} quads, {d.Cells.Length} cells; {d.Tail.Length} bytes of unresolved template/material data. Point mesh is diagnostic only (origin + byte/255 * extent). Not a grass renderer."){name="Grass metadata"};
   var points=new Vector3[d.VertexCount/4];var indices=new int[points.Length];foreach(var c in d.Cells)for(int j=0;j<c.Count;j+=4){int i=c.First+j,k=i/4,o=i*8;points[k]=new Vector3(c.Origin[0]+c.Extent[0]*d.PackedVertices[o]/255f,c.Origin[1]+c.Extent[1]*d.PackedVertices[o+1]/255f,c.Origin[2]+c.Extent[2]*d.PackedVertices[o+2]/255f)*0.01f;indices[k]=k;}var mesh=new Mesh{name="Diagnostic grass points",indexFormat=points.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.vertices=points;mesh.SetIndices(indices,MeshTopology.Points,0);ctx.AddObjectToAsset("points",mesh);ctx.AddObjectToAsset("metadata",report);ctx.SetMainObject(report);
  }
 }
}
