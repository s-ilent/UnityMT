using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityMT {
 public enum ModLightmapMode { Preserve, GenerateIfFree, GenerateWithPackedUVs, ProbeOnly }
 // Per-group import result. The original source graph remains authoritative.
 public sealed class BakeMeshProjection : ScriptableObject {
  public Mesh mesh;
  public Material sourceMaterial,projectedMaterial;
  public int secondaryBinding;
  public BakeUVLayout layout;
  public string status;
  public bool generated;
  public int sourceVertexCount,derivedVertexCount;
 }
 internal static class BakeMeshBuilder {
  static void Require(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
  static VertexAttribute UVAttribute(int i)=>(VertexAttribute)((int)VertexAttribute.TexCoord0+i);
  static BakeUVLayout UVLayout(Mesh mesh,int materialReads=0){
   var dimensions=new int[8];var formats=new bool[8];
   for(int i=0;i<8;i++){
    var attribute=UVAttribute(i);
    if(mesh.HasVertexAttribute(attribute)){
     dimensions[i]=mesh.GetVertexAttributeDimension(attribute);
     formats[i]=mesh.GetVertexAttributeFormat(attribute)==VertexAttributeFormat.Float32;
    }
   }
   return BakeUVLayout.Plan(dimensions,formats,materialReads);
  }
  static List<Vector4>[] UVs(Mesh mesh){
   var result=new List<Vector4>[8];
   for(int i=0;i<8;i++){result[i]=new List<Vector4>();mesh.GetUVs(i,result[i]);}
   return result;
  }
  static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
  static bool FiniteUV(Vector4 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z)&&Finite(v.w);
  static void CheckMeshBudget(Mesh mesh){
   Require(mesh&&mesh.isReadable&&mesh.vertexCount>0&&mesh.vertexCount<=500000&&mesh.subMeshCount>0&&mesh.subMeshCount<=256,"Expected readable bounded static mesh");
   Require(mesh.blendShapeCount==0&&!mesh.HasVertexAttribute(VertexAttribute.BlendWeight)&&!mesh.HasVertexAttribute(VertexAttribute.BlendIndices),"Skinning/blend shapes not supported by static bake projection");
   long count=0;
   for(int i=0;i<mesh.subMeshCount;i++){
    Require(mesh.GetTopology(i)==MeshTopology.Triangles&&mesh.GetIndexCount(i)%3==0,"Only triangle submeshes supported");
    count+=mesh.GetIndexCount(i);Require(count<=1500000,"Triangle corner budget exceeded");
   }
   Require(count>0,"Empty mesh");
  }
  // Verify all projected attribute values at every ordered triangle corner.
  // Unity's unwrap may split vertices. It must not alter source positions,
  // normals, tangents, colors, original UVs or submesh/corner associations.
  // If it reorders triangles this conservative check refuses the result.
  static void VerifyBakeMesh(Mesh source,Mesh derived,BakeUVLayout layout,List<Vector4>[] before){
   CheckMeshBudget(derived);
   Require(source.subMeshCount==derived.subMeshCount,"Submesh count changed");
   var after=UVs(derived);
   for(int ch=0;ch<8;ch++){
    int expected=ch==1?2:ch==layout.sourceUV1Channel?(layout.mode=="PackUV1"?4:2):source.HasVertexAttribute(UVAttribute(ch))?source.GetVertexAttributeDimension(UVAttribute(ch)):0;
    bool present=derived.HasVertexAttribute(UVAttribute(ch));
    Require((expected>0)==present,"UV presence changed at channel "+ch);
    if(!present)continue;
    var format=ch==1||ch==layout.sourceUV1Channel?VertexAttributeFormat.Float32:source.GetVertexAttributeFormat(UVAttribute(ch));
    Require(derived.GetVertexAttributeDimension(UVAttribute(ch))==expected&&derived.GetVertexAttributeFormat(UVAttribute(ch))==format&&after[ch].Count==derived.vertexCount&&after[ch].All(FiniteUV),"UV format/count/value changed at channel "+ch);
   }
   foreach(var attr in source.GetVertexAttributes().Where(x=>(int)x.attribute<(int)VertexAttribute.TexCoord0)){
    Require(derived.HasVertexAttribute(attr.attribute)&&derived.GetVertexAttributeDimension(attr.attribute)==attr.dimension&&derived.GetVertexAttributeFormat(attr.attribute)==attr.format,"Non-UV vertex attribute layout changed");
   }
   var sv=source.vertices;var dv=derived.vertices;var sn=source.normals;var dn=derived.normals;var st=source.tangents;var dt=derived.tangents;var sc=source.colors;var dc=derived.colors;
   Require((sn.Length==0?dn.Length==0:sn.Length==sv.Length&&dn.Length==dv.Length)&&(st.Length==0?dt.Length==0:st.Length==sv.Length&&dt.Length==dv.Length)&&(sc.Length==0?dc.Length==0:sc.Length==sv.Length&&dc.Length==dv.Length),"Non-UV attribute count changed");
   Require(after[1].All(v=>v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1),"Generated lightmap UV outside unit square");
   for(int sub=0;sub<source.subMeshCount;sub++){
    var si=source.GetIndices(sub,true);var di=derived.GetIndices(sub,true);Require(si.Length==di.Length,"Triangle corner count changed");
    for(int i=0;i<si.Length;i++){
     int x=si[i],y=di[i];Require(x>=0&&x<sv.Length&&y>=0&&y<dv.Length,"Index outside vertex array");
     Require(sv[x].Equals(dv[y])&&(sn.Length==0||sn[x].Equals(dn[y]))&&(st.Length==0||st[x].Equals(dt[y]))&&(sc.Length==0||sc[x].Equals(dc[y])),"Geometry attribute changed at triangle corner");
     for(int ch=0;ch<8;ch++){
      if(before[ch].Count==0)continue;
      var expected=before[ch][x];
      if(ch==1){
       var moved=after[layout.sourceUV1Channel][y];
       Require(layout.sourceUV1Pair=="zw"?expected.x.Equals(moved.z)&&expected.y.Equals(moved.w):expected.x.Equals(moved.x)&&expected.y.Equals(moved.y),"Original secondary UV lost");
      }else if(ch==layout.sourceUV1Channel&&layout.mode=="PackUV1"){
       var packed=after[ch][y];Require(expected.x.Equals(packed.x)&&expected.y.Equals(packed.y),"Original destination xy lost");
      }else Require(expected.Equals(after[ch][y]),"Original UV value changed at channel "+ch);
     }
    }
    for(int i=0;i<di.Length;i+=3){
     var a=after[1][di[i]];var b=after[1][di[i+1]];var c=after[1][di[i+2]];
     Require(Math.Abs((double)(b.x-a.x)*(c.y-a.y)-(double)(b.y-a.y)*(c.x-a.x))>1e-12,"Degenerate generated lightmap UV triangle");
    }
   }
  }
  internal static Mesh BuildBakeMesh(Mesh source,out BakeUVLayout layout,int materialReads=0){
   CheckMeshBudget(source);layout=UVLayout(source,materialReads);Require(layout.CanUnwrap,layout.reason+"; use probe-only lighting");
   var before=UVs(source);
   for(int ch=0;ch<8;ch++)Require(before[ch].Count==0||before[ch].Count==source.vertexCount&&before[ch].All(FiniteUV),"Invalid source UV channel "+ch);
   var mesh=UnityEngine.Object.Instantiate(source);
   try{
    if(layout.mode=="PackUV1"){
     int ch=layout.sourceUV1Channel;var packed=new List<Vector4>(source.vertexCount);
     for(int i=0;i<source.vertexCount;i++){var a=before[ch][i];var b=before[1][i];packed.Add(new Vector4(a.x,a.y,b.x,b.y));}
     mesh.SetUVs(ch,packed);
    }else if(layout.mode=="MoveUV1")mesh.SetUVs(layout.sourceUV1Channel,before[1].Select(v=>new Vector2(v.x,v.y)).ToList());
    mesh.SetUVs(1,new List<Vector2>());
    Require(Unwrapping.GenerateSecondaryUVSet(mesh),"Unity secondary unwrap failed");
    VerifyBakeMesh(source,mesh,layout,before);
    mesh.name=source.name;
    return mesh;
   }catch{UnityEngine.Object.DestroyImmediate(mesh);throw;}
  }
  // Only used on newly constructed, nonpersistent importer-owned meshes.
  // Never change an existing imported mesh or external material.
  internal static Mesh Prepare(Mesh source,ModLightmapMode mode,out BakeUVLayout layout,out bool generated,out string status,int materialReads=-1){
   layout=UVLayout(source,mode==ModLightmapMode.Preserve||mode==ModLightmapMode.ProbeOnly?0:materialReads);generated=false;
   if(mode==ModLightmapMode.ProbeOnly){status="Probe-only requested";return source;}
   if(mode==ModLightmapMode.Preserve){status="Original UV layout preserved";return source;}
   if(mode!=ModLightmapMode.GenerateIfFree&&mode!=ModLightmapMode.GenerateWithPackedUVs)throw new InvalidDataException("Invalid MOD lightmap mode");
   if(!layout.CanUnwrap){status=layout.reason;return source;}
   if(mode==ModLightmapMode.GenerateIfFree&&layout.mode!="FreeUV1"){status="Original UV1 occupied; packed material bindings not selected";return source;}
   try{
    var result=BuildBakeMesh(source,out layout,materialReads);generated=true;status="Generated lightmap UV1; overlap/bake not certified";return result;
   }catch(Exception e) when(e is InvalidDataException||e is ArgumentException||e is InvalidOperationException||e is UnityException||e is OverflowException){
    status="Lightmap unwrap rejected: "+e.Message;return source;
   }
  }
  internal static Material BindSecondary(Material source,int selector){
   Require(source&&selector>=1&&selector<=3&&source.HasProperty(BakeUVLayout.SecondaryBindingProperty)&&source.GetFloat(BakeUVLayout.SecondaryBindingProperty)==0f,"Expected certified unrelocated secondary material");
   // Clone only the binding state; preserve the original authored material,
   // shader, texture references, keywords and GI options.
   var material=new Material(source){name=source.name+"_UVBinding"+selector};
   material.SetFloat(BakeUVLayout.SecondaryBindingProperty,selector);
   return material;
  }
  internal static void ConfigureReceiver(MeshRenderer renderer,bool generated){
   renderer.receiveGI=generated?ReceiveGI.Lightmaps:ReceiveGI.LightProbes;
   if(!generated)renderer.scaleInLightmap=0;
   // Stage-level ContributeGI policy stays separate from a reusable model.
  }
 }
 public static partial class GraphlitProbe {
  // Synthetic geometry exercises actual Unity unwrap and preservation checks.
  public static void RunBakeUVIntegrationBatch(){
   var src=new Mesh();Mesh dst=null;
   try{
    src.vertices=new[]{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,1,0),new Vector3(0,1,0)};
    src.triangles=new[]{0,1,2,0,2,3};
    src.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
    src.uv2=new[]{new Vector2(.1f,.2f),new Vector2(.3f,.4f),new Vector2(.5f,.6f),new Vector2(.7f,.8f)};
    src.RecalculateNormals();var original=src.uv2;
    dst=BakeMeshBuilder.BuildBakeMesh(src,out var plan);Require(plan.mode=="PackUV1"&&plan.sourceUV1Channel==0&&src.uv2.SequenceEqual(original)&&src.GetVertexAttributeDimension(VertexAttribute.TexCoord0)==2,"Packed bake projection or original preservation failed");
    UnityEngine.Object.DestroyImmediate(dst);dst=null;
    src.SetUVs(0,new List<Vector4>{new Vector4(0,0,2,3),new Vector4(1,0,4,5),new Vector4(1,1,6,7),new Vector4(0,1,8,9)});
    dst=BakeMeshBuilder.BuildBakeMesh(src,out plan);Require(plan.mode=="MoveUV1"&&plan.sourceUV1Channel==3&&src.uv2.SequenceEqual(original),"Vacant UV3 relocation failed");
    UnityEngine.Object.DestroyImmediate(dst);dst=null;
    src.SetUVs(1,new List<Vector2>());dst=BakeMeshBuilder.BuildBakeMesh(src,out plan);Require(plan.mode=="FreeUV1"&&!src.HasVertexAttribute(VertexAttribute.TexCoord1),"Free-channel bake projection failed");
    UnityEngine.Object.DestroyImmediate(dst);dst=null;
    src.uv2=original;
    var preserved=BakeMeshBuilder.Prepare(src,ModLightmapMode.GenerateIfFree,out plan,out bool generated,out string status,BakeUVLayout.PairMask(0,"xy"));
    Require(preserved==src&&!generated&&src.uv2.SequenceEqual(original),"Occupied original UV1 must remain unchanged in safe mode");
    preserved=BakeMeshBuilder.Prepare(src,ModLightmapMode.GenerateWithPackedUVs,out plan,out generated,out status,BakeUVLayout.PairMask(1,"xy"));
    Require(preserved==src&&!generated&&src.uv2.SequenceEqual(original),"Material reading source UV1 must keep original mesh");
    preserved=BakeMeshBuilder.Prepare(src,ModLightmapMode.GenerateWithPackedUVs,out plan,out generated,out status);
    Require(preserved==src&&!generated,"Unknown material contract must keep original mesh");
    var go=new GameObject("Bake receiver fixture");
    try{var renderer=go.AddComponent<MeshRenderer>();BakeMeshBuilder.ConfigureReceiver(renderer,false);
     Require(renderer.receiveGI==ReceiveGI.LightProbes&&renderer.scaleInLightmap==0,"Probe-only receiver");}
    finally{UnityEngine.Object.DestroyImmediate(go);}
    Debug.Log("UnityMT synthetic packed, moved and free UV1 unwrap / safe fallback PASS; actual bake and overlap validation outstanding.");
   }finally{if(dst)UnityEngine.Object.DestroyImmediate(dst);UnityEngine.Object.DestroyImmediate(src);}
  }
 }
}
