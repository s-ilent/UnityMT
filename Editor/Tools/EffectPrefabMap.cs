using System;
using UnityEngine;
namespace UnityMT {
 [CreateAssetMenu(menuName="UnityMT/Effect prefab map",fileName="EffectPrefabMap")]
 public sealed class EffectPrefabMap:ScriptableObject {
  [Serializable] public sealed class Binding {public string effectListPath;public GameObject prefab;}
  public Binding[] bindings=Array.Empty<Binding>();
 }
}
