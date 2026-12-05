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
 }
}
