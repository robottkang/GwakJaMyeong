using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace Room
{
    public class CameraManager : MonoBehaviour
    {
        [SerializeField]
        private Camera mainCamera;

        public async UniTask TurnCamera(float duration)
        {
            for (int i = 0; i < 180 * duration; i++)
            {
                mainCamera.transform.RotateAround(Vector3.zero, Vector3.up, 1/duration);
                await UniTask.Yield();
            }
        }
    }
}
