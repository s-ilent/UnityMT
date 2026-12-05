using System;
using System.IO;
using System.Linq;
using UnityMT;

internal static class MaterialSurfacePlanChecks {
 static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 static void Reject(Action f,string why){try{f();}catch(InvalidDataException){return;}throw new InvalidDataException(why);}
 internal static void Run(){
  const string sha="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
  var expression=new MaterialOperationExpression{commandIndex=4,expressionKey=new string('1',64),root=2,requiresContext=true,operations=new[]{
   new MaterialOperation{kind="ContextInput",components=3,contextStructureHandle=0x100008,contextParameterIndex=0,memberIndex=5,memberName="color"},
   new MaterialOperation{kind="Property",components=3,bufferHandle=0x100001,memberIndex=2,words=new[]{0x3f800000,0x3f000000,0x3f800000}},
   new MaterialOperation{kind="Multiply",components=3,inputs=new[]{0,1}}}};
  var graph=new MaterialOperationGraph{packageSha256=sha,expressions=new[]{expression}};
  var site=new MaterialSamplingSite{functionHandle=0x100002,tokenIndex=6,textureHandle=0x100003,textureIndex=0,textureCommandIndex=1,textureType=2,texturePath="synthetic/a",samplerHandle=0x100004,samplerCommandIndex=2,methodCode=96};
  var recipe=new MaterialSurfaceRecipe{surfaceMode="Cutout",producers=new[]{
   new MaterialSurfaceProducer{id=0,kind="UV",uvChannel=0},
   new MaterialSurfaceProducer{id=1,kind="Sample2D",samplingFunctionHandle=site.functionHandle,samplingTokenIndex=6,uvProducer=0,samplePort=3,samplerPolicy="TextureAssociatedApproximation"},
   new MaterialSurfaceProducer{id=2,kind="Swizzle",inputProducer=1,swizzle="xyz"},
   new MaterialSurfaceProducer{id=3,kind="Expression",commandIndex=4},
   new MaterialSurfaceProducer{id=4,kind="Swizzle",inputProducer=1,swizzle="w"},
   new MaterialSurfaceProducer{id=5,kind="Constant",words=new[]{0x3f000000}}},
   contextBindings=new[]{new MaterialContextBinding{consumer=3,structureHandle=0x100008,parameterIndex=0,memberIndex=5,producer=2}},
   outputs=new[]{new MaterialSurfaceOutput{port=3,producer=3},new MaterialSurfaceOutput{port=4,producer=4},new MaterialSurfaceOutput{port=5,producer=5},new MaterialSurfaceOutput{port=9,producer=3}}};
  MaterialSurfacePlan Build()=>MaterialSurfacePlan.Compose(graph,new[]{site},recipe);
  var a=Build();Check(a.operations.Length==8&&a.outputs.Length==4&&a.operations.Count(o=>o.kind=="Sample2D")==1&&a.outputs[0].operation==a.outputs[3].operation,"Multi-output plan reuses producer and sample");
  Check(a.operations.Single(o=>o.kind=="ContextBinding").inputs.Single()==2&&a.origins.Length==a.operations.Length&&a.key.Length==64,"Context binding provenance");
  Check(expression.operations[0].kind=="ContextInput"&&expression.operations[0].inputs.Length==0,"Composition must not mutate source");
  expression.operations[1].words[0]=0x40000000;site.textureIndex=1;site.texturePath="synthetic/b";
  var b=Build();Check(a.key==b.key&&a.operations.Single(o=>o.kind=="Property").words[0]!=b.operations.Single(o=>o.kind=="Property").words[0]&&a.operations.Single(o=>o.kind=="Sample2D").texturePath!=b.operations.Single(o=>o.kind=="Sample2D").texturePath,"Authored values and texture assignments excluded from sharing key");
  Array.Reverse(recipe.producers);Array.Reverse(recipe.outputs);Check(Build().key==b.key,"Recipe array ordering canonical");
  var sample=recipe.producers.Single(p=>p.id==1);var uv=recipe.producers.Single(p=>p.id==0);var binding=recipe.contextBindings[0];var swizzle=recipe.producers.Single(p=>p.id==2);
  uv.uvChannel=1;Check(Build().key!=b.key,"UV channel participates in key");uv.uvChannel=0;
  binding.producer=3;Reject(()=>Build(),"Context cycle accepted");binding.producer=4;Reject(()=>Build(),"Wrong context width accepted");binding.producer=2;
  binding.memberIndex=6;Reject(()=>Build(),"Missing context binding accepted");binding.memberIndex=5;
  swizzle.swizzle="xyzwx";Reject(()=>Build(),"Invalid swizzle accepted");swizzle.swizzle="xyz";
  sample.samplerPolicy=null;Reject(()=>Build(),"Implicit sampler policy accepted");sample.samplerPolicy="TextureAssociatedApproximation";
  site.samplerCommandIndex=-1;site.status="Sampler binding ambiguous or inconsistent";Reject(()=>Build(),"Ambiguous sampler accepted");site.samplerCommandIndex=2;
  site.methodCode=100;Reject(()=>Build(),"Gradient sampling silently approximated");site.methodCode=96;
  recipe.surfaceMode="Opaque";Reject(()=>Build(),"Opaque alpha/cutoff accepted");recipe.surfaceMode="Cutout";
  var outputs=recipe.outputs;recipe.outputs=outputs.Concat(new[]{outputs[0]}).ToArray();Reject(()=>Build(),"Duplicate surface port accepted");recipe.outputs=outputs;
  Console.WriteLine("PASS explicit composed surface plans, context binding, texture reuse, assignment-independent keys and rejection guards (synthetic)");
 }
}
