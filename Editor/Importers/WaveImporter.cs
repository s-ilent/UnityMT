using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"mtwav")] public sealed class WaveImporter:ScriptedImporter {
  public override void OnImportAsset(AssetImportContext ctx){var wave=new AdpcmWave(File.ReadAllBytes(ctx.assetPath));string name=Path.GetFileNameWithoutExtension(ctx.assetPath);var clip=AudioClip.Create(name,wave.Samples.Length,1,wave.Rate,false);var samples=new float[wave.Samples.Length];for(int i=0;i<samples.Length;i++)samples[i]=wave.Samples[i]/32768f;if(!clip.SetData(samples,0))throw new InvalidDataException("Unity rejected PCM samples");
   var report=new StringBuilder($"Microsoft ADPCM mono; {wave.Rate} Hz; {samples.Length} samples. Sampler loops (id,type,start,end,fraction,play count):\n");foreach(var loop in wave.Loops)report.AppendLine(string.Join(",",loop));report.AppendLine("Loop metadata retained only; no playback or emitters inferred.");ctx.AddObjectToAsset("metadata",new TextAsset(report.ToString()){name="Audio metadata"});ctx.AddObjectToAsset("clip",clip);ctx.SetMainObject(clip);
  }
 }
}
