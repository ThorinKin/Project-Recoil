// Assets/Scripts/Core/Pool/ObjectPool.cs
// 总注释：单预制体对象池；支持预热、取对象、归还对象。

using System.Collections.Generic;
using UnityEngine;

namespace LiangWu.GameFeel
{
    public sealed class ObjectPool : MonoBehaviour
    {
        [SerializeField] private GameObject prefab;
        [SerializeField] private int preloadCount = 8;
        [SerializeField] private int maxCount = 128;
        [SerializeField] private bool allowExpand = true;
        [SerializeField] private Transform pooledRoot;

        private readonly Queue<GameObject> _available = new Queue<GameObject>(32);
        private readonly HashSet<GameObject> _allObjects = new HashSet<GameObject>();

        public GameObject Prefab => prefab;
        public int AvailableCount => _available.Count;
        public int TotalCount => _allObjects.Count;

        private void Awake()
        {
            if (pooledRoot == null)
            {
                pooledRoot = transform;
            }

            Prewarm();
        }

        public void Prewarm()
        {
            if (prefab == null)
            {
                Debug.LogWarning($"[ObjectPool] {name} prefab is null.", this);
                return;
            }

            int targetCount = Mathf.Clamp(preloadCount, 0, Mathf.Max(0, maxCount));
            while (_allObjects.Count < targetCount)
            {
                CreateNewInstance();
            }
        }

        public GameObject Get()
        {
            return Get(Vector3.zero, Quaternion.identity);
        }

        public GameObject Get(Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"[ObjectPool] {name} prefab is null.", this);
                return null;
            }

            GameObject instance = null;

            while (_available.Count > 0 && instance == null)
            {
                instance = _available.Dequeue();
            }

            if (instance == null)
            {
                if (!allowExpand && _allObjects.Count >= maxCount)
                {
                    return null;
                }

                if (_allObjects.Count >= maxCount)
                {
                    return null;
                }

                instance = CreateNewInstance();
            }

            if (instance == null)
            {
                return null;
            }

            Transform tr = instance.transform;
            tr.SetParent(null, false);
            tr.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
            return instance;
        }

        public T Get<T>(Vector3 position, Quaternion rotation) where T : Component
        {
            GameObject go = Get(position, rotation);
            return go != null ? go.GetComponent<T>() : null;
        }

        public void Return(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            if (!_allObjects.Contains(instance))
            {
                Destroy(instance);
                return;
            }

            instance.SetActive(false);
            instance.transform.SetParent(pooledRoot, false);
            _available.Enqueue(instance);
        }

        public static void ReturnToPool(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            PooledObject member = instance.GetComponent<PooledObject>();
            if (member != null && member.Owner != null)
            {
                member.Owner.Return(instance);
                return;
            }

            Destroy(instance);
        }

        private GameObject CreateNewInstance()
        {
            GameObject instance = Instantiate(prefab, pooledRoot);
            instance.name = prefab.name;
            instance.SetActive(false);

            PooledObject pooled = instance.GetComponent<PooledObject>();
            if (pooled == null)
            {
                pooled = instance.AddComponent<PooledObject>();
            }
            pooled.Bind(this);

            _allObjects.Add(instance);
            _available.Enqueue(instance);
            return instance;
        }

        public sealed class PooledObject : MonoBehaviour
        {
            public ObjectPool Owner { get; private set; }

            internal void Bind(ObjectPool owner)
            {
                Owner = owner;
            }
        }
    }
}
