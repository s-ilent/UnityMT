using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
namespace UnityMT {
 // Read-only integration gate for the imported prefab, not a substitute for Play Mode.
 public static class RigidPlaybackAudit {
  public static string Audit(string modelPath,int expectedSlot,bool expectedLoop){
   var root=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
   if(!root)throw new InvalidDataException("Missing imported MOD prefab: "+modelPath);
   var all=AssetDatabase.LoadAllAssetsAtPath(modelPath);
   var clips=all.OfType<AnimationClip>().ToArray();var animators=root.GetComponentsInChildren<Animator>(true);
   if(expectedSlot<0){
    if(animators.Length!=0||all.OfType<AnimatorController>().Any()||clips.Any(c=>c.name=="preview_playback_clip"))throw new InvalidDataException("Unexpected playback objects in disabled preview");
    return "PASS playback disabled; source clips="+clips.Length;
   }
   string name="motion_"+expectedSlot.ToString("D3");
   var source=clips.Single(c=>c.name==name);var copy=clips.Single(c=>c.name=="preview_playback_clip");
   if(animators.Length!=1||animators[0].gameObject!=root||animators[0].applyRootMotion)throw new InvalidDataException("Expected exactly one root Animator without root motion");
   var controller=animators[0].runtimeAnimatorController as AnimatorController;
   if(!controller||AssetDatabase.GetAssetPath(controller)!=modelPath||controller.layers.Length!=1)throw new InvalidDataException("Missing or external preview controller");
   var machine=controller.layers[0].stateMachine;
   if(!machine||machine.states.Length!=1||!machine.defaultState||machine.defaultState!=machine.states[0].state||machine.defaultState.name!=name||machine.defaultState.motion!=copy)throw new InvalidDataException("Incorrect preview default state");
   if(AssetDatabase.GetAssetPath(machine)!=modelPath||AssetDatabase.GetAssetPath(machine.defaultState)!=modelPath)throw new InvalidDataException("Missing controller subassets");
   if(AnimationUtility.GetAnimationClipSettings(copy).loopTime!=expectedLoop||AnimationUtility.GetAnimationClipSettings(source).loopTime)throw new InvalidDataException("Unexpected loop policy");
   var bindings=AnimationUtility.GetCurveBindings(source);var copyBindings=AnimationUtility.GetCurveBindings(copy);
   if(bindings.Length==0||bindings.Length!=copyBindings.Length||source.frameRate!=copy.frameRate||source.length!=copy.length)throw new InvalidDataException("Playback copy differs in timing or binding count");
   foreach(var binding in bindings){
    if(binding.type!=typeof(Transform)||string.IsNullOrEmpty(binding.path)||!root.transform.Find(binding.path))throw new InvalidDataException("Unresolved or model-root binding: "+binding.path);
    var a=AnimationUtility.GetEditorCurve(source,binding);var b=AnimationUtility.GetEditorCurve(copy,binding);
    if(a==null||b==null||a.length!=b.length||!a.keys.SequenceEqual(b.keys))throw new InvalidDataException("Playback curve differs: "+binding.path+"/"+binding.propertyName);
   }
   return $"PASS slot={expectedSlot}; loop={expectedLoop}; source clips={clips.Length-1}; bindings={bindings.Length}; duration={source.length:R}";
  }
 }
}
