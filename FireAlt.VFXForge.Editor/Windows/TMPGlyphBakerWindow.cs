#if UGUI
using System;
using System.Collections.Generic;
using System.IO;
using FireAlt.VFXForge.Data;
using TMPro;
using Unity.Assertions;
using Unity.Mathematics;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.UIElements;

namespace FireAlt.VFXForge.Editor
{
    /// <summary>
    /// Bakes a TextMeshProUGUI font into a fixed-cell glyph atlas texture and a <see cref="GlyphAtlas"/> asset.
    /// Each glyph is centered horizontally on its own ink bounds, and all glyphs share the font's baseline.
    /// </summary>
    [NoAutoStaticsCleanup]
    public class TMPGlyphBakerWindow : EditorWindow
    {
        private const string TITLE = "TMP Glyph Baker";
        private const string DEFAULT_ATLAS_NAME = "GlyphAtlas";
        private const int MIN_CELL_SIZE = 8;
        private const float FIELD_SPACING = 6f;
        private const float BAKE_CANVAS_SIZE = 2000f;

        private static readonly List<int> SupersampleOptions = new() { 1, 2, 4, 8 };
        private static readonly Color SuccessColor = new(0.6f, 0.9f, 0.6f);
        private static readonly Color WarningColor = new(0.95f, 0.8f, 0.4f);
        private static readonly Color ErrorColor = new(0.95f, 0.5f, 0.5f);

        private ObjectField _sourceTextField;
        private IntegerField _cellSizeField;
        private IntegerField _asciiStartField;
        private IntegerField _asciiEndField;
        private SliderInt _paddingField;
        private PopupField<int> _supersampleField;
        private EnumField _filterModeField;
        private IntegerField _cellPaddingField;
        private TextField _outputFolderField;
        private TextField _atlasNameField;
        private Label _statusLabel;

        [MenuItem("FireAlt/TMP Glyph Baker")]
        public static void ShowWindow()
        {
            var window = GetWindow<TMPGlyphBakerWindow>();
            window.titleContent = new GUIContent(TITLE);
            window.minSize = new Vector2(400, 480);
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = root.style.paddingBottom = 10;

            _sourceTextField = AddField(root, new ObjectField("Source Text (TMP UGUI)")
            {
                objectType = typeof(TextMeshProUGUI),
                allowSceneObjects = true,
                tooltip = "The TextMeshProUGUI whose font settings are baked. It is never modified.",
            });
            _cellSizeField = AddField(root, new IntegerField("Glyph Cell Size (px)")
            {
                value = 64,
                tooltip = "Width and height, in pixels, of each square glyph cell.",
            });

            var advanced = AddField(root, new Foldout { text = "Advanced Options", value = false });
            _asciiStartField = AddField(advanced, new IntegerField("ASCII Range Start") { value = 32 });
            _asciiEndField = AddField(advanced, new IntegerField("ASCII Range End") { value = 126 });
            _paddingField = AddField(advanced, new SliderInt("Padding (%)", 0, 40)
            {
                value = 15,
                showInputField = true,
                tooltip = "Empty margin inside each cell, as a percentage of the cell size.",
            });
            _supersampleField = AddField(advanced, new PopupField<int>("Supersampling", SupersampleOptions, 2,
                FormatSupersample, FormatSupersample)
            {
                tooltip = "Renders each glyph at N× resolution and box-downsamples it for antialiasing.",
            });
            _filterModeField = AddField(advanced, new EnumField("Atlas Filter Mode", FilterMode.Point));
            _cellPaddingField = AddField(advanced, new IntegerField("Cell Padding (px)")
            {
                value = 1,
                tooltip = "Transparent border around each cell that prevents bilinear bleeding between glyphs.",
            });
            _outputFolderField = AddField(advanced, new TextField("Output Folder") { value = "Assets/GlyphAtlases" });
            _atlasNameField = AddField(advanced, new TextField("Atlas Name") { value = DEFAULT_ATLAS_NAME });
            advanced.Add(new HelpBox("Writes a PNG atlas and a GlyphAtlas asset that stores each glyph's " +
                "TMP text-shaping advance in cell units.", HelpBoxMessageType.Info));

            var processButton = AddField(root, new Button(OnProcessClicked) { text = "Process" });
            processButton.style.height = 28;
            processButton.style.marginTop = FIELD_SPACING;

            _statusLabel = AddField(root, new Label { style = { whiteSpace = WhiteSpace.Normal } });
        }

        private static T AddField<T>(VisualElement parent, T field) where T : VisualElement
        {
            field.style.marginBottom = FIELD_SPACING;
            parent.Add(field);
            return field;
        }

        private static string FormatSupersample(int factor) => factor + "x";

        private void OnProcessClicked()
        {
            var settings = ReadSettings();
            var error = Validate(settings);
            if (error != null)
            {
                ShowError(error);
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                ShowStatus("Bake cancelled: open scenes must be saved so they can be restored after baking.",
                    WarningColor);
                return;
            }

            var sceneSetup = EditorSceneManager.GetSceneManagerSetup();
            if (Array.Exists(sceneSetup, setup => string.IsNullOrEmpty(setup.path)))
            {
                ShowError("Save every open scene so it can be reopened after baking, then try again.");
                return;
            }

            try
            {
                var result = Bake(settings, sceneSetup);
                ShowStatus(FormatResult(result), SuccessColor);

                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(result.TexturePath);
                Selection.activeObject = texture;
                EditorGUIUtility.PingObject(texture);
            }
            catch (Exception ex)
            {
                ShowError("Bake failed: " + ex.Message);
                Debug.LogException(ex);
            }
        }

        private BakeSettings ReadSettings()
        {
            var outputFolder = _outputFolderField.value.Replace('\\', '/').TrimEnd('/');
            return new BakeSettings
            {
                Source = _sourceTextField.value as TextMeshProUGUI,
                CellSize = _cellSizeField.value,
                AsciiRange = new int2(_asciiStartField.value, _asciiEndField.value),
                Padding = _paddingField.value / 100f,
                Supersample = _supersampleField.value,
                FilterMode = (FilterMode)_filterModeField.value,
                CellPadding = Mathf.Max(0, _cellPaddingField.value),
                OutputFolder = outputFolder,
                AtlasName = string.IsNullOrWhiteSpace(_atlasNameField.value) ? DEFAULT_ATLAS_NAME : _atlasNameField.value,
            };
        }

        private static string Validate(in BakeSettings settings)
        {
            if (settings.Source == null)
            {
                return "Assign a TextMeshProUGUI in the Source Text field.";
            }

            if (settings.Source.font == null)
            {
                return "The source TextMeshProUGUI has no Font Asset assigned.";
            }

            if (settings.CellSize < MIN_CELL_SIZE)
            {
                return $"Glyph Cell Size must be at least {MIN_CELL_SIZE}px.";
            }

            if (settings.AsciiRange.y < settings.AsciiRange.x)
            {
                return "ASCII Range End must be greater than or equal to ASCII Range Start.";
            }

            return string.IsNullOrWhiteSpace(settings.OutputFolder) ? "Output Folder cannot be empty." : null;
        }

        private static string FormatResult(in BakeResult result)
        {
            var message = $"Baked {result.GlyphCount - result.SkippedCount}/{result.GlyphCount} glyphs into a " +
                $"{result.AtlasSize.x}x{result.AtlasSize.y} atlas.\n{result.TexturePath}";
            if (result.SkippedCount > 0)
            {
                message += $"\n{result.SkippedCount} character(s) could not be resolved by the font asset or its " +
                    "fallbacks and were left transparent with a zero shift.";
            }

            return message + $"\nGlyph data: {result.DataPath}";
        }

        private void ShowStatus(string message, Color color)
        {
            _statusLabel.text = message;
            _statusLabel.style.color = color;
        }

        private void ShowError(string message)
        {
            ShowStatus(message, ErrorColor);
            EditorUtility.DisplayDialog(TITLE, message, "OK");
        }

        // The user's scenes are unloaded for the bake: Camera.scene alone does not keep their content out of the
        // render, and there is no public API to scope a preview scene's culling. The source is cloned first because
        // it may live in one of those scenes.
        private static BakeResult Bake(in BakeSettings settings, SceneSetup[] sceneSetup)
        {
            var previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var text = CreateBakeText(previewScene, settings.Source);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                try
                {
                    return BakeIsolated(settings, previewScene, text);
                }
                finally
                {
                    EditorSceneManager.RestoreSceneManagerSetup(sceneSetup);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static BakeResult BakeIsolated(in BakeSettings settings, Scene previewScene, TextMeshProUGUI text)
        {
            var faceInfo = text.font.faceInfo;
            text.fontSize = CalculateFontSize(faceInfo, settings.CellSize, settings.Padding);
            var baselineY = CalculateBaselineY(faceInfo, text.fontSize);

            var glyphCount = settings.AsciiRange.y - settings.AsciiRange.x + 1;
            var grid = new AtlasGrid(glyphCount, settings.CellSize, settings.CellPadding);
            var toGamma = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var glyphShifts = new float[glyphCount];
            var skippedCount = 0;

            using var renderer = new MatteRenderer(previewScene, settings.CellSize, settings.Supersample);
            var atlas = new Texture2D(grid.Size.x, grid.Size.y, TextureFormat.RGBA32, false);
            try
            {
                atlas.SetPixels32(new Color32[grid.Size.x * grid.Size.y]);
                for (var i = 0; i < glyphCount; i++)
                {
                    var character = (char)(settings.AsciiRange.x + i);
                    EditorUtility.DisplayProgressBar(TITLE, $"Rendering '{character}' ({i + 1}/{glyphCount})",
                        (float)i / glyphCount);

                    if (!TryShapeGlyph(text, character, out var info))
                    {
                        skippedCount++;
                        continue;
                    }

                    glyphShifts[i] = (info.xAdvance - info.origin) / settings.CellSize;
                    if (!info.isVisible)
                    {
                        continue;
                    }

                    PlaceGlyph(text.rectTransform, info, baselineY);
                    var cellOrigin = grid.GetCellOrigin(i);
                    var pixels = renderer.RenderGlyph(toGamma);
                    atlas.SetPixels32(cellOrigin.x, cellOrigin.y, settings.CellSize, settings.CellSize, pixels);
                }

                atlas.Apply(false, false);

                var basePath = settings.OutputFolder + "/" + settings.AtlasName;
                var texturePath = WriteAtlasTexture(atlas, basePath + ".png", settings.FilterMode);
                var dataPath = WriteAtlasData(basePath + ".asset", settings.AsciiRange, glyphShifts);
                return new BakeResult
                {
                    GlyphCount = glyphCount,
                    SkippedCount = skippedCount,
                    AtlasSize = grid.Size,
                    TexturePath = texturePath,
                    DataPath = dataPath,
                };
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                DestroyImmediate(atlas);
            }
        }

        // A fresh component is used instead of instantiating the source: copying TMP's generated meshes and
        // submesh objects can render a stray texel into every baked cell.
        private static TextMeshProUGUI CreateBakeText(Scene previewScene, TextMeshProUGUI source)
        {
            var canvas = CreateGameObject("BakerCanvas", previewScene, typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(BAKE_CANVAS_SIZE, BAKE_CANVAS_SIZE);

            var textObject = CreateGameObject("BakerText", previewScene, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            textObject.transform.SetParent(canvas.transform, false);

            var text = textObject.GetComponent<TextMeshProUGUI>();
            EditorUtility.CopySerialized(source, text);
            text.rectTransform.sizeDelta = new Vector2(BAKE_CANVAS_SIZE, BAKE_CANVAS_SIZE);
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = false;
            return text;
        }

        private static GameObject CreateGameObject(string name, Scene scene, params Type[] components)
        {
            var gameObject = new GameObject(name, components);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            return gameObject;
        }

        private static float CalculateFontSize(FaceInfo faceInfo, int cellSize, float padding)
        {
            var faceHeight = faceInfo.ascentLine - faceInfo.descentLine;
            if (faceInfo.pointSize <= 0f || faceHeight <= 0f)
            {
                throw new InvalidOperationException("The Font Asset's face metrics have a non-positive height.");
            }

            return cellSize * (1f - padding) * faceInfo.pointSize / faceHeight;
        }

        private static float CalculateBaselineY(FaceInfo faceInfo, float fontSize)
        {
            var scale = fontSize / faceInfo.pointSize;
            return -(faceInfo.ascentLine + faceInfo.descentLine) * scale * 0.5f;
        }

        // Shaping each character, rather than filtering by characterLookupTable, also resolves characters that a
        // dynamic font atlas or its fallbacks has not loaded yet.
        private static bool TryShapeGlyph(TextMeshProUGUI text, char character, out TMP_CharacterInfo info)
        {
            text.text = character.ToString();
            text.ForceMeshUpdate(true, true);

            var isResolved = text.textInfo.characterCount > 0;
            info = isResolved ? text.textInfo.characterInfo[0] : default;
            return isResolved;
        }

        private static void PlaceGlyph(RectTransform textTransform, in TMP_CharacterInfo info, float baselineY)
        {
            var inkCenterX = (info.bottomLeft.x + info.topRight.x) * 0.5f;
            textTransform.localPosition = new Vector3(-inkCenterX, baselineY - info.baseLine, 0f);
        }

        private static string WriteAtlasTexture(Texture2D atlas, string path, FilterMode filterMode)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, atlas.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = filterMode;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return path;
        }

        private static string WriteAtlasData(string path, int2 asciiRange, float[] glyphShifts)
        {
            var atlasData = AssetDatabase.LoadAssetAtPath<GlyphAtlas>(path);
            if (atlasData == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                {
                    throw new IOException($"Cannot create a GlyphAtlas at {path}: the path holds another asset.");
                }

                atlasData = CreateInstance<GlyphAtlas>();
                AssetDatabase.CreateAsset(atlasData, path);
            }

            atlasData.asciiRange = asciiRange;
            atlasData.glyphShifts = glyphShifts;
            EditorUtility.SetDirty(atlasData);
            AssetDatabase.SaveAssetIfDirty(atlasData);
            return path;
        }

        private static Color[] ReconstructFromMattes(Color[] blackMatte, Color[] whiteMatte)
        {
            Assert.AreEqual(blackMatte.Length, whiteMatte.Length, "Matte renders differ in size.");

            var result = new Color[blackMatte.Length];
            for (var i = 0; i < result.Length; i++)
            {
                var black = blackMatte[i];
                var white = whiteMatte[i];
                var background = (white.r - black.r + white.g - black.g + white.b - black.b) / 3f;
                var alpha = Mathf.Clamp01(1f - background);
                if (alpha > 0f)
                {
                    var color = black / alpha;
                    result[i] = new Color(color.r, color.g, color.b, alpha);
                }
            }

            return result;
        }

        private static Color32[] DownsamplePremultiplied(Color[] source, int sourceSize, int factor, bool toGamma)
        {
            Assert.AreEqual(sourceSize * sourceSize, source.Length, "Source pixel count does not match its size.");

            var size = sourceSize / factor;
            var result = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    result[y * size + x] = AverageBlock(source, sourceSize, factor, x * factor, y * factor, toGamma);
                }
            }

            return result;
        }

        private static Color32 AverageBlock(Color[] source, int sourceSize, int factor, int startX, int startY,
            bool toGamma)
        {
            var premultiplied = Color.clear;
            for (var y = startY; y < startY + factor; y++)
            {
                for (var x = startX; x < startX + factor; x++)
                {
                    var sample = source[y * sourceSize + x];
                    premultiplied += new Color(sample.r * sample.a, sample.g * sample.a, sample.b * sample.a, sample.a);
                }
            }

            if (premultiplied.a <= 0f)
            {
                return default;
            }

            var color = new Color(premultiplied.r / premultiplied.a, premultiplied.g / premultiplied.a,
                premultiplied.b / premultiplied.a, premultiplied.a / (factor * factor));
            return toGamma ? color.gamma : color;
        }

        private struct BakeSettings
        {
            public TextMeshProUGUI Source;
            public int CellSize;
            public int2 AsciiRange;
            public float Padding;
            public int Supersample;
            public FilterMode FilterMode;
            public int CellPadding;
            public string OutputFolder;
            public string AtlasName;
        }

        private struct BakeResult
        {
            public int GlyphCount;
            public int SkippedCount;
            public int2 AtlasSize;
            public string TexturePath;
            public string DataPath;
        }

        private readonly struct AtlasGrid
        {
            private readonly int _columns;
            private readonly int _rows;
            private readonly int _stride;
            private readonly int _padding;

            public AtlasGrid(int cellCount, int cellSize, int padding)
            {
                _columns = Mathf.CeilToInt(Mathf.Sqrt(cellCount));
                _rows = Mathf.CeilToInt(cellCount / (float)_columns);
                _stride = cellSize + padding * 2;
                _padding = padding;
            }

            public int2 Size => new(_columns * _stride, _rows * _stride);

            public int2 GetCellOrigin(int index)
            {
                var column = index % _columns;
                var rowFromBottom = _rows - 1 - index / _columns;
                return new int2(column * _stride + _padding, rowFromBottom * _stride + _padding);
            }
        }

        private sealed class MatteRenderer : IDisposable
        {
            private readonly Camera _camera;
            private readonly RenderTexture _target;
            private readonly Texture2D _readback;
            private readonly int _supersample;

            public MatteRenderer(Scene previewScene, int cellSize, int supersample)
            {
                var size = cellSize * supersample;
                _supersample = supersample;
                _target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                _target.Create();
                _readback = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);

                _camera = CreateGameObject("BakerCamera", previewScene, typeof(Camera)).GetComponent<Camera>();
                _camera.scene = previewScene;
                _camera.enabled = false;
                _camera.transform.position = new Vector3(0f, 0f, -10f);
                _camera.orthographic = true;
                _camera.orthographicSize = cellSize / 2f;
                _camera.nearClipPlane = 0.1f;
                _camera.farClipPlane = 20f;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.allowHDR = false;
                _camera.allowMSAA = false;
                _camera.targetTexture = _target;
            }

            public Color32[] RenderGlyph(bool toGamma)
            {
                var pixels = ReconstructFromMattes(Render(Color.black), Render(Color.white));
                return DownsamplePremultiplied(pixels, _target.width, _supersample, toGamma);
            }

            public void Dispose()
            {
                _camera.targetTexture = null;
                _target.Release();
                DestroyImmediate(_target);
                DestroyImmediate(_readback);
            }

            private Color[] Render(Color matte)
            {
                _camera.backgroundColor = matte;
                _camera.Render();

                var previous = RenderTexture.active;
                RenderTexture.active = _target;
                _readback.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
                RenderTexture.active = previous;
                return _readback.GetPixels();
            }
        }
    }
}
#endif
