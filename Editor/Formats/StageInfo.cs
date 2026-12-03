using System;
using System.Text;
using System.Collections.Generic;
namespace UnityMT {
 // Deliberately bounded to the observed v0x109 prefix. Later fields remain raw.
 internal sealed class StageInfo {
  internal readonly string Model,Filter,Navigation,Light; internal readonly string[] Collisions;internal readonly string[] Paths;
  internal StageInfo(byte[] bytes){var b=new Bin(bytes);Bin.Require(b.U32(0)==0x00697473&&b.U32(4)==0x109,"Unsupported STI revision");int o=8;
   string Read(){int start=o;while(o<bytes.Length&&bytes[o]!=0){Bin.Require(bytes[o]>=32&&bytes[o]<=126,"STI non-ASCII prefix");o++;}Bin.Require(o<bytes.Length,"STI unterminated prefix");return Encoding.ASCII.GetString(bytes,start,o++-start);}
   Model=Read();string ft=Read();Filter=Read();Bin.Require((ft=="rScheduler"&&Filter.Length>0)||(ft==""&&Filter==""),"STI filter layout");Collisions=new string[6];for(int i=0;i<6;i++)Collisions[i]=Read();string navType=Read();
   if(navType=="rNavigationMesh"){Navigation=Read();Bin.Require(Navigation.Length>0,"STI empty navigation reference");}
   else if(navType==""){Navigation="";int next=o;string field=Read(); // st0100 omits the second empty navigation string; st0101 retains it.
    Bin.Require(field==""||field=="rStartPos","STI nav layout");if(field=="rStartPos")o=next;}
   else throw new System.IO.InvalidDataException("STI nav type unsupported: "+navType);
   // The later light field is not structurally decoded. Only accept an unambiguous typed local light path.
   var paths=new List<string>();var lights=new List<string>();for(int i=8;i<bytes.Length;){int start=i;while(i<bytes.Length&&bytes[i]>=32&&bytes[i]<=126)i++;if(i>start&&i<bytes.Length&&bytes[i]==0){string s=Encoding.ASCII.GetString(bytes,start,i-start);if(s.StartsWith("scr\\",StringComparison.Ordinal)||s.StartsWith("effect\\",StringComparison.Ordinal)||s.StartsWith("sound\\",StringComparison.Ordinal)){paths.Add(s);if(s.StartsWith("scr\\",StringComparison.Ordinal)&&s.Contains("\\sdl\\")&&s.EndsWith("_l00",StringComparison.Ordinal)&&start>=11&&Encoding.ASCII.GetString(bytes,start-11,11)=="rScheduler\0")lights.Add(s);}}i++;}Paths=paths.ToArray();Bin.Require(lights.Count<=1,"Ambiguous STI light scheduler");Light=lights.Count==1?lights[0]:"";
  }
 }
}
