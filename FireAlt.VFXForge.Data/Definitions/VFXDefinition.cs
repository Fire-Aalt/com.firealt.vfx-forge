using Unity.Scripting.LifecycleManagement;
using System;
using FireAlt.Core.Inspectors;
using FireAlt.Core.ObjectManagement;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.VFX;

namespace FireAlt.VFXForge.Data
{
    [NoAutoStaticsCleanup]
    public class VFXDefinition : ScriptableObject, IUID
    {
        [SerializeField, InspectorReadOnly]
        internal ushort key;
        
        int IUID.ID
        {
            get => key;
            set
            {
                if (value is < 0 or > ushort.MaxValue)
                {
                    Debug.LogError("Ran out of keys");
                    return;
                }

                key = (ushort)value;
            }
        }
        
        public static implicit operator VFXKey(VFXDefinition definition)
        {
            return definition == null ? 0 : definition.key;
        }
        
        public VisualEffectAsset visualEffectAsset;
        public int initialCapacity = 64;
        public bool useMaxCapacity;
        [ShowIf(nameof(useMaxCapacity))]
        public int maxCapacity = 128;
        public float timeoutDuration = 30f;
        
        [EnumToggleButtons]
        public VFXType vfxType;
        [VFXDataTypeDropdown(VFXDataTypeBakerKind.Data)]
        public ulong vfxDataType;
        [VFXDataTypeDropdown(VFXDataTypeBakerKind.ArrayData)]
        public ulong vfxArrayDataType;
        
        public bool IsPersistent => vfxType == VFXType.Persistent;
        public int InitialCapacity => math.max(initialCapacity, 0);
        public int MaxCapacity => math.max(maxCapacity, InitialCapacity);
        public int DataGpuSize => DataTypeInfo.GpuSize;
        public int ArrayDataGpuSize => ArrayDataTypeInfo.GpuSize;
        
        public VFXTypeRegistry.TypeInfo DataTypeInfo => VFXTypeRegistry.GetTypeInfo(vfxDataType);
        public VFXTypeRegistry.TypeInfo ArrayDataTypeInfo => VFXTypeRegistry.GetTypeInfo(vfxArrayDataType);
        
#if UNITY_EDITOR
        public static event Action OnVFXDefinitionChanged = delegate { };

        private void OnEnable()
        {
            // The referenced VFX asset may still be importing while this definition loads.
            UnityEditor.EditorApplication.delayCall += WarnIfCulledSimulation;
        }

        private void WarnIfCulledSimulation()
        {
            if (this == null || visualEffectAsset == null)
            {
                return;
            }

            using var serializedAsset = new UnityEditor.SerializedObject(visualEffectAsset);
            var cullingFlags = serializedAsset.FindProperty("m_Infos.m_CullingFlags");
            if (cullingFlags == null || cullingFlags.intValue == 0)
            {
                return;
            }

            Debug.LogWarning($"{name}: '{visualEffectAsset.name}' must use Culling Flags 'Always Recompute Bounds And Simulate'. " +
                             "Otherwise the graph skips its first update after VFX Forge enables it, and the spawns of that frame are lost.",
                this);
        }

        private void OnValidate()
        {
            timeoutDuration = math.max(timeoutDuration, 0);
            initialCapacity = math.max(initialCapacity, 0);
            maxCapacity = math.max(maxCapacity, initialCapacity);
            OnVFXDefinitionChanged.Invoke();
        }
#endif
    }
}
