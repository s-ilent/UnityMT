using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // Only an explicitly selected float3 Lit input, not automatic original surface mapping.
  sealed class LoweredExpression {public Graph graph;public Dictionary<string,int[]> assignments;public Dictionary<string,MaterialOperation> textures;}
  [Serializable] sealed class ScalarLiteral {public float _value;}
  [Serializable] sealed class LegacyFunctionSettings {public string _code;public bool _useFile=false;}
  [Serializable] sealed class SwizzleSettings {public string swizzle;}
  static string StableId(string key,string role){
   using(var sha=SHA256.Create()){var bytes=sha.ComputeHash(Encoding.UTF8.GetBytes("UnityMT.Graphlit.v1|"+key+"|"+role));var id=new byte[16];Array.Copy(bytes,id,16);return new Guid(id).ToString();}
  }
  static string FloatNodeName(int components)=>components==1?"Float":"Float"+components.ToString(CultureInfo.InvariantCulture);
  static float FloatWord(int word){float f=BitConverter.Int32BitsToSingle(word);Require(!float.IsNaN(f)&&!float.IsInfinity(f),"Nonfinite literal/property");return f;}
  static string PropertyName(MaterialOperation op)=>"_MT_"+unchecked((uint)op.bufferHandle).ToString("x8",CultureInfo.InvariantCulture)+"_"+op.memberIndex.ToString(CultureInfo.InvariantCulture);

  // Read actual material graph rather than a stale tag or assumed primary UV.
  // Only the generator's canonical Lit subset qualifies. Unknown/custom nodes,
  // implicit sampling coordinates or edited/extended serialization fail closed.
  internal static int MaterialUVReads(UnityEditor.AssetImporters.AssetImportContext ctx,Material material){
   if(!material||!material.shader)return -1;
   var shader=material.shader;string materialPath=UnityEditor.AssetDatabase.GetAssetPath(material);
   string path=UnityEditor.AssetDatabase.GetAssetPath(shader);
   if(!string.IsNullOrEmpty(materialPath)&&materialPath!=ctx.assetPath&&materialPath.StartsWith("Assets/",StringComparison.Ordinal))ctx.DependsOnArtifact(materialPath);
   // Unity's built-in Standard variants use UV0 plus optional UV1 detail.
   // Do not generalize this to custom shaders with similar property names.
   if((path=="Resources/unity_builtin_extra"||path=="Library/unity default resources"||string.IsNullOrEmpty(path))&&(shader.name=="Standard"||shader.name=="Standard (Specular setup)")&&material.HasProperty("_UVSec")){
    float detail=material.GetFloat("_UVSec");
    if(detail==0)return BakeUVLayout.PairMask(0,"xy");
    if(detail==1)return BakeUVLayout.PairMask(0,"xy")|BakeUVLayout.PairMask(1,"xy");
    return -1;
   }
   if(string.IsNullOrEmpty(path)||!path.StartsWith("Assets/",StringComparison.Ordinal)||!path.EndsWith(".graphlit",StringComparison.Ordinal)||!shader.name.StartsWith("UnityMT/Generated/Surface_",StringComparison.Ordinal))return -1;
   ctx.DependsOnSourceAsset(path);ctx.DependsOnArtifact(path);
   try{
    var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackagePath);
    if(package==null||package.name!="com.z3y.graphlit"||package.version!=Version)return -1;
    var info=new System.IO.FileInfo(path);if(!info.Exists||info.Length>8*1024*1024)return -1;
    int reads=GraphUVReads(System.IO.File.ReadAllText(path),shader.name);
    if(reads>=0&&(reads&BakeUVLayout.LogicalSecondary)!=0&&(!material.HasProperty(BakeUVLayout.SecondaryBindingProperty)||material.GetFloat(BakeUVLayout.SecondaryBindingProperty)!=0f))return -1;
    if(reads>=0&&(reads&BakeUVLayout.RoleSecondary)!=0&&(!material.HasProperty(BakeUVLayout.RoleSecondaryProperty)||material.GetFloat(BakeUVLayout.RoleSecondaryProperty)!=4f))return -1;
    if(reads>=0&&(reads&BakeUVLayout.RoleExtend)!=0&&(!material.HasProperty(BakeUVLayout.RoleExtendProperty)||material.GetFloat(BakeUVLayout.RoleExtendProperty)!=4f))return -1;
    return reads;
   }catch(Exception e) when(e is System.IO.IOException||e is ArgumentException||e is UnauthorizedAccessException){return -1;}
  }
  static int GraphUVReads(string json,string shaderName){
   var graph=JsonUtility.FromJson<Graph>(json);
   if(graph?.data?.shaderName!=shaderName||graph.nodes==null||graph.nodes.Length==0||graph.nodes.Length>16384||graph.data.unlocked||JsonUtility.ToJson(graph,true)+"\n"!=json)return -1;
   if(graph.nodes.Any(n=>n==null||string.IsNullOrEmpty(n.guid)||string.IsNullOrEmpty(n.type)||n.connections==null)||graph.nodes.Select(n=>n.guid).Distinct().Count()!=graph.nodes.Length)return -1;
   var ids=new HashSet<string>(graph.nodes.Select(n=>n.guid),StringComparer.Ordinal);
   if(graph.nodes.Any(n=>n.connections.Any(c=>c==null||!ids.Contains(c.node))))return -1;
   if(graph.nodes.Count(n=>n.type=="Graphlit.LitTemplate")!=1)return -1;
   var allowed=new HashSet<string>(StringComparer.Ordinal){
    "VertexColorNode","SwizzleNode","AppendNode","FloatNode","FloatPropertyNode","Float2PropertyNode","Float3PropertyNode","Float4PropertyNode","Texture2DPropertyNode",
    "AddNode","SubtractNode","MultiplyNode","DivideNode","AbsNode","ACosNode","ASinNode","ATanNode","Atan2Node","CeilNode","ClampNode","CosNode","CrossNode","DistanceNode","DotNode","FloorNode","FmodNode","FracNode","LerpNode","MaxNode","MinNode","NormalizeNode","PowNode","RoundNode","SaturateNode","SinNode","SmoothstepNode","SqrtNode","StepNode","TanNode"
   };
   // A single exact binding property may feed only our own logical coordinate
   // nodes. No arbitrary HLSL is certified as a rebindable material.
   var recognized=new HashSet<Node>();
   int mask=0;
   foreach(var spec in new[]{
    (name:BakeUVLayout.SecondaryBindingProperty,code:BakeUVLayout.SecondaryBindingHlsl,value:"0",bit:BakeUVLayout.LogicalSecondary),
    (name:BakeUVLayout.RoleSecondaryProperty,code:BakeUVLayout.RoleSecondaryHlsl,value:"4",bit:BakeUVLayout.RoleSecondary),
    (name:BakeUVLayout.RoleExtendProperty,code:BakeUVLayout.RoleExtendHlsl,value:"4",bit:BakeUVLayout.RoleExtend)}){
   var logical=graph.nodes.Where(n=>n.type=="Graphlit.CustomFunctionNode"&&n.data==JsonUtility.ToJson(new LegacyFunctionSettings{_code=spec.code})).ToArray();
   var bindingProps=graph.data.properties?.Where(p=>p!=null&&p.referenceName==spec.name).ToArray();
   if(bindingProps==null||bindingProps.Length!=(logical.Length>0?1:0))return -1;
   if(logical.Length>0){
    var prop=bindingProps[0];
    if(string.IsNullOrEmpty(prop.guid)||prop.type!=1||prop.declaration!=0||prop._value!=spec.value||graph.data.properties.Count(p=>p!=null&&p.guid==prop.guid)!=1)return -1;
    var propertyNodes=graph.nodes.Where(n=>n.type=="Graphlit.FloatPropertyNode"&&n.data==JsonUtility.ToJson(new PropertyRef{_ref=prop.guid})).ToArray();
    if(propertyNodes.Length!=1||propertyNodes[0].connections.Length!=0)return -1;
    string id=propertyNodes[0].guid;
    if(logical.Any(n=>n.connections.Length!=1||n.connections[0].node!=id||n.connections[0].a!=0||n.connections[0].b!=0))return -1;
    if(graph.nodes.Any(n=>!logical.Contains(n)&&n.connections.Any(c=>c.node==id)))return -1;
    var logicalIds=new HashSet<string>(logical.Select(n=>n.guid),StringComparer.Ordinal);
    if(graph.nodes.Any(n=>n.connections.Any(c=>logicalIds.Contains(c.node)&&c.a!=99)))return -1;
    // The property GUID may not be referenced by another typed property node.
    if(graph.nodes.Any(n=>n!=propertyNodes[0]&&n.type.EndsWith("PropertyNode",StringComparison.Ordinal)&&JsonUtility.FromJson<PropertyRef>(n.data)?._ref==prop.guid))return -1;
    mask|=spec.bit;foreach(var node in logical)recognized.Add(node);
   }
   }
   foreach(var node in graph.nodes){
    if(node.type=="Graphlit.UVNode"){
     var uv=JsonUtility.FromJson<UVSettings>(node.data);
     if(uv==null||uv._uv<0||uv._uv>3||(uv._channels!=2&&uv._channels!=4)||node.connections.Length!=0||JsonUtility.ToJson(uv)!=node.data)return -1;
     mask|=BakeUVLayout.PairMask(uv._uv,"xy");
     if(uv._channels==4)mask|=BakeUVLayout.PairMask(uv._uv,"zw");
    }else if(recognized.Contains(node)){
     // All implicit UV arguments and the binding selector are accounted for above.
    }else if(node.type=="Graphlit.LitTemplate"){
     if(node.data!="{}"||node.connections.Any(c=>MaterialSurfacePlan.PortWidth(c.b)==0))return -1;
    }else if(node.type=="Graphlit.SampleTexture2DNode"||node.type=="Graphlit.SampleTexture2DLodNode"||node.type=="Graphlit.SampleTexture2DBiasNode"){
     if(node.data!=JsonUtility.ToJson(new SamplingSettings())||node.connections.Count(c=>c.b==0)!=1||node.connections.Count(c=>c.b==1)!=1||node.connections.Count(c=>c.b==8)!=1)return -1;
    }else if(string.IsNullOrEmpty(node.type)||!node.type.StartsWith("Graphlit.",StringComparison.Ordinal)||!allowed.Contains(node.type.Substring(9)))return -1;
   }
   return mask;
  }
  static LoweredExpression Lower(MaterialOperationExpression e,int litPort,string shaderName){
   Require(e!=null&&e.expressionKey?.Length==64&&e.expressionKey.All(Uri.IsHexDigit)&&e.operations!=null&&e.operations.Length>0&&e.operations.Length<=256&&e.root==e.operations.Length-1,"Unresolved or invalid expression");
   Require((litPort==3||litPort==9)&&e.operations[e.root]?.components==3,"Only explicit float3 albedo/emission inputs supported");
   return LowerOperations(e.operations,new[]{new MaterialSurfaceRoot{port=litPort,operation=e.root}},e.expressionKey+"|"+litPort.ToString(CultureInfo.InvariantCulture),shaderName);
  }
  static LoweredExpression LowerOperations(MaterialOperation[] operations,MaterialSurfaceRoot[] roots,string key,string shaderName,string lighting="ModernLit"){
   Require(operations!=null&&operations.Length>0&&operations.Length<=4096&&roots!=null&&roots.Length>0&&roots.Select(r=>r.port).Distinct().Count()==roots.Length,"Invalid composed graph");
   var nodes=new List<Node>();var props=new List<Property>();var assignments=new Dictionary<string,int[]>(StringComparer.Ordinal);
   var textures=new Dictionary<string,MaterialOperation>(StringComparer.Ordinal);
   var outputs=new (string guid,int port)[operations.Length];
   var widths=new int[operations.Length];var depths=new int[operations.Length];
   Node Make(string role,string type,int x,int y,string data,params Edge[] edges)=>new Node{guid=StableId(key,role),type="Graphlit."+type,x=x,y=y,data=data,connections=edges};
   Edge Link((string guid,int port) src,int input)=>new Edge{node=src.guid,a=src.port,b=input};
   for(int i=0;i<operations.Length;i++){
    var op=operations[i];Require(op!=null&&op.components>=1&&op.components<=4&&op.inputs!=null,"Invalid operation shape");widths[i]=op.components;
    string role="op:"+i.ToString(CultureInfo.InvariantCulture);
    Node node;int output=0;
    if(op.kind=="ContextInput"||op.kind=="ArgumentInput")throw new InvalidOperationException("Original symbolic input requires an explicit producer binding; no default is inferred");
    if(op.kind=="VertexColor"){
     Require(op.components==4&&op.inputs.Length==0,"Invalid explicit vertex color");
     node=Make(role,"VertexColorNode",-900,i*160,"{}");
    }else if(op.kind=="SourceUV1"||op.kind=="UVSecondaryRole"||op.kind=="UVExtendRole"){
     Require(lighting=="ModernLit"&&op.components==2&&op.inputs.Length==0,"Invalid logical coordinate");
     bool raw=op.kind=="SourceUV1",secondary=op.kind=="UVSecondaryRole";
     string name=raw?BakeUVLayout.SecondaryBindingProperty:secondary?BakeUVLayout.RoleSecondaryProperty:BakeUVLayout.RoleExtendProperty;
     string code=raw?BakeUVLayout.SecondaryBindingHlsl:secondary?BakeUVLayout.RoleSecondaryHlsl:BakeUVLayout.RoleExtendHlsl;
     string selectorRole=raw?"logical-secondary-selector":op.kind+"-selector";
     string pid=StableId(key,"property:"+name),selectorId=StableId(key,selectorRole);
     if(!assignments.ContainsKey(name)){
      assignments.Add(name,new[]{raw?0:BitConverter.SingleToInt32Bits(4f)});
      props.Add(new Property{guid=pid,referenceName=name,displayName=raw?"Source Secondary UV Binding":op.kind+" Binding",type=1,_value=raw?"0":"4"});
      nodes.Add(Make(selectorRole,"FloatPropertyNode",-1160,i*160,JsonUtility.ToJson(new PropertyRef{_ref=pid})));
     }
     node=Make(role,"CustomFunctionNode",-900,i*160,JsonUtility.ToJson(new LegacyFunctionSettings{_code=code}),Link((selectorId,0),0));output=99;depths[i]=1;
    }else if(op.kind=="UVPackedZW"){
     Require(op.components==2&&op.uvChannel>=0&&op.uvChannel<=3&&op.inputs.Length==0,"Invalid packed UV binding");
     var uv4=Make(role+":uv4","UVNode",-1160,i*160,JsonUtility.ToJson(new UVSettings{_uv=op.uvChannel,_channels=4}));nodes.Add(uv4);
     node=Make(role,"SwizzleNode",-900,i*160,JsonUtility.ToJson(new SwizzleSettings{swizzle="zw"}),Link((uv4.guid,0),0));output=1;depths[i]=1;
    }else if(op.kind=="UV"){
     Require(op.components==2&&op.uvChannel>=0&&op.uvChannel<=3&&op.inputs.Length==0,"Invalid explicit UV");
     node=Make(role,"UVNode",-900,i*160,JsonUtility.ToJson(new UVSettings{_uv=op.uvChannel}));
    }else if(op.kind=="UnitySH"){
     Require(op.inputs.Length==1&&op.inputs[0]>=0&&op.inputs[0]<i&&widths[op.inputs[0]]==3&&op.components==3,"Invalid Unity SH normal");
     depths[i]=1+depths[op.inputs[0]];
     node=Make(role,"CustomFunctionNode",-900+depths[i]*270,i*160,JsonUtility.ToJson(new LegacyFunctionSettings{_code=LegacyLightingEquations.UnityAmbientHlsl}),Link(outputs[op.inputs[0]],0));output=99;
    }else if(op.kind=="NormalAG"||op.kind=="NormalAGPC"||op.kind=="NormalAGPCFloor"){
     Require(op.inputs.Length==1&&op.inputs[0]>=0&&op.inputs[0]<i&&widths[op.inputs[0]]==4&&op.components==3,"Invalid AG normal input");
     // The existing conventional preview remains byte-identical. PC options
     // explicitly subtract the recovered bias BEFORE scaling. Floor mode
     // represents the observed program 1504 Z guard (algebraically max(q,1e-4)).
     bool pc=op.kind!="NormalAG",floor=op.kind=="NormalAGPCFloor";
     int x=-900+depths[op.inputs[0]]*270,y=i*160;
     var ag=Make(role+":ag","SwizzleNode",x+270,y,JsonUtility.ToJson(new SwizzleSettings{swizzle="wy"}),Link(outputs[op.inputs[0]],0));nodes.Add(ag);
     var two=Make(role+":two","FloatNode",x+270,y+120,JsonUtility.ToJson(new ScalarLiteral{_value=2f}));nodes.Add(two);
     var one=Make(role+":one","FloatNode",x+270,y+200,JsonUtility.ToJson(new ScalarLiteral{_value=1f}));nodes.Add(one);
     var two2=Make(role+":two2","AppendNode",x+540,y+120,"",Link((two.guid,0),0),Link((two.guid,0),1));nodes.Add(two2);
     var one2=Make(role+":one2","AppendNode",x+540,y+200,"",Link((one.guid,0),0),Link((one.guid,0),1));nodes.Add(one2);
     Node xy;
     if(pc){
      // Reuse the scalar/vector slots above without leaving dead graph nodes.
      one.data=JsonUtility.ToJson(new ScalarLiteral{_value=127f/255f});
      var centered=Make(role+":centered","SubtractNode",x+810,y,"",Link((ag.guid,1),0),Link((one2.guid,6),1));nodes.Add(centered);
      xy=Make(role+":xy","MultiplyNode",x+1080,y,"",Link((centered.guid,2),0),Link((two2.guid,6),1));nodes.Add(xy);
      one=Make(role+":unit","FloatNode",x+1350,y+320,JsonUtility.ToJson(new ScalarLiteral{_value=1f}));nodes.Add(one);
     }else{
      var mul=Make(role+":mul","MultiplyNode",x+810,y,"",Link((ag.guid,1),0),Link((two2.guid,6),1));nodes.Add(mul);
      xy=Make(role+":xy","SubtractNode",x+1080,y,"",Link((mul.guid,2),0),Link((one2.guid,6),1));nodes.Add(xy);
     }
     var dot=Make(role+":dot","DotNode",x+1350,y,"",Link((xy.guid,2),0),Link((xy.guid,2),1));nodes.Add(dot);
     var sat=Make(role+":sat","SaturateNode",x+1620,y,"",Link((dot.guid,2),0));nodes.Add(sat);
     var rem=Make(role+":rem","SubtractNode",x+1890,y,"",Link((one.guid,0),0),Link((sat.guid,1),1));nodes.Add(rem);
     var zInput=rem;
     if(floor){
      var minimum=Make(role+":minimum","FloatNode",x+1890,y+120,JsonUtility.ToJson(new ScalarLiteral{_value=0.0001f}));nodes.Add(minimum);
      zInput=Make(role+":floor","MaxNode",x+2160,y,"",Link((rem.guid,2),0),Link((minimum.guid,0),1));nodes.Add(zInput);
     }
     var z=Make(role+":z","SqrtNode",x+(floor?2430:2160),y,"",Link((zInput.guid,2),0));nodes.Add(z);
     var sx=Make(role+":x","SwizzleNode",x+1350,y+120,JsonUtility.ToJson(new SwizzleSettings{swizzle="x"}),Link((xy.guid,2),0));nodes.Add(sx);
     var sy=Make(role+":y","SwizzleNode",x+1350,y+240,JsonUtility.ToJson(new SwizzleSettings{swizzle="y"}),Link((xy.guid,2),0));nodes.Add(sy);
     depths[i]=depths[op.inputs[0]]+(floor?10:9);
     node=Make(role,"AppendNode",x+(floor?2700:2430),y,"",Link((sx.guid,1),0),Link((sy.guid,1),1),Link((z.guid,1),2));output=5;
    }else if(op.kind=="Swizzle"){
     Require(op.inputs.Length==1&&op.inputs[0]>=0&&op.inputs[0]<i&&MaterialSurfacePlan.SwizzleValid(op.swizzle,widths[op.inputs[0]])&&op.swizzle.Length==op.components,"Invalid explicit swizzle");
     depths[i]=1+depths[op.inputs[0]];node=Make(role,"SwizzleNode",-900+depths[i]*270,i*160,JsonUtility.ToJson(new SwizzleSettings{swizzle=op.swizzle}),Link(outputs[op.inputs[0]],0));output=1;
    }else if(op.kind=="Sample2D"){
     Require(MaterialSurfacePlan.SampleWidth(op.samplePort)==op.components&&op.textureIndex>=0&&!string.IsNullOrEmpty(op.texturePath)&&op.samplerHandle!=0&&op.inputs.All(x=>x>=0&&x<i),"Invalid texture sampling operation");
     bool regular=op.sampleMethod==96;Require(regular||op.sampleMethod==97||op.sampleMethod==101,"Unsupported sampling method");
     Require(op.inputs.Length==(regular?1:2)&&widths[op.inputs[0]]==2&&(regular||widths[op.inputs[1]]==1),"Invalid sample arguments");
     string name="_MTTex_"+unchecked((uint)op.textureHandle).ToString("x8",CultureInfo.InvariantCulture);
     string pid=StableId(key,"property:"+name);
     if(textures.TryGetValue(name,out var prior))Require(prior.textureIndex==op.textureIndex&&prior.texturePath==op.texturePath,"Conflicting original texture assignments");
     else{textures.Add(name,op);props.Add(new Property{guid=pid,referenceName=name,displayName=name,type=7,_value="white"});}
     // Explicit approximation uses the texture's own sampler. No original sampler
     // state is synthesized or written into an imported Unity texture.
     var tex=Make(role+":texture","Texture2DPropertyNode",-1160,i*160,JsonUtility.ToJson(new PropertyRef{_ref=pid}));nodes.Add(tex);
     depths[i]=1+op.inputs.Max(x=>depths[x]);
     var links=new List<Edge>{Link(outputs[op.inputs[0]],0),Link((tex.guid,0),1),Link((tex.guid,1),8)};
     if(!regular)links.Add(Link(outputs[op.inputs[1]],op.sampleMethod==101?9:10));
     node=Make(role,regular?"SampleTexture2DNode":op.sampleMethod==101?"SampleTexture2DLodNode":"SampleTexture2DBiasNode",-900+depths[i]*270,i*160,JsonUtility.ToJson(new SamplingSettings()),links.ToArray());output=op.samplePort;
    }else if(op.kind=="Property"){
     Require(op.inputs.Length==0&&op.memberIndex>=0&&op.words?.Length==op.components,"Invalid property");
     foreach(int w in op.words)FloatWord(w);
     string name=PropertyName(op);string pid=StableId(key,"property:"+name);
     if(assignments.TryGetValue(name,out var previous)){Require(previous.SequenceEqual(op.words),"Conflicting property values");Require(props.Single(p=>p.referenceName==name).type==op.components,"Conflicting property widths");}
     else{assignments.Add(name,(int[])op.words.Clone());props.Add(new Property{guid=pid,referenceName=name,displayName=name,type=op.components,_value=op.components==1?"0":"(0, 0, 0, 0)"});}
     node=Make(role,FloatNodeName(op.components)+"PropertyNode",-900,i*160,JsonUtility.ToJson(new PropertyRef{_ref=pid}));
    }else if(op.kind=="Literal"){
     Require(op.inputs.Length==0&&op.words?.Length==op.components,"Invalid literal");
     var links=new Edge[op.components];Node scalar=null;
     for(int c=0;c<op.components;c++){
      float f=FloatWord(op.words[c]);string payload=JsonUtility.ToJson(new ScalarLiteral{_value=f});
      Require(BitConverter.SingleToInt32Bits(JsonUtility.FromJson<ScalarLiteral>(payload)._value)==op.words[c],"Literal JSON changes original bits");
      scalar=Make(role+":scalar:"+c.ToString(CultureInfo.InvariantCulture),"FloatNode",-1160,i*160+c*38,payload);nodes.Add(scalar);links[c]=Link((scalar.guid,0),c);
     }
     if(op.components==1){outputs[i]=(scalar.guid,0);continue;}
     node=Make(role,"AppendNode",-900,i*160,"",links);output=op.components==2?6:op.components==3?5:4;
    }else if(op.intrinsicCode>=0){
     Require(op.inputs.Length>=1&&op.inputs.Length<=3&&op.inputs.All(x=>x>=0&&x<i),"Invalid intrinsic operands");
     Require(MaterialOperationGraph.Intrinsic(op.intrinsicCode,op.inputs.Select(x=>widths[x]).ToArray(),out var kind,out int width)&&kind==op.kind&&width==op.components,"Unsupported intrinsic overload");
     depths[i]=1+op.inputs.Max(x=>depths[x]);
     node=Make(role,kind+"Node",-900+depths[i]*270,i*160,"",op.inputs.Select((x,j)=>Link(outputs[x],j)).ToArray());
     // Passthrough unary output=1; binary expression output=2; Clamp/Lerp output=3.
     output=op.inputs.Length;
    }else if(op.kind=="Parameter"||op.kind=="ContextBinding"||op.kind=="ArgumentBinding"||op.kind=="LocalRead"||op.kind=="LocalWrite"){
     Require((op.kind=="Parameter"||op.kind=="ArgumentBinding"?op.parameterIndex>=0:op.kind=="ContextBinding"?op.contextParameterIndex>=0&&op.memberIndex>=0:op.localIndex>=0&&op.localDeclarationOffset>=0)&&op.inputs.Length==1&&op.inputs[0]>=0&&op.inputs[0]<i&&widths[op.inputs[0]]==op.components,"Invalid parameter binding");
     outputs[i]=outputs[op.inputs[0]];depths[i]=depths[op.inputs[0]];continue;
    }else if(op.kind=="Construct"){
     Require(op.components>=2&&op.inputs.Length>=1&&op.inputs.Length<=4&&op.inputs.All(x=>x>=0&&x<i)&&op.inputs.Sum(x=>widths[x])==op.components,"Invalid vector constructor operands");
     if(op.inputs.Length==1){outputs[i]=outputs[op.inputs[0]];depths[i]=depths[op.inputs[0]];continue;}
     depths[i]=1+op.inputs.Max(x=>depths[x]);
     var links=new List<Edge>();int slot=0;
     foreach(int x in op.inputs){
      if(widths[x]==1){links.Add(Link(outputs[x],slot++));continue;}
      for(int j=0;j<widths[x];j++){
       var part=Make(role+":component:"+slot.ToString(CultureInfo.InvariantCulture),"SwizzleNode",-900+depths[i]*270-150,i*160+slot*45,JsonUtility.ToJson(new SwizzleSettings{swizzle="xyzw"[j].ToString()}),Link(outputs[x],0));
       nodes.Add(part);links.Add(Link((part.guid,1),slot++));
      }
     }
     node=Make(role,"AppendNode",-900+depths[i]*270,i*160,"",links.ToArray());
     output=op.components==2?6:op.components==3?5:4;
    }else{
     Require(op.kind=="Add"||op.kind=="Subtract"||op.kind=="Multiply"||op.kind=="Divide","Unsupported operation "+op.kind);
     Require(op.inputs.Length==2&&op.inputs.All(x=>x>=0&&x<i)&&op.inputs.All(x=>widths[x]==op.components||widths[x]==1)&&op.inputs.Max(x=>widths[x])==op.components,"Invalid arithmetic operands");
     depths[i]=1+Math.Max(depths[op.inputs[0]],depths[op.inputs[1]]);
     // Explicit scalar broadcast avoids relying on Graphlit's implicit truncation.
     var links=new Edge[2];
     for(int j=0;j<2;j++){
      int x=op.inputs[j];var src=outputs[x];
      if(widths[x]==1&&op.components>1){
       var splat=Make(role+":splat:"+j.ToString(CultureInfo.InvariantCulture),"AppendNode",-900+depths[i]*270-160,i*160+j*70,"",Enumerable.Range(0,op.components).Select(k=>Link(src,k)).ToArray());
       nodes.Add(splat);src=(splat.guid,op.components==2?6:op.components==3?5:4);
      }
      links[j]=Link(src,j);
     }
     node=Make(role,op.kind+"Node",-900+depths[i]*270,i*160,"",links);output=2;
    }
    nodes.Add(node);outputs[i]=(node.guid,output);
   }
   Require(roots.All(r=>r.operation>=0&&r.operation<operations.Length&&MaterialSurfacePlan.OutputWidth(lighting,r.port)==widths[r.operation]),"Invalid surface roots");
   var reachable=new HashSet<int>();var todo=new Stack<int>(roots.Select(r=>r.operation));while(todo.Count>0){int i=todo.Pop();if(reachable.Add(i))foreach(int x in operations[i].inputs)todo.Push(x);}
   Require(reachable.Count==operations.Length,"Disconnected operations");
   int endX=-900+(roots.Max(r=>depths[r.operation])+1)*270,endY=roots.Max(r=>r.operation)*160;
   if(lighting=="LegacyDirectPreview"||lighting=="LegacyForwardPreview"){
    bool forward=lighting=="LegacyForwardPreview";
    var ids=forward?new[]{3,10,14,100,101,102,9,105,106,107,108}:new[]{3,10,14,100,101,102,9,103,104};
    var links=ids.Select((port,j)=>Link(outputs[roots.Single(r=>r.port==port).operation],j)).ToArray();
    var light=Make("legacy:direct","CustomFunctionNode",endX,endY,JsonUtility.ToJson(new LegacyFunctionSettings{_code=forward?LegacyLightingEquations.ForwardPreviewHlsl:LegacyLightingEquations.DirectPreviewHlsl}),links);
    nodes.Add(light);
    var targetLinks=new List<Edge>{Link((light.guid,99),3)};
    targetLinks.AddRange(roots.Where(r=>r.port==4||r.port==5).Select(r=>Link(outputs[r.operation],r.port)));
    // Unlit avoids a second BRDF. Custom lighting enables Graphlit light passes
    // for the Unity-driven variant; neither variant claims MT light traversal.
    nodes.Add(Make("output","UnlitTemplate",endX+330,endY,forward?"{\"_customLighting\":true}":"{}",targetLinks.ToArray()));
   }else nodes.Add(Make("output","LitTemplate",endX,endY,"{}",roots.OrderBy(r=>r.port).Select(r=>Link(outputs[r.operation],r.port)).ToArray()));
   return new LoweredExpression{graph=new Graph{data=new Data{shaderName=shaderName,properties=props.OrderBy(x=>x.referenceName,StringComparer.Ordinal).ToArray()},nodes=nodes.ToArray()},assignments=assignments,textures=textures};
  }

  // Synthetic source/selection graph, no retail MFX claims. Exercise the actual G02 builder.
  static MaterialOperationExpression SyntheticExpression(float first,bool expanded=false){
   const string sha="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
   var shape=new ShaderNamedDescriptor{declaredClass=3,declaredData=1,declaredColumns=3,declaredRows=1,declaredElements=1};
   var buffer=new ShaderPackageRecord{name="SyntheticBuffer",slot=1,handleWord=0x101001,typeCode=0,constantWordCount=3,members=new[]{new ShaderPackageMember{name="SyntheticRGB",shapeCandidate=true,wordCount=3,typeWord=0x100131}}};
   var obj=new ShaderPackageRecord{name="SyntheticOutput",slot=2,handleWord=0x102002,typeCode=2,function=new ShaderFunctionRecord{firstDescriptor=shape}};
   // ((property * literal0) + literal1 - literal2) / literal3.
   var tokens=new List<ShaderAstToken>{new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0,operandCount=0}};
   var immediate=new List<int>();var operands=new List<int>();
   int[] operators={42,43,45,47};
   float[][] literals={new[]{.125f,.5f,.75f},new[]{.25f,.125f,.5f},new[]{.0625f,.25f,.125f},new[]{2f,4f,8f}};
   for(int i=0;i<4;i++){
    tokens.Add(new ShaderAstToken{typeCode=4,classType=3,dataType=1,columnCount=3,rowCount=1,immediateWordIndex=immediate.Count,immediateWordCount=3,operandCount=0});
    immediate.AddRange(literals[i].Select(BitConverter.SingleToInt32Bits));
    tokens.Add(new ShaderAstToken{typeCode=2,operatorCode=operators[i],argumentCount=0,operandCount=2,firstOperand=operands.Count});
    operands.Add(2*i+1);operands.Add(2*i+2);
   }
   if(expanded){
    // Replace the original chain with scalar / (property + float3(a,b,c)).
    // Scalar on the left deliberately exercises noncommutative operand order.
    tokens.Clear();immediate.Clear();operands.Clear();
    void Scalar(float value){tokens.Add(new ShaderAstToken{typeCode=4,classType=2,dataType=1,columnCount=1,rowCount=1,immediateWordIndex=immediate.Count,immediateWordCount=1,operandCount=0});immediate.Add(BitConverter.SingleToInt32Bits(value));}
    Scalar(2f);
    tokens.Add(new ShaderAstToken{typeCode=1,recordSlot=1,memberIndex=0,operandCount=0});
    Scalar(.125f);Scalar(.5f);Scalar(.75f);
    tokens.Add(new ShaderAstToken{typeCode=10,classType=3,dataType=1,columnCount=3,rowCount=1,argumentCount=3,operandCount=3,firstOperand=0});operands.AddRange(new[]{3,4,5});
    tokens.Add(new ShaderAstToken{typeCode=2,operatorCode=43,operandCount=2,firstOperand=3});operands.AddRange(new[]{2,6});
    tokens.Add(new ShaderAstToken{typeCode=2,operatorCode=47,operandCount=2,firstOperand=5});operands.AddRange(new[]{1,7});
   }
   var ast=new ShaderAstSourceGraph{statements=new[]{new ShaderAstStatement{typeCode=1,childIndices=new[]{2}},new ShaderAstStatement{typeCode=11,parentIndex=1,childIndices=new[]{3}},new ShaderAstStatement{typeCode=3,parentIndex=2,firstToken=0,tokenCount=tokens.Count,expressionRoots=new[]{tokens.Count}}},tokens=tokens.ToArray(),immediateWords=immediate.ToArray(),operandTokenIndices=operands.ToArray()};
   var fn=new ShaderPackageRecord{name="SyntheticFunction",slot=3,handleWord=0x103003,typeCode=2,function=new ShaderFunctionRecord{ast=ast,firstDescriptor=shape}};
   var package=new ShaderPackageSourceGraph{records=new[]{buffer,obj,fn}};
   var c=new MaterialSourceCommand{index=0,kind=0,slot=2,thirdWord=obj.handleWord,valueWord=fn.handleWord,pcShaderObjectName=obj.name,pcFunctionSelectionName=fn.name};
   var b=new MaterialSourceCommand{index=1,kind=1,slot=1,thirdWord=buffer.handleWord,pcShaderObjectName=buffer.name,constantSpanIndex=0};
   var selection=new MaterialShaderSelection{commandIndex=0,objectName=obj.name,selectionName=fn.name,objectHandle=obj.handleWord,selectionHandle=fn.handleWord,objectSlot=2,selectionSlot=3,status="Exact object and selection handles"};
   var values=new[]{first,2f,3f};var words=values.Select(BitConverter.SingleToInt32Bits).ToArray();
   var member=new MaterialSourceMember{name="SyntheticRGB",componentCount=3,words=(int[])words.Clone(),finiteFloats=values};
   var rec=new MaterialSourceRecord{index=0,commands=new[]{c,b},declaredCommandCount=2,candidateConstants=new[]{new MaterialSourceSpan{length=12,words=words,pcMembers=new[]{member}}},shaderSelectionGraph=new MaterialShaderSelectionGraph{selections=new[]{selection}}};
   var source=new MaterialSourceGraph{shaderPackageSha256=sha,records=new[]{rec}};
   return MaterialOperationGraph.Build(source,rec,package,sha).expressions.Single();
  }
  public static void GenerateAndValidateExpression(string path){
   const string name="UnityMT/Generated/GraphlitExpressionProbe";
   var first=Lower(SyntheticExpression(1f),9,name);var second=Lower(SyntheticExpression(4f),9,name);
   void Reject(MaterialOperationExpression expr,int port,string label){try{Lower(expr,port,name);}catch(InvalidOperationException){return;}throw new InvalidOperationException(label);}
   var invalid=SyntheticExpression(1f);invalid.expressionKey=null;Reject(invalid,9,"Unresolved expression accepted");
   invalid=SyntheticExpression(1f);invalid.operations[2].inputs=new[]{2,1};Reject(invalid,9,"Forward/cyclic operand accepted");
   invalid=SyntheticExpression(1f);invalid.operations[1].words[0]=0x7fc00000;Reject(invalid,9,"Nonfinite literal accepted");
   Reject(SyntheticExpression(1f),4,"Unsupported surface port accepted");
   Require(JsonUtility.ToJson(first.graph)==JsonUtility.ToJson(second.graph),"Changing authored values changed the graph");
   Require(first.graph.nodes.Length==22&&first.graph.data.properties.Length==1,"Expected property, twelve scalars, four Append, four arithmetic and output nodes");
   Require(first.graph.nodes.Select(n=>n.guid).Distinct().Count()==first.graph.nodes.Length,"Duplicate node IDs");
   var p=first.graph.data.properties.Single();
   Require(!first.assignments[p.referenceName].SequenceEqual(second.assignments[p.referenceName]),"Assignments were not retained separately");
   ValidateGenerated(path,"GraphlitExpressionProbe.graphlit",first.graph,m=>{
    Vector4 V(int[] w)=>new Vector4(FloatWord(w[0]),FloatWord(w[1]),FloatWord(w[2]),0);
    var a=V(first.assignments[p.referenceName]);var b=V(second.assignments[p.referenceName]);
    var other=new Material(m.shader);
    try{m.SetVector(p.referenceName,a);other.SetVector(p.referenceName,b);Require(m.GetVector(p.referenceName).Equals(a)&&other.GetVector(p.referenceName).Equals(b)&&m.shader==other.shader,"Independent material assignments failed");}
    finally{UnityEngine.Object.DestroyImmediate(other);}
   });
   Debug.Log("UnityMT Graphlit expression probe PASS: original synthetic selection -> typed IR -> native nodes; two independent assignments share one graph. No render equivalence asserted.");
  }
  public static void RunExpandedExpressionBatch(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--graphlit-output");Require(i>=0&&i+1<args.Length,"Missing --graphlit-output");
   const string name="UnityMT/Generated/GraphlitExpandedExpressionProbe";
   var e=SyntheticExpression(1f,true);Require(e.root==7&&e.operations[5].kind=="Construct"&&e.operations[7].inputs.SequenceEqual(new[]{0,6}),"Expanded IR shape/order mismatch");
   var lowered=Lower(e,9,name);var other=Lower(SyntheticExpression(4f,true),9,name);
   Require(JsonUtility.ToJson(lowered.graph)==JsonUtility.ToJson(other.graph),"Expanded graph identity changed");
   Require(lowered.graph.nodes.Length==10,"Expected four scalar nodes, property, constructor, Add, splat, Divide, output");
   var divide=lowered.graph.nodes.Single(n=>n.type=="Graphlit.DivideNode");
   var splat=lowered.graph.nodes.Single(n=>n.guid==divide.connections.Single(c=>c.b==0).node);
   Require(splat.type=="Graphlit.AppendNode"&&splat.connections.Length==3&&splat.connections.Select(c=>c.node).Distinct().Count()==1,"Scalar left broadcast not explicit");
   Require(lowered.graph.nodes.Single(n=>n.guid==divide.connections.Single(c=>c.b==1).node).type=="Graphlit.AddNode","Right operand order changed");
   ValidateGenerated(args[i+1],"GraphlitExpandedExpressionProbe.graphlit",lowered.graph,null);
  }
  public static void RunIntrinsicExpressionBatch(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--graphlit-output");Require(i>=0&&i+1<args.Length,"Missing --graphlit-output");
   // Synthetic IR only: source-to-IR intrinsic dispatch is tested in the native harness.
   // All supported node types are connected in a single expression.
   var ops=new List<MaterialOperation>();
   int Add(MaterialOperation n){ops.Add(n);return ops.Count-1;}
   int Literal(params float[] values)=>Add(new MaterialOperation{kind="Literal",components=values.Length,words=values.Select(BitConverter.SingleToInt32Bits).ToArray()});
   int Call(int code,params int[] inputs){
    Require(MaterialOperationGraph.Intrinsic(code,inputs.Select(x=>ops[x].components).ToArray(),out var kind,out int width),"Synthetic intrinsic signature");
    return Add(new MaterialOperation{kind=kind,components=width,intrinsicCode=code,inputs=inputs});
   }
   int v=Literal(.125f,.5f,.75f),lo=Literal(0f,0f,0f),hi=Literal(1f,1f,1f);
   foreach(int code in new[]{2,12,28,30,15,59,57,63,50})v=Call(code,v);
   foreach(int code in new[]{45,46,51})v=Call(code,v,hi);
   v=Call(13,v,lo,hi);v=Call(40,v,hi,lo);
   int scalar=Call(24,v,hi);
   int root=Add(new MaterialOperation{kind="Construct",components=3,inputs=new[]{scalar,scalar,scalar}});
   var expr=new MaterialOperationExpression{root=root,operations=ops.ToArray(),expressionKey=new string('e',64)};
   var lowered=Lower(expr,9,"UnityMT/Generated/GraphlitIntrinsicExpressionProbe");
   foreach(string kind in new[]{"Abs","Ceil","Floor","Frac","Cos","Sin","Saturate","Sqrt","Normalize","Max","Min","Pow","Clamp","Lerp","Dot"})
    Require(lowered.graph.nodes.Count(n=>n.type=="Graphlit."+kind+"Node")==1,"Missing native intrinsic node "+kind);
   var dot=lowered.graph.nodes.Single(n=>n.type=="Graphlit.DotNode");
   var append=lowered.graph.nodes.Single(n=>n.type=="Graphlit.AppendNode"&&n.connections.Length==3&&n.connections.All(c=>c.node==dot.guid));
   Require(append.connections.All(c=>c.a==2),"Dot scalar output port mismatch");
   ValidateGenerated(args[i+1],"GraphlitIntrinsicExpressionProbe.graphlit",lowered.graph,null);
  }
  public static void RunExpressionBatch(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--graphlit-output");Require(i>=0&&i+1<args.Length,"Missing --graphlit-output");
   GenerateAndValidateExpression(args[i+1]);
  }
 }
}
