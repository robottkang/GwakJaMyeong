using System.Collections.Generic;
using UnityEngine;

namespace Room
{
    public class ObjectPool : MonoBehaviour
    {
        [SerializeField]
        private GameObject prefab;
        private readonly Queue<GameObject> objects = new();

        public GameObject GetObject(Transform parent)
        {
            if (objects.Count == 0) return Instantiate(prefab, parent);

            GameObject item = objects.Dequeue();
            item.transform.SetParent(parent, false);
            item.SetActive(true);
            return item;
        }

        public void ReturnObject(GameObject item)
        {
            item.SetActive(false);
            item.transform.SetParent(transform, false);
            objects.Enqueue(item);
        }
    }
}
