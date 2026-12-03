using System;
using System.Collections.Generic;
namespace UnityMT {
 // Observed DDON mono Microsoft ADPCM. RIFF container may have proprietary trailing chunks.
 internal sealed class AdpcmWave {
  internal readonly int Rate, BlockAlign, SamplesPerBlock;
  internal readonly short[] Samples;
  internal readonly List<uint[]> Loops=new List<uint[]>();
  static readonly int[] Adapt={230,230,230,230,307,409,512,614,768,614,512,409,307,230,230,230};
  internal AdpcmWave(byte[] bytes){var b=new Bin(bytes);b.Magic("RIFF");Bin.Require(b.Text(8,4)=="WAVE","Not WAVE");int end=checked(b.I(4)+8);b.Range(12,end-12);int fmt=-1,fmtSize=0,data=-1,dataSize=0,fact=-1;
   for(int p=12;p<end;){b.Range(p,8);string kind=b.Text(p,4);int n=b.I(p+4),o=p+8;Bin.Require(o+(long)n+(n&1)<=end,"WAVE chunk exceeds RIFF");
    if(kind=="fmt "){Bin.Require(fmt<0,"Duplicate WAVE format");fmt=o;fmtSize=n;}else if(kind=="data"){Bin.Require(data<0,"Duplicate WAVE data");data=o;dataSize=n;}else if(kind=="fact"&&n>=4)fact=b.I(o);else if(kind=="smpl"){Bin.Require(n>=36,"Short smpl");int count=b.I(o+28);Bin.Require(36L+24L*count<=n,"Truncated smpl loops");for(int i=0;i<count;i++){var loop=new uint[6];for(int j=0;j<6;j++)loop[j]=b.U32(o+36+24*i+4*j);Loops.Add(loop);}}p=checked(o+n+(n&1));}
   Bin.Require(fmt>=0&&fmtSize>=22&&data>=0,"Missing WAVE format or data");Bin.Require(b.U16(fmt)==2&&b.U16(fmt+2)==1&&b.U16(fmt+14)==4,"Only mono Microsoft ADPCM supported");Rate=b.I(fmt+4);BlockAlign=b.U16(fmt+12);SamplesPerBlock=b.U16(fmt+18);int coefficients=b.U16(fmt+20);Bin.Require(Rate>0&&BlockAlign>=7&&SamplesPerBlock==2+(BlockAlign-7)*2&&coefficients>0&&22+4*coefficients<=fmtSize&&dataSize%BlockAlign==0,"Unsupported ADPCM block format");
   int total=checked(dataSize/BlockAlign*SamplesPerBlock);int countSamples=fact<0?total:fact;Bin.Require(countSamples>0&&countSamples<=total,"Invalid WAVE sample count");Samples=new short[countSamples];int write=0;
   void Put(int value){if(write<Samples.Length)Samples[write]=(short)value;write++;}
   for(int p=data;p<data+dataSize;p+=BlockAlign){int predictor=b.B(p);Bin.Require(predictor<coefficients,"ADPCM predictor out of range");int c1=unchecked((short)b.U16(fmt+22+predictor*4)),c2=unchecked((short)b.U16(fmt+24+predictor*4));int delta=b.U16(p+1),s1=unchecked((short)b.U16(p+3)),s2=unchecked((short)b.U16(p+5));Put(s2);Put(s1);
    for(int j=7;j<BlockAlign;j++){int packed=b.B(p+j);for(int k=4;k>=0;k-=4){int nib=(packed>>k)&15;int signed=nib>=8?nib-16:nib;long prediction=((long)s1*c1+(long)s2*c2)/256+signed*(long)delta;int value=(int)Math.Max(-32768,Math.Min(32767,prediction));Put(value);s2=s1;s1=value;delta=(int)Math.Max(16,Math.Min(int.MaxValue,(long)delta*Adapt[nib]/256));}}}
   Bin.Require(write==total,"ADPCM decoded sample count mismatch");
  }
 }
}
