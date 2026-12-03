using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"sbc",-100)]
 public sealed class SbcImporter : ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var d=new Collision(File.ReadAllBytes(ctx.assetPath));var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var v=new Vector3[d.Positions.Length/3];for(int i=0;i<v.Length;i++)v[i]=new Vector3(d.Positions[i*3],d.Positions[i*3+1],d.Positions[i*3+2])*0.01f;
   var mesh=new Mesh{name=root.name,indexFormat=v.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.vertices=v;mesh.SetTriangles(d.Indices,0,true);ctx.AddObjectToAsset("collision_mesh",mesh);root.AddComponent<MeshCollider>().sharedMesh=mesh;
   var report=new System.Text.StringBuilder("triangle,material,attribute\n");for(int i=0;i<d.Materials.Length;i++)report.Append(i).Append(',').Append(d.Materials[i]).Append(',').Append(d.Attributes[i].ToString("x8")).Append('\n');var meta=new TextAsset(report.ToString()){name="Collision face attributes"};ctx.AddObjectToAsset("face_attributes",meta);ctx.AddObjectToAsset("collision",root);ctx.SetMainObject(root);ctx.LogImportWarning("Original SBC topology, source axes and winding preserved. Gameplay collision masks and Unity sidedness are not verified.");
  }
 }
}
