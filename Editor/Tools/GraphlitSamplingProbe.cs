using System;
using System.Linq;
using UnityEngine;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // Synthetic backend contract only. The sampler is deliberately carried by a
  // second texture property; this is NOT an MT sampler-state reconstruction.
  const string SampleTexture="_MTProbeTexture",SampleSampler="_MTProbeSamplerCarrier",SampleScale="_MTProbeUVScale",SampleOffset="_MTProbeUVOffset";
  [Serializable] sealed class UVSettings {public int _uv,_channels=2;}
  [Serializable] sealed class SamplingSettings {public bool autoKeyword=false;}
  static Graph SamplingGraph(){
   const string key="UnityMT.SyntheticSampling.v1";
   string Id(string role)=>StableId(key,role);
   Property Prop(string name,int type,string value)=>new Property{guid=Id("property:"+name),referenceName=name,displayName=name,type=type,_value=value};
   Node Make(string role,string type,int x,int y,string data,params Edge[] links)=>new Node{guid=Id(role),type="Graphlit."+type,x=x,y=y,data=data,connections=links};
   Edge Link(Node n,int output,int input)=>new Edge{node=n.guid,a=output,b=input};
   Node Ref(Property prop,string type,int x,int y)=>Make("node:"+prop.referenceName,type,x,y,JsonUtility.ToJson(new PropertyRef{_ref=prop.guid}));
   var texture=Prop(SampleTexture,7,"white");var carrier=Prop(SampleSampler,7,"white");
   var scale=Prop(SampleScale,2,"(1, 1, 0, 0)");var offset=Prop(SampleOffset,2,"(0, 0, 0, 0)");
   var tex=Ref(texture,"Texture2DPropertyNode",-1000,0);var sam=Ref(carrier,"Texture2DPropertyNode",-1000,180);
   var uv=Make("uv","UVNode",-1000,360,JsonUtility.ToJson(new UVSettings{_uv=1}));
   var scaleNode=Ref(scale,"Float2PropertyNode",-1000,520);var offsetNode=Ref(offset,"Float2PropertyNode",-1000,680);
   var mul=Make("uvscale","MultiplyNode",-730,360,"",Link(uv,0,0),Link(scaleNode,0,1));
   var add=Make("uvoffset","AddNode",-460,360,"",Link(mul,2,0),Link(offsetNode,0,1));
   var lod=Make("lod","FloatNode",-460,560,JsonUtility.ToJson(new ScalarLiteral{_value=1f}));
   var bias=Make("bias","FloatNode",-460,720,JsonUtility.ToJson(new ScalarLiteral{_value=-.5f}));
   string sampling=JsonUtility.ToJson(new SamplingSettings());
   var regular=Make("sample","SampleTexture2DNode",-170,0,sampling,Link(add,2,0),Link(tex,0,1),Link(sam,1,8));
   var level=Make("samplelod","SampleTexture2DLodNode",-170,260,sampling,Link(add,2,0),Link(tex,0,1),Link(sam,1,8),Link(lod,0,9));
   var biased=Make("samplebias","SampleTexture2DBiasNode",-170,520,sampling,Link(add,2,0),Link(tex,0,1),Link(sam,1,8),Link(bias,0,10));
   var sum=Make("sum","AddNode",120,100,"",Link(regular,2,0),Link(level,2,1));
   var total=Make("total","AddNode",390,300,"",Link(sum,2,0),Link(biased,2,1));
   var output=Make("output","LitTemplate",660,300,"{}",Link(total,2,9));
   return new Graph{data=new Data{shaderName="UnityMT/Generated/GraphlitSamplingProbe",properties=new[]{texture,carrier,scale,offset}},nodes=new[]{tex,sam,uv,scaleNode,offsetNode,mul,add,lod,bias,regular,level,biased,sum,total,output}};
  }
  static void CheckSamplingGraph(Graph graph){
   Require(graph.nodes.Length==15&&graph.nodes.Select(n=>n.guid).Distinct().Count()==15&&graph.data.properties.Length==4,"Unexpected sampling graph shape");
   var texture=graph.data.properties.Single(p=>p.referenceName==SampleTexture);
   var carrier=graph.data.properties.Single(p=>p.referenceName==SampleSampler);
   Node PropertyNode(Property prop)=>graph.nodes.Single(n=>n.type=="Graphlit.Texture2DPropertyNode"&&JsonUtility.FromJson<PropertyRef>(n.data)._ref==prop.guid);
   var tex=PropertyNode(texture);var sam=PropertyNode(carrier);
   var uv=graph.nodes.Single(n=>n.type=="Graphlit.UVNode");
   var uvSettings=JsonUtility.FromJson<UVSettings>(uv.data);Require(uvSettings._uv==1&&uvSettings._channels==2,"Explicit synthetic UV1 mismatch");
   var samples=graph.nodes.Where(n=>n.type.StartsWith("Graphlit.SampleTexture2D",StringComparison.Ordinal)).ToArray();
   Require(samples.Length==3,"Missing sample methods");
   foreach(var node in samples){
    Require(node.connections.Single(c=>c.b==1).node==tex.guid&&node.connections.Single(c=>c.b==1).a==0,"Texture connection");
    Require(node.connections.Single(c=>c.b==8).node==sam.guid&&node.connections.Single(c=>c.b==8).a==1,"Independent sampler connection");
    Require(graph.nodes.Single(n=>n.guid==node.connections.Single(c=>c.b==0).node).type=="Graphlit.AddNode","Explicit UV expression missing");
    Require(!JsonUtility.FromJson<SamplingSettings>(node.data).autoKeyword,"Auto keyword enabled");
    if(node.type=="Graphlit.SampleTexture2DLodNode")Require(node.connections.Any(c=>c.b==9),"LOD missing");
    if(node.type=="Graphlit.SampleTexture2DBiasNode")Require(node.connections.Any(c=>c.b==10),"Bias missing");
   }
  }
  static void CheckSamplingMaterial(Material material){
   // Temporary test textures, deliberately different sampler settings.
   // Unity assignments are checked here, not actual GPU sampling results.
   var texture=new Texture2D(2,2,TextureFormat.RGBA32,true,true);
   var carrier=new Texture2D(2,2,TextureFormat.RGBA32,true,true);
   try{
    texture.name="Synthetic sample texture";texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Repeat;
    carrier.name="Synthetic sampler carrier";carrier.filterMode=FilterMode.Point;carrier.wrapMode=TextureWrapMode.Clamp;
    texture.SetPixels(new[]{Color.red,Color.green,Color.blue,Color.white});texture.Apply();
    carrier.SetPixels(new[]{Color.white,Color.white,Color.white,Color.white});carrier.Apply();
    material.SetTexture(SampleTexture,texture);material.SetTexture(SampleSampler,carrier);
    material.SetVector(SampleScale,new Vector4(2,3,0,0));material.SetVector(SampleOffset,new Vector4(.25f,.5f,0,0));
    Require(material.GetTexture(SampleTexture)==texture&&material.GetTexture(SampleSampler)==carrier,"Independent texture/sampler assignments failed");
    Require(material.GetVector(SampleScale).Equals(new Vector4(2,3,0,0))&&material.GetVector(SampleOffset).Equals(new Vector4(.25f,.5f,0,0)),"UV assignments failed");
   }finally{
    material.SetTexture(SampleTexture,null);material.SetTexture(SampleSampler,null);
    UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(carrier);
   }
  }
  public static void RunSamplingBatch(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--graphlit-output");Require(i>=0&&i+1<args.Length,"Missing --graphlit-output");
   var graph=SamplingGraph();CheckSamplingGraph(graph);
   Require(JsonUtility.ToJson(graph)==JsonUtility.ToJson(SamplingGraph()),"Nondeterministic sampling graph");
   ValidateGenerated(args[i+1],"GraphlitSamplingProbe.graphlit",graph,CheckSamplingMaterial);
   Debug.Log("UnityMT Graphlit sampling probe PASS: synthetic UV1 affine transform, explicit texture and sampler ports, ordinary/LOD/bias graph and property assignments. No rendered sampling or MT state equivalence asserted.");
  }
 }
}
