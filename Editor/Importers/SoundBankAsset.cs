using System;
using UnityEngine;
namespace UnityMT {
 public sealed class SoundBankAsset : ScriptableObject {
  [Serializable] public sealed class Program {public int id,first,count;public string packed,flags;}
  [Serializable] public sealed class Element {public string resource,type;public AudioClip clip;public byte[] raw;}
  public Program[] programs; public Element[] elements; public byte[] buses;
 }
}
