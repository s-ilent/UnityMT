using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityMT {
 // Metadata subasset for an explicitly generated mesh. The original mesh
 // remains authoritative; this is a detached, non-automatic bake projection.
 public sealed class BakeMeshProjection : ScriptableObject {
  public Mesh source;
  public BakeUVLayout layout;
  public int sourceVertexCount,derivedVertexCount;
 }
 public static partial class GraphlitProbe {
  static VertexAttribute UVAttribute(int i)=>(VertexAttribute)((int)VertexAttribute.TexCoord0+i);
  static BakeUVLayout UVLayout(Mesh mesh){
   var dimensions=new int[8];var formats=new bool[8];
   for(int i=0;i<8;i++){
    var attribute=UVAttribute(i);
    if(mesh.HasVertexAttribute(attribute)){
     dimensions[i]=mesh.GetVertexAttributeDimension(attribute);
     formats[i]=mesh.GetVertexAttributeFormat(attribute)==VertexAttributeFormat.Float32;
    }
   }
   return BakeUVLayout.Plan(dimensions,formats);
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
  static Mesh BuildBakeMesh(Mesh source,out BakeUVLayout layout){
   CheckMeshBudget(source);layout=UVLayout(source);Require(layout.CanUnwrap,layout.reason+"; use probe-only lighting");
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
    mesh.name=source.name+"_BakeUV";
    return mesh;
   }catch{UnityEngine.Object.DestroyImmediate(mesh);throw;}
  }
  public static void GenerateBakeMesh(Mesh source,string path){
   Require(source&&EditorUtility.IsPersistent(source)&&AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source)) is ModImporter,"Select an imported MOD mesh subasset");
   Require(path.EndsWith(".asset",StringComparison.Ordinal),"Explicit .asset destination required");
   string full=CheckPath(path,Path.GetFileName(path));
   Require(!File.Exists(full)&&AssetDatabase.LoadMainAssetAtPath(path)==null,"Existing destination refused");
   var mesh=BuildBakeMesh(source,out var layout);BakeMeshProjection info=null;
   try{
    info=ScriptableObject.CreateInstance<BakeMeshProjection>();info.name="Bake UV mapping";info.source=source;info.layout=layout;info.sourceVertexCount=source.vertexCount;info.derivedVertexCount=mesh.vertexCount;
    AssetDatabase.CreateAsset(mesh,path);AssetDatabase.AddObjectToAsset(info,mesh);AssetDatabase.SaveAssetIfDirty(mesh);
    Require(AssetDatabase.LoadAssetAtPath<Mesh>(path)==mesh&&AssetDatabase.LoadAllAssetsAtPath(path).OfType<BakeMeshProjection>().SingleOrDefault()==info,"Derived mesh/metadata persistence failed");
    Debug.Log("UnityMT detached bake mesh: "+layout.mode+"; original UV1 -> "+(layout.sourceUV1Channel<0?"absent":"UV"+layout.sourceUV1Channel+"."+layout.sourceUV1Pair)+"; "+source.vertexCount+" -> "+mesh.vertexCount+" vertices. Retarget source UV1 consumers before use. No overlap/padding or rendered bake validation.");
   }finally{
    if(!EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);
    if(info&&!EditorUtility.IsPersistent(info))UnityEngine.Object.DestroyImmediate(info);
   }
  }
  [MenuItem("Assets/UnityMT/Create Bake-Ready Mesh Copy",true)]
  static bool CanCreateBakeMesh()=>Selection.activeObject is Mesh mesh&&AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModImporter;
  [MenuItem("Assets/UnityMT/Create Bake-Ready Mesh Copy")]
  static void CreateBakeMeshMenu(){
   var mesh=Selection.activeObject as Mesh;if(!mesh)return;
   string path=EditorUtility.SaveFilePanelInProject("Create detached bake mesh",mesh.name+"_BakeUV","asset","Choose a new asset. Original mesh and renderers remain unchanged.");
   if(!string.IsNullOrEmpty(path))GenerateBakeMesh(mesh,path);
  }
  public static void RunBakeMeshBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   string source=Arg("--mesh-asset");long localId=long.Parse(Arg("--mesh-local-id"),System.Globalization.CultureInfo.InvariantCulture);
   var mesh=AssetDatabase.LoadAllAssetsAtPath(source).OfType<Mesh>().SingleOrDefault(m=>AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id)&&id==localId);
   GenerateBakeMesh(mesh,Arg("--mesh-output"));
  }
  // A separate explicit editor action, not an importer setting. ContributeGI is
  // left intact: a surface may contribute to baked GI without receiving a map.
  [MenuItem("GameObject/UnityMT/Mark Selected MOD Renderers Probe-Only")]
  static void MarkProbeOnly(){
   var renderers=Selection.gameObjects.Where(go=>go&&!EditorUtility.IsPersistent(go)&&go.scene.IsValid()&&go.scene.isLoaded&&PrefabStageUtility.GetPrefabStage(go)==null).SelectMany(go=>go.GetComponentsInChildren<MeshRenderer>(true)).Distinct().ToArray();
   int changed=0;
   foreach(var r in renderers){
    var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh||!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(f.sharedMesh)) is ModImporter))continue;
    Undo.RecordObject(r,"Receive lighting from probes");
    r.receiveGI=ReceiveGI.LightProbes;r.scaleInLightmap=0;
    PrefabUtility.RecordPrefabInstancePropertyModifications(r);EditorSceneManager.MarkSceneDirty(r.gameObject.scene);changed++;
   }
   Debug.Log("UnityMT marked "+changed+" selected MOD renderer instances probe-only; ContributeGI unchanged. No scene saved or source mesh modified.");
  }
  // Synthetic geometry exercises actual Unity unwrap and preservation checks.
  public static void RunBakeUVIntegrationBatch(){
   var src=new Mesh();Mesh dst=null;
   try{
    src.vertices=new[]{new Vector3(0,0,0),new Vector3(1,0,0),new Vector3(1,1,0),new Vector3(0,1,0)};
    src.triangles=new[]{0,1,2,0,2,3};
    src.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
    src.uv2=new[]{new Vector2(.1f,.2f),new Vector2(.3f,.4f),new Vector2(.5f,.6f),new Vector2(.7f,.8f)};
    src.RecalculateNormals();var original=src.uv2;
    dst=BuildBakeMesh(src,out var plan);Require(plan.mode=="PackUV1"&&plan.sourceUV1Channel==0&&src.uv2.SequenceEqual(original)&&src.GetVertexAttributeDimension(VertexAttribute.TexCoord0)==2,"Packed bake projection or original preservation failed");
    UnityEngine.Object.DestroyImmediate(dst);dst=null;
    src.SetUVs(0,new List<Vector4>{new Vector4(0,0,2,3),new Vector4(1,0,4,5),new Vector4(1,1,6,7),new Vector4(0,1,8,9)});
    dst=BuildBakeMesh(src,out plan);Require(plan.mode=="MoveUV1"&&plan.sourceUV1Channel==3&&src.uv2.SequenceEqual(original),"Vacant UV3 relocation failed");
    UnityEngine.Object.DestroyImmediate(dst);dst=null;
    src.SetUVs(1,new List<Vector2>());dst=BuildBakeMesh(src,out plan);Require(plan.mode=="FreeUV1"&&!src.HasVertexAttribute(VertexAttribute.TexCoord1),"Free-channel bake projection failed");
    Debug.Log("UnityMT synthetic packed, moved and free UV1 unwrap PASS; actual bake and overlap validation outstanding.");
   }finally{if(dst)UnityEngine.Object.DestroyImmediate(dst);UnityEngine.Object.DestroyImmediate(src);}
  }
 }
}
