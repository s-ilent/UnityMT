using System;
using UnityEngine;
namespace UnityMT {
 public sealed class SoundRequestAsset : ScriptableObject {
  [Serializable] public sealed class Record {public int requestId;public byte[] raw;}
  [Serializable] public sealed class Bank {public string resource;public SoundBankAsset asset;}
  public Record[] records; public Bank[] banks;
 }
}
