using System;
namespace UnityMT {
 // Shared bounded row-window mechanics. Format-specific revision, count,
 // ownership and evidence policy remain the caller's responsibility.
 internal static class SourceRecordWindowRules {
  internal static bool TryLength(int sourceLength,int offset,long count,int stride,out int length){
   length=0;
   if(sourceLength<0||offset<0||offset>sourceLength||count<0||stride<=0||count>(sourceLength-offset)/(long)stride)return false;
   length=(int)(count*stride);return true;
  }
  internal static int Length(int sourceLength,int offset,long count,int stride){
   Bin.Require(TryLength(sourceLength,offset,count,stride,out int length),"Source record window outside resource");
   return length;
  }
  internal static byte[] Field(byte[] snapshot,int offset,int count,int stride,int row,int fieldOffset,int width){
   if(row<0||row>=count)throw new ArgumentOutOfRangeException(nameof(row));
   Length(snapshot.Length,offset,count,stride);
   Bin.Require(width>0&&fieldOffset>=0&&fieldOffset<=stride-width,"Source field outside row");
   return new Bin(snapshot).Slice(checked(offset+row*stride+fieldOffset),width);
  }
  internal static byte[] Row(byte[] snapshot,int offset,int count,int stride,int row)=>Field(snapshot,offset,count,stride,row,0,stride);
 }
}
