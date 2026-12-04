using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(3,"grs",-100)] public sealed class GrsImporter:ScriptedImporter {
  [Min(0.01f)] public float width=0.7f,height=0.6f;
  [Range(0,1)] public float cutoff=0.5f;
  public bool flipV=false;
  const int TileSize=32, MaxQuads=16000;
  struct Anchor {internal Vector3 Position;internal int Offset;}
  public override void OnImportAsset(AssetImportContext ctx){
   var bytes=File.ReadAllBytes(ctx.assetPath);var graph=VegetationSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);Grass d;try{d=new Grass(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.SetMainObject(source);ctx.LogImportWarning("Vegetation source only: "+e.Message);return;}var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
   // Exact observed resource path strings; don't infer a material by basename.
   var paths=Regex.Matches(Encoding.ASCII.GetString(d.Tail),@"scr\\[A-Za-z0-9_\\]+_BM(?=\x00)").Cast<Match>().Select(m=>m.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var report=new TextAsset($"GRS: {d.VertexCount/4} quads, {d.Cells.Length} cells; {d.Tail.Length} bytes of unresolved template data. Preview dimensions and yaw approximate. Textures: {string.Join(", ",paths)}"){name="Grass metadata"};
   var points=new Vector3[d.VertexCount/4];var indices=new int[points.Length];var buckets=new SortedDictionary<(int,int),List<Anchor>>();
   foreach(var c in d.Cells)for(int j=0;j<c.Count;j+=4){int i=c.First+j,k=i/4,o=i*8;var pos=new Vector3(c.Origin[0]+c.Extent[0]*d.PackedVertices[o]/255f,c.Origin[1]+c.Extent[1]*d.PackedVertices[o+1]/255f,c.Origin[2]+c.Extent[2]*d.PackedVertices[o+2]/255f)*0.01f;points[k]=pos;indices[k]=k;var key=(Mathf.FloorToInt(pos.x/TileSize),Mathf.FloorToInt(pos.z/TileSize));if(!buckets.TryGetValue(key,out var list))buckets.Add(key,list=new List<Anchor>());list.Add(new Anchor{Position=pos,Offset=o});}
   var pointMesh=new Mesh{name="Diagnostic grass points",indexFormat=points.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};pointMesh.vertices=points;pointMesh.SetIndices(indices,MeshTopology.Points,0);ctx.AddObjectToAsset("points",pointMesh);ctx.AddObjectToAsset("metadata",report);
   if(paths.Length!=1){ctx.LogImportWarning("Grass preview skipped: expected one unique colour texture, found "+paths.Length);ctx.AddObjectToAsset("grass",root);ctx.SetMainObject(root);return;}
   var texture=ImportPaths.Resolve<Texture2D>(ctx,ImportPaths.Resource(ctx.assetPath,paths[0],".tex"));var shader=Shader.Find("UnityMT/Grass Preview");if(!shader||!texture){ctx.LogImportWarning("Grass preview skipped: shader or texture unavailable");ctx.AddObjectToAsset("grass",root);ctx.SetMainObject(root);return;}
   var shaderPath=AssetDatabase.GetAssetPath(shader);if(!string.IsNullOrEmpty(shaderPath))ctx.DependsOnArtifact(shaderPath);
   var material=new Material(shader){name="grass_material"};material.SetTexture("_MainTex",texture);material.SetFloat("_Cutoff",cutoff);ctx.AddObjectToAsset("grass_material",material);
   var chosen=material;if(GetExternalObjectMap().TryGetValue(new AssetImporter.SourceAssetIdentifier(typeof(Material),"grass_material"),out var mapped)&&mapped is Material replacement&&replacement){chosen=replacement;var path=AssetDatabase.GetAssetPath(chosen);if(!string.IsNullOrEmpty(path))ctx.DependsOnArtifact(path);}
   foreach(var pair in buckets)for(int first=0;first<pair.Value.Count;first+=MaxQuads){
    int count=Math.Min(MaxQuads,pair.Value.Count-first);var name=$"Tile_{pair.Key.Item1}_{pair.Key.Item2}_{first/MaxQuads}";
    var origin=new Vector3(pair.Key.Item1*TileSize,0,pair.Key.Item2*TileSize);var v=new Vector3[count*4];var uv=new Vector2[v.Length];var centers=new List<Vector3>(v.Length);var raw0=new List<Vector4>(v.Length);var raw1=new List<Vector4>(v.Length);var tri=new int[count*6];
    float w=Mathf.Max(.01f,width),h=Mathf.Max(.01f,height);
    for(int i=0;i<count;i++){var a=pair.Value[first+i];var center=a.Position-origin;for(int j=0;j<4;j++){int k=i*4+j,o=a.Offset+j*8;bool right=(j&1)!=0,top=j>=2;v[k]=center+new Vector3(right?w*.5f:-w*.5f,top?h:0,0);uv[k]=new Vector2(right?1:0,top?(flipV?1:0):(flipV?0:1));centers.Add(center);raw0.Add(new Vector4(d.PackedVertices[o],d.PackedVertices[o+1],d.PackedVertices[o+2],d.PackedVertices[o+3]));raw1.Add(new Vector4(d.PackedVertices[o+4],d.PackedVertices[o+5],d.PackedVertices[o+6],d.PackedVertices[o+7]));}int t=i*6,b=i*4;tri[t]=b;tri[t+1]=b+2;tri[t+2]=b+1;tri[t+3]=b+1;tri[t+4]=b+2;tri[t+5]=b+3;}
    var mesh=new Mesh{name=name};mesh.vertices=v;mesh.uv=uv;mesh.SetUVs(1,centers);mesh.SetUVs(2,raw0);mesh.SetUVs(3,raw1);mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(new Vector3(w,0,w));mesh.bounds=bounds;
    ctx.AddObjectToAsset(name,mesh);var go=new GameObject(name);go.transform.SetParent(root.transform,false);go.transform.localPosition=origin;go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=chosen;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
   }
   ctx.AddObjectToAsset("grass",root);ctx.SetMainObject(root);ctx.LogImportWarning("Grass billboard preview: exact source anchors and bytes, approximate dimensions, billboard facing, UV convention and shading. No original wind/lighting yet.");
  }
 }
}
