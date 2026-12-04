using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace UnityMT {
 // Read-only diagnostic: call on an assembled stage or model prefab with the explicit MOD asset path.
 // Checks geometry in mesh-local coordinates; world transforms and rendering states are reported separately.
 public static class ModelProjectionAudit {
  public static string Audit(GameObject root,string sourcePath){
   if(!root)throw new ArgumentNullException(nameof(root));
   var settings=AssetImporter.GetAtPath(sourcePath) as ModImporter;
   if(settings==null)throw new InvalidDataException("Expected an imported static MOD asset: "+sourcePath);
   var d=new Model(File.ReadAllBytes(sourcePath));
   var byGroup=new Dictionary<string,List<MeshFilter>>(StringComparer.Ordinal);
   foreach(var f in root.GetComponentsInChildren<MeshFilter>(true)){
    var mesh=f.sharedMesh;if(!mesh||!string.Equals(AssetDatabase.GetAssetPath(mesh),sourcePath,StringComparison.OrdinalIgnoreCase))continue;
    if(!byGroup.TryGetValue(mesh.name,out var list))byGroup[mesh.name]=list=new List<MeshFilter>();list.Add(f);
   }
   var report=new StringBuilder();report.AppendLine($"MOD projection audit: {sourcePath}; root={root.name}; scale={settings.scale}; mirrorZ={settings.mirrorZ}; reverseWinding={settings.reverseWinding}");
   int missing=0,instances=0,geometryMismatch=0,visibleCandidates=0;
   for(int i=0;i<d.Groups.Length;i++){
    var g=d.Groups[i];string id="mesh_"+i.ToString("D4");
    if(!byGroup.TryGetValue(id,out var found)){missing++;report.AppendLine($"{id}: MISSING source mesh reference; material={d.Names[g.Material]}; vertices={g.Count}; triangles={g.IndexCount/3}");continue;}
    foreach(var f in found){instances++;var mesh=f.sharedMesh;var r=f.GetComponent<MeshRenderer>();bool geometry=false;float maxError=0;
     if(mesh.isReadable&&mesh.vertexCount==g.Count&&mesh.subMeshCount==1&&mesh.GetTopology(0)==MeshTopology.Triangles){
      var vertices=mesh.vertices;var indices=mesh.GetIndices(0);geometry=indices.Length==g.IndexCount;
      for(int j=0;j<vertices.Length;j++){int k=(g.First+j)*3;var p=new Vector3(d.Positions[k],d.Positions[k+1],d.Positions[k+2]*(settings.mirrorZ?-1:1))*settings.scale;maxError=Mathf.Max(maxError,(vertices[j]-p).magnitude);}
      geometry&=maxError<=1e-5f;
      if(geometry)for(int j=0;j<indices.Length;j++){int source=j;if(settings.mirrorZ^settings.reverseWinding){int rem=j%3;if(rem==1)source=j+1;else if(rem==2)source=j-1;}if(indices[j]!=d.Indices[g.Start+source]-g.First){geometry=false;break;}}
     }
     if(!geometry)geometryMismatch++;
     bool candidate=r&&r.enabled&&!r.forceRenderingOff&&f.gameObject.activeInHierarchy;if(candidate)visibleCandidates++;
     string material=r?string.Join(", ",r.sharedMaterials.Select(m=>m?m.name+" ["+m.shader.name+", queue "+m.renderQueue+"]":"null")):"no renderer";
     report.AppendLine($"{id}: {f.name}; sourceMaterial={d.Names[g.Material]}; geometry={(geometry?"match":"unverified/mismatch")}; maxPositionError={maxError:R}; vertices={mesh.vertexCount}; active={f.gameObject.activeInHierarchy}; enabled={(r&&r.enabled)}; forceOff={(r&&r.forceRenderingOff)}; layer={f.gameObject.layer}; material={material}; worldBounds={(r?r.bounds.ToString():"n/a")}; worldMatrix={f.transform.localToWorldMatrix.ToString()}");
    }
   }
   report.AppendLine($"Groups={d.Groups.Length}; missing={missing}; instances={instances}; geometryMismatchOrUnreadable={geometryMismatch}; enabledActiveCandidates={visibleCandidates}. Candidate does not imply camera visibility.");return report.ToString();
  }
 }
}
