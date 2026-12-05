using System;
namespace UnityMT {
 // Direct equation primitives recovered from PC MFX SHA256
 // 0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef.
 // These are numerical functions, not claims about active runtime permutations.
 public static class LegacyLightingEquations {
  static double Sat(double x)=>Math.Min(1,Math.Max(0,x));
  // FDistanceAttenuation (slot 1309), FDistanceAttenuationSquareLaw (1310).
  public static double Attenuation(double distance,double start,double invRange,bool squared){
   double a=1-Sat((distance-start)*invRange);return squared?a*a:a;
  }
  // getAngularAttenuation (1311), cosAngle = dot(-spotDir,lightDir).
  public static double Angular(double cosAngle,double offset,double scale,double exponent)=>Math.Pow(Sat((cosAngle-offset)*scale),exponent);
  // FBRDFHalfLambert (1371) and FBRDFDeferredLighting (1793). Forward
  // gate/backlight and deferred flag handling are outside this scalar primitive.
  public static double Diffuse(double nDotL,double blend){
   double linear=Math.Max(0,nDotL),half=Math.Pow(nDotL*.5+.5,2.7);
   return linear+(half-linear)*blend;
  }
  public static double Specular(double nDotH,double shininess)=>Math.Pow(Math.Max(nDotH,1e-5),shininess);
  // FDistanceFog variants 1256–1260. Deliberately retain original domain behavior.
  public static double Fog(int mode,double distance,double start,double invRange,double density){
   double d=distance*invRange;
   switch(mode){
    case 0:return density*Sat((distance-start)*invRange);
    case 1:return density*(1-Math.Exp(-d));
    case 2:return density*(1-Math.Exp(-d*d));
    case 3:return density*Math.Exp(-1/d);
    case 4:double x=1/d;return density*Math.Exp(-x*x);
    default:throw new ArgumentOutOfRangeException(nameof(mode));
   }
  }
  // FToneMap 1035, selected alternatives 2109–2112. Scalar per RGB channel.
  public static double Tone(int mode,double color,double relativeEncode){
   double x=color*relativeEncode;
   switch(mode){case 0:return color;case 1:return x;case 2:return 1-Math.Exp(-x);case 3:return Math.Pow(1-Math.Exp(-2*x),1.5);case 4:return x/(1+x);default:throw new ArgumentOutOfRangeException(nameof(mode));}
  }
  public static double EncodeLogLight(double light,double k)=>Math.Pow(2,-light*k);
  public static double DecodeLogLight(double encoded,double k)=>Math.Min(-Math.Log(encoded,2),8)*k;
  // Audit 21: exact recovered scalar and componentwise material equations.
  public static double Fresnel(double nDotV,double f0)=>f0+(1-f0)*Math.Pow(1-nDotV,5);
  public static double DiffuseChannel(double direct,double ambient,double color,double occlusion)=>(direct+ambient)*color*occlusion;
  public static double SpecularChannel(double direct,double color,double reflection,double occlusion)=>(direct*color+reflection)*occlusion;
  public static double FinalChannel(double albedo,double diffuse,double specular,double fresnel)=>albedo*diffuse+specular*fresnel;
  // Seven float4 vectors as stored by shader CBAmbient.fSHCoef, not native SHFACTOR.
  public static double[] EvaluatePackedSH(double nx,double ny,double nz,double[] coefficients){
   if(coefficients==null||coefficients.Length!=28)throw new ArgumentException("Exactly seven float4 shader coefficients required",nameof(coefficients));
   double[] a={nx,ny,nz,1},b={nx*ny,ny*nz,nz*nz,nz*nx};double c=nx*nx-ny*ny;
   var result=new double[3];
   for(int channel=0;channel<3;channel++){
    for(int i=0;i<4;i++)result[channel]+=coefficients[4*channel+i]*a[i]+coefficients[4*(channel+3)+i]*b[i];
    result[channel]+=coefficients[24+channel]*c;
   }
   return result;
  }
  // Native Graphlit custom-function node. Recovered weight formulas above, but
  // the RGB sum and explicit single-light inputs are a controlled preview, not
  // a reconstruction of MT light gates, shadowing, reflection, fog, or BRDF.
  // ViewDirectionWS points toward camera, i.e. negative original eye_dir.
  public const string DirectPreviewHlsl=@"float3 UnityMTLegacyDirectPreview(float3 albedo, float3 normalTS, float3 specularColor, float shininess, float halfLambertBlend, float3 ambient, float3 emission, float3 lightDirection, float3 lightColor, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 ViewDirectionWS)
{
    float3 N = normalize(normalTS.x * TangentWS + normalTS.y * BitangentWS + normalTS.z * NormalWS);
    float3 L = normalize(lightDirection);
    float3 V = normalize(ViewDirectionWS);
    float3 H = normalize(L + V);
    float ndl = clamp(dot(N, L), -1.0, 1.0);
    float diffuseWeight = lerp(max(0.0, ndl), pow(ndl * 0.5 + 0.5, 2.7), halfLambertBlend);
    float specularWeight = pow(max(dot(N, H), 1e-5), shininess);
    return albedo * ambient + (albedo * diffuseWeight + specularColor * specularWeight) * lightColor + emission;
}";
  // Graphlit's pinned light adapter supplies Unity light enumeration, attenuation,
  // and shadowing. MT distance/light-group and gate semantics are NOT substituted.
  // Explicit ambient, reflection, Fresnel and occlusion inputs retain independence.
  public const string UnityAmbientHlsl=@"float3 UnityMTUnityAmbient(float3 normalTS, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 PositionWS)
{
    float3 N = SafeNormalize(normalTS.x * TangentWS + normalTS.y * BitangentWS + normalTS.z * NormalWS);
    return SampleSH(N, PositionWS);
}";
  public const string ForwardPreviewHlsl=@"void UnityMTLegacyAccumulate(Light light, float3 N, float3 V, float shininess, float halfLambertBlend, inout float3 diffuse, inout float3 specular)
{
    if (!light.enabled) return;
    float3 L = SafeNormalize(light.direction);
    float3 H = SafeNormalize(L + V);
    float ndl = clamp(dot(N, L), -1.0, 1.0);
    float dw = lerp(max(0.0, ndl), pow(ndl * 0.5 + 0.5, 2.7), halfLambertBlend);
    float sw = pow(max(dot(N, H), 1e-5), shininess);
    float3 energy = light.color * light.distanceAttenuation * light.shadowAttenuation;
    if (!light.specularOnly) diffuse += energy * dw;
    specular += energy * sw;
}
float3 UnityMTLegacyForwardPreview(float3 albedo, float3 normalTS, float3 specularColor, float shininess, float halfLambertBlend, float3 ambient, float3 emission, float occlusion, float fresnel, float3 diffuseColor, float3 reflection, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 ViewDirectionWS, float3 PositionWS, float4 LightmapUV, float4 PositionCSRaw)
{
    float3 N = SafeNormalize(normalTS.x * TangentWS + normalTS.y * BitangentWS + normalTS.z * NormalWS);
    float3 V = SafeNormalize(ViewDirectionWS);
    float3 directDiffuse = 0;
    float3 directSpecular = 0;
    Light main = GetMainLight(PositionWS, TransformWorldToShadowCoord(PositionWS), LightmapUV.xy);
    UnityMTLegacyAccumulate(main, N, V, shininess, halfLambertBlend, directDiffuse, directSpecular);
    #ifdef VERTEXLIGHT_ON
    for (uint i = 0; i < GetAdditionalLightCount(); i++)
    {
        Light light = GetAdditionalLight(PositionWS, i);
        UnityMTLegacyAccumulate(light, N, V, shininess, halfLambertBlend, directDiffuse, directSpecular);
    }
    #endif
    #ifdef UNIVERSALRP
    uint pixelLightCount = GetAdditionalLightsCount();
    uint meshRenderingLayers = GetMeshRenderingLayer();
    InputData inputData = (InputData)0;
    inputData.positionWS = PositionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(PositionCSRaw);
    LIGHT_LOOP_BEGIN(pixelLightCount)
        URPLight additional = GetAdditionalLight(lightIndex, PositionWS, SampleShadowMask(LightmapUV.xy));
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(additional.layerMask, meshRenderingLayers))
        #endif
        {
            Light light;
            CopyUniversalLight(light, additional);
            UnityMTLegacyAccumulate(light, N, V, shininess, halfLambertBlend, directDiffuse, directSpecular);
        }
    LIGHT_LOOP_END
    #endif
    #ifdef UNITY_PASS_FORWARDADD
    ambient = 0;
    reflection = 0;
    emission = 0;
    #endif
    float3 diffuse = (directDiffuse + ambient) * diffuseColor * occlusion;
    float3 specular = (directSpecular * specularColor + reflection) * occlusion;
    return albedo * diffuse + specular * fresnel + emission;
}";
 }
}
