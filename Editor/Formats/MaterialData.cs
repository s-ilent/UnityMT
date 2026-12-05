using System;
using System.Collections.Generic;
namespace UnityMT {
 internal sealed class MaterialData {
  internal sealed class Record {internal uint Hash;internal uint[] Header;internal uint[] Commands;}
  internal readonly string[] Textures;internal readonly Record[] Records;
  internal MaterialData(byte[] bytes){var b=new Bin(bytes);b.Magic("MRL");Bin.Require(b.U32(4)==34,"Only MRL v34 supported");int nm=b.I(8),nt=b.I(12),to=b.I(20),mo=b.I(24);b.Range(to,76L*nt);b.Range(mo,60L*nm);Textures=new string[nt];for(int i=0;i<nt;i++){Bin.Require(b.U32(to+i*76)!=0,"Generated LUT texture candidate is source-only");Textures[i]=b.Text(to+i*76+12,64).Replace('\\','/');}Records=new Record[nm];var seen=new HashSet<uint>();for(int i=0;i<nm;i++){int p=mo+60*i;var r=new Record{Hash=b.U32(p+4),Header=new uint[15]};Bin.Require(seen.Add(r.Hash),"Duplicate material hash");for(int j=0;j<15;j++)r.Header[j]=b.U32(p+4*j);int count=(int)(r.Header[6]&0xfff),o=checked((int)r.Header[13]);b.Range(o,12L*count);r.Commands=new uint[count*3];for(int j=0;j<count;j++){for(int k=0;k<3;k++)r.Commands[j*3+k]=b.U32(o+j*12+k*4);if((r.Commands[j*3]&15)==3)Bin.Require(r.Commands[j*3+1]>0&&r.Commands[j*3+1]<=nt,"Bad texture index");}Records[i]=r;}}
 }
}
