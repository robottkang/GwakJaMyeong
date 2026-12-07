using Card;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using UnityEngine;

namespace Room
{
    public class OpponentController : FieldController, IInRoomCallbacks, IOnEventCallback
    {
        [SerializeField]
        private CardStackController deck;
        [SerializeField]
        private CardStackController dust;
        public bool IsReadyToPlay { get; private set; } = false;
        private List<CardData.CardCode> pendingPlanCards;
        public bool IsReadyPlanCard { get; set; } = false;
        public override FieldController OpponentField => PlayerController.Instance;

        public static OpponentController Instance { get; private set; }

        private void Awake()
        {
            Instance = this;

            PhotonNetwork.AddCallbackTarget(this);

            PhaseEventBus.Subscribe(Phase.Opening, () => deck.DrawCard(5));

            PhaseEventBus.Subscribe(Phase.Draw, () =>
            {
                if (deck.LastCardIndex < 0)
                {
                    dust.DrawCard(9);
                    deck.StackCard(9);
                }

                deck.DrawCard(3);
            });

            PhaseEventBus.Subscribe(Phase.End, () =>
            {
                foreach (var plan in StrategyPlans) plan.ClearStrategyPlan();
                dust.StackCard(3);
            });
        }

        private void Start()
        {
            if (PhotonNetwork.InRoom &&
                PhotonNetwork.CurrentRoom.PlayerCount >= 2)
            {
                deck.StackCard(deck.cardCount);
            }
        }

        private void OnDestroy()
        {
            PhotonNetwork.RemoveCallbackTarget(this);
        }

        public void OnPlayerEnteredRoom(Player newPlayer)
        {
            deck.StackCard(deck.cardCount);
        }

        public void OnPlayerLeftRoom(Player otherPlayer)
        {
            deck.DrawCard(deck.cardCount);
        }

        public void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged) { }

        public void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps) { }

        public void OnMasterClientSwitched(Player newMasterClient) { }

        public void PlacePendingPlanCards()
        {
            if (pendingPlanCards == null || pendingPlanCards.Count != StrategyPlans.Length || IsReadyPlanCard) return;

            List<CardData.CardCode> cardCodeList = pendingPlanCards;
            pendingPlanCards = null;
            Debug.Log($"Receive {cardCodeList[0]}, {cardCodeList[1]}, {cardCodeList[2]}");

            for (int i = 0; i < cardCodeList.Count; i++)
            {
                GameObject planCardObj = ObjectPool.GetObject("Card Pool");
                planCardObj.GetComponent<PlanCard>().Initialize(cardCodeList[i], this);
                planCardObj.transform.rotation = Quaternion.Euler(0, 0, 180f);
                planCardObj.GetComponent<PlanCard>().CanMove = false;
                StrategyPlans[i].PlaceCard(planCardObj);
            }

            IsReadyPlanCard = true;
        }

        public void OnEvent(EventData photonEvent)
        {
            if (PhaseManager.CurrentPhase == Phase.GameOver) return;
            if (photonEvent.IsEventCodeEqual(DuelEventCode.Ready))
            {
                IsReadyToPlay = photonEvent.ConvertEventData<bool>().content;
            }

            if (photonEvent.IsEventCodeEqual(DuelEventCode.SendCardData))
            {
                pendingPlanCards = photonEvent.ConvertEventData<List<CardData.CardCode>>().content;
                if (PhaseManager.CurrentPhase == Phase.StrategyPlan) PlacePendingPlanCards();
            }

            if (photonEvent.IsEventCodeEqual(DuelEventCode.SetCardDepolyment))
            {
                var data = photonEvent.ConvertEventData<CardDeployment>();

                if (data.targetUser == SelfUserType)
                {
                    switch (data.content)
                    {
                        case CardDeployment.Opened:
                            CurrentCard.Open();
                            break;
                        case CardDeployment.Turned:
                            CurrentCard.Turn();
                            break;
                        case CardDeployment.Disabled:
                            CurrentCard.Disable();
                            break;
                        default:
                            throw new System.NotImplementedException();
                    }
                }
            }
        }
    }
}
