using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace UnityMT {
 // Optional Graphlit backend smoke test. No compile-time dependency and no writes from importers.
 // JSON contract inspected against Graphlit 2.7.5, c6d709a6a80d6b4e29d3b0eaa43447c586fc6990.
 public static class GraphlitProbe {
  const string PackagePath="Packages/com.z3y.graphlit/package.json";
  const string Version="2.7.5";
  const string ShaderName="UnityMT/Generated/GraphlitProbe";
  const string Albedo="_MTProbeAlbedo",Emission="_MTProbeEmission";
  const string AlbedoId="a68785dc-1b9a-44e6-9721-51362c113f83",EmissionId="a68785dc-1b9a-44e6-9721-51362c113f84";
  const string AlbedoNode="a68785dc-1b9a-44e6-9721-51362c113f85",EmissionNode="a68785dc-1b9a-44e6-9721-51362c113f86",OutputNode="a68785dc-1b9a-44e6-9721-51362c113f87";

  // Minimal authored subset of the external serialization contract, not Graphlit implementation code.
  [Serializable] sealed class Graph {public Data data;public Node[] nodes;public Group[] groups=Array.Empty<Group>();}
  [Serializable] sealed class Data {public string shaderName;public Property[] properties;public int precision=1,defaultPreviewState=1;public bool unlocked;}
  [Serializable] sealed class Property {public string guid,referenceName,displayName;public int type=3;public string _value;public int declaration,keywordPassFlags=-1;}
  [Serializable] sealed class Node {public string type,guid,data;public int x,y,precision=1,preview;public bool previewDisabled=true;public Edge[] connections=Array.Empty<Edge>();}
  [Serializable] sealed class Edge {public int a,b;public string node;}
  [Serializable] sealed class Group {public int x,y;public string title;public string[] elements;}
  [Serializable] sealed class PropertyRef {public string _ref;}

  static Property MakeProperty(string id,string name,string label,string value)=>new Property{guid=id,referenceName=name,displayName=label,_value=value};
  static Node MakePropertyNode(string id,string property,int y)=>new Node{type="Graphlit.Float3PropertyNode",guid=id,x=-360,y=y,data=JsonUtility.ToJson(new PropertyRef{_ref=property})};
  static Graph CreateGraph()=>new Graph{
   data=new Data{shaderName=ShaderName,properties=new[]{MakeProperty(AlbedoId,Albedo,"Probe Albedo","(0.25, 0.5, 0.75, 0)"),MakeProperty(EmissionId,Emission,"Probe Emission","(0.125, 0.25, 0.5, 0)")}},
   nodes=new[]{MakePropertyNode(AlbedoNode,AlbedoId,0),MakePropertyNode(EmissionNode,EmissionId,200),
    new Node{type="Graphlit.LitTemplate",guid=OutputNode,x=0,y=0,data="{}",connections=new[]{new Edge{a=0,b=3,node=AlbedoNode},new Edge{a=0,b=9,node=EmissionNode}}}}
  };
  static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
  static string CheckPath(string path){
   Require(!string.IsNullOrEmpty(path)&&path.StartsWith("Assets/",StringComparison.Ordinal)&&path.EndsWith("/GraphlitProbe.graphlit",StringComparison.Ordinal)&&!path.Contains("\\")&&!path.Split('/').Any(s=>s==".."||s=="."||s==""),"Use an explicit Assets/<existing folder>/GraphlitProbe.graphlit path");
   string full=Path.GetFullPath(path);string root=Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   Require(full.StartsWith(root,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(Path.GetDirectoryName(full)),"Output must be inside an existing Assets folder");
   // Refuse linked directories so the explicit generation action cannot escape the project.
   for(var dir=new DirectoryInfo(Path.GetDirectoryName(full));dir!=null;dir=dir.Parent){
    Require((dir.Attributes&FileAttributes.ReparsePoint)==0,"Linked output directory refused");
    if(string.Equals(dir.FullName,Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))break;
   }
   if(File.Exists(full))Require((File.GetAttributes(full)&FileAttributes.ReparsePoint)==0,"Linked graph refused");
   Require(!File.Exists(full+".meta")||File.Exists(full),"Orphaned metadata at output path");
   return full;
  }
  static void CheckGraph(Graph g){
   Require(g?.data?.shaderName==ShaderName&&g.data.properties?.Length==2&&g.nodes?.Length==3,"Unexpected graph shape");
   var expected=CreateGraph();
   for(int i=0;i<2;i++){var p=g.data.properties[i];var e=expected.data.properties[i];Require(p.guid==e.guid&&p.referenceName==e.referenceName&&p.type==e.type&&p._value==e._value,"Property contract mismatch");}
   foreach(var e in expected.nodes){var n=g.nodes.SingleOrDefault(x=>x.guid==e.guid);Require(n!=null&&n.type==e.type&&n.connections?.Length==e.connections.Length,"Node contract mismatch");
    if(e.type=="Graphlit.Float3PropertyNode")Require(JsonUtility.FromJson<PropertyRef>(n.data)?._ref==JsonUtility.FromJson<PropertyRef>(e.data)._ref,"Property reference mismatch");
    for(int i=0;i<e.connections.Length;i++){var c=n.connections[i];var d=e.connections[i];Require(c.a==d.a&&c.b==d.b&&c.node==d.node,"Connection contract mismatch");}
   }
  }
  static void CheckExternalReader(string path){
   var importer=AssetImporter.GetAtPath(path);Require(importer!=null&&importer.GetType().FullName=="Graphlit.GraphlitImporter","Graphlit importer not selected");
   var read=importer.GetType().GetMethod("ReadGraphData",BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(string)},null);
   Require(read!=null,"Pinned Graphlit public reader missing");
   var graph=read.Invoke(null,new object[]{AssetDatabase.AssetPathToGUID(path)});
   Require(graph!=null,"Graphlit returned no graph");
   CheckGraph(JsonUtility.FromJson<Graph>(EditorJsonUtility.ToJson(graph)));
  }
  static Shader ImportShader(string path){
   AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   var shader=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Shader>().SingleOrDefault();
   Require(shader!=null&&shader.name==ShaderName,"Expected a single generated shader");
   Require(!ShaderUtil.ShaderHasError(shader),"Generated shader has compiler errors: "+string.Join("; ",ShaderUtil.GetShaderMessages(shader).Select(x=>x.message)));
   Require(shader.isSupported,"Generated shader is not supported by the active graphics device/pipeline");
   var m=new Material(shader);
   try{
    Require(m.HasProperty(Albedo)&&m.HasProperty(Emission)&&m.passCount>0,"Generated shader lacks expected properties/passes");
    Require((m.GetVector(Albedo)-new Vector4(.25f,.5f,.75f,0)).sqrMagnitude<1e-8f,"Albedo property default mismatch");
    Require((m.GetVector(Emission)-new Vector4(.125f,.25f,.5f,0)).sqrMagnitude<1e-8f,"Emission property default mismatch");
   }finally{UnityEngine.Object.DestroyImmediate(m);}
   return shader;
  }
  static string Identity(Shader shader){Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shader,out string guid,out long id),"Shader has no persistent identity");return guid+":"+id;}

  // Explicit tool action only. Existing user-edited graph is never overwritten.
  public static void GenerateAndValidate(string path){
   var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackagePath);
   Require(package!=null&&package.name=="com.z3y.graphlit"&&package.version==Version,"Install the documented Graphlit 2.7.5 revision first");
   string full=CheckPath(path);string json=JsonUtility.ToJson(CreateGraph(),true)+"\n";
   CheckGraph(JsonUtility.FromJson<Graph>(json));
   var bytes=new UTF8Encoding(false).GetBytes(json);
   if(File.Exists(full))Require(File.ReadAllBytes(full).SequenceEqual(bytes),"Existing graph differs; refusing to overwrite");
   else using(var stream=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.Write(bytes,0,bytes.Length);
   var shader=ImportShader(path);string identity=Identity(shader);CheckExternalReader(path);
   Require(Identity(ImportShader(path))==identity,"Shader identity changed on reimport");
   CheckExternalReader(path);Require(File.ReadAllBytes(full).SequenceEqual(bytes),"Graph changed during import");
   Debug.Log("UnityMT Graphlit probe PASS: serialized graph round-trip, shader properties, synchronous reimport identity "+identity+"; pipeline="+(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name??"Built-in"));
  }
  // -executeMethod UnityMT.GraphlitProbe.RunBatch --graphlit-output Assets/<folder>/GraphlitProbe.graphlit
  public static void RunBatch(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--graphlit-output");
   Require(i>=0&&i+1<args.Length,"Missing --graphlit-output");
   GenerateAndValidate(args[i+1]);
  }
 }
}
