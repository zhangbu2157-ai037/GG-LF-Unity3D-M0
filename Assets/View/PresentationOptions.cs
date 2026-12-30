using UnityEngine;

namespace GeneGearView
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class PresentationOptions
    {
        public const string TierKey="gglf3d.quality", SoundKey="gglf3d.effects", TouchKey="gglf3d.touch";
        public static int Tier { get; private set; }=1;
        public static int Volume { get; private set; }=65;
        public const string ShakeKey="gglf3d.shake";
        public const string SparksKey="gglf3d.sparks";
        public static bool Sparks { get; private set; }=true;
        public static bool Shake { get; private set; }
        public static bool LargeTouch { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            Tier=1;
            Volume=65;
            Shake=LargeTouch=false;
            Sparks=true;
        }

        public static void Apply()
        {
            Tier=Mathf.Clamp(PlayerPrefs.GetInt(TierKey,1),0,2);
            Volume=Mathf.Clamp(PlayerPrefs.GetInt(SoundKey,65),0,100);
            Shake=PlayerPrefs.GetInt(ShakeKey,0)!=0;
            Sparks=PlayerPrefs.GetInt(SparksKey,1)!=0;
            LargeTouch=PlayerPrefs.GetInt(TouchKey,Application.isMobilePlatform ? 1 : 0)!=0;
            QualitySettings.shadows=Tier==0 ? ShadowQuality.Disable : ShadowQuality.All;
            QualitySettings.shadowResolution=Tier==2 ? ShadowResolution.High : ShadowResolution.Medium;
            Shader.SetGlobalFloat("_GGDapple",Tier==0 ? 0 : 1);
            QualitySettings.shadowCascades=Tier==2 ? 2 : 0;
            QualitySettings.shadowDistance=Tier==2 ? 44 : 30;
            QualitySettings.antiAliasing=Tier==2 ? 4 : Tier==1 ? 2 : 0;
            QualitySettings.lodBias=Tier==0 ? .65f : Tier==1 ? 1 : 1.4f;
        }
        public static void Illuminate(int value,Light sun,Light logo)
        {
            float gain=.70f+Mathf.Clamp(value,0,100)*.006f;
            Shader.SetGlobalFloat("_GGFill",gain-1);
            RenderSettings.fogColor=new Color(.36f,.55f,.57f)*gain;
            RenderSettings.ambientSkyColor=new Color(.53f,.633f,.724f)*gain;
            RenderSettings.ambientEquatorColor=new Color(.354f,.448f,.5f)*gain;
            RenderSettings.ambientGroundColor=new Color(.18f,.286f,.284f)*gain;
            if (sun)
            {
                sun.intensity=1.16f*gain;
                sun.shadows=Tier==0 ? LightShadows.None : LightShadows.Soft;
                sun.shadowStrength=.84f;
                sun.shadowBias=.028f;
                sun.shadowNormalBias=.22f;
                sun.shadowNearPlane=.2f;
            }
            if (logo) logo.intensity=2.55f*gain;
            SceneDetail3D.IlluminateWater(gain);
        }
    }
}
