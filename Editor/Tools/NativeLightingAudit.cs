using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // Read-only preflight. A populated UV1 is not proof of a lightmap unwrap.
  // In particular ModImporter stores original secondary texture coordinates here.
  public static void RunNativeLightingAuditBatch(){
   var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--stage-asset");
   Require(index>=0&&index+1<args.Length,"Missing --stage-asset");
   AuditNativeLighting(args[index+1]);
  }
  public static void AuditNativeLighting(string assetPath){
   Require(!string.IsNullOrEmpty(assetPath)&&assetPath.StartsWith("Assets/",StringComparison.Ordinal)&&!assetPath.Contains("\\")&&!assetPath.Split('/').Any(x=>x==""||x=="."||x==".."),"Expected imported prefab asset path");
   var root=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
   Require(root,"Expected imported prefab-like stage asset (scene files are not opened)");
   var renderers=root.GetComponentsInChildren<MeshRenderer>(true);
   var meshes=new Dictionary<Mesh,int>();
   int missing=0,contributeGI=0,metaSlots=0,materialSlots=0,volumeSlots=0,volumeCapableSlots=0,bakedEmissionSlots=0,lightmapAssigned=0;
   foreach(var renderer in renderers){
    var filter=renderer.GetComponent<MeshFilter>();var mesh=filter?filter.sharedMesh:null;
    if(!mesh)missing++;else{meshes.TryGetValue(mesh,out int n);meshes[mesh]=n+1;}
    if((GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)&StaticEditorFlags.ContributeGI)!=0)contributeGI++;
    if(renderer.lightmapIndex>=0&&renderer.lightmapIndex<65534)lightmapAssigned++;
    foreach(var material in renderer.sharedMaterials){
     materialSlots++;if(!material||!material.shader)continue;
     if(material.FindPass("Meta")>=0)metaSlots++;
     if(material.HasProperty("_VRC_LightVolumes")&&material.shader.keywordSpace.FindKeyword("_VRC_LIGHTVOLUMES").isValid){
      volumeCapableSlots++;if(material.GetFloat("_VRC_LightVolumes")==1&&material.IsKeywordEnabled("_VRC_LIGHTVOLUMES"))volumeSlots++;
     }
     if((material.globalIlluminationFlags&MaterialGlobalIlluminationFlags.BakedEmissive)!=0)bakedEmissionSlots++;
    }
   }
   var channelCounts=new int[8];int noUV1=0,sourceUV1=0,otherUV1=0,non2D=0,unreadable=0,invalid=0,outside=0,degenerate=0,uncheckedTopology=0;
   int noUV1Slots=0,sourceUV1Slots=0;
   var layouts=new SortedDictionary<string,int>(StringComparer.Ordinal);
   var importResults=new Dictionary<string,Dictionary<Mesh,BakeMeshProjection>>(StringComparer.Ordinal);
   int generatedUV1=0,probeOnly=0,reboundSecondary=0;
   foreach(var pair in meshes){
    var mesh=pair.Key;
    var dimensions=new int[8];var formats=new bool[8];
    for(int i=0;i<8;i++){
     var attribute=(VertexAttribute)((int)VertexAttribute.TexCoord0+i);
     if(mesh.HasVertexAttribute(attribute)){channelCounts[i]++;dimensions[i]=mesh.GetVertexAttributeDimension(attribute);formats[i]=mesh.GetVertexAttributeFormat(attribute)==VertexAttributeFormat.Float32;}
    }
    string path=AssetDatabase.GetAssetPath(mesh);
    bool mod=AssetImporter.GetAtPath(path) is ModImporter;
    BakeMeshProjection result=null;
    if(mod){
     if(!importResults.TryGetValue(path,out var entries)){
      entries=AssetDatabase.LoadAllAssetsAtPath(path).OfType<BakeMeshProjection>().Where(x=>x.mesh).GroupBy(x=>x.mesh).Where(x=>x.Count()==1).ToDictionary(x=>x.Key,x=>x.Single());
      importResults.Add(path,entries);
     }
     entries.TryGetValue(mesh,out result);
     var plan=result?.layout??BakeUVLayout.Plan(dimensions,formats);
     string label=(result==null?"Candidate ":result.generated?"Generated ":"Probe-only ")+plan.mode+(plan.sourceUV1Channel>=0?" UV"+plan.sourceUV1Channel+"."+plan.sourceUV1Pair:"");
     layouts.TryGetValue(label,out int count);layouts[label]=count+1;
     if(result!=null&&!result.generated)probeOnly++;
     if(result!=null&&result.generated&&result.secondaryBinding>0)reboundSecondary++;
    }
    if(!mesh.HasVertexAttribute(VertexAttribute.TexCoord1)){noUV1++;noUV1Slots+=pair.Value;continue;}
    if(result!=null&&result.generated)generatedUV1++;
    else if(mod){sourceUV1++;sourceUV1Slots+=pair.Value;}else otherUV1++;
    if(mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord1)!=2){non2D++;continue;}
    if(!mesh.isReadable||mesh.vertexCount>2_000_000){unreadable++;continue;}
    var uv=new List<Vector2>();mesh.GetUVs(1,uv);
    if(uv.Count!=mesh.vertexCount||uv.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsInfinity(v.x)||float.IsInfinity(v.y))){invalid++;continue;}
    if(uv.Any(v=>v.x<0||v.x>1||v.y<0||v.y>1))outside++;
    // Degenerate triangle audit only; this is NOT an overlap, chart padding,
    // seam or texel density test. Bound index work independently of UV count.
    long indexCount=0;bool supported=true;
    for(int i=0;i<mesh.subMeshCount;i++){
     indexCount+=mesh.GetIndexCount(i);
     if(indexCount>6_000_000||mesh.GetTopology(i)!=MeshTopology.Triangles){supported=false;break;}
    }
    if(!supported){uncheckedTopology++;continue;}
    bool flat=false,bad=false;
    for(int i=0;i<mesh.subMeshCount&&!bad;i++){
     int[] indices=mesh.GetIndices(i,true);if(indices.Length%3!=0){bad=true;break;}
     for(int j=0;j<indices.Length;j+=3){
      int x=indices[j],y=indices[j+1],z=indices[j+2];
      if(x<0||y<0||z<0||x>=uv.Count||y>=uv.Count||z>=uv.Count){bad=true;break;}
      var ab=uv[y]-uv[x];var ac=uv[z]-uv[x];
      if(Math.Abs((double)ab.x*ac.y-(double)ab.y*ac.x)<=1e-12)flat=true;
     }
    }
    if(bad)invalid++;else if(flat)degenerate++;
   }
   Debug.Log("UnityMT native lighting audit: "+renderers.Length+" mesh renderers; "+meshes.Count+" unique meshes; "+missing+" missing meshes; "+contributeGI+" ContributeGI; "+lightmapAssigned+" assigned lightmap indices (not proof of a valid bake).");
   Debug.Log("UnityMT native lighting UV audit: unique mesh channel occupancy UV0–7 ["+string.Join(", ",channelCounts)+"]; "+noUV1+" missing UV1 ("+noUV1Slots+" renderer instances); "+sourceUV1+" imported MOD UV1 ("+sourceUV1Slots+" instances, source secondary UV not certified as lightmap UV); "+otherUV1+" other UV1; "+non2D+" non-float2; "+unreadable+" unreadable/over-budget; "+invalid+" invalid; "+outside+" outside unit square; "+degenerate+" with degenerate UV triangles; "+uncheckedTopology+" topology/size not checked.");
   Debug.Log("UnityMT MOD UV import results and allocation candidates: "+generatedUV1+" generated UV1; "+probeOnly+" probe-only meshes; "+reboundSecondary+" rebound logical-secondary meshes; "+string.Join("; ",layouts.Select(x=>x.Key+": "+x.Value)));
   Debug.Log("UnityMT native lighting material audit: "+metaSlots+"/"+materialSlots+" slots expose Meta pass; "+volumeCapableSlots+" expose Light Volumes; "+volumeSlots+" opted in; "+bakedEmissionSlots+" BakedEmissive. No bake, UV changes, scene changes, overlap validation or rendered parity claimed.");
  }
 }
}
