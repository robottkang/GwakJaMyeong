using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Room
{
    public class OpponentControllerHelper : MonoBehaviour
    {
        [Header("- Solo")]
        [SerializeField]
        private PostureController soloPostureCtrl;
        [SerializeField]

        private void Start()
        {
            switch (GameManager.Instance.PlayMode)
            {
                case PlayMode.Solo:
                    // OpponentPostureController가 setposture을 실행할때 Changer 실행
                    break;
                default:
                    throw new System.Exception("?");
            }
        }
    }
}
