using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CaveExplorer.Editor
{
    public static class CaveAtmosphereSetup
    {
        public const string ProfilePath = CaveArtGenerator.Root + "/CaveVolumeProfile.asset";
        const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";

        public static void ConfigureURPForDynamicShadows()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            var settings = new SerializedObject(pipeline);
            settings.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            settings.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8;
            settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
            settings.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
            settings.FindProperty("m_SoftShadowsSupported").boolValue = true;
            settings.FindProperty("m_SupportsLightCookies").boolValue = true;
            settings.FindProperty("m_SupportsHDR").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(pipeline);
        }

        public static VolumeProfile GenerateProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            T Effect<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var effect))
                {
                    effect = profile.Add<T>();
                    effect.name = typeof(T).Name;
                    effect.hideFlags = HideFlags.HideInHierarchy;
                    AssetDatabase.AddObjectToAsset(effect, profile);
                }
                effect.active = true;
                EditorUtility.SetDirty(effect);
                return effect;
            }

            Effect<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom = Effect<Bloom>();
            bloom.threshold.Override(.92f);
            bloom.intensity.Override(.23f);
            bloom.scatter.Override(.57f);
            var vignette = Effect<Vignette>();
            vignette.intensity.Override(.29f);
            vignette.smoothness.Override(.48f);
            Effect<FilmGrain>().intensity.Override(.105f);
            var color = Effect<ColorAdjustments>();
            color.contrast.Override(7);
            color.saturation.Override(-9);
            color.postExposure.Override(.12f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }
    }
}
