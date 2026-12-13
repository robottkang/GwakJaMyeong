using Card;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System;
using UnityEngine;

namespace Room
{
    public class OpponentController : FieldController, IInRoomCallbacks
    {
        [SerializeField]
        private CardStackController deck;
        [SerializeField]
        private CardStackController dust;
        private string[] commitments;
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
                    UI.DuelDisplay.ClearDiscards();
                    dust.DrawCard(9);
                    deck.StackCard(9);
                }

                deck.DrawCard(3);
            });

            PhaseEventBus.Subscribe(Phase.End, () =>
            {
                foreach (var plan in StrategyPlans)
                {
                    UI.DuelDisplay.RecordDiscard(plan.FirstPlacedPlanCard);
                    plan.ClearStrategyPlan();
                }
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
            if (Instance == this) Instance = null;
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

        public void PlacePlanCards(string[] hashes)
        {
            if (IsReadyPlanCard || !PlanCommitment.IsValid(hashes, StrategyPlans.Length))
                throw new InvalidOperationException("Invalid strategy commitments.");

            commitments = hashes;
            foreach (var plan in StrategyPlans)
            {
                GameObject obj = ObjectPool.GetObject("Card Pool");
                PlanCard card = obj.GetComponent<PlanCard>();
                card.Initialize(null, this);
                plan.PlaceCard(obj);
            }

            IsReadyPlanCard = true;
        }

        private CardData VerifyCard(int slot, CardProof proof)
        {
            if (!PlanCommitment.Verify(commitments[slot], PhaseManager.TurnCount, slot, proof))
                throw new InvalidOperationException("Card does not match the confirmed strategy.");

            return Array.Find(AssetDatabase.Instance.CardsData, data => data.ThisCardCode == proof.code)
                ?? throw new InvalidOperationException("Missing card data.");
        }

        public void ApplyDeployment(CardPlay play)
        {
            PlanCard card = CurrentCard;
            int slot = DuelManager.StrategyPlanOrder;
            if (play == null || card == null || card.CurrentDeployment != CardDeployment.Placed ||
                play.proofs == null || (play.deployment != CardDeployment.Opened && play.proofs.Length != 0))
                throw new InvalidOperationException("Unexpected card deployment.");

            switch (play.deployment)
            {
                case CardDeployment.Opened when !card.Disabled:
                    if (play.proofs.Length < 1 || play.proofs.Length > 2)
                        throw new InvalidOperationException("Missing or unexpected proof.");

                    CardData data = VerifyCard(slot, play.proofs[0]);
                    if (card.Invalidated || !data.CanOpen(PostureCtrl.CurrentPosture))
                        throw new InvalidOperationException("Invalid opening posture.");

                    if (play.proofs.Length == 2)
                    {
                        if (data.ThisCardCode != CardData.CardCode.Dupliaren || slot == 0)
                            throw new InvalidOperationException("Unexpected card copy.");
                        card.CopySource = VerifyCard(slot - 1, play.proofs[1]);
                    }

                    card.Reveal(data);
                    card.Open();
                    if ((CurrentCard != card) != (play.proofs.Length == 2))
                        throw new InvalidOperationException("Card copy does not match the deployment.");
                    break;
                case CardDeployment.Turned when !card.Disabled && card.CanTurn:
                    card.Turn();
                    break;
                case CardDeployment.Disabled when card.Disabled || !card.CanTurn:
                    card.Disable();
                    break;
                default:
                    throw new InvalidOperationException("Illegal card deployment.");
            }
        }
    }
}
