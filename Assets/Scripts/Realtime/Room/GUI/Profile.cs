using UnityEngine;
using TMPro;

namespace Room.UI
{
    public class Profile : MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private FieldController fieldController;
        [SerializeField]
        private TextMeshProUGUI hp;

        private string side;
        private int previousHp = -1;

        private void Awake()
        {
            side = fieldController is PlayerController ? "나" : "상대";
        }

        private void Update()
        {
            if (previousHp == fieldController.Hp) return;
            previousHp = fieldController.Hp;
            hp.text = $"{side}  {previousHp}";
        }
    }
}
