#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using FireAlt.VFXForge.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.VFX;

namespace FireAlt.VFXForge.Tests
{
    public class VFXCullingFlagsTests
    {
        private const string TEMPLATE_PATH = "Packages/com.firealt.vfx-forge/Shaders/Templates/Persistent(Single).vfx";
        private const string COPY_PATH = "Assets/VFXCullingFlagsTest.vfx";
        private const string PACKAGE_GRAPHS_FOLDER = "Packages/com.firealt.vfx-forge/Shaders";
        private const string WARNING = "'VFXCullingFlagsTest' must use Culling Flags";

        private VFXDefinition _definition;

        [TearDown]
        public void TearDown()
        {
            if (_definition != null)
            {
                Object.DestroyImmediate(_definition);
            }
            AssetDatabase.DeleteAsset(COPY_PATH);
        }

        [Test]
        public void PackageGraphsAlwaysSimulate()
        {
            var guids = AssetDatabase.FindAssets("t:VisualEffectAsset", new[] { PACKAGE_GRAPHS_FOLDER });
            Assume.That(guids, Is.Not.Empty);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                Assert.That(GetCullingFlags(AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path)), Is.Zero, path);
            }
        }

        [Test]
        public void SetAlwaysSimulateClearsCullingFlags()
        {
            var asset = CopyCulledTemplate();

            VFXForgeCullingFlags.SetAlwaysSimulate(asset);

            Assert.That(GetCullingFlags(asset), Is.Zero);
            StringAssert.Contains("m_CullingFlags: 0", File.ReadAllText(COPY_PATH));
        }

        [UnityTest]
        public IEnumerator DefinitionWarnsWhenSimulationIsCulled()
        {
            var asset = CopyCulledTemplate();

            LogAssert.Expect(LogType.Warning, new Regex(Regex.Escape(WARNING)));
            CreateDefinition(asset);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator DefinitionDoesNotWarnWhenAlwaysSimulating()
        {
            var asset = CopyCulledTemplate();
            VFXForgeCullingFlags.SetAlwaysSimulate(asset);

            var warned = false;
            void OnLog(string message, string stackTrace, LogType type) => warned |= message.Contains(WARNING);
            Application.logMessageReceived += OnLog;
            try
            {
                CreateDefinition(asset);
                yield return null;
                yield return null;
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            Assert.IsFalse(warned);
        }

        private void CreateDefinition(VisualEffectAsset asset)
        {
            _definition = ScriptableObject.CreateInstance<VFXDefinition>();
            _definition.visualEffectAsset = asset;
        }

        private static VisualEffectAsset CopyCulledTemplate()
        {
            Assert.IsTrue(AssetDatabase.CopyAsset(TEMPLATE_PATH, COPY_PATH));
            var text = File.ReadAllText(COPY_PATH);
            File.WriteAllText(COPY_PATH, text.Replace("m_CullingFlags: 0", "m_CullingFlags: 3"));
            AssetDatabase.ImportAsset(COPY_PATH, ImportAssetOptions.ForceUpdate);

            var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(COPY_PATH);
            Assert.That(GetCullingFlags(asset), Is.EqualTo(3));
            return asset;
        }

        private static int GetCullingFlags(VisualEffectAsset asset)
        {
            using var serializedAsset = new SerializedObject(asset);
            return serializedAsset.FindProperty("m_Infos.m_CullingFlags").intValue;
        }
    }
}
#endif
