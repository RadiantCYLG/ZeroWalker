using System.Collections.Generic;
using UnityEngine;

namespace ZeroWalker.Combat
{
    /// <summary>
    /// 子弹对象池：按子弹预制体各维护一条可用对象队列。
    /// 取子弹时优先复用队列里的失活实例（重置运行状态后激活），队列为空才 Instantiate；
    /// 子弹寿命耗尽或命中目标后经 <see cref="Bullet.Finished"/> 回收到队列并失活，不再销毁物体。
    /// </summary>
    public sealed class BulletPool
    {
        private readonly Transform _root;
        private readonly Dictionary<Bullet, Queue<Bullet>> _available = new Dictionary<Bullet, Queue<Bullet>>();
        private readonly Dictionary<Bullet, Bullet> _sourcePrefabs = new Dictionary<Bullet, Bullet>();
        private int _createdCount;

        public BulletPool(Transform root)
        {
            _root = root;
        }

        /// <summary>池中当前可复用的失活子弹数量。</summary>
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

        /// <summary>对象池实际创建的子弹实例总数（含正在飞行的与池中的）。</summary>
        public int CreatedCount => _createdCount;

        /// <summary>取一发子弹：优先复用池中同预制体的失活实例，没有再实例化新对象。</summary>
        public Bullet Rent(Bullet prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
                return null;

            if (!_available.TryGetValue(prefab, out var queue))
            {
                queue = new Queue<Bullet>();
                _available.Add(prefab, queue);
            }

            while (queue.Count > 0)
            {
                var reused = queue.Dequeue();
                if (reused == null)
                    continue;

                reused.transform.SetParent(_root, false);
                reused.transform.SetPositionAndRotation(position, rotation);
                reused.gameObject.SetActive(true);
                reused.ResetForReuse();
                return reused;
            }

            var instance = Object.Instantiate(prefab, position, rotation, _root);
            instance.Finished += HandleFinished;
            _sourcePrefabs.Add(instance, prefab);
            _createdCount++;
            return instance;
        }

        /// <summary>把结束飞行的子弹放回对应预制体的队列；重复回收会被忽略。</summary>
        public void Return(Bullet bullet)
        {
            if (bullet == null || !bullet.gameObject.activeSelf)
                return;

            if (!_sourcePrefabs.TryGetValue(bullet, out var prefab))
                return;

            if (!_available.TryGetValue(prefab, out var queue))
            {
                queue = new Queue<Bullet>();
                _available.Add(prefab, queue);
            }

            bullet.gameObject.SetActive(false);
            bullet.transform.SetParent(_root, false);
            queue.Enqueue(bullet);
        }

        private void HandleFinished(Bullet bullet)
        {
            Return(bullet);
        }
    }
}
