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
    /// 生成两种敌人并把它们摆进当前场景：
    /// 近战型（巡逻 → 追击 → 前摇 → 扑击，用 ClanMelee 的 Spine 素材）与
    /// 远程型（瞄准 → 开火 → 冷却，用 ClanRanged 的 Spine 素材）。
    /// 重复执行会重建两种预制体并替换场景里的旧实例，但保留它们当前在场景里的位置。
    /// </summary>
    public static class EnemySetup
    {
        private const string PrefabFolder = "Assets/Prefabs/Enemies";
        private const string MeleeSkeletonDataPath = "Assets/ArtRes/Enemies/ClanMelee/ClanMelee_SkeletonData.asset";
        private const string RangedSkeletonDataPath = "Assets/ArtRes/Enemies/ClanRanged/ClanRanged_SkeletonData.asset";
        private const string MeleePrefabPath = PrefabFolder + "/MeleeEnemy.prefab";
        private const string RangedPrefabPath = PrefabFolder + "/RangedEnemy.prefab";
        private const string BulletPrefabPath = "Assets/Prefabs/Bullet.prefab";
        private const string HitEffectPrefabPath = "Assets/Prefabs/HitEffect.prefab";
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

        private static readonly Vector2 MeleeSpawn = new Vector2(5.0f, 0.1f);
        private static readonly Vector2 RangedSpawn = new Vector2(-5.0f, 0.9f);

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

            var meleePrefab = BuildMelee(meleeSkeletonData, hitEffectPrefab);
            var rangedPrefab = BuildRanged(rangedSkeletonData, bulletPrefab);

            var scene = EditorSceneManager.GetActiveScene();
            var container = EnsureContainer();

            var meleePosition = GetInstancePosition(container.transform, "MeleeEnemy", MeleeSpawn);
            DestroyChild(container.transform, "MeleeEnemy");
            var melee = Place(meleePrefab, container.transform, "MeleeEnemy", meleePosition);

            var rangedPosition = GetInstancePosition(container.transform, "RangedEnemy", RangedSpawn);
            DestroyChild(container.transform, "RangedEnemy");
            var ranged = Place(rangedPrefab, container.transform, "RangedEnemy", rangedPosition);

            // 敌人子弹靠 Player 标签判断该不该命中
            var player = Object.FindObjectOfType<PlayerController>();
            if (player != null)
                player.gameObject.tag = GameTags.Player;
            else
                Debug.LogWarning("[EnemySetup] 场景里没有找到玩家，敌人子弹将无法命中。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = melee != null ? melee : ranged;

            Debug.Log("[EnemySetup] 完成：Tag" + (createdTag ? " 已新建" : " 已存在")
                + "；近战敌人 " + (melee != null ? melee.transform.position.ToString() : "未放置")
                + "；远程敌人 " + (ranged != null ? ranged.transform.position.ToString() : "未放置")
                + "；玩家标签 = " + (player != null ? player.gameObject.tag : "无"));
        }

        private static GameObject BuildMelee(SkeletonDataAsset skeletonData, HitEffect hitEffectPrefab)
        {
            var root = BuildRoot("MeleeEnemy", EnemyKind.Melee, MeleeColliderSize, MeleeColliderOffset);

            var visual = root.transform.Find("Visual");
            visual.localScale = new Vector3(MeleeVisualScale, MeleeVisualScale, 1f);
            var skeletonAnimation = SkeletonAnimation.AddToGameObject(visual.gameObject, skeletonData);
            skeletonAnimation.GetComponent<MeshRenderer>().sortingOrder = 1;

            var view = root.AddComponent<MeleeEnemyView>();
            SetReference(view, "skeletonAnimation", skeletonAnimation);

            var agent = root.AddComponent<MeleeEnemy>();
            SetReference(agent, "visual", visual);
            SetReference(agent, "hitEffectPrefab", hitEffectPrefab);

            return SavePrefab(root, MeleePrefabPath);
        }

        private static GameObject BuildRanged(SkeletonDataAsset skeletonData, Bullet bulletPrefab)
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

        /// <summary>取已有实例的位置，重跑菜单时把敌人留在原地（用户可能手动挪过）。</summary>
        private static Vector2 GetInstancePosition(Transform parent, string name, Vector2 fallback)
        {
            var existing = parent.Find(name);
            if (existing == null)
                return fallback;

            return existing.position;
        }

        private static void DestroyChild(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
        }

        private static GameObject Place(GameObject prefab, Transform parent, string name, Vector2 position)
        {
            if (prefab == null) return null;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.position = new Vector3(position.x, position.y, 0f);
            return instance;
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
