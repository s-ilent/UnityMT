using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
namespace UnityMT {
 // PC GMD v0x10302, 20-byte index entries. The PS4 variant has the
 // same revision but different record widths. Never try alternate layouts.
 internal static class GuiMessageSource {
  internal const uint ArcType=0x242bb29a;
  internal static bool Signature(byte[] d)=>d.Length>=4&&d[0]==71&&d[1]==77&&d[2]==68&&d[3]==0;
  internal static SourceTree Build(byte[] data){
   var b=new Bin(data);
   Bin.Require(Signature(data),"Unexpected GMD signature");
   b.Range(0,40);Bin.Require(b.U32(4)==0x10302,"Unsupported GMD revision");
   int keys=b.I(20),messages=b.I(24),nameBytes=b.I(28),messageBytes=b.I(32),packageBytes=b.I(36);
   Bin.Require(keys<=100000&&messages<=100000,"GMD entry budget");
   long table=41L+packageBytes,buckets=table+20L*keys,names=buckets+(keys>0?1024:0),texts=names+nameBytes;
   Bin.Require(texts+messageBytes==data.Length,"GMD PC section boundary");
   Bin.Require(data[40+packageBytes]==0&&Array.IndexOf(data,(byte)0,40,packageBytes)<0,"GMD package terminator");
   var t=new SourceTree(data,"GMD message package");
   var utf8=new UTF8Encoding(false,true);
   int Word(int parent,string label,int p,string status="Decoded"){
    uint value=b.U32(p);int n=t.Add(parent,label,"word",p,4,status,SourceTree.Hex(value)+" ("+value+")");t.Nodes[n].integer=value;return n;
   }
   int Text(int parent,string label,string kind,int start,int length,int index=-1){
    string value=null;
    try{value=utf8.GetString(data,start,length-1);}catch(DecoderFallbackException){}
    int n=t.Add(parent,label,kind,start,length,value==null?"Opaque":"Decoded",value??"Unidentified text encoding; original bytes retained");
    t.Nodes[n].objectId=index;return n;
   }
   int header=t.Add(0,"Header","header",0,40,"Framed");
   t.Add(header,"Signature","signature",0,4,"Decoded","GMD");
   Word(header,"Version",4);Word(header,"Language ID",8);Word(header,"Update time low word",12,"Partial");Word(header,"Update time high word",16,"Partial");
   Word(header,"Index count",20);Word(header,"Message count",24);Word(header,"Name pool bytes",28);Word(header,"Message pool bytes",32);Word(header,"Package name byte length",36);
   Text(0,"Package name","gmd package",40,packageBytes+1);
   int indexTable=t.Add(0,"Index records","table",(int)table,20*keys,"Framed");
   var keyNodes=new int[keys];var nameFields=new int[keys];var linkFields=new int[keys];
   for(int i=0;i<keys;i++){
    int p=(int)table+20*i;
    int n=t.Add(indexTable,"Index "+i,"gmd index",p,20,"Partial","Original packed index and hash words");
    keyNodes[i]=n;t.Nodes[n].objectId=i;
    Word(n,"Packed message index / flag candidate",p,"Partial");
    Word(n,"Hash A",p+4,"Partial");Word(n,"Hash B",p+8,"Partial");
    nameFields[i]=Word(n,"Name pool offset",p+12);
    linkFields[i]=Word(n,"Link index candidate",p+16,"Partial");
   }
   int bucketTable=t.Add(0,"Hash buckets","table",(int)buckets,keys>0?1024:0,"Framed");
   if(keys>0)for(int i=0;i<256;i++)Word(bucketTable,"Bucket "+i,(int)buckets+4*i,"Partial");
   int namePool=t.Add(0,"Key name pool","table",(int)names,nameBytes,"Framed");
   var nameNodes=new Dictionary<int,int>();int cursor=(int)names;
   while(cursor<texts){
    int nul=Array.IndexOf(data,(byte)0,cursor,(int)texts-cursor);
    Bin.Require(nul>=cursor,"Unterminated GMD key name");
    Bin.Require(nameNodes.Count<100000,"GMD name expansion budget");
    nameNodes.Add(cursor-(int)names,Text(namePool,"Name "+nameNodes.Count,"gmd name",cursor,nul-cursor+1,nameNodes.Count));cursor=nul+1;
   }
   int messagePool=t.Add(0,"Messages","table",(int)texts,messageBytes,"Framed");
   var messageNodes=new int[messages];
   for(int i=0;i<messages;i++){
    int nul=Array.IndexOf(data,(byte)0,cursor,data.Length-cursor);
    Bin.Require(nul>=cursor,"Unterminated or missing GMD message");
    messageNodes[i]=Text(messagePool,"Message "+i,"gmd message",cursor,nul-cursor+1,i);cursor=nul+1;
   }
   Bin.Require(cursor==data.Length,"GMD message count does not cover pool");
   // Resolve bounded exact name starts and candidate message/link indices only.
   // Missing targets remain unresolved; do not follow hash chains or infer text identity.
   void Link(int n,uint raw){
    uint index=raw==uint.MaxValue?0:raw;
    if(raw!=0&&index<(uint)keys)t.Nodes[n].targetNode=keyNodes[(int)index]+1;
   }
   for(int i=0;i<keys;i++){
    int p=(int)table+20*i;uint index=b.U32(p)&0x7fffffffu,offset=b.U32(p+12);
    if(index<(uint)messages)t.Nodes[keyNodes[i]].targetNode=messageNodes[(int)index]+1;
    if(offset<=int.MaxValue&&nameNodes.TryGetValue((int)offset,out int name)){
     t.Nodes[nameFields[i]].targetNode=name+1;
     string value=t.Nodes[name].value;
     if(t.Nodes[name].status=="Decoded")t.Nodes[keyNodes[i]].name="Index "+i+" — "+value;
    }else{t.Nodes[nameFields[i]].status="Partial";t.Nodes[nameFields[i]].value+="; unresolved name offset";}
    Link(linkFields[i],b.U32(p+16));
   }
   if(keys>0)for(int i=0;i<256;i++)Link(bucketTable+1+i,b.U32((int)buckets+4*i));
   t.Nodes[0].status="Framed";return t;
  }
 }
}
