using System.Collections.Generic;
using UnityEngine;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 敌人对象池：每种预制体各有一条可用对象队列。
    /// 取敌人时优先从队列里复用失活实例（重置血量、大脑、动画等状态后激活），队列为空才 Instantiate；
    /// 敌人死亡动画与延迟播完后经 <see cref="EnemyAgent.DeathFinished"/> 回收到队列并失活，不再销毁物体。
    /// </summary>
    public sealed class EnemyPool
    {
        private readonly Transform _root;
        private readonly Dictionary<GameObject, Queue<EnemyAgent>> _available = new Dictionary<GameObject, Queue<EnemyAgent>>();
        private readonly Dictionary<EnemyAgent, GameObject> _sourcePrefabs = new Dictionary<EnemyAgent, GameObject>();
        private int _createdCount;

        public EnemyPool(Transform root)
        {
            _root = root;
        }

        /// <summary>池中当前可复用的失活敌人数量。</summary>
        public int AvailableCount
        {
            get
            {
                var total = 0;
                foreach (var queue in _available.Values)
                    total += queue.Count;
                return total;
            }
        }

        /// <summary>对象池实际创建的敌人实例总数（含正在使用的与池中的）。</summary>
        public int CreatedCount => _createdCount;

        /// <summary>取一个敌人：优先复用池中同预制体的失活实例，没有再实例化新对象。</summary>
        public EnemyAgent Rent(GameObject prefab, Vector3 position)
        {
            if (prefab == null)
                return null;

            if (!_available.TryGetValue(prefab, out var queue))
            {
                queue = new Queue<EnemyAgent>();
                _available.Add(prefab, queue);
            }

            while (queue.Count > 0)
            {
                var reused = queue.Dequeue();
                if (reused == null)
                    continue;

                reused.transform.SetParent(_root, false);
                reused.transform.position = position;
                reused.transform.rotation = Quaternion.identity;
                reused.gameObject.SetActive(true);
                reused.ResetForReuse();
                return reused;
            }

            var instance = Object.Instantiate(prefab, position, Quaternion.identity, _root);
            var enemy = instance.GetComponent<EnemyAgent>();
            if (enemy == null)
            {
                Debug.LogError("[EnemyPool] 预制体 " + prefab.name + " 上没有 EnemyAgent 组件，无法加入对象池。", prefab);
                Object.Destroy(instance);
                return null;
            }

            _sourcePrefabs.Add(enemy, prefab);
            enemy.DeathFinished += HandleDeathFinished;
            _createdCount++;
            return enemy;
        }

        /// <summary>把死亡结束的敌人放回对应预制体的队列；重复回收会被忽略。</summary>
        public void Return(EnemyAgent enemy)
        {
            if (enemy == null || !enemy.gameObject.activeSelf)
                return;

            if (!_sourcePrefabs.TryGetValue(enemy, out var prefab))
                return;

            if (!_available.TryGetValue(prefab, out var queue))
            {
                queue = new Queue<EnemyAgent>();
                _available.Add(prefab, queue);
            }

            enemy.gameObject.SetActive(false);
            enemy.transform.SetParent(_root, false);
            queue.Enqueue(enemy);
        }

        private void HandleDeathFinished(EnemyAgent enemy)
        {
            Return(enemy);
        }
    }
}
