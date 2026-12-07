using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.AssetImporters;
using UnityEditor;
namespace UnityMT {
 [ScriptedImporter(32,Arc.ModelExtension,-100)]
 public sealed partial class ModImporter : ScriptedImporter {
  public bool experimentalRigidSkinPreview=false;
  public SourceDataAsset shaderPackage;
  [Tooltip("Experimental: use the bound MFX UV_Primary F16 pair on strictly supported static groups. Missing or ambiguous views keep legacy UVs.")]
  public bool experimentalNamedPrimaryUV=false;
  [Tooltip("Experimental CPU-reader attribute preview: Color to COLOR, UV_Extend to TEXCOORD5, unsigned Occlusion to TEXCOORD6.x. No original lighting or color-space interpretation is inferred.")]
  public bool experimentalNamedExtraChannels=false;
  [Tooltip("Optional native lighting projection. GenerateIfFree preserves original UV1; GenerateWithPackedUVs checks current material reads and binds certified logical secondary coordinates. Unsupported meshes receive probe lighting. Preserve leaves existing import behavior unchanged.")]
  public ModLightmapMode lightmapMode=ModLightmapMode.Preserve;

  // Exact named, bounded storage view; reject ambiguous aliases and unsupported shapes.
  // This is a projection of CPU-reader values, not a PC GPU input-layout decoder.
  internal static bool TryNamedChannel(byte[] bytes,ModelSourceGroup group,string name,int components,Func<ModelVertexAttribute,bool> allowed,out Vector4[] values,out string status){
   values=null;status="No named "+name+" view";
   if(group?.pcAttributeViews==null||group.vertexCount<=0||group.vertexCount>65535)return false;
   ModelVertexAttribute selected=null;
   foreach(var a in group.pcAttributeViews){
    if(a==null||a.name!=name)continue;
    if(a.destinationStart!=0||a.componentCount<=0||a.decodedComponentsPerElement<=0||a.componentCount*a.decodedComponentsPerElement!=components||!allowed(a)){status="Unsupported "+name+" storage";return false;}
    if(selected!=null&&(selected.offset!=a.offset||selected.storageFormatCode!=a.storageFormatCode||selected.componentBytes!=a.componentBytes||selected.componentCount!=a.componentCount||selected.decodedComponentsPerElement!=a.decodedComponentsPerElement)){status="Ambiguous "+name+" views";return false;}
    selected=a;
   }
   if(selected==null)return false;
   var result=new Vector4[group.vertexCount];
   try{for(int j=0;j<result.Length;j++){var v=selected.ReadFiniteValues(bytes,group,j);if(v==null||v.Length!=components){status="Nonfinite or unavailable "+name+" values";return false;}var value=Vector4.zero;for(int k=0;k<components;k++)value[k]=v[k];result[j]=value;}}
   catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){status="Invalid "+name+" window: "+ex.Message;return false;}
   values=result;status=name+" "+selected.encoding+" at +"+selected.offset;return true;
  }
  internal static bool TryExtraChannel(byte[] bytes,ModelSourceGroup group,string name,out Vector4[] values,out string status){
   if(name=="UV_Extend")return TryNamedChannel(bytes,group,name,2,a=>a.storageFormatCode==2,out values,out status);
   if(name=="Color")return TryNamedChannel(bytes,group,name,4,a=>a.storageFormatCode==10||a.storageFormatCode==14,out values,out status);
   if(name=="Occlusion")return TryNamedChannel(bytes,group,name,1,a=>a.storageFormatCode==10,out values,out status);
   values=null;status="Unsupported extra channel name";return false;
  }
  internal static ModelSourceGroup MatchingSourceGroup(ModelSourceGraph graph,int i,Model.Group g){
   if(graph==null||graph.boneCount!=0||graph.groups==null||i<0||i>=graph.groups.Length)return null;
   var sg=graph.groups[i];
   return sg!=null&&sg.index==i&&sg.layoutHash==g.LayoutHash&&sg.stride==g.Stride&&sg.vertexCount==g.Count&&sg.sourceFirst==g.SourceFirst&&sg.baseVertex==g.BaseVertex&&sg.bufferOffset==g.ByteOffset&&sg.vertexOffset==(long)graph.vertexOffset+g.ByteOffset+((long)g.BaseVertex+g.SourceFirst)*g.Stride&&sg.vertexLength==(long)g.Count*g.Stride?sg:null;
  }
  void ApplyNamedExtraChannels(AssetImportContext ctx,Mesh mesh,byte[] bytes,ModelSourceGroup group){
   if(group==null){ctx.LogImportWarning(mesh.name+": no matching source group for named extra channels");return;}
   foreach(string name in new[]{"UV_Extend","Color","Occlusion"}){
    if(!TryExtraChannel(bytes,group,name,out var data,out var status)){if(!status.StartsWith("No named ",StringComparison.Ordinal))ctx.LogImportWarning(mesh.name+": "+status);continue;}
    if(name=="Color"){var colors=new Color[data.Length];for(int j=0;j<colors.Length;j++)colors[j]=new Color(data[j].x,data[j].y,data[j].z,data[j].w);mesh.colors=colors;}
    else{var uv=new System.Collections.Generic.List<Vector2>(data.Length);foreach(var v in data)uv.Add(new Vector2(v.x,name=="UV_Extend"?(flipV?1-v.y:v.y):0));mesh.SetUVs(name=="UV_Extend"?5:6,uv);}
    ctx.LogImportWarning(mesh.name+": experimental "+status);
   }
  }

  // Source reader owns storage decoding; this is only a Unity projection policy.
  internal static bool TryNamedPrimaryUV(byte[] bytes,ModelSourceGroup group,bool flipV,out Vector2[] uv,out string status,out int offset){
   uv=null;offset=-1;status="No bound primary UV view";
   if(group==null||group.pcAttributeViews==null)return false;
   ModelVertexAttribute primary=null;
   foreach(var view in group.pcAttributeViews){
    if(view==null||(view.name!="UV_Primary"&&view.originalMemberName!="UV_Primary"))continue;
    if(view.storageFormatCode!=2||view.componentBytes!=2||view.componentCount!=2||view.decodedComponentsPerElement!=1||view.destinationStart!=0){status="Unsupported primary UV storage";return false;}
    if(primary!=null&&primary.offset!=view.offset){status="Ambiguous primary UV offsets";return false;}primary=view;
   }
   if(primary==null)return false;
   if(group.vertexCount<=0||group.vertexCount>65535){status="Invalid vertex count";return false;}
   var values=new Vector2[group.vertexCount];
   try{for(int j=0;j<values.Length;j++){var pair=primary.ReadFiniteValues(bytes,group,j);if(pair==null||pair.Length!=2){status="Nonfinite or unsupported primary UV";return false;}values[j]=new Vector2(pair[0],flipV?1-pair[1]:pair[1]);}}
   catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){status="Invalid primary UV window: "+ex.Message;return false;}
   uv=values;offset=primary.offset;status="MFX UV_Primary F16 at +"+primary.offset;return true;
  }
  // Select only a source graph view that describes the same strictly framed group.
  internal static Model ReadStaticModel(byte[] bytes,ModelSourceGraph graph,bool named,Action<string> diagnostic=null){
   if(!named)return new Model(bytes);
   if(graph==null||graph.boneCount!=0){diagnostic?.Invoke("Named primary UV preview unavailable: no bound static model graph; using legacy reader");return new Model(bytes);}
   return new Model(bytes,(i,g)=>{
    var sg=MatchingSourceGroup(graph,i,g);
    if(sg==null){diagnostic?.Invoke("Group "+i+": source window does not match strict geometry; using legacy UV");return null;}
    if(TryNamedPrimaryUV(bytes,sg,false,out _,out var status,out int offset))return offset;
    diagnostic?.Invoke("Group "+i+": "+status+"; using legacy UV");return null;
   });
  }
  SourceDataAsset AttachModelSource(AssetImportContext ctx,SourceTree tree,bool main=false){
   var source=SourceDataAsset.Attach(ctx,tree,"MOD",main);
   if(shaderPackage&&shaderPackage.shaderPackageGraph!=null&&source.modelGraph!=null){string path=AssetDatabase.GetAssetPath(shaderPackage);if(!string.IsNullOrEmpty(path)){ctx.DependsOnArtifact(path);source.modelGraph.BindShaderPackage(shaderPackage.shaderPackageGraph,shaderPackage.sourceSha256);}}
   return source;
  }
  public float scale=0.01f;
  public bool mirrorZ=false,reverseWinding=false,flipV=false;
  public bool recalculateNormals=true,recalculateTangents=true;
  public bool useSourceNormals=true, useSourceTangents=false, preservePackedChannels=true;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);ModelSourceGraph projectionGraph=null;if(experimentalNamedPrimaryUV&&shaderPackage&&shaderPackage.shaderPackageGraph!=null){string shaderPath=AssetDatabase.GetAssetPath(shaderPackage);if(!string.IsNullOrEmpty(shaderPath)){ctx.DependsOnArtifact(shaderPath);projectionGraph=ModelSourceGraph.Build(bytes);projectionGraph?.BindShaderPackage(shaderPackage.shaderPackageGraph,shaderPackage.sourceSha256);}}Model d;try{d=ReadStaticModel(bytes,projectionGraph,experimentalNamedPrimaryUV,message=>ctx.LogImportWarning(message));}catch(Exception e) when(e is InvalidDataException||e is OverflowException){if(experimentalRigidSkinPreview&&TryRigidPreview(ctx,bytes,e.Message))return;AttachModelSource(ctx,ModelSourceTree.Build(bytes,e.Message),true);ctx.LogImportWarning("MOD source inspection only: "+e.Message);return;}var tree=ModelSourceTree.Build(bytes,"Static projection supported");var sourceAsset=AttachModelSource(ctx,tree);if(!(scale>0)||float.IsInfinity(scale))throw new InvalidDataException("Scale must be finite and positive");string name=Path.GetFileNameWithoutExtension(ctx.assetPath);var lib=ImportPaths.Resolve<MaterialLibrary>(ctx,Path.ChangeExtension(ctx.assetPath,".mrl"));var root=new GameObject(name);var materials=new Material[d.Names.Length];for(int i=0;i<materials.Length;i++){materials[i]=lib?lib.Find(Bin.NameHash(d.Names[i])):null;if(!materials[i]){ctx.LogImportWarning("Unresolved material: "+d.Names[i]);var shader=Shader.Find("Standard");if(!shader)throw new InvalidDataException("Missing Standard shader");materials[i]=new Material(shader){name=d.Names[i]};ctx.AddObjectToAsset("fallback_"+i,materials[i]);}}
   var materialUVReads=new System.Collections.Generic.Dictionary<Material,int>();
   var boundMaterials=new System.Collections.Generic.Dictionary<(int,int,int,int),Material>();
   // Keep each source group independently inspectable; compact into its declared vertex range.
   for(int i=0;i<d.Groups.Length;i++){var g=d.Groups[i];string id="mesh_"+i.ToString("D4");var mesh=new Mesh{name=id,indexFormat=g.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};var v=new Vector3[g.Count];var uv=new Vector2[g.Count];for(int j=0;j<g.Count;j++){int k=g.First+j;v[j]=new Vector3(d.Positions[3*k],d.Positions[3*k+1],d.Positions[3*k+2]*(mirrorZ?-1:1))*scale;uv[j]=new Vector2(d.UV[2*k],flipV?1-d.UV[2*k+1]:d.UV[2*k+1]);}var indices=new int[g.IndexCount];for(int j=0;j<indices.Length;j++)indices[j]=d.Indices[g.Start+j]-g.First;if(mirrorZ^reverseWinding)for(int j=0;j<indices.Length;j+=3){int x=indices[j+1];indices[j+1]=indices[j+2];indices[j+2]=x;}
    if(experimentalNamedPrimaryUV&&g.SelectedUVOffset!=g.UVOffset)ctx.LogImportWarning(id+": experimental named primary UV +"+g.SelectedUVOffset+" (legacy +"+g.UVOffset+")");
    mesh.vertices=v;mesh.uv=uv;if(g.SecondaryUVOffset>=0){var second=new Vector2[g.Count];for(int j=0;j<g.Count;j++){int k=(g.First+j)*2;second[j]=new Vector2(d.SecondaryUV[k],flipV?1-d.SecondaryUV[k+1]:d.SecondaryUV[k+1]);}mesh.uv2=second;}mesh.SetTriangles(indices,0,true);if(recalculateNormals||useSourceNormals)mesh.RecalculateNormals();
    if(useSourceNormals&&(g.Declaration==3||g.Declaration==0x43)){var normals=mesh.normals;for(int j=0;j<g.Count;j++){int k=g.First+j;var source=new Vector3(d.Normals[k*3],d.Normals[k*3+1],d.Normals[k*3+2]*(mirrorZ?-1:1));if(source.sqrMagnitude>0.8f&&source.sqrMagnitude<1.2f)normals[j]=source.normalized*(reverseWinding?-1:1);}mesh.normals=normals;}
    if((recalculateNormals||useSourceNormals)&&(recalculateTangents||useSourceTangents))mesh.RecalculateTangents();
    if(useSourceTangents&&g.LayoutHash==0xd8297028&&g.Declaration==0x43&&mesh.normals.Length==g.Count){var tangents=mesh.tangents;var normals=mesh.normals;for(int j=0;j<g.Count;j++){int k=(g.First+j)*4;float X(int offset)=>(d.Packed1[k+offset]*255f-127f)/127f;var t=new Vector3(X(0),X(1),X(2)*(mirrorZ?-1:1));float w=X(3);if(t.sqrMagnitude<0.8f||t.sqrMagnitude>1.2f||Mathf.Abs(w)<0.9f)continue;var n=normals[j];if(Mathf.Abs(Vector3.Dot(n,t))>0.15f)continue;t=(t-n*Vector3.Dot(n,t)).normalized;float sign=-Mathf.Sign(w)*(mirrorZ?-1:1)*(flipV?-1:1)*(reverseWinding?-1:1);tangents[j]=new Vector4(t.x,t.y,t.z,sign);}mesh.tangents=tangents;}
    if(preservePackedChannels){var p0=new System.Collections.Generic.List<Vector4>(g.Count);var p1=new System.Collections.Generic.List<Vector4>(g.Count);var p2=new System.Collections.Generic.List<Vector4>(g.Count);for(int j=0;j<g.Count;j++){int k=(g.First+j)*4;var a=d.Packed0;p0.Add(new Vector4(a[k],a[k+1],a[k+2],a[k+3]));if(g.Stride>=24){a=d.Packed1;p1.Add(new Vector4(a[k],a[k+1],a[k+2],a[k+3]));}if(g.Stride>=28){a=d.Packed2;p2.Add(new Vector4(a[k],a[k+1],a[k+2],a[k+3]));}}mesh.SetUVs(2,p0);if(p1.Count>0)mesh.SetUVs(3,p1);if(p2.Count>0)mesh.SetUVs(4,p2);}
    if(experimentalNamedExtraChannels)ApplyNamedExtraChannels(ctx,mesh,bytes,MatchingSourceGroup(sourceAsset.modelGraph,i,g));
    BakeMeshProjection lighting=null;var material=materials[g.Material];var rendererMaterial=material;
    bool hasRoles=material.HasProperty(BakeUVLayout.RoleSecondaryProperty)||material.HasProperty(BakeUVLayout.RoleExtendProperty);
    int reads=-1;
    if(hasRoles||lightmapMode==ModLightmapMode.GenerateIfFree||lightmapMode==ModLightmapMode.GenerateWithPackedUVs){
     if(!materialUVReads.TryGetValue(material,out reads)){reads=GraphlitProbe.MaterialUVReads(ctx,material);materialUVReads.Add(material,reads);}
    }
    int secondary=4,extend=4;
    if(reads>=0&&(reads&BakeUVLayout.RoleSecondary)!=0)secondary=BakeUVLayout.RoleSelector(g.LayoutHash,g.Stride,g.SelectedUVOffset,g.SecondaryUVOffset,BakeUVLayout.RoleSecondary);
    if(reads>=0&&(reads&BakeUVLayout.RoleExtend)!=0)extend=BakeUVLayout.RoleSelector(g.LayoutHash,g.Stride,g.SelectedUVOffset,g.SecondaryUVOffset,BakeUVLayout.RoleExtend);
    int resolvedReads=BakeUVLayout.ResolveRoleReads(reads,secondary,extend);
    bool certifiedRoles=hasRoles&&reads>=0&&(reads&BakeUVLayout.RoleMask)!=0&&resolvedReads>=0;
    if(hasRoles&&!certifiedRoles)ctx.LogImportWarning(id+": Uncertified semantic UV binding; material preview may be incorrect; no lightmap relocation");
    int selector=0,relocation=0;
    if(lightmapMode!=ModLightmapMode.Preserve){
     int originalCount=mesh.vertexCount;
     var prepared=BakeMeshBuilder.Prepare(mesh,lightmapMode,out var layout,out bool generated,out string status,resolvedReads);
     relocation=generated?layout.SecondarySelector():0;
     selector=generated&&reads>=0&&(reads&BakeUVLayout.LogicalSecondary)!=0?relocation:0;
     if(prepared!=mesh){UnityEngine.Object.DestroyImmediate(mesh);mesh=prepared;}
     lighting=ScriptableObject.CreateInstance<BakeMeshProjection>();lighting.name=id+"_lighting";
     lighting.mesh=mesh;lighting.layout=layout;lighting.generated=generated;lighting.status=status;
     lighting.sourceMaterial=material;lighting.secondaryBinding=selector;
     lighting.sourceVertexCount=originalCount;lighting.derivedVertexCount=mesh.vertexCount;
     if(!generated&&lightmapMode!=ModLightmapMode.ProbeOnly)ctx.LogImportWarning(id+": "+status+"; probe-only receiver");
    }
    int boundSecondary=certifiedRoles&&secondary==0?relocation:4,boundExtend=certifiedRoles&&extend==0?relocation:4;
    if(selector!=0||boundSecondary!=4||boundExtend!=4){
     var key=(g.Material,selector,boundSecondary,boundExtend);
     if(!boundMaterials.TryGetValue(key,out rendererMaterial)){
      rendererMaterial=selector!=0?BakeMeshBuilder.BindSecondary(material,selector):new Material(material){name=material.name+"_RoleBinding"};
      if(boundSecondary!=4)rendererMaterial.SetFloat(BakeUVLayout.RoleSecondaryProperty,boundSecondary);
      if(boundExtend!=4)rendererMaterial.SetFloat(BakeUVLayout.RoleExtendProperty,boundExtend);
      string bindingId="uvbinding_"+g.Material+"_"+selector;
      if(boundSecondary!=4||boundExtend!=4)bindingId+="_"+boundSecondary+"_"+boundExtend;
      ctx.AddObjectToAsset(bindingId,rendererMaterial);boundMaterials.Add(key,rendererMaterial);
     }
    }
    if(lighting)lighting.projectedMaterial=rendererMaterial;
    ctx.AddObjectToAsset(id,mesh);if(lighting)ctx.AddObjectToAsset(id+"_lighting",lighting);
    var child=new GameObject(id+"_"+d.Names[g.Material]);child.transform.SetParent(root.transform,false);child.AddComponent<MeshFilter>().sharedMesh=mesh;
    var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=rendererMaterial;
    if(lighting)BakeMeshBuilder.ConfigureReceiver(renderer,lighting.generated);
   }
   ctx.AddObjectToAsset("model",root);ctx.SetMainObject(root);ctx.LogImportWarning("Static MOD: packed normals supported for observed declarations; source tangents experimental for 0x43 only. Packed bytes retained in TEXCOORD2/3/4; secondary source UV in TEXCOORD1 unless explicitly relocated by the lightmap projection; other semantics and LOD flags unresolved.");
  }
 }
}
