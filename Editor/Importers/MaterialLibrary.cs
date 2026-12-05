using System;
using UnityEngine;
namespace UnityMT {
 // Editor-only asset metadata. No component from this assembly is attached to model prefabs.
 public sealed class MaterialLibrary : ScriptableObject {
  [Serializable] public sealed class Entry {public string hash;public string sourceName;public string[] headerWords;public string[] commandWords;public Material material;public string projectionStatus;}
  public string[] texturePaths;
  public Texture[] textures;
  public Entry[] entries;
  public Material Find(uint hash) {string h=hash.ToString("x8");foreach(var e in entries)if(e.hash==h)return e.material;return null;}
 }
}
