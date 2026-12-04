using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.Animations;
using UnityEngine;
namespace UnityMT {
 public sealed partial class ModImporter {
  // Explicit selection overrides the archive-local, compatibility-gated discovery result.
  // Discovery alone does not imply a playback policy.
  public string experimentalMotionResource="";
  [Tooltip("Auto-selected archive-local LMT resource; explicit Motion Resource overrides it.")] public string experimentalAutoMotionResource="";
  public float experimentalMotionFrameRate=30f;
  [Tooltip("Explicit original motion slot for native playback; -1 disables playback. Not an inferred game state.")]
  public int experimentalPlaybackSlot=-1;
  [Tooltip("Repeat the explicitly selected preview motion. Not a decoded game loop flag.")]
  public bool experimentalPlaybackLoop=false;
  void AttachRigidMotionClips(AssetImportContext ctx,RigidModel model,Transform root,Transform[] bones){
   string resource=string.IsNullOrWhiteSpace(experimentalMotionResource)?experimentalAutoMotionResource:experimentalMotionResource;
   if(string.IsNullOrWhiteSpace(resource))return;
   RigidMotion motion;
   try{
    Bin.Require(experimentalMotionFrameRate>=1&&experimentalMotionFrameRate<=240,"Preview frame rate must be 1–240");
    string path=ImportPaths.Resource(ctx.assetPath,resource,".mtlmt");
    var source=ImportPaths.Resolve<SourceDataAsset>(ctx,path);
    Bin.Require(source!=null&&source.sourceFormat=="LMT"&&source.motionGraph!=null,"LMT source graph unavailable; import or reimport its source asset");
    motion=new RigidMotion(source.nodes,source.motionGraph,model);
   }catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException||ex is UnauthorizedAccessException){ctx.LogImportWarning("Experimental LMT clip export skipped: "+ex.Message);return;}
   AnimationClip selected=null;
   foreach(var m in motion.Motions){
    var clip=new AnimationClip{name="motion_"+m.Slot.ToString("D3"),frameRate=experimentalMotionFrameRate};
    foreach(var track in m.Tracks){
     int slot=Array.IndexOf(model.Ids,track.BoneId);string path=AnimationUtility.CalculateTransformPath(bones[slot],root);
     int components=track.Channel==0?4:3;string property=track.Channel==0?"m_LocalRotation":track.Channel==1?"m_LocalPosition":"m_LocalScale";
     var values=new float[track.Values.Length][];Quaternion previous=Quaternion.identity;
     for(int k=0;k<values.Length;k++){
      var v=track.Values[k];if(track.Channel==0){var q=new Quaternion(mirrorZ?-v[0]:v[0],mirrorZ?-v[1]:v[1],v[2],v[3]).normalized;if(k>0&&Quaternion.Dot(previous,q)<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w);previous=q;values[k]=new[]{q.x,q.y,q.z,q.w};}
      else if(track.Channel==1)values[k]=new[]{v[0]*scale,v[1]*scale,v[2]*scale*(mirrorZ?-1:1)};
      else values[k]=new[]{v[0],v[1],v[2]};
     }
     for(int c=0;c<components;c++){
      bool pad=track.Frames[track.Frames.Length-1]<m.FrameCount-1;var keys=new Keyframe[values.Length+(pad?1:0)];for(int k=0;k<values.Length;k++)keys[k]=new Keyframe(track.Frames[k]/experimentalMotionFrameRate,values[k][c]);if(pad)keys[keys.Length-1]=new Keyframe((m.FrameCount-1)/experimentalMotionFrameRate,values[values.Length-1][c]);
      // Linear component curves are an explicitly provisional preview, not original MT interpolation.
      var curve=new AnimationCurve(keys);for(int k=0;k<keys.Length;k++){AnimationUtility.SetKeyLeftTangentMode(curve,k,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,k,AnimationUtility.TangentMode.Linear);}
      AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),property+"."+"xyzw"[c]),curve);
     }
    }
    clip.EnsureQuaternionContinuity();ctx.AddObjectToAsset(clip.name,clip);
    if(m.Slot==experimentalPlaybackSlot)selected=clip;
   }
   if(experimentalPlaybackSlot>=0){
    if(selected==null)ctx.LogImportWarning("Explicit playback slot not exported; leaving model in rest pose.");
    else AttachPlayback(ctx,root.gameObject,selected);
   }
   ctx.LogImportWarning($"Experimental LMT: {motion.Motions.Count} native clip subassets; configurable preview FPS and linear interpolation. Playback requires explicit slot selection.");
  }
  void AttachPlayback(AssetImportContext ctx,GameObject root,AnimationClip source){
   // Keep the source motion clips unchanged. All generated objects belong to this import;
   // no AssetDatabase writes, Undo operations or external controllers during import.
   var playback=UnityEngine.Object.Instantiate(source);playback.name="preview_playback_clip";
   var settings=AnimationUtility.GetAnimationClipSettings(playback);settings.loopTime=experimentalPlaybackLoop;AnimationUtility.SetAnimationClipSettings(playback,settings);
   var state=new AnimatorState{name=source.name,motion=playback,speed=1f,writeDefaultValues=false,hideFlags=HideFlags.HideInHierarchy};
   var machine=new AnimatorStateMachine{name="Preview",hideFlags=HideFlags.HideInHierarchy};
   machine.states=new[]{new ChildAnimatorState{state=state,position=new Vector3(250,80,0)}};machine.defaultState=state;
   var controller=new AnimatorController{name="preview_playback_controller"};
   controller.layers=new[]{new AnimatorControllerLayer{name="Preview",stateMachine=machine,defaultWeight=1f,syncedLayerIndex=-1}};
   ctx.AddObjectToAsset("preview_playback_clip",playback);ctx.AddObjectToAsset("preview_playback_state",state);ctx.AddObjectToAsset("preview_playback_machine",machine);ctx.AddObjectToAsset("preview_playback_controller",controller);
   var animator=root.AddComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
   ctx.LogImportWarning($"Explicit preview playback: {source.name}; loop={experimentalPlaybackLoop}. Not original motion-selection semantics.");
  }
 }
}
