using Spine.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZeroWalker.Combat;
using ZeroWalker.Enemies;
using ZeroWalker.Player;
using ZeroWalker.VFX;

namespace ZeroWalker.EditorTools
{
    /// <summary>
    /// 生成两种敌人的预制体到 Resources 目录（运行时才能动态加载）：
    /// 近战型（巡逻 → 追击 → 前摇 → 扑击，用 ClanMelee 的 Spine 素材）与
    /// 远程型（瞄准 → 开火 → 冷却，用 ClanRanged 的 Spine 素材）。
    /// 同时清理场景里预摆的敌人，并给 Enemies 物体挂上区域刷怪导演 EnemyWaveDirector；
    /// 敌人只在 Play 时由导演按区域动态刷新。重复执行会重建两种预制体，保留原 GUID。
    /// </summary>
    public static class EnemySetup
    {
        private const string PrefabFolder = "Assets/Resources/Prefabs/Enemies";
        private const string MeleeSkeletonDataPath = "Assets/ArtRes/Enemies/ClanMelee/ClanMelee_SkeletonData.asset";
        private const string RangedSkeletonDataPath = "Assets/ArtRes/Enemies/ClanRanged/ClanRanged_SkeletonData.asset";
        private const string MeleePrefabPath = PrefabFolder + "/MeleeEnemy.prefab";
        private const string RangedPrefabPath = PrefabFolder + "/RangedEnemy.prefab";
        private const string BulletPrefabPath = "Assets/Prefabs/Bullet.prefab";
        private const string HitEffectPrefabPath = "Assets/Prefabs/HitEffect.prefab";
        private const string SlowVfxPrefabPath = "Assets/Prefabs/Bullet_Q_VFX.prefab";
        private const string ContainerName = "Enemies";

        // 近战视觉缩放：ClanMelee 骨架原高约 2.44 米，乘 0.73 ≈ 1.78 米，略矮于玩家 Blitz（约 1.92 米）
        private const float MeleeVisualScale = 0.73f;

        // 远程视觉缩放：ClanRanged 骨架原高约 3.16 米，乘 0.56 ≈ 1.77 米，与近战敌人同一量级
        private const float RangedVisualScale = 0.56f;

        // 近战碰撞体贴合缩放后的 ClanMelee 骨架：脚底在原点，胶囊从脚到头顶
        private static readonly Vector2 MeleeColliderSize = new Vector2(0.85f, 2.1f) * MeleeVisualScale;
        private static readonly Vector2 MeleeColliderOffset = new Vector2(0f, 1.05f * MeleeVisualScale);

        // 远程碰撞体贴合缩放后的 ClanRanged 骨架
        private static readonly Vector2 RangedColliderSize = new Vector2(0.85f, 2.1f) * RangedVisualScale;
        private static readonly Vector2 RangedColliderOffset = new Vector2(0f, 1.05f * RangedVisualScale);

        [MenuItem("ZeroWalker/生成敌人", priority = 30)]
        public static void Generate()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[EnemySetup] 播放模式下不能重建，请先停止播放。");
                return;
            }

            var meleeSkeletonData = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(MeleeSkeletonDataPath);
            if (meleeSkeletonData == null)
            {
                Debug.LogError("[EnemySetup] 找不到 " + MeleeSkeletonDataPath + "，无法生成近战敌人。");
                return;
            }

            var rangedSkeletonData = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(RangedSkeletonDataPath);
            if (rangedSkeletonData == null)
            {
                Debug.LogError("[EnemySetup] 找不到 " + RangedSkeletonDataPath + "，无法生成远程敌人。");
                return;
            }

            var createdTag = EnemyTagSetup.EnsureTag(GameTags.Enemy);

            EnsureFolder(PrefabFolder);

            var bulletPrefab = AssetDatabase.LoadAssetAtPath<Bullet>(BulletPrefabPath);
            if (bulletPrefab == null)
                Debug.LogWarning("[EnemySetup] 找不到 " + BulletPrefabPath + "，远程敌人将打不出子弹。");

            var hitEffectPrefab = AssetDatabase.LoadAssetAtPath<HitEffect>(HitEffectPrefabPath);
            if (hitEffectPrefab == null)
                Debug.LogWarning("[EnemySetup] 找不到 " + HitEffectPrefabPath + "，近战扑击不会有命中特效。");

            var slowVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlowVfxPrefabPath);
            if (slowVfxPrefab == null)
                Debug.LogWarning("[EnemySetup] 找不到 " + SlowVfxPrefabPath + "，敌人减速时不会显示闪电特效。");

            BuildMelee(meleeSkeletonData, hitEffectPrefab, slowVfxPrefab);
            BuildRanged(rangedSkeletonData, bulletPrefab, slowVfxPrefab);

            var scene = EditorSceneManager.GetActiveScene();
            var container = EnsureContainer();
            ClearOldInstances(container.transform);
            EnsureDirector(container);

            // 敌人子弹靠 Player 标签判断该不该命中
            var player = Object.FindObjectOfType<PlayerController>();
            if (player != null)
                player.gameObject.tag = GameTags.Player;
            else
                Debug.LogWarning("[EnemySetup] 场景里没有找到玩家，敌人子弹将无法命中。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = container;

            Debug.Log("[EnemySetup] 完成：Tag" + (createdTag ? " 已新建" : " 已存在")
                + "；近战预制体 " + MeleePrefabPath
                + "；远程预制体 " + RangedPrefabPath
                + "；场景 Enemies 已挂 EnemyWaveDirector（Play 时按区域动态刷新）"
                + "；玩家标签 = " + (player != null ? player.gameObject.tag : "无"));
        }

        private static GameObject BuildMelee(SkeletonDataAsset skeletonData, HitEffect hitEffectPrefab, GameObject slowVfxPrefab)
        {
            var root = BuildRoot("MeleeEnemy", EnemyKind.Melee, MeleeColliderSize, MeleeColliderOffset);

            var visual = root.transform.Find("Visual");
            visual.localScale = new Vector3(MeleeVisualScale, MeleeVisualScale, 1f);
            var skeletonAnimation = SkeletonAnimation.AddToGameObject(visual.gameObject, skeletonData);
            skeletonAnimation.GetComponent<MeshRenderer>().sortingOrder = 1;

            var view = root.AddComponent<MeleeEnemyView>();
            SetReference(view, "skeletonAnimation", skeletonAnimation);
            var slowVfxView = root.AddComponent<EnemySlowVfxView>();
            SetReference(slowVfxView, "slowVfxPrefab", slowVfxPrefab);

            var agent = root.AddComponent<MeleeEnemy>();
            SetReference(agent, "visual", visual);
            SetReference(agent, "hitEffectPrefab", hitEffectPrefab);

            return SavePrefab(root, MeleePrefabPath);
        }

        private static GameObject BuildRanged(SkeletonDataAsset skeletonData, Bullet bulletPrefab, GameObject slowVfxPrefab)
        {
            var root = BuildRoot("RangedEnemy", EnemyKind.Ranged, RangedColliderSize, RangedColliderOffset);

            var visual = root.transform.Find("Visual");
            visual.localScale = new Vector3(RangedVisualScale, RangedVisualScale, 1f);
            var skeletonAnimation = SkeletonAnimation.AddToGameObject(visual.gameObject, skeletonData);
            // ClanRanged 美术默认朝左；翻转骨架初始朝向，让 EnemyAgent 的 visual.localScale.x 翻面与美术朝向一致
            skeletonAnimation.initialFlipX = true;
            skeletonAnimation.GetComponent<MeshRenderer>().sortingOrder = 1;

            var view = root.AddComponent<RangedEnemyView>();
            SetReference(view, "skeletonAnimation", skeletonAnimation);
            var slowVfxView = root.AddComponent<EnemySlowVfxView>();
            SetReference(slowVfxView, "slowVfxPrefab", slowVfxPrefab);

            var agent = root.AddComponent<RangedEnemy>();
            SetReference(agent, "visual", visual);
            SetReference(agent, "skeletonAnimation", skeletonAnimation);
            SetReference(agent, "bulletPrefab", bulletPrefab);

            return SavePrefab(root, RangedPrefabPath);
        }

        /// <summary>两种敌人共用的根：刚体、碰撞体、血量、子物体 Visual；渲染与视图由各自生成。</summary>
        private static GameObject BuildRoot(string name, EnemyKind kind, Vector2 colliderSize, Vector2 colliderOffset)
        {
            var root = new GameObject(name);
            root.tag = GameTags.Enemy;

            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var collider = root.AddComponent<CapsuleCollider2D>();
            collider.direction = CapsuleDirection2D.Vertical;
            collider.size = colliderSize;
            collider.offset = colliderOffset;
            collider.isTrigger = true;

            var health = root.AddComponent<EnemyHealth>();
            SetEnum(health, "kind", (int)kind);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            return root;
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject EnsureContainer()
        {
            var container = GameObject.Find(ContainerName);
            if (container == null)
                container = new GameObject(ContainerName);

            return container;
        }

        /// <summary>清掉场景里预摆的旧敌人实例（敌人改由运行时按区域动态生成）。</summary>
        private static void ClearOldInstances(Transform container)
        {
            var oldEnemies = container.GetComponentsInChildren<EnemyAgent>(true);
            for (var i = 0; i < oldEnemies.Length; i++)
                Object.DestroyImmediate(oldEnemies[i].gameObject);
        }

        private static void EnsureDirector(GameObject container)
        {
            if (container.GetComponent<EnemyWaveDirector>() == null)
                container.AddComponent<EnemyWaveDirector>();
        }

        private static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            var current = parts[0];

            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static void SetReference(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(property);

            if (field == null)
            {
                Debug.LogWarning("[EnemySetup] " + target.GetType().Name + " 上找不到字段 " + property);
                return;
            }

            field.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string property, int value)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(property);

            if (field == null)
            {
                Debug.LogWarning("[EnemySetup] " + target.GetType().Name + " 上找不到枚举 " + property);
                return;
            }

            field.enumValueIndex = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
