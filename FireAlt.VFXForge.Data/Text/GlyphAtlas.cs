using FireAlt.Core.Inspectors;
using Unity.Mathematics;
using UnityEngine;

namespace FireAlt.VFXForge.Data
{
    /// <summary>
    /// Fixed-cell glyph atlas data baked by the TMP Glyph Baker window.
    /// Each shift is the glyph's text-shaping advance, in atlas cell units.
    /// </summary>
    public sealed class GlyphAtlas : ScriptableObject
    {
        [InspectorReadOnly]
        public int2 asciiRange;
        [HideInInspector]
        public float[] glyphShifts;
    }
}
