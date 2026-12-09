using System;
using System.Text;
using System.Collections.Generic;
namespace UnityMT {
 // Deliberately bounded to the observed v0x109 prefix. Later fields remain raw.
 internal sealed class StageInfo {
  internal readonly string Model,Filter,Navigation,Occluder,Light; internal readonly string[] Collisions;internal readonly string[] Paths;internal readonly int PrefixEnd;
  internal StageInfo(byte[] bytes){var b=new Bin(bytes);Bin.Require(b.U32(0)==0x00697473&&b.U32(4)==0x109,"Unsupported STI revision");int o=8;
   string Read(){int start=o;while(o<bytes.Length&&bytes[o]!=0){Bin.Require(bytes[o]>=32&&bytes[o]<=126,"STI non-ASCII prefix");o++;}Bin.Require(o<bytes.Length,"STI unterminated prefix");return Encoding.ASCII.GetString(bytes,start,o++-start);}
   Model=Read();string ft=Read();Filter=ft=="rScheduler"?Read():"";Bin.Require((ft=="rScheduler"&&Filter.Length>0)||ft=="","STI filter layout");
   Collisions=new string[6];for(int i=0;i<6;i++){Collisions[i]=Read();Bin.Require(Collisions[i]==""||Collisions[i].Contains("\\collision\\"),"STI collision slot layout");}
   string navType=Read();Navigation=navType=="rNavigationMesh"?Read():"";Bin.Require(navType==""||(navType=="rNavigationMesh"&&Navigation.Length>0),"STI nav layout: "+navType);
   string ocType=Read();Occluder=ocType=="rOccluderEx"?Read():"";Bin.Require(ocType==""||(ocType=="rOccluderEx"&&Occluder.Length>0),"STI occluder layout: "+ocType);
   PrefixEnd=o;Bin.Require(Read()=="rStartPos","STI expected rStartPos after occluder");
   // The later light field is not structurally decoded. Only accept an unambiguous typed local light path.
   var paths=new List<string>();for(int i=8;i<bytes.Length;){int start=i;while(i<bytes.Length&&bytes[i]>=32&&bytes[i]<=126)i++;if(i>start&&i<bytes.Length&&bytes[i]==0){string s=Encoding.ASCII.GetString(bytes,start,i-start);if(s.StartsWith("scr\\",StringComparison.Ordinal)||s.StartsWith("effect\\",StringComparison.Ordinal)||s.StartsWith("sound\\",StringComparison.Ordinal))paths.Add(s);}i++;}Paths=paths.ToArray();
   // The tail is not structurally decoded. Its single rScheduler-typed reference is the light
   // field; the resource name carries no meaning, so the importer asserts the target content.
   var lights=new List<string>();for(int i=PrefixEnd;i+11<bytes.Length;i++)if(bytes[i]==114&&Encoding.ASCII.GetString(bytes,i,11)=="rScheduler\0"){int s=i+11,e=s;while(e<bytes.Length&&bytes[e]!=0&&e-s<1024)e++;if(e<bytes.Length)lights.Add(Encoding.ASCII.GetString(bytes,s,e-s));}
   Bin.Require(lights.Count<=1,"Ambiguous STI light scheduler");Light=lights.Count==1?lights[0]:"";
  }
 }
}
