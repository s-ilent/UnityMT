using System;
using System.IO;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 public sealed partial class ModImporter {
  bool TryRigidPreview(AssetImportContext ctx,byte[] bytes,string originalReason){
   RigidModel d;try{d=new RigidModel(bytes);if(!(scale>0)||float.IsInfinity(scale))throw new InvalidDataException("Invalid preview scale");}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.LogImportWarning("Rigid preview rejected: "+e.Message);return false;}
   var lib=ImportPaths.Resolve<MaterialLibrary>(ctx,Path.ChangeExtension(ctx.assetPath,".mrl"));var shader=Shader.Find("Standard");if(!shader){ctx.LogImportWarning("Rigid preview unavailable: missing Standard fallback shader");return false;}
   var tree=ModelSourceTree.Build(bytes,originalReason+"; opt-in rigid preview of textured groups only");SourceDataAsset.Attach(ctx,tree,"MOD");var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var bones=new Transform[d.Parents.Length];float z=mirrorZ?-1:1;
   for(int i=0;i<bones.Length;i++)bones[i]=new GameObject("bone_"+d.Ids[i].ToString("D3")).transform;
   for(int i=0;i<bones.Length;i++){var m=d.Local[i];bones[i].SetParent(d.Parents[i]==255?root.transform:bones[d.Parents[i]],false);bones[i].localPosition=new Vector3((float)m[12],(float)m[13],(float)m[14]*z)*scale;var forward=new Vector3((float)m[8]*z,(float)m[9]*z,(float)m[10]);var up=new Vector3((float)m[4],(float)m[5],(float)m[6]*z);bones[i].localRotation=Quaternion.LookRotation(forward,up);}
   var bind=new Matrix4x4[bones.Length];for(int i=0;i<bones.Length;i++)bind[i]=bones[i].worldToLocalMatrix*root.transform.localToWorldMatrix;
   var mats=new Material[d.Names.Length];for(int i=0;i<mats.Length;i++){mats[i]=lib?lib.Find(Bin.NameHash(d.Names[i])):null;if(!mats[i]){mats[i]=new Material(shader){name=d.Names[i]};ctx.AddObjectToAsset("fallback_"+i,mats[i]);}}
   for(int i=0;i<d.Groups.Length;i++){var g=d.Groups[i];if(!g.Textured)continue;string id="mesh_"+i.ToString("D4");var mesh=new Mesh{name=id};var v=new Vector3[g.Count];var uv=new Vector2[g.Count];var weights=new BoneWeight[g.Count];for(int j=0;j<g.Count;j++){v[j]=new Vector3(g.Positions[3*j],g.Positions[3*j+1],g.Positions[3*j+2]*z)*scale;uv[j]=new Vector2(g.UV[2*j],flipV?1-g.UV[2*j+1]:g.UV[2*j+1]);weights[j]=new BoneWeight{boneIndex0=g.Slots[j],weight0=1};}var indices=(int[])g.Indices.Clone();if(mirrorZ^reverseWinding)for(int j=0;j<indices.Length;j+=3){int k=indices[j+1];indices[j+1]=indices[j+2];indices[j+2]=k;}
    mesh.vertices=v;mesh.uv=uv;mesh.boneWeights=weights;mesh.bindposes=bind;mesh.SetTriangles(indices,0,true);mesh.RecalculateNormals();if(recalculateTangents)mesh.RecalculateTangents();ctx.AddObjectToAsset(id,mesh);var child=new GameObject(id+"_"+d.Names[g.Material]);child.transform.SetParent(root.transform,false);var r=child.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=mesh;r.bones=bones;r.rootBone=root.transform;r.sharedMaterial=mats[g.Material];r.localBounds=mesh.bounds;}
   AttachRigidMotionClips(ctx,d,root.transform,bones);ctx.AddObjectToAsset("model",root);ctx.SetMainObject(root);ctx.LogImportWarning("Experimental rigid MOD preview: candidate slot weights; recalculated normals; 12-byte groups preserved only in source inspection. Stage prop integration and preview playback are opt-in.");return true;
  }
 }
}
