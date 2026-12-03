Shader "UnityMT/Grass Preview" {
 Properties { _MainTex("Grass",2D)="white"{} _Cutoff("Alpha cutoff",Range(0,1))=0.5 _Color("Tint",Color)=(1,1,1,1) _FadeStart("Preview fade start (m)",Float)=30 _FadeEnd("Preview fade end (m)",Float)=50 }
 SubShader {
 Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "DisableBatching"="True" }
 Cull Off ZWrite On
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #pragma multi_compile_fog
 #include "UnityCG.cginc"
 sampler2D _MainTex; float4 _MainTex_ST; float4 _Color; float _Cutoff, _FadeStart, _FadeEnd;
 struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float3 center:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_FOG_COORDS(1) float distanceToCamera:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
 v2f vert(appdata v){ v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float3 cameraPos=_WorldSpaceCameraPos;
 #if defined(USING_STEREO_MATRICES)
 cameraPos=(unity_StereoWorldSpaceCameraPos[0]+unity_StereoWorldSpaceCameraPos[1])*0.5;
 #endif
 float3 localCam=mul(unity_WorldToObject,float4(cameraPos,1)).xyz;
 float2 dir=localCam.xz-v.center.xz; float l2=dot(dir,dir); float2 right=l2>1e-8?float2(dir.y,-dir.x)*rsqrt(l2):float2(1,0);
 float3 delta=v.vertex.xyz-v.center; float3 p=v.center+float3(right.x*delta.x,delta.y,right.y*delta.x);
 o.distanceToCamera=distance(cameraPos,mul(unity_ObjectToWorld,float4(v.center,1)).xyz); o.pos=UnityObjectToClipPos(float4(p,1)); o.uv=TRANSFORM_TEX(v.uv,_MainTex); UNITY_TRANSFER_FOG(o,o.pos); return o; }
 fixed4 frag(v2f i):SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); fixed4 c=tex2D(_MainTex,i.uv)*_Color; float f=saturate((i.distanceToCamera-_FadeStart)/max(0.01,_FadeEnd-_FadeStart)); clip(c.a-lerp(_Cutoff,1.001,f)); UNITY_APPLY_FOG(i.fogCoord,c); return c; }
 ENDCG
 }
 }
 Fallback Off
}
