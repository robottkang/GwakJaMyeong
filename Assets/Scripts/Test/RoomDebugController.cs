using Card;
using Card.Posture;
using System;
using System.Collections.Generic;
using UnityEngine;
using EasyButton = EasyButtons.ButtonAttribute;

namespace Room.Diagnostics
{
    public class RoomDebugController : MonoBehaviour
    {
        [Header("- ChangePhase")]
        [SerializeField] private Phase targetPhase = Phase.PreGame;
        [Header("- SetMyDeck")]
        [SerializeField] private bool shuffleMyDeck = true;
        [SerializeField] private List<CardData> myDeck = new();
        [Header("- SetActionToken")]
        [SerializeField] private UserType targetActionToken = UserType.None;
        [Header("- ChangeOpponentPosture")]
        [SerializeField] private PostureType opponentPosture = PostureType.None;
        [Header("- SetOpponentStrategyPlans")]
        [SerializeField] private List<CardData> opponentStrategyPlans = new();
        [Header("- ControlOpponentPlanCard")]
        [SerializeField] private CardDeployment targetDeployment = CardDeployment.Placed;

        [EasyButton(Mode = EasyButtons.ButtonMode.EnabledInPlayMode)]
        private void Test(TestMethod method)
        {
            switch (method)
            {
                case TestMethod.ChangePhase:
                    ChangePhase();
                    break;
                case TestMethod.SetMyDeck:
                    SetMyDeck();
                    break;
                case TestMethod.SetActionToken:
                    SetActionToken();
                    break;
                case TestMethod.ChangeOpponentPosture:
                    ChangeOpponentPosture();
                    break;
                case TestMethod.SetOpponentStrategyPlans:
                    SetOpponentStrategyPlans();
                    break;
                case TestMethod.ControlOpponentPlanCard:
                    ControlOpponentPlanCard();
                    break;
                default:
                    throw new NotImplementedException();
            }
        }

        private void Start()
        {
            if (!GameManager.Instance.EnabledDebug || Photon.Pun.PhotonNetwork.InRoom)
            {
                Destroy(this);
            }
        }

        private void SetMyDeck()
        {
            FindObjectOfType<DeckZoneController>()
                .SetDeck(shuffleMyDeck ? DeckZoneController.Shuffle(myDeck) : myDeck);
        }

        private void SetActionToken()
        {
            DuelManager.SetPlayerActionToken(targetActionToken);
        }

        private void ChangePhase()
        {
            PhaseManager.CurrentPhase = targetPhase;
        }

        private void ChangeOpponentPosture()
        {
            OpponentController.Instance.PostureCtrl.ChangePosture(opponentPosture);
        }

        private void SetOpponentStrategyPlans()
        {
            OpponentController opponent = OpponentController.Instance;
            if (opponent.IsReadyPlanCard || opponentStrategyPlans.Count != opponent.StrategyPlans.Length) return;

            for (int i = 0; i < opponent.StrategyPlans.Length; i++)
            {
                GameObject obj = ObjectPool.GetObject("Card Pool");
                obj.GetComponent<PlanCard>().Initialize(opponentStrategyPlans[i], opponent);
                opponent.StrategyPlans[i].PlaceCard(obj);
            }

            opponent.IsReadyPlanCard = true;
        }

        private void ControlOpponentPlanCard()
        {
            switch (targetDeployment)
            {
                case CardDeployment.Placed:
                    OpponentController.Instance.CurrentCard.CurrentDeployment = CardDeployment.Placed;
                    break;
                case CardDeployment.Opened:
                    OpponentController.Instance.CurrentCard.Open();
                    break;
                case CardDeployment.Turned:
                    OpponentController.Instance.CurrentCard.Turn();
                    break;
                case CardDeployment.Disabled:
                    OpponentController.Instance.CurrentCard.Disable();
                    break;
                default:
                    throw new NotImplementedException();
            }
        }

        private enum TestMethod
        {
            ChangePhase,
            SetMyDeck,
            SetActionToken,
            ChangeOpponentPosture,
            SetOpponentStrategyPlans,
            ControlOpponentPlanCard,
        }
    }
}
