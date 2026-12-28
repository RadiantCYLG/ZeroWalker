using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZeroWalker.Framework.Content;
using ZeroWalker.UI;

namespace ZeroWalker.EditorTools
{
    /// <summary>
    /// 生成战斗 HUD 的贴图、字体资源、GameHudPanel 预制体，并把 UI_Manager 与入口脚本接到 HUD Canvas。
    /// 画面只负责参考风格的展示；尺寸数值仍从 ui.json 读取，运行时代码不写死尺寸。
    /// </summary>
    public static class GameHudSetup
    {
        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string SpriteFolder = "Assets/ArtRes/UI";
        private const string FontFolder = "Assets/ArtRes/Fonts";
        private const string PrefabFolder = "Assets/Resources/UI";
        private const string PrefabPath = PrefabFolder + "/GameHudPanel.prefab";
        private const string HealthSegmentPath = SpriteFolder + "/HudHealthSegment.png";
        private const string StaminaSegmentPath = SpriteFolder + "/HudStaminaSegment.png";
        private const string BackdropPath = SpriteFolder + "/HudBackdrop.png";
        private const string FontPath = FontFolder + "/SourceHanSansCN-Bold.otf";
        private const string FontSourceFileName = "SourceHanSansCN-Bold.otf";

        // 以下只是编辑器摆放时的布局起点与留白，不是运行时手感数值。
        private const float LeftMargin = 64f;
        private const float BottomMargin = 48f;
        private const float MinPanelWidth = 640f;
        private const float TopPadding = 2f;
        private const float LabelHeight = 22f;
        private const float HealthValueWidth = 132f;
        private const float HealthValueGap = 16f;
        private const float RowGap = 16f;
        private const float LabelGap = 6f;
        private const float BottomPadding = 18f;

        [MenuItem("ZeroWalker/生成战斗 HUD（UGUI）", priority = 45)]
        public static void Generate()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[GameHudSetup] 播放模式下不能重建，请先停止播放。");
                return;
            }

            // 编辑器里改完 JSON 后直接重跑菜单时，重新读盘，避免沿用 ContentLoader 的缓存。
            ContentLoader.Reload();

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            EnsureFolder(SpriteFolder);
            EnsureFolder(FontFolder);
            EnsureFolder(PrefabFolder);

            var segmentSprite = EnsureSprite(HealthSegmentPath, BuildParallelogramPng(128, 40, 8));
            var staminaSprite = EnsureSprite(StaminaSegmentPath, BuildParallelogramPng(128, 28, 6));
            var backdropSprite = EnsureSprite(BackdropPath, BuildBackdropPng());
            var font = EnsureFont();

            var prefab = BuildPrefab(segmentSprite, staminaSprite, backdropSprite, font);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SetupScene();
            Selection.activeObject = prefab;

            Debug.Log("[GameHudSetup] 完成：已在 " + PrefabPath + " 生成战斗 HUD，并把 UI_Manager 接到 HUD Canvas。");
        }

        private static GameObject BuildPrefab(
            Sprite segmentSprite,
            Sprite staminaSprite,
            Sprite backdropSprite,
            Font font)
        {
            var tuning = ContentLoader.Current.ui;
            var player = ContentLoader.Current.player;
            var segmentCount = Mathf.Max(1, tuning.hudHealthSegments);
            var totalSegmentWidth = segmentCount * tuning.hudHealthSegmentWidth
                + Mathf.Max(0, segmentCount - 1) * tuning.hudHealthSegmentGap;

            var healthLabelTop = -TopPadding;
            var healthRowTop = -(LabelHeight + LabelGap);
            var staminaLabelTop = healthRowTop - tuning.hudHealthSegmentHeight - RowGap;
            var staminaBarTop = staminaLabelTop - LabelHeight - LabelGap;
            var contentBottom = staminaBarTop - tuning.hudStaminaBarHeight;
            var panelHeight = Mathf.Abs(contentBottom) + BottomPadding;
            var panelWidth = Mathf.Max(MinPanelWidth, totalSegmentWidth + HealthValueGap + HealthValueWidth);

            var root = new GameObject("GameHudPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(GameHudPanel));
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.zero;
            rootRect.pivot = Vector2.zero;
            rootRect.anchoredPosition = new Vector2(LeftMargin, BottomMargin);
            rootRect.sizeDelta = new Vector2(panelWidth, panelHeight);

            var canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(root.transform, false);
            var backdropRect = (RectTransform)backdrop.transform;
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = new Vector2(-24f, -18f);
            backdropRect.offsetMax = new Vector2(32f, 18f);
            var backdropImage = backdrop.GetComponent<Image>();
            backdropImage.sprite = backdropSprite;
            backdropImage.color = Color.white;
            backdropImage.raycastTarget = false;

            var healthLabel = CreateText(
                root.transform,
                "HealthLabel",
                font,
                ContentLoader.GetText("hud_health_label"),
                18,
                new Color32(232, 238, 242, 255),
                TextAnchor.MiddleLeft);
            PlaceTopLeft((RectTransform)healthLabel.transform, new Vector2(0f, healthLabelTop), new Vector2(180f, LabelHeight));

            var segmentsRoot = new GameObject("HealthSegments", typeof(RectTransform));
            segmentsRoot.transform.SetParent(root.transform, false);
            var segmentsRootRect = (RectTransform)segmentsRoot.transform;
            PlaceTopLeft(segmentsRootRect, new Vector2(0f, healthRowTop), new Vector2(totalSegmentWidth, tuning.hudHealthSegmentHeight));

            var segmentRects = new RectTransform[segmentCount];
            var segmentFills = new Image[segmentCount];
            for (var i = 0; i < segmentCount; i++)
            {
                var segment = new GameObject("Segment_" + i, typeof(RectTransform), typeof(Image));
                segment.transform.SetParent(segmentsRoot.transform, false);
                var segmentRect = (RectTransform)segment.transform;
                segmentRect.anchorMin = new Vector2(0f, 1f);
                segmentRect.anchorMax = new Vector2(0f, 1f);
                segmentRect.pivot = new Vector2(0f, 1f);
                segmentRect.sizeDelta = new Vector2(tuning.hudHealthSegmentWidth, tuning.hudHealthSegmentHeight);
                segmentRect.anchoredPosition = new Vector2(
                    i * (tuning.hudHealthSegmentWidth + tuning.hudHealthSegmentGap),
                    0f);

                var track = segment.GetComponent<Image>();
                track.sprite = segmentSprite;
                track.color = new Color(0.22f, 0.26f, 0.29f, 0.55f);
                track.raycastTarget = false;

                var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fill.transform.SetParent(segment.transform, false);
                var fillRect = (RectTransform)fill.transform;
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = Vector2.zero;
                fillRect.offsetMax = Vector2.zero;

                var fillImage = fill.GetComponent<Image>();
                fillImage.sprite = segmentSprite;
                fillImage.color = new Color32(238, 242, 245, 255);
                fillImage.raycastTarget = false;
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                fillImage.fillAmount = 1f;

                segmentRects[i] = segmentRect;
                segmentFills[i] = fillImage;
            }

            var healthValue = CreateText(
                root.transform,
                "HealthValue",
                font,
                player.maxHealth + "/" + player.maxHealth,
                26,
                new Color32(242, 245, 248, 255),
                TextAnchor.MiddleLeft);
            PlaceTopLeft(
                (RectTransform)healthValue.transform,
                new Vector2(totalSegmentWidth + HealthValueGap, healthRowTop + 2f),
                new Vector2(HealthValueWidth, Mathf.Max(30f, tuning.hudHealthSegmentHeight + 4f)));

            var staminaLabel = CreateText(
                root.transform,
                "StaminaLabel",
                font,
                ContentLoader.GetText("hud_stamina_label"),
                18,
                new Color32(213, 232, 240, 255),
                TextAnchor.MiddleLeft);
            PlaceTopLeft((RectTransform)staminaLabel.transform, new Vector2(0f, staminaLabelTop), new Vector2(180f, LabelHeight));

            var staminaBar = new GameObject("StaminaBar", typeof(RectTransform), typeof(Image));
            staminaBar.transform.SetParent(root.transform, false);
            var staminaBarRect = (RectTransform)staminaBar.transform;
            PlaceTopLeft(staminaBarRect, new Vector2(0f, staminaBarTop), new Vector2(tuning.hudStaminaBarWidth, tuning.hudStaminaBarHeight));

            var staminaTrack = staminaBar.GetComponent<Image>();
            staminaTrack.sprite = staminaSprite;
            staminaTrack.color = new Color(0.10f, 0.20f, 0.26f, 0.88f);
            staminaTrack.raycastTarget = false;

            var staminaFillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            staminaFillGo.transform.SetParent(staminaBar.transform, false);
            var staminaFillRect = (RectTransform)staminaFillGo.transform;
            staminaFillRect.anchorMin = Vector2.zero;
            staminaFillRect.anchorMax = Vector2.one;
            staminaFillRect.offsetMin = Vector2.zero;
            staminaFillRect.offsetMax = Vector2.zero;

            var staminaFill = staminaFillGo.GetComponent<Image>();
            staminaFill.sprite = staminaSprite;
            staminaFill.color = new Color32(56, 199, 244, 255);
            staminaFill.raycastTarget = false;
            staminaFill.type = Image.Type.Filled;
            staminaFill.fillMethod = Image.FillMethod.Horizontal;
            staminaFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            staminaFill.fillAmount = 1f;

            var panel = root.GetComponent<GameHudPanel>();
            SetReference(panel, "healthLabel", healthLabel);
            SetReference(panel, "healthValue", healthValue);
            SetReference(panel, "staminaLabel", staminaLabel);
            SetReference(panel, "healthSegmentsRoot", segmentsRootRect);
            SetObjectArray(panel, "healthSegmentRoots", segmentRects);
            SetObjectArray(panel, "healthSegmentFills", segmentFills);
            SetReference(panel, "staminaBarRoot", staminaBarRect);
            SetReference(panel, "staminaFill", staminaFill);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Text CreateText(
            Transform parent,
            string objectName,
            Font font,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);

            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void PlaceTopLeft(RectTransform rect, Vector2 anchoredPosition, Vector2 size)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        private static void SetupScene()
        {
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                canvas = CreateCanvas();
            }

            if (canvas.transform.parent != null)
            {
                Debug.LogWarning("[GameHudSetup] HUD Canvas 不是场景根物体，UI_Manager 无法跨场景保留。");
            }

            if (canvas.GetComponent<GraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            }

            var manager = Object.FindObjectOfType<UI_Manager>();
            if (manager == null)
            {
                manager = canvas.gameObject.AddComponent<UI_Manager>();
            }
            else if (manager.gameObject != canvas.gameObject)
            {
                Debug.LogWarning("[GameHudSetup] 场景里已有挂在其他对象上的 UI_Manager，未重复添加。");
            }

            if (canvas.GetComponent<GameHudBootstrap>() == null)
            {
                canvas.gameObject.AddComponent<GameHudBootstrap>();
            }

            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetAsFirstSibling();
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Selection.activeGameObject = manager.gameObject;
        }

        private static Canvas CreateCanvas()
        {
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static Font EnsureFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font != null)
            {
                return font;
            }

            if (!File.Exists(FontPath))
            {
                var source = Path.Combine(
                    System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                    "Microsoft", "Windows", "Fonts", FontSourceFileName);
                if (File.Exists(source))
                {
                    Directory.CreateDirectory(FontFolder);
                    File.Copy(source, FontPath);
                    AssetDatabase.ImportAsset(FontPath, ImportAssetOptions.ForceUpdate);
                    font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
                }
                else
                {
                    Debug.LogWarning("[GameHudSetup] 未找到 " + source + "，HUD 将退回内置字体。请把 " + FontSourceFileName + " 放到 " + FontFolder + "。");
                }
            }

            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return font;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            var parts = path.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static Sprite EnsureSprite(string path, byte[] png)
        {
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, png);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>白色平行四边形，上方相对下方右斜，用于血条分段与气力条。</summary>
        private static byte[] BuildParallelogramPng(int width, int height, int slant)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            var bodyWidth = width - slant;
            var topDenominator = Mathf.Max(1, height - 1f);

            for (var y = 0; y < height; y++)
            {
                var shift = slant * (y / topDenominator);
                for (var x = 0; x < width; x++)
                {
                    var localX = x + 0.5f - shift;
                    var alphaX = Mathf.Clamp01(localX + 0.5f)
                        * Mathf.Clamp01(bodyWidth - localX + 0.5f);
                    var alphaY = Mathf.Clamp01(y + 0.5f)
                        * Mathf.Clamp01(height - (y + 0.5f) + 0.5f);
                    var alpha = Mathf.Clamp01(alphaX * alphaY);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            return Encode(texture, pixels);
        }

        /// <summary>左下角使用的暗色渐隐底板，只在左侧保留轻微可读性，不抢画面。</summary>
        private static byte[] BuildBackdropPng()
        {
            const int width = 512;
            const int height = 192;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];

            for (var y = 0; y < height; y++)
            {
                var vertical = Mathf.Lerp(0.55f, 1f, y / (height - 1f));
                for (var x = 0; x < width; x++)
                {
                    var normalizedX = x / (width - 1f);
                    var horizontal = 1f - Mathf.Clamp01(normalizedX / 0.84f);
                    horizontal = Mathf.Pow(horizontal, 1.6f);
                    var alpha = Mathf.Clamp01(0.58f * horizontal * vertical);
                    pixels[y * width + x] = new Color32(4, 7, 9, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            return Encode(texture, pixels);
        }

        private static byte[] Encode(Texture2D texture, Color32[] pixels)
        {
            texture.SetPixels32(pixels);
            texture.Apply();

            var bytes = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return bytes;
        }

        private static void SetReference(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(property);
            if (field == null)
            {
                Debug.LogWarning("[GameHudSetup] " + target.GetType().Name + " 上找不到字段 " + property);
                return;
            }

            field.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectArray(Object target, string property, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(property);
            if (field == null)
            {
                Debug.LogWarning("[GameHudSetup] " + target.GetType().Name + " 上找不到数组字段 " + property);
                return;
            }

            field.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
            {
                field.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
