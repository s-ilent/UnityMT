using System;
using UnityEngine;
namespace UnityMT {
 // Editor inspection asset. No runtime playback or invented emitter geometry.
 public sealed class SpatialResourceAsset:ScriptableObject {
  [Serializable] public sealed class Reference {public string resourceClass,path;public int byteOffset;public UnityEngine.Object asset;}
  [Serializable] public sealed class Field {public string name;public byte[] descriptor;public int nameOffset,nameLength;public bool nameUtf8;}
  [Serializable] public sealed class SchemaType {public string hash;public Field[] fields;}
  [Serializable] public sealed class Record {public int id;public string path;public float output;public byte[] raw;}
  public string format,category;public int stage,area,layoutCount,schemaOffset,valueOffset,flags;public string declaredCount,categoryHash;
  public int[] bgmIds;public float[] equalizerLengths;public byte[] areaFlags;
  public Reference[] references;public SchemaType[] schema;public Record[] records,secondaryRecords;
 }
}
