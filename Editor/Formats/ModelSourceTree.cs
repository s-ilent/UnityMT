using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 // MOD inspection is independent of whether the mesh projection supports a layout.
 internal static class ModelSourceTree {
  internal static SourceTree Build(byte[] bytes,string reason){var t=new SourceTree(bytes,"Source data");var b=new Bin(bytes);
   try{b.Magic("MOD");b.Range(0,132);Bin.Require(b.U16(4)==210,"Unknown MOD header revision");int bones=b.U16(6),groups=b.U16(8),materials=b.U16(10),bo=b.I(36),go=b.I(40),no=b.I(44),mo=b.I(48),vo=b.I(52),io=b.I(56),end=b.I(60);
    t.Add(0,"Header","header",0,132,"Partial",$"v210; {bones} bones; {groups} mesh groups; {materials} materials; {b.I(12)} vertices");
    if(bones>0){int mark=t.Nodes.Count;try{Skeleton(t,b,bones,bo,go);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){t.Rollback(mark);if(bo>=0&&go>=bo&&go<=bytes.Length)t.Add(0,"Skeleton storage","opaque",bo,go-bo,"Opaque",e.Message);else t.Add(0,"Skeleton storage","opaque",0,bytes.Length,"Opaque",e.Message);}}
    b.Range(no,128L*materials);b.Range(mo,48L*groups);b.Range(vo,io-(long)vo);b.Range(io,end-(long)io);Bin.Require(no>=132&&mo>=no+128L*materials&&vo>=mo+48L*groups,"MOD table overlap");
    int mats=t.Add(0,"Material names","table",no,128*materials,"Decoded");for(int i=0;i<materials;i++)t.Add(mats,"Material "+i,"name",no+128*i,128,"Decoded",b.Text(no+128*i,128));
    int table=t.Add(0,"Mesh groups","table",mo,48*groups,"Partial");for(int i=0;i<groups;i++){int p=mo+48*i,count=b.U16(p+2),stride=b.B(p+10);int g=t.Add(table,"Mesh group "+i,"mesh descriptor",p,48,"Partial",$"Layout {SourceTree.Hex(b.U32(p+20))}; stride {stride}; declaration {b.B(p+11)}; {count} vertices; material {(b.U32(p+4)>>12)&4095}");t.Nodes[g].projection="Not reconstructed";
     long start=(long)b.U32(p+16)+((long)b.U32(p+12)+b.U32(p+32))*stride,len=(long)count*stride;if(start<=io-(long)vo&&len<=io-(long)vo-start)t.Add(g,"Vertex payload","opaque",vo+(int)start,(int)len,"Opaque");
     long ix=2L*b.U32(p+24),il=2L*b.U32(p+28);if(ix<=end-(long)io&&il<=end-(long)io-ix)t.Add(g,"Index payload","opaque",io+(int)ix,(int)il,"Opaque");
    }
    t.Add(0,"Vertex storage","opaque",vo,io-vo,"Opaque");t.Add(0,"Index storage","opaque",io,end-io,"Opaque");
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException){t.Add(0,"Unresolved structure","opaque",0,bytes.Length,"Opaque",e.Message);}
   try{if(b.U16(6)>0)new RigidModel(bytes).Inspect(t);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){/* Existing opaque source nodes remain. */}
   // Independent flat records remain visible even if hierarchy validation rejected the nested tree.
   if(!t.Nodes.Exists(n=>n.kind=="bone")){try{int count=b.U16(6),start=b.I(36),end=b.I(40);if(count>0&&start>=132&&end==start+152L*count+256){b.Range(start,end-start);int root=t.Add(0,"Framed skeleton records","skeleton",start,end-start,"Partial","Hierarchy not validated");for(int i=0;i<count;i++){int p=start+24*i;int n=t.Add(root,"Bone record "+i,"bone",p,24,"Partial",$"ID {b.B(p)}; parent slot {b.B(p+1)}");t.Nodes[n].objectId=b.B(p);for(int bank=0;bank<2;bank++)t.Add(n,"Matrix bank "+bank,"matrix",start+24*count+64*(bank*count+i),64,"Partial");}t.Add(root,"Bone ID lookup","table",end-256,256,"Partial");}}catch(Exception e) when(e is InvalidDataException||e is OverflowException){/* Raw snapshot remains. */}}
   t.Add(0,"Projection diagnostic","diagnostic",0,0,"Partial",reason);return t;
  }
  static void Skeleton(SourceTree t,Bin b,int count,int start,int end){b.Range(start,152L*count+256);Bin.Require(start>=132&&end==start+152L*count+256,"Unknown skeleton storage layout");int matrices=start+24*count,map=matrices+128*count;var ids=new HashSet<int>();int roots=0;
   for(int i=0;i<count;i++){int p=start+24*i,id=b.B(p),parent=b.B(p+1);Bin.Require(ids.Add(id)&&b.B(map+id)==i,"Invalid bone ID remap");Bin.Require(parent==255||parent<count&&parent!=i,"Invalid parent index");if(parent==255)roots++;for(int j=0;j<5;j++)b.F(p+4+4*j);var seen=new HashSet<int>();int cursor=i;while(cursor!=255){Bin.Require(cursor<count&&seen.Add(cursor),"Invalid bone hierarchy");cursor=b.B(start+24*cursor+1);}}
   Bin.Require(roots>0,"No skeleton root");for(int i=0;i<256;i++){int slot=b.B(map+i);Bin.Require(slot==255||slot<count&&b.B(start+24*slot)==i,"Invalid reverse bone map");}
   int root=t.Add(0,"Skeleton","skeleton",start,end-start,"Partial",$"{count} bones; {roots} roots; matrix semantics and skinning unresolved");int[] nodes=new int[count];for(int i=0;i<count;i++)nodes[i]=-1;int AddBone(int i){if(nodes[i]>=0)return nodes[i];int p=start+24*i;int parent=b.B(p+1);int parentNode=parent==255?root:AddBone(parent);int n=t.Add(parentNode,"Bone "+i+" (ID "+b.B(p)+")","bone",p,24,"Partial",$"Parent slot {b.B(p+1)}; auxiliary bytes {b.B(p+2)}, {b.B(p+3)}");nodes[i]=n;t.Nodes[n].objectId=b.B(p);var f=new float[5];for(int j=0;j<5;j++)f[j]=b.F(p+4+4*j);int v=t.Add(n,"Descriptor parameters","float vector",p+4,20,"Partial",SourceTree.Floats(f));t.Nodes[v].floats=f;for(int bank=0;bank<2;bank++){int o=matrices+64*(bank*count+i);var m=new float[16];for(int j=0;j<16;j++)m[j]=b.F(o+4*j);int a=t.Add(n,"Matrix bank "+bank,"matrix",o,64,"Partial",SourceTree.Floats(m));t.Nodes[a].floats=m;}MatrixRelationship(t,b,n,matrices+64*i,matrices+64*(count+i));return n;}for(int i=0;i<count;i++)AddBone(i);
   int lookup=t.Add(root,"Bone ID lookup","table",map,256,"Decoded","255 = unmapped");for(int i=0;i<256;i++){int v=b.B(map+i);if(v!=255){int n=t.Add(lookup,"ID "+i,"bone slot",map+i,1,"Decoded",v.ToString());t.Nodes[n].integer=v;}}
  }
  // Storage-order product residual, not a claim about bind pose semantics.
  internal static void MatrixRelationship(SourceTree t,Bin b,int parent,int a,int c){
   var x=new double[16];var y=new double[16];for(int i=0;i<16;i++){x[i]=b.F(a+4*i);y[i]=b.F(c+4*i);}
   double Residual(double[] left,double[] right){double max=0;for(int r=0;r<4;r++)for(int col=0;col<4;col++){double v=0;for(int k=0;k<4;k++)v+=left[4*r+k]*right[4*k+col];max=Math.Max(max,Math.Abs(v-(r==col?1:0)));}return max;}
   double xy=Residual(x,y),yx=Residual(y,x);string F(double v)=>v.ToString("G9",System.Globalization.CultureInfo.InvariantCulture);
   t.Add(parent,"Matrix pair relationship","matrix relationship",a,0,"Partial","Storage-order max absolute identity residual: bank0*bank1="+F(xy)+"; bank1*bank0="+F(yx)+". Numerical diagnostic only; coordinate convention and bind semantics unresolved.");
  }

 }
}
