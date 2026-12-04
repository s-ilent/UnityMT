using System;
using System.Collections.Generic;
namespace UnityMT {
 internal static class SchedulerSourceTree {
  internal static SourceTree Build(byte[] bytes,Scheduler d,out int[] map){var b=new Bin(bytes);var tree=new SourceTree(bytes,"Source data");tree.Add(0,"Header","header",0,24);int strings=b.I(20),end=24+32*d.Tracks.Length;int tracks=tree.Add(0,"Tracks","table",24,end-24,"Decoded",d.Tracks.Length+" tracks");map=new int[d.Tracks.Length];for(int i=0;i<map.Length;i++)map[i]=-1;
   int timelineBudget=100000;var offsets=new SortedSet<int>{strings};foreach(var t in d.Tracks){if(t.KeyOffset>=end&&t.KeyOffset<strings)offsets.Add(t.KeyOffset);if(t.ValueOffset>=end&&t.ValueOffset<strings)offsets.Add(t.ValueOffset);}var spans=new Dictionary<int,int>();int prev=-1;foreach(int o in offsets){if(prev>=0)spans[prev]=o-prev;prev=o;}
   foreach(var t in d.Tracks)if(t.Kind==2)map[t.Index]=Add(tree,tracks,t,d,strings,spans,ref timelineBudget);
   foreach(var t in d.Tracks)if(t.Kind!=2){int parent=t.Parent<(uint)map.Length&&d.Tracks[(int)t.Parent].Kind==2?map[(int)t.Parent]:tracks;map[t.Index]=Add(tree,parent,t,d,strings,spans,ref timelineBudget);}
   if(strings>end)tree.Add(0,"Key/value storage","opaque",end,strings-end,"Opaque","Storage region; per-track spans use next known offset, not assumed exact record sizes");if(strings<bytes.Length)tree.Add(0,"String storage","opaque",strings,bytes.Length-strings,"Opaque");return tree;
  }
  static string ResourceClass(uint type){switch(type){case 0x58a15856:return "rModel";case 0x2739b57c:return "rGrass";case 0x241f5deb:return "rTexture";default:return null;}}
  static int Add(SourceTree tree,int parent,Scheduler.Track t,Scheduler d,int strings,Dictionary<int,int> spans,ref int timelineBudget){var b=new Bin(tree.Bytes);string value=$"Track {t.Index}; kind {t.Kind}; parent/count {t.Parent}; flags {SourceTree.Hex(t.Flags)}; hash {SourceTree.Hex(t.Hash)}; X/Y {SourceTree.Hex(t.X)}/{SourceTree.Hex(t.Y)}; {t.Count} key(s); key offset {t.KeyOffset}; value offset {t.ValueOffset}";int n=tree.Add(parent,t.Index+": "+t.Name,t.Kind==2?"object track":"track",24+32*t.Index,32,t.Decoded?"Decoded":t.Kind==2?"Container":"Opaque",value);var node=tree.Nodes[n];node.typeCode=t.Kind;node.projection=t.Kind==2?"Not projected":"Property / track (no standalone GameObject)";
   if(t.KeyOffset!=0&&t.ValueOffset!=0&&spans.TryGetValue(t.KeyOffset,out int ks)&&spans.TryGetValue(t.ValueOffset,out int vs)){
    int key=tree.Add(n,"Key stream","scheduler key span",t.KeyOffset,ks,"Opaque","Bounded by next known offset; encoding unresolved");if(t.Count==1&&ks>=4)tree.Add(key,"First key word","word",t.KeyOffset,4,"Opaque",SourceTree.Hex(b.U32(t.KeyOffset)));
    int stream=tree.Add(n,"Value stream","scheduler value span",t.ValueOffset,vs,"Partial","Bounded by next known offset; may include padding");int p=t.ValueOffset;
    if(t.Decoded){int size=t.Kind==8?12:t.Kind==11?1:4;if(vs>=size){int k=tree.Add(stream,"Value","value",p,size,"Decoded",t.Resource!=null?SourceTree.Hex(t.ResourceType)+": "+t.Resource:t.Floats!=null?SourceTree.Floats(t.Floats):t.UInt.ToString());tree.Nodes[k].floats=t.Floats;tree.Nodes[k].integer=t.UInt;tree.Nodes[k].resourcePath=t.Resource;tree.Nodes[k].resourceClass=ResourceClass(t.ResourceType);if(t.Resource!=null){int off=strings+b.I(p),len=4;while(off+len<tree.Bytes.Length&&b.B(off+len)!=0)len++;if(off+len<tree.Bytes.Length)tree.Add(k,"Resource string record","resource storage",off,len+1,"Decoded",t.Resource);}if(vs>size)tree.Add(stream,"Uninterpreted remainder","opaque",p+size,vs-size,"Opaque");}}
    else if(t.Count==1&&t.Kind==12&&vs==4){uint target=b.U32(p);string text=SourceTree.Hex(target);bool light=t.Name=="mpTargetLight"&&target>0&&target<(uint)d.Tracks.Length&&d.Tracks[(int)target].Kind==2;if(light)text+=" → "+d.Tracks[(int)target].Name;else if(t.Name=="mpWind"&&target==0)text+=" (observed empty pointer)";int k=tree.Add(stream,"Object reference word","scheduler object reference",p,4,light?"Decoded":"Partial",text);tree.Nodes[k].integer=target;if(light)tree.Nodes[k].objectId=(int)target;node.status="Partial";}
    else if(t.Count==1&&t.Kind==16&&vs==64){var values=new float[16];bool finite=true;for(int i=0;i<16;i++){values[i]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(p+4*i)));finite&=!float.IsNaN(values[i])&&!float.IsInfinity(values[i]);}if(finite){int k=tree.Add(stream,"16 float components","scheduler curve payload",p,64,"Partial",SourceTree.Floats(values));tree.Nodes[k].floats=values;node.status="Partial";}else tree.Add(stream,"Nonfinite curve payload","opaque",p,vs,"Opaque","Nonfinite float components; raw bytes retained");}
    else if(t.Count==1&&t.Kind==15&&vs==4){int k=tree.Add(stream,"Command value word","scheduler command word",p,4,"Partial",SourceTree.Hex(b.U32(p)));tree.Nodes[k].integer=b.U32(p);node.status="Partial";}
    else if(t.Count>1){
     // Exact span fit is evidence for a fixed-width candidate, not proof of timing or interpolation.
     int width=t.Kind==8?12:t.Kind==11?1:t.Kind==6||t.Kind==9||t.Kind==13?4:0;
     if(width!=0&&ks==4*t.Count&&vs==width*t.Count&&t.Count<=4096&&t.Count<=timelineBudget){
      timelineBudget-=t.Count;node.status="Partial";
      for(int i=0;i<t.Count;i++){int q=t.KeyOffset+4*i,r=p+width*i;uint word=b.U32(q);int a=tree.Add(key,"Key word "+i,"scheduler key word",q,4,"Partial",SourceTree.Hex(word));tree.Nodes[a].integer=word;
       int z=tree.Add(stream,"Value candidate "+i,"scheduler value candidate",r,width,"Partial");var v=tree.Nodes[z];
       if(t.Kind==8||t.Kind==9){var f=new float[width/4];bool finite=true;for(int j=0;j<f.Length;j++){f[j]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(r+4*j)));finite&=!float.IsNaN(f[j])&&!float.IsInfinity(f[j]);}v.value=finite?SourceTree.Floats(f):"Nonfinite float candidate; raw bytes retained";if(finite)v.floats=f;}
       else {uint raw=width==1?b.B(r):b.U32(r);v.integer=raw;v.value=SourceTree.Hex(raw);}
      }
     }else tree.Add(stream,"Unresolved timeline payload","opaque",p,vs,"Opaque","No exact supported stride fit or candidate expansion budget exceeded");
    }
    else tree.Add(stream,"Unresolved payload","opaque",p,vs,"Opaque");
   }return n;}
 }
 internal static class LayoutSourceTree {
  internal static SourceTree Build(byte[] bytes,Layout data){var tree=new SourceTree(bytes,"Source data");tree.Add(0,"Header","header",0,100,"Decoded","Declared placements: "+data.DeclaredCount);foreach(var item in data.SourceRecords){var n=tree.Add(0,item.Index+": "+item.Name,"layout record",item.Offset,item.Size,"Partial","Candidate transform: "+SourceTree.Floats(item.Transform));tree.Nodes[n].typeCode=item.Type;if(!data.Supported)tree.Nodes[n].projection="Not projected: incomplete or unsupported layout";int name=tree.Add(n,"Identifier","string",item.Offset+item.NameOffset,item.Type==3?22:9,"Decoded",item.Name);int t=tree.Add(n,"Transform candidate","float components",item.Offset+item.TransformOffset,36,"Partial",SourceTree.Floats(item.Transform));tree.Nodes[t].floats=item.Transform;}if(data.SourceEnd<bytes.Length)tree.Add(0,"Unresolved placement records","opaque",data.SourceEnd,bytes.Length-data.SourceEnd,"Opaque","Unknown record boundary or failed structural check");return tree;}
 }
}
