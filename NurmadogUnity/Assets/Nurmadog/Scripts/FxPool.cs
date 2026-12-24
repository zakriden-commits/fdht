using System.Collections.Generic;
using UnityEngine;

namespace Nurmadog
{
    /// <summary>Small object pool for hit sparks, sweat and dust.</summary>
    public class FxPool : MonoBehaviour
    {
        public static FxPool Instance { get; private set; }

        [System.Serializable]
        public class Entry
        {
            public string key;
            public GameObject prefab;
            public int count = 8;
            public float life = 0.9f;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        private readonly Dictionary<string, Queue<GameObject>> pools = new Dictionary<string, Queue<GameObject>>();
        private readonly Dictionary<string, float> lives = new Dictionary<string, float>();
        private Transform root;

        private void Awake()
        {
            Instance = this;
            root = new GameObject("FxPool").transform;
            root.SetParent(transform);
            foreach (var e in entries)
            {
                var q = new Queue<GameObject>();
                if (e.prefab == null) continue;
                for (int i = 0; i < e.count; i++)
                {
                    var go = Instantiate(e.prefab, root);
                    go.SetActive(false);
                    q.Enqueue(go);
                }
                pools[e.key] = q;
                lives[e.key] = e.life;
            }
        }

        public GameObject Spawn(string key, Vector3 position, Quaternion? rotation = null, float scale = 1f)
        {
            if (!pools.TryGetValue(key, out var q)) return null;
            GameObject go = q.Count > 0 ? q.Dequeue() : null;
            if (go == null)
            {
                var entry = entries.Find(e => e.key == key);
                if (entry == null || entry.prefab == null) return null;
                go = Instantiate(entry.prefab, root);
            }
            go.transform.position = position;
            go.transform.rotation = rotation ?? Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;
            go.SetActive(true);
            StartCoroutine(Reclaim(key, go));
            return go;
        }

        private System.Collections.IEnumerator Reclaim(string key, GameObject go)
        {
            float life = lives.TryGetValue(key, out var l) ? l : 0.9f;
            yield return new WaitForSeconds(life);
            if (go == null) yield break;
            go.SetActive(false);
            if (pools.TryGetValue(key, out var q)) q.Enqueue(go);
        }
    }
}
