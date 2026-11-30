using UnityEngine.VFX;

namespace UnityEditor.VFX
{
    public static class VFXForgeCullingFlags
    {
        public static void SetAlwaysSimulate(VisualEffectAsset asset)
        {
            var resource = asset.GetResource();
            if (resource == null || resource.cullingFlags == VFXCullingFlags.CullNone)
            {
                return;
            }

            resource.cullingFlags = VFXCullingFlags.CullNone;
            resource.WriteAsset();
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(asset), ImportAssetOptions.ForceUpdate);
        }
    }
}
