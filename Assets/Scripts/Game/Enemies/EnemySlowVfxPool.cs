using System.Collections.Generic;
using UnityEngine;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 敌人减速闪电特效的对象池：所有敌人共用同一条失活队列。
    /// Rent 优先复用队列里的实例并重置 Animator，队列为空才 Instantiate；
    /// Return 把实例挂回池根节点并失活入队，不销毁。池根节点随场景卸载一起销毁。
    /// </summary>
    public static class EnemySlowVfxPool
    {
        private const string RootName = "EnemySlowVfxPool";
        private static readonly Queue<GameObject> Available = new Queue<GameObject>();
        private static Transform _root;

        /// <summary>池中当前可复用的失活特效数量。</summary>
        public static int AvailableCount => Available.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Available.Clear();
            _root = null;
        }

        /// <summary>借一个特效：优先复用失活实例；取出的实例挂到 parent 下并从头播放。</summary>
        public static GameObject Rent(GameObject prefab, Transform parent)
        {
            if (prefab == null || parent == null)
                return null;

            EnsureRoot();

            GameObject instance = null;
            while (Available.Count > 0)
            {
                var candidate = Available.Dequeue();
                if (candidate != null)
                {
                    instance = candidate;
                    break;
                }
            }

            if (instance == null)
                instance = Object.Instantiate(prefab, _root);

            // 保留预制体自带的局部位置与缩放（闪电挂在敌人根节点上方），只换父节点并点亮。
            instance.transform.SetParent(parent, false);
            instance.SetActive(true);

            var animator = instance.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }

            return instance;
        }

        /// <summary>归还特效：失活并挂回池根节点，留在队列里等待复用。</summary>
        public static void Return(GameObject instance)
        {
            if (instance == null)
                return;

            EnsureRoot();
            instance.transform.SetParent(_root, false);
            instance.SetActive(false);
            Available.Enqueue(instance);
        }

        private static void EnsureRoot()
        {
            if (_root != null)
                return;

            var rootObject = new GameObject(RootName);
            _root = rootObject.transform;
        }
    }
}
