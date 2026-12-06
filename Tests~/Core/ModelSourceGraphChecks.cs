using System;
using System.IO;
using System.Text.Json;
using UnityMT;
static class ModelSourceGraphChecks {
 static void Check(bool value,string context){if(!value)throw new InvalidDataException(context);}
 internal static int Run(){
  // Synthetic MOD with a self-parented bone and a layout the renderer cannot decode.
  byte[] b=new byte[132+152+256+128+48+12+6];void U16(int p,int v){b[p]=(byte)v;b[p+1]=(byte)(v>>8);}void U32(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
  b[0]=77;b[1]=79;b[2]=68;U16(4,210);U16(6,1);U16(8,1);U16(10,1);int bo=132,go=bo+408,no=go,mo=no+128,vo=mo+48,io=vo+12;
  int[] offsets={bo,go,no,mo,vo,io,b.Length};for(int i=0;i<7;i++)U32(36+4*i,(uint)offsets[i]);b[bo]=7;b[bo+1]=0;U16(mo+2,1);b[mo+10]=12;U32(mo+20,0xdeadbeef);U32(mo+28,3);U16(io+2,1);U16(io+4,2);
  var g=ModelSourceGraph.Build(b);Check(g.bones.Length==1&&g.bones[0].id==7&&g.bones[0].parentSlot==0,"Invalid hierarchy must not erase framed bone");Check(g.groups.Length==1&&g.groups[0].layoutHash==0xdeadbeef&&g.groups[0].vertexOffset==vo&&g.groups[0].indices.Length==3&&g.groups[0].positions==null,"Unknown layout must retain descriptor and index values");
  U32(mo+8,0x12340008);g=ModelSourceGraph.Build(b);Check(g.groups[0].primitiveWeightCode==1&&g.groups[0].descriptorWords[2]==0x12340008,"Primitive weight field and raw word");
  U32(mo+8,0x123400f8);g=ModelSourceGraph.Build(b);Check(g.groups[0].primitiveWeightCode==31&&g.groups[0].primitiveWeightCodeEvidence.Contains("unverified"),"Unknown higher code preserved");
  var options=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<ModelSourceGraph>(JsonSerializer.Serialize(g,options),options);Check(copy.groups[0].descriptorWords[5]==unchecked((int)0xdeadbeef)&&copy.bones[0].matrix1Words.Length==16,"Graph round trip");
  U32(mo+16,uint.MaxValue);g=ModelSourceGraph.Build(b);Check(g.groups[0].vertexOffset==-1&&g.groups[0].indices.Length==3,"Invalid vertex window preserves other fields");
  CheckPrimaryUVPolicy();
  Console.WriteLine("PASS MOD source graph, invalid hierarchy, unknown layout, round trip, invalid vertex window and synthetic UV selection guards");return 0;
 }
 static void CheckPrimaryUVPolicy(){
  // Synthetic mechanism test only: no original game bytes or new layout claims.
  const int no=132,mo=no+128,vo=mo+48,io=vo+3*28;
  var b=new byte[io+6];void U16(int p,int v){b[p]=(byte)v;b[p+1]=(byte)(v>>8);}void U32(int p,uint v){for(int i=0;i<4;i++)b[p+i]=(byte)(v>>(8*i));}
  b[0]=77;b[1]=79;b[2]=68;U16(4,210);U16(8,1);U16(10,1);U32(12,3);U32(16,3);U32(20,1);U32(24,84);U32(44,no);U32(48,mo);U32(52,vo);U32(56,io);U32(60,(uint)b.Length);
  U16(mo+2,3);b[mo+10]=28;b[mo+11]=3;U32(mo+20,0xa14e003c);U32(mo+28,3);U16(io+2,1);U16(io+4,2);
  for(int i=0;i<3;i++){U16(vo+i*28+16,0x3c00);U16(vo+i*28+18,0x4000);U16(vo+i*28+20,0x4200);U16(vo+i*28+22,0x4400);}
  var legacy=new Model(b);var selected=new Model(b,(i,g)=>16);
  Check(legacy.Groups[0].SelectedUVOffset==20&&legacy.UV[0]==3&&legacy.UV[1]==4,"Legacy UV unchanged");
  Check(selected.Groups[0].SelectedUVOffset==16&&selected.UV[0]==1&&selected.UV[1]==2,"Selected UV read");
  Check(selected.Indices[0]==legacy.Indices[0]&&selected.Indices[1]==legacy.Indices[1]&&selected.Indices[2]==legacy.Indices[2]&&selected.Positions.Length==legacy.Positions.Length,"Topology unchanged");
  void Reject(Action a,string label){try{a();}catch(InvalidDataException){return;}throw new InvalidDataException(label);}
  U16(vo+20,0x7e00);Reject(()=>new Model(b),"Legacy nonfinite UV must reject");Check(new Model(b,(i,g)=>16).UV[0]==1,"Finite selected UV bypasses unselected nonfinite legacy channel");Reject(()=>new Model(b,(i,g)=>27),"Out-of-stride UV must reject");
  U16(vo+16,0x7e00);Reject(()=>new Model(b,(i,g)=>16),"Selected nonfinite UV must reject");U16(vo+16,0x3c00);
  U16(io+4,3);Reject(()=>new Model(b,(i,g)=>16),"Invalid index must reject despite valid UV policy");U16(io+4,2);
  U32(mo+20,0xdeadbeef);Reject(()=>new Model(b,(i,g)=>16),"Unknown layout must reject despite valid UV policy");
 }
}
