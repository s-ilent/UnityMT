using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace UnityMT {
 internal sealed class Scheduler {
  internal sealed class Track {internal int Index,Kind,Count;internal uint Flags,Parent,Hash,X,Y,KeyWord;internal int KeyOffset,ValueOffset;internal string Name,Resource;internal uint ResourceType,UInt;internal float[] Floats;internal bool Decoded;}
  internal readonly Track[] Tracks;
  internal Scheduler(byte[] bytes){var b=new Bin(bytes);Bin.Require(b.U32(0)==0x004c4453&&b.U16(4)==22,"Unsupported SDL revision");int n=b.U16(6),strings=b.I(20),end=24+32*n;Bin.Require(end<=strings&&strings<=bytes.Length,"SDL string table");Tracks=new Track[n];
   string Str(int off){Bin.Require(off>=0&&off<bytes.Length-strings,"SDL string offset");int p=strings+off,q=p;while(q<bytes.Length&&bytes[q]!=0)q++;Bin.Require(q<bytes.Length,"SDL unterminated string");return Encoding.UTF8.GetString(bytes,p,q-p);}
   for(int i=0;i<n;i++){int p=24+32*i;uint f=b.U32(p);var t=new Track{Index=i,Flags=f,Kind=(int)(f&255),Count=(int)(f>>16),Parent=b.U32(p+4),Name=Str(b.I(p+8)),Hash=b.U32(p+12),X=b.U32(p+16),Y=b.U32(p+20),KeyOffset=b.I(p+24),ValueOffset=b.I(p+28)};Tracks[i]=t;int k=t.KeyOffset,v=t.ValueOffset;if(k!=0||v!=0)Bin.Require(k>=end&&k<strings&&v>=end&&v<strings,"SDL key/value bounds");if(t.Count!=1||k==0||v==0)continue;Bin.Require(k<=strings-4,"SDL key range");t.KeyWord=b.U32(k);int size=t.Kind==8?12:t.Kind==11?1:t.Kind==6||t.Kind==9||t.Kind==13?4:0;if(size==0)continue;Bin.Require(v<=strings-size,"SDL value range");switch(t.Kind){case 6:t.UInt=b.U32(v);break;case 8:t.Floats=new[]{b.F(v),b.F(v+4),b.F(v+8)};break;case 9:t.Floats=new[]{b.F(v)};break;case 11:t.UInt=b.B(v);break;case 13:int off=b.I(v);Bin.Require(off<bytes.Length-strings-4,"SDL resource offset");t.ResourceType=b.U32(strings+off);t.Resource=Str(off+4);break;}t.Decoded=true;}
  }
  // Provisional render policy: the corpus audit confirms mode 7 is used by primary
  // ScrBaseModel architecture. Keep the existing special-model policy for other objects.
  internal bool PreviewModelActive(Track obj,bool includeSpecial){var draw=Property(obj,"mDrawMode");return includeSpecial||draw==null||draw.UInt!=7||string.Equals(obj.Name,"ScrBaseModel",StringComparison.Ordinal);}
  internal Track Property(Track obj,string name){Track found=null;foreach(var t in Tracks)if(t.Decoded&&t.Parent==(uint)obj.Index&&t.Name==name){Bin.Require(found==null,"Duplicate SDL property "+name);found=t;}return found;}
  // Role assertions inspect the scheduler contents, never the resource name.
  internal bool HasModelReferences(){foreach(var t in Tracks)if(t.Kind==2){var m=Property(t,"mpModel");if(m?.Resource!=null&&m.ResourceType==0x58a15856u)return true;}return false;}
  internal bool HasLightRecords(){foreach(var t in Tracks)if(t.Kind==2){var pos=Property(t,"mPos");var rgb=Property(t,"mColor");var start=Property(t,"mStart");var end=Property(t,"mEnd");if(pos?.Floats?.Length==3&&rgb?.Floats?.Length==3&&start?.Floats?.Length==1&&end?.Floats?.Length==1)return true;}return false;}
  internal bool HasFilterRecords(){foreach(var t in Tracks)if(t.Kind==2&&(t.Name=="InfiniteLight"||t.Name=="HemiSphereLightExt"||t.Name=="ColorFogExt"||t.Name=="BloomFilter"||t.Name=="DOFFilter"||t.Name=="ColorCorrectFilter"))return true;return false;}
  internal static bool HasRole(byte[] bytes,string role){Scheduler d;try{d=new Scheduler(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){return false;}return role=="render"?d.HasModelReferences():role=="lighting"?d.HasLightRecords():role=="filter"?d.HasFilterRecords():false;}
 }
}
