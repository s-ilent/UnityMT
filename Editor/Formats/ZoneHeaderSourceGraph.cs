using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 [Serializable] public sealed class ZoneGroupCountCandidate {
  public int index,offset,layoutCountWord,globalCountWord,gridCellCountWord,gridRegistrationCountWord;
  public bool gridCountsAvailable;
 }
 // Match only the earlier source-derived memory description ending at the
 // existing first supported XFS schema. Never search for another schema or
 // assign shape/layout payload boundaries based on these counts.
 [Serializable] public sealed class ZoneHeaderSourceGraph {
  public int revisionWord,modeWord,nameLengthWord,categoryHashWord,categoryAttributesWord;
  public int descriptionOffset=-1,descriptionEnd=-1,layoutCountWord,groupCountWord;
  public int contentsCountWord,globalIndexCountWord,uniqueIdCountWord,globalGridCellCountWord,globalGridRegistrationCountWord;
  public bool globalGridCountsAvailable,exactDescriptionCandidate;
  public int[] shapeTags=Array.Empty<int>();
  public ZoneGroupCountCandidate[] groups=Array.Empty<ZoneGroupCountCandidate>();
  public string status;
  internal static ZoneHeaderSourceGraph Build(byte[] bytes,int schemaOffset){
   var g=new ZoneHeaderSourceGraph{status="Unresolved zone memory description"};var b=new Bin(bytes);
   if(bytes.Length<16||b.U32(0)!=0x006e6f7au)return g;
   g.revisionWord=unchecked((int)b.U32(4));g.modeWord=unchecked((int)b.U32(8));g.nameLengthWord=unchecked((int)b.U32(12));
   if(g.nameLengthWord<=0||g.nameLengthWord>bytes.Length-24)return g;
   int p=16+g.nameLengthWord;g.categoryHashWord=unchecked((int)b.U32(p));g.categoryAttributesWord=unchecked((int)b.U32(p+4));p+=8;
   g.descriptionOffset=p;
   if(g.revisionWord!=2016020100||g.modeWord<0||g.modeWord>2||schemaOffset<p||schemaOffset>bytes.Length-24)return g;
   int Read(){Bin.Require(p<=schemaOffset-4,"Zone memory description boundary");int v=unchecked((int)b.U32(p));p+=4;return v;}
   try{
    g.layoutCountWord=Read();Bin.Require(g.layoutCountWord>=0&&g.layoutCountWord<=100000&&g.layoutCountWord<=(schemaOffset-p)/4,"Zone layout count budget");
    var tags=new int[g.layoutCountWord];for(int i=0;i<tags.Length;i++)tags[i]=Read();
    g.groupCountWord=Read();int groupWidth=g.modeWord==1?16:8;
    Bin.Require(g.groupCountWord>=0&&g.groupCountWord<=100000&&g.groupCountWord<=(schemaOffset-p)/groupWidth,"Zone group count budget");
    var groups=new ZoneGroupCountCandidate[g.groupCountWord];for(int i=0;i<groups.Length;i++){
     var row=new ZoneGroupCountCandidate{index=i,offset=p,layoutCountWord=Read(),globalCountWord=Read()};
     if(g.modeWord==1){row.gridCountsAvailable=true;row.gridCellCountWord=Read();row.gridRegistrationCountWord=Read();}
     groups[i]=row;
    }
    g.contentsCountWord=Read();g.globalIndexCountWord=Read();g.uniqueIdCountWord=Read();
    if(g.modeWord==2){g.globalGridCountsAvailable=true;g.globalGridCellCountWord=Read();g.globalGridRegistrationCountWord=Read();}
    Bin.Require(p==schemaOffset,"Zone candidate description does not end at existing schema");
    g.descriptionEnd=p;g.shapeTags=tags;g.groups=groups;g.exactDescriptionCandidate=true;
    g.status="Exact earlier-source description candidate; shape and grid payloads unresolved";
   }catch(InvalidDataException e){g.status=e.Message;}
   return g;
  }
 }
}
