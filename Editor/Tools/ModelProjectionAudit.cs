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
   var bytes=File.ReadAllBytes(sourcePath);
   var hash=SourceDataAsset.Hash(bytes);
   var sourceAsset=AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<SourceDataAsset>().FirstOrDefault(a=>a.sourceFormat=="MOD"&&a.sourceSha256==hash);
   var graph=sourceAsset?sourceAsset.modelGraph:null;
   var d=ModImporter.ReadStaticModel(bytes,graph,settings.experimentalNamedPrimaryUV);
   var byGroup=new Dictionary<string,List<MeshFilter>>(StringComparer.Ordinal);
   foreach(var f in root.GetComponentsInChildren<MeshFilter>(true)){
    var mesh=f.sharedMesh;if(!mesh||!string.Equals(AssetDatabase.GetAssetPath(mesh),sourcePath,StringComparison.OrdinalIgnoreCase))continue;
    if(!byGroup.TryGetValue(mesh.name,out var list))byGroup[mesh.name]=list=new List<MeshFilter>();list.Add(f);
   }
   var report=new StringBuilder();report.AppendLine($"MOD projection audit: {sourcePath}; root={root.name}; scale={settings.scale}; mirrorZ={settings.mirrorZ}; reverseWinding={settings.reverseWinding}");
   int missing=0,instances=0,geometryMismatch=0,visibleCandidates=0,uvMismatch=0,uvUnverified=0,namedGroups=0,namedDisagreement=0,legacyUnavailable=0,extraMismatch=0,extraUnverified=0;
   report.AppendLine("Named extra channel preview="+settings.experimentalNamedExtraChannels+"; Named UV preview="+settings.experimentalNamedPrimaryUV+"; comparison against bound CPU-reader views is not GPU or visual parity.");
   for(int i=0;i<d.Groups.Length;i++){
    var g=d.Groups[i];var sg=ModImporter.MatchingSourceGroup(graph,i,g);
    bool named=ModImporter.TryNamedPrimaryUV(bytes,sg,settings.flipV,out var namedUv,out var namedStatus,out _)&&namedUv.Length==g.Count;
    var selectedUv=new Vector2[g.Count];var legacyUv=g.SelectedUVOffset==g.UVOffset||sg?.uv0?.Length==g.Count*2?new Vector2[g.Count]:null;var secondary=g.SecondaryUVOffset>=0?new Vector2[g.Count]:null;
    for(int j=0;j<g.Count;j++){int k=(g.First+j)*2;selectedUv[j]=new Vector2(d.UV[k],settings.flipV?1-d.UV[k+1]:d.UV[k+1]);if(legacyUv!=null){if(g.SelectedUVOffset==g.UVOffset)legacyUv[j]=selectedUv[j];else legacyUv[j]=new Vector2(sg.uv0[j*2],settings.flipV?1-sg.uv0[j*2+1]:sg.uv0[j*2+1]);}if(secondary!=null)secondary[j]=new Vector2(d.SecondaryUV[k],settings.flipV?1-d.SecondaryUV[k+1]:d.SecondaryUV[k+1]);}
    if(named){namedGroups++;if(legacyUv==null)legacyUnavailable++;else if(!CompareUV(namedUv,legacyUv,out _))namedDisagreement++;}
    var expectedUV=selectedUv;
    report.AppendLine($"group {i}: layout=0x{g.LayoutHash:X8}; stride={g.Stride}; legacyUV0=+{g.UVOffset}; selectedUV0=+{g.SelectedUVOffset}; namedUV0={namedStatus}; views={sg?.pcAttributeViews?.Length??0}; layoutStatus={sg?.pcInputLayoutStatus??"unavailable"}");
    if(sg?.pcAttributeViews!=null)foreach(var view in sg.pcAttributeViews)report.AppendLine($"  source attribute {view.name}: +{view.offset}, {view.encoding}, count={view.componentCount}, member={view.originalMemberName}");
    // Compare the CPU reader interpretations in source coordinates before any mesh transforms.
    foreach(string semantic in new[]{"Position","Normal","Tangent"}){
     int components=semantic=="Tangent"?4:3;
     bool ok=ModImporter.TryNamedChannel(bytes,sg,semantic,components,a=>semantic=="Position"?a.storageFormatCode==1:true,out var candidates,out var candidateStatus);
     if(!ok){report.AppendLine("  CPU candidate "+semantic+": "+candidateStatus);continue;}
     float maxDelta=0,minLength=float.PositiveInfinity,maxLength=0;int finiteLength=0;
     for(int j=0;j<candidates.Length;j++){var c=candidates[j];var xyz=new Vector3(c.x,c.y,c.z);int k=(g.First+j)*3;var legacy=semantic=="Position"?new Vector3(d.Positions[k],d.Positions[k+1],d.Positions[k+2]):new Vector3(d.Normals[k],d.Normals[k+1],d.Normals[k+2]);float length=xyz.magnitude;if(Finite(length)){finiteLength++;minLength=Mathf.Min(minLength,length);maxLength=Mathf.Max(maxLength,length);}if(semantic!="Tangent"){float delta=(xyz-legacy).magnitude;maxDelta=Finite(delta)?Mathf.Max(maxDelta,delta):float.PositiveInfinity;}}
     report.AppendLine($"  CPU candidate {candidateStatus}; values={candidates.Length}, finiteVectorLengths={finiteLength}, minLength={minLength:R}, maxLength={maxLength:R}, rawXYZDeltaToLegacy={(semantic=="Tangent"?"not compared":maxDelta.ToString("R"))}; not GPU parity");
    }
    var extras=new Dictionary<string,Vector4[]>();foreach(string semantic in new[]{"UV_Extend","Color","Occlusion"}){bool ok=ModImporter.TryExtraChannel(bytes,sg,semantic,out var data,out var extraStatus);if(ok)extras.Add(semantic,data);report.AppendLine("  Extra candidate: "+extraStatus+"; available="+ok);}
    string id="mesh_"+i.ToString("D4");
    if(!byGroup.TryGetValue(id,out var found)){missing++;report.AppendLine($"{id}: MISSING source mesh reference; material={d.Names[g.Material]}; vertices={g.Count}; triangles={g.IndexCount/3}");continue;}
    foreach(var f in found){instances++;var mesh=f.sharedMesh;var r=f.GetComponent<MeshRenderer>();bool geometry=false;float maxError=0;
     if(mesh.isReadable&&mesh.vertexCount==g.Count&&mesh.subMeshCount==1&&mesh.GetTopology(0)==MeshTopology.Triangles){
      var vertices=mesh.vertices;var indices=mesh.GetIndices(0);geometry=indices.Length==g.IndexCount;
      for(int j=0;j<vertices.Length;j++){int k=(g.First+j)*3;var p=new Vector3(d.Positions[k],d.Positions[k+1],d.Positions[k+2]*(settings.mirrorZ?-1:1))*settings.scale;float error=(vertices[j]-p).magnitude;if(!Finite(error)){geometry=false;maxError=float.PositiveInfinity;}else maxError=Mathf.Max(maxError,error);}
      geometry&=maxError<=1e-5f;
      if(geometry)for(int j=0;j<indices.Length;j++){int source=j;if(settings.mirrorZ^settings.reverseWinding){int rem=j%3;if(rem==1)source=j+1;else if(rem==2)source=j-1;}if(indices[j]!=d.Indices[g.Start+source]-g.First){geometry=false;break;}}
     }
     if(!geometry)geometryMismatch++;
     if(!mesh.isReadable||mesh.vertexCount!=g.Count){uvUnverified++;if(settings.experimentalNamedExtraChannels)extraUnverified++;report.AppendLine("  Vertex channel checks unavailable: unreadable mesh or vertex count mismatch");}
     else{
      var actual=mesh.uv;bool uvOk=CompareUV(actual,expectedUV,out float uvError);float legacyError=0;bool legacyOk=legacyUv!=null&&CompareUV(actual,legacyUv,out legacyError);float namedError=0;bool namedOk=named&&CompareUV(actual,namedUv,out namedError);
      bool secondaryOk=CompareUV(mesh.uv2,secondary??Array.Empty<Vector2>(),out float secondaryError);
      if(!uvOk||!secondaryOk)uvMismatch++;
      report.AppendLine($"  UV0 selected match={uvOk}, maxError={uvError:R}; legacy match={(legacyUv==null?"unavailable":legacyOk.ToString())}, maxError={(legacyUv==null?"n/a":legacyError.ToString("R"))}; named match={(named?namedOk.ToString():"unavailable")}, maxError={(named?namedError.ToString("R"):"n/a")}; UV1 match={secondaryOk}, maxError={secondaryError:R}");
      if(settings.experimentalNamedExtraChannels)foreach(string semantic in new[]{"UV_Extend","Color","Occlusion"}){
       extras.TryGetValue(semantic,out var data);bool ok;float error=0;
       if(semantic=="Color"){var colors=mesh.colors;ok=colors.Length==(data?.Length??0);if(ok&&data!=null)for(int j=0;j<colors.Length;j++){var c=colors[j];float e=(new Vector4(c.r,c.g,c.b,c.a)-data[j]).magnitude;if(!Finite(e)){error=float.PositiveInfinity;break;}error=Mathf.Max(error,e);}ok&=error<=1e-5f;}
       else{var actualExtra=new List<Vector2>();mesh.GetUVs(semantic=="UV_Extend"?5:6,actualExtra);var expected=new Vector2[data?.Length??0];for(int j=0;j<expected.Length;j++)expected[j]=new Vector2(data[j].x,semantic=="UV_Extend"?(settings.flipV?1-data[j].y:data[j].y):0);ok=CompareUV(actualExtra.ToArray(),expected,out error);}
       if(!ok)extraMismatch++;report.AppendLine($"  Extra {semantic}: {(data==null?"expected absent":"CPU candidate available")}; match={ok}, maxError={error:R}");
      }
      var normals=mesh.normals;var tangents=mesh.tangents;int normalNonfinite=0,tangentNonfinite=0,sourceNormalEligible=0,sourceNormalMismatch=0,sourceTangentEligible=0,sourceTangentMismatch=0;float normalError=0,tangentError=0;
      foreach(var n in normals)if(!Finite(n.x)||!Finite(n.y)||!Finite(n.z))normalNonfinite++;
      foreach(var t in tangents)if(!Finite(t.x)||!Finite(t.y)||!Finite(t.z)||!Finite(t.w))tangentNonfinite++;
      if(settings.useSourceNormals&&(g.Declaration==3||g.Declaration==0x43))for(int j=0;j<g.Count;j++){int k=(g.First+j)*3;var n=new Vector3(d.Normals[k],d.Normals[k+1],d.Normals[k+2]*(settings.mirrorZ?-1:1));if(n.sqrMagnitude<=0.8f||n.sqrMagnitude>=1.2f)continue;sourceNormalEligible++;if(normals.Length!=g.Count){sourceNormalMismatch++;continue;}float error=(normals[j]-n.normalized*(settings.reverseWinding?-1:1)).magnitude;if(!Finite(error)||error>1e-5f)sourceNormalMismatch++;if(Finite(error))normalError=Mathf.Max(normalError,error);}
      if(settings.useSourceTangents&&g.LayoutHash==0xd8297028&&g.Declaration==0x43&&normals.Length==g.Count)for(int j=0;j<g.Count;j++){int k=(g.First+j)*4;float X(int o)=>(d.Packed1[k+o]*255f-127f)/127f;var t=new Vector3(X(0),X(1),X(2)*(settings.mirrorZ?-1:1));float w=X(3);var n=normals[j];if(t.sqrMagnitude<0.8f||t.sqrMagnitude>1.2f||Mathf.Abs(w)<0.9f||!Finite(Vector3.Dot(n,t))||Mathf.Abs(Vector3.Dot(n,t))>0.15f)continue;sourceTangentEligible++;if(tangents.Length!=g.Count){sourceTangentMismatch++;continue;}t=(t-n*Vector3.Dot(n,t)).normalized;float sign=-Mathf.Sign(w)*(settings.mirrorZ?-1:1)*(settings.flipV?-1:1)*(settings.reverseWinding?-1:1);float error=(tangents[j]-new Vector4(t.x,t.y,t.z,sign)).magnitude;if(!Finite(error)||error>1e-5f)sourceTangentMismatch++;if(Finite(error))tangentError=Mathf.Max(tangentError,error);}
      report.AppendLine($"  normals={normals.Length}, nonfinite={normalNonfinite}, sourceEligible={sourceNormalEligible}, sourceMismatch={sourceNormalMismatch}, maxError={normalError:R}; tangents={tangents.Length}, nonfinite={tangentNonfinite}, sourceEligible={sourceTangentEligible}, sourceMismatch={sourceTangentMismatch}, maxError={tangentError:R}; recalculated/unmapped values not compared to original");
     }
     bool candidate=r&&r.enabled&&!r.forceRenderingOff&&f.gameObject.activeInHierarchy;if(candidate)visibleCandidates++;
     string material=r?string.Join(", ",r.sharedMaterials.Select(m=>m?m.name+" ["+m.shader.name+", queue "+m.renderQueue+"]":"null")):"no renderer";
     report.AppendLine($"{id}: {f.name}; sourceMaterial={d.Names[g.Material]}; geometry={(geometry?"match":"unverified/mismatch")}; maxPositionError={maxError:R}; vertices={mesh.vertexCount}; active={f.gameObject.activeInHierarchy}; enabled={(r&&r.enabled)}; forceOff={(r&&r.forceRenderingOff)}; layer={f.gameObject.layer}; material={material}; worldBounds={(r?r.bounds.ToString():"n/a")}; worldMatrix={f.transform.localToWorldMatrix.ToString()}");
    }
   }
   report.AppendLine($"Groups={d.Groups.Length}; missing={missing}; instances={instances}; geometryMismatchOrUnreadable={geometryMismatch}; UVMismatchInstances={uvMismatch}; UVUnverifiedInstances={uvUnverified}; namedUVGroups={namedGroups}; namedVsLegacyDisagreementGroups={namedDisagreement}; namedWithLegacyUnavailableGroups={legacyUnavailable}; extraChannelMismatches={extraMismatch}; extraUnverifiedInstances={extraUnverified}; enabledActiveCandidates={visibleCandidates}. Candidate does not imply camera visibility.");return report.ToString();
  }
  static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
  static bool CompareUV(Vector2[] a,Vector2[] b,out float maxError){maxError=0;if(a.Length!=b.Length){maxError=float.PositiveInfinity;return false;}for(int i=0;i<a.Length;i++){float e=(a[i]-b[i]).magnitude;if(!Finite(e)){maxError=float.PositiveInfinity;return false;}maxError=Mathf.Max(maxError,e);}return maxError<=1e-5f;}
 }
}
