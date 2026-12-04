using System;
using System.IO;
using UnityMT;
static class MatrixRelationshipChecks {
 static void Check(float translation, string expected){
  var bytes=new byte[128];for(int bank=0;bank<2;bank++)for(int i=0;i<16;i++){
   float v=i%5==0?1:i==3?(bank==0?2:translation):0;
   Array.Copy(BitConverter.GetBytes(v),0,bytes,bank*64+i*4,4);
  }
  var t=new SourceTree(bytes,"synthetic");ModelSourceTree.MatrixRelationship(t,new Bin(bytes),0,0,64);
  if(t.Nodes.Count!=2||!t.Nodes[1].value.Contains("bank0*bank1="+expected+"; bank1*bank0="+expected+"."))throw new InvalidDataException(t.Nodes[1].value);
 }
 internal static int Run(){Check(-2,"0");Check(1,"3");Console.WriteLine("PASS matrix relationship synthetic cases");return 0;}
}
