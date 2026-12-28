using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ZeroWalker.UI;

namespace ZeroWalker.EditorTools
{
    /// <summary>
    /// 生成敌人头顶迷你血条面板预制体。血条的尺寸与颜色保存在预制体里，
    /// 运行时由 UI_Manager 加载，只查敌人血量并定位，不覆盖这些样式。
    /// </summary>
    public static class EnemyHealthBarSetup
    {
        private const string SpritePath = "Assets/ArtRes/UI/HudHealthSegment.png";
        private const string PrefabFolder = "Assets/Resources/UI";
        private const string PrefabPath = PrefabFolder + "/EnemyHealthBarPanel.prefab";

        // 编辑器摆放时的尺寸起点，属于表现布局，不参与运行时计算。
        private const float BarWidth = 64f;
        private const float BarHeight = 12f;
        private const float BarBottomGap = 3f;

        // 血条填充色按需求固定为 #DB6D32；底槽用暗暖色衬托。
        private static readonly Color FillColor = new Color32(219, 109, 50, 255);
        private static readonly Color TrackColor = new Color32(30, 18, 13, 220);

        [MenuItem("ZeroWalker/生成敌人血条（UGUI）", priority = 46)]
        public static void Generate()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[EnemyHealthBarSetup] 播放模式下不能重建，请先停止播放。");
                return;
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            if (sprite == null)
            {
                Debug.LogError("[EnemyHealthBarSetup] 缺少血条贴图 " + SpritePath
                    + "，请先运行菜单 ZeroWalker/生成战斗 HUD（UGUI）。");
                return;
            }

            EnsureFolder(PrefabFolder);
            var prefab = BuildPrefab(sprite);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = prefab;

            Debug.Log("[EnemyHealthBarSetup] 完成：已在 " + PrefabPath + " 生成敌人头顶血条面板。");
        }

        private static GameObject BuildPrefab(Sprite sprite)
        {
            var root = new GameObject(
                "EnemyHealthBarPanel",
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(EnemyHealthBarPanel));
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            var canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            var barRoot = new GameObject("BarRoot", typeof(RectTransform));
            barRoot.transform.SetParent(root.transform, false);
            var barRootRect = (RectTransform)barRoot.transform;
            barRootRect.anchorMin = Vector2.zero;
            barRootRect.anchorMax = Vector2.one;
            barRootRect.offsetMin = Vector2.zero;
            barRootRect.offsetMax = Vector2.zero;

            var template = new GameObject(
                "EnemyHealthBarItem",
                typeof(RectTransform),
                typeof(EnemyHealthBarItem));
            template.transform.SetParent(barRoot.transform, false);
            var templateRect = (RectTransform)template.transform;
            templateRect.anchorMin = new Vector2(0.5f, 0.5f);
            templateRect.anchorMax = new Vector2(0.5f, 0.5f);
            templateRect.pivot = new Vector2(0.5f, 0f);
            templateRect.sizeDelta = new Vector2(BarWidth, BarHeight);
            templateRect.anchoredPosition = Vector2.zero;

            CreateBarImage(template.transform, "Track", sprite, TrackColor, false);
            var fill = CreateBarImage(template.transform, "Fill", sprite, FillColor, true);

            var item = template.GetComponent<EnemyHealthBarItem>();
            SetReference(item, "fillImage", fill);

            var panel = root.GetComponent<EnemyHealthBarPanel>();
            SetReference(panel, "barRoot", barRootRect);
            SetReference(panel, "barTemplate", item);

            // 模板只用于运行时复制，不参与显示。
            template.SetActive(false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Image CreateBarImage(
            Transform parent,
            string objectName,
            Sprite sprite,
            Color color,
            bool filled)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, BarBottomGap);
            rect.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;

            if (filled)
            {
                image.type = Image.Type.Filled;
                image.fillMethod = Image.FillMethod.Horizontal;
                image.fillOrigin = (int)Image.OriginHorizontal.Left;
                image.fillAmount = 1f;
            }

            return image;
        }

        private static void SetReference(Object target, string propertyName, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError("[EnemyHealthBarSetup] " + target.GetType().Name + " 缺少字段 " + propertyName);
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
