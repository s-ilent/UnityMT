using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityMT {
 // Bounded EAN geometry decoder for explicit native grid authoring. No timing,
 // original frame selection, or source texture orientation is inferred.
 internal sealed class ParticleAtlasPreview {
  internal int Width,Height,TileWidth,TileHeight;
  internal int[] X,Y;
  internal int Count=>X.Length;
  internal int Columns=>Width/TileWidth;
  internal int Rows=>Height/TileHeight;
  internal bool Grid {
   get {
    if(Width%TileWidth!=0||Height%TileHeight!=0||Columns>256||Rows>256)return false;
    for(int i=0;i<Count;i++)if(X[i]%TileWidth!=0||Y[i]%TileHeight!=0)return false;
    return true;
   }
  }
  internal bool TryTile(int frame,bool reverseRows,out int tile){
   tile=0;if(!Grid||frame<0||frame>=Count)return false;
   int row=Y[frame]/TileHeight;if(reverseRows)row=Rows-1-row;
   tile=row*Columns+X[frame]/TileWidth;return true;
  }
  internal bool TrySequence(bool reverseRows,out int first){
   first=0;if(!TryTile(0,reverseRows,out first))return false;
   for(int i=1;i<Count;i++)if(!TryTile(i,reverseRows,out int tile)||tile!=first+i)return false;
   return true;
  }
  internal static List<ParticleAtlasPreview> Read(byte[] data){
   new Bin(data).Magic("EAN");return Read(OtherResources.Build(data).Nodes.ToArray());
  }
  // The EAN importer has already decoded the source rectangles. This consumer
  // only tests native-grid eligibility; it never reparses the original bytes.
  internal static List<ParticleAtlasPreview> Read(SourceNode[] nodes){
   Bin.Require(nodes!=null&&nodes.Length>0&&nodes[0].length>=16,"Missing EAN source graph");
   var children=Enumerable.Range(1,nodes.Length-1).ToLookup(i=>nodes[i].parent);
   int Child(int parent,string kind,string name=null){var matches=children[parent].Where(i=>nodes[i].kind==kind&&(name==null||nodes[i].name==name)).Take(2).ToArray();Bin.Require(matches.Length==1,"Missing/ambiguous EAN source field: "+(name??kind));return matches[0];}
   long Word(int parent,string name,int offset){int i=Child(parent,"word",name);Bin.Require(nodes[i].offset==offset&&nodes[i].length==4&&nodes[i].integer>=0&&nodes[i].integer<=uint.MaxValue,"Invalid EAN source word");return nodes[i].integer;}
   int length=nodes[0].length;Bin.Require(nodes[Child(0,"header","Signature")].value=="EAN"&&Word(0,"Header word +0x04",4)==0x20120224&&Word(0,"Payload length",8)==length-16,"Unsupported EAN envelope");
   long declared=Word(0,"Entry count",12);Bin.Require(declared>0&&declared<=4096,"Invalid EAN entry count");int n=(int)declared;
   int table=Child(0,"table","Animation entries");var records=children[table].Where(i=>nodes[i].kind=="animation entry").OrderBy(i=>nodes[i].offset).ToArray();
   Bin.Require(records.Length==n&&nodes[table].offset==16&&nodes[table].length==32*n,"Invalid EAN descriptor table");
   int expected=32*n,total=0;var entries=new List<ParticleAtlasPreview>(n);
   for(int i=0;i<n;i++){
    int index=records[i],p=16+32*i;Bin.Require(nodes[index].offset==p&&nodes[index].length==32,"Invalid EAN descriptor");
    long offset=Word(index,"Payload-relative offset",p),count=Word(index,"Record count",p+4);Bin.Require(offset==expected&&count>0&&count<=65536-total,"Invalid EAN frame span");total+=(int)count;
    int bytes=checked((int)count*24);Bin.Require(offset+bytes<=length-16,"Truncated EAN frames");expected=checked((int)offset+bytes);
    uint size=(uint)Word(index,"Word 7",p+28);int w=(int)(size&65535),h=(int)(size>>16);Bin.Require(w>0&&h>0,"Empty EAN rectangle");
    var entry=new ParticleAtlasPreview{TileWidth=w,TileHeight=h,X=new int[(int)count],Y=new int[(int)count]};
    int frames=Child(index,"table","Records");var keys=children[frames].Where(k=>nodes[k].kind=="animation record").OrderBy(k=>nodes[k].offset).ToArray();
    Bin.Require(nodes[frames].offset==16+offset&&nodes[frames].length==bytes&&keys.Length==count,"Invalid EAN frame table");
    for(int j=0;j<count;j++){
     int key=keys[j],q=16+(int)offset+j*24;Bin.Require(nodes[key].offset==q&&nodes[key].length==24,"Invalid EAN frame record");
     var packed=nodes[Child(key,"atlas packed rectangle")];var uv=nodes[Child(key,"atlas UV rectangle")];
     Bin.Require(packed.offset==q&&packed.length==8&&packed.floats!=null&&packed.floats.Length==4&&uv.offset==q+8&&uv.length==16&&uv.floats!=null&&uv.floats.Length==4,"Missing EAN typed rectangle");
     var r=packed.floats;Bin.Require(r[0]>=0&&r[0]<=65535&&r[1]>=0&&r[1]<=65535&&r[0]==Math.Truncate(r[0])&&r[1]==Math.Truncate(r[1])&&r[2]==w&&r[3]==h,"Invalid EAN packed rectangle");
     int x=(int)r[0],y=(int)r[1];double u=uv.floats[0],v=uv.floats[1],U=uv.floats[2],V=uv.floats[3];
     Bin.Require(u>=0&&u<U&&U<=1&&v>=0&&v<V&&V<=1,"Invalid EAN UV rectangle");
     double W=w/(U-u),H=h/(V-v);Bin.Require(W<=65536&&H<=65536&&Math.Abs(W-Math.Round(W))<0.01&&Math.Abs(H-Math.Round(H))<0.01&&Math.Abs(x-W*u)<0.01&&Math.Abs(y-H*v)<0.01,"Inconsistent EAN packed rectangle and UVs");
     int aw=(int)Math.Round(W),ah=(int)Math.Round(H);Bin.Require(x+w<=aw&&y+h<=ah,"EAN rectangle outside atlas");
     if(j==0){entry.Width=aw;entry.Height=ah;}else Bin.Require(aw==entry.Width&&ah==entry.Height,"Inconsistent EAN entry extent");entry.X[j]=x;entry.Y[j]=y;
    }
    entries.Add(entry);
   }
   Bin.Require(expected==length-16,"EAN payload coverage mismatch");return entries;
  }
 }
}
