using System;
using System.Collections.Generic;
using System.Linq;

namespace Swordcraft
{
    // 하나의 대전은 한 실행 흐름에서 진행한다. 입력이 필요할 때만 대전을 멈추고 해당 좌석에 요청을 남긴다.
    public sealed partial class DuelEngine
    {
        internal const int VomTag = 1, Pflug = 2, Ochs = 4, Alber = 8;
        private const int allPostures = VomTag | Pflug | Ochs | Alber;
        private const int opened = 1, turned = 2, disabled = 3;
        private const int slotCount = 3;

        private sealed class Request
        {
            public int id, postures;
            public string type, reason;
            public bool canTurn;
        }

        private sealed class Field
        {
            public readonly int seat;
            public readonly List<CardDefinition> deck;
            public readonly List<CardDefinition> hand = new();
            public readonly List<Plan> discards = new();
            public readonly Plan[] plans = new Plan[slotCount];
            public Field other;
            public Request request;
            public int hp = 10, posture = VomTag;

            public Field(int seat, List<CardDefinition> deck)
            {
                this.seat = seat;
                this.deck = deck;
            }

            public DuelField View(bool owner)
            {
                DuelField view = new()
                {
                    hp = hp,
                    posture = posture,
                    handCount = hand.Count,
                    deckCount = deck.Count,
                    discardCount = discards.Count,
                    discards = discards.Select(p => p.OriginalCode(owner)).ToArray(),
                    confirmed = plans[0] != null,
                    originals = new string[slotCount],
                    plans = new string[slotCount],
                    deployments = new int[slotCount],
                    invalidated = new bool[slotCount],
                    disabled = new bool[slotCount],
                    protectedCard = new bool[slotCount],
                    cannotTurn = new bool[slotCount],
                    damageBuff = new int[slotCount],
                    damageDebuff = new int[slotCount],
                    stabBuff = new int[slotCount]
                };

                for (int i = 0; i < plans.Length; i++)
                {
                    Plan plan = plans[i];
                    view.originals[i] = plan?.OriginalCode(owner) ?? "";
                    view.plans[i] = plan?.CurrentCode(owner) ?? "";
                    if (plan == null) continue;

                    view.deployments[i] = plan.deployment;
                    view.invalidated[i] = plan.invalidated;
                    view.disabled[i] = plan.disabled;
                    view.protectedCard[i] = plan.protectedCard;
                    view.cannotTurn[i] = plan.cannotTurn;
                    view.damageBuff[i] = plan.damageBuff;
                    view.damageDebuff[i] = plan.damageDebuff;
                    view.stabBuff[i] = plan.stabBuff;
                }
                return view;
            }
        }

        private readonly Dictionary<string, CardDefinition> catalog;
        private readonly Random random;
        private readonly Field player1, player2;
        private readonly Queue<Action> steps = new();
        private readonly Queue<string> log = new();

        private Field first, turnLeader, nextLeader;
        private int turn = 1, slot, revision, requestId, winner;
        private string phase = "Opening";

        public DuelEngine(CardDefinition[] definitions, string[] firstDeck, string[] secondDeck, int seed)
            : this(definitions, firstDeck, secondDeck, new Random(seed)) { }

        public DuelEngine(CardDefinition[] definitions, string[] firstDeck, string[] secondDeck, Random random)
        {
            if (!DeckValidator.IsValid(firstDeck) || !DeckValidator.IsValid(secondDeck))
                throw new ArgumentException("Invalid deck.");

            catalog = DeckValidator.ReadCatalog(definitions);
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            player1 = new Field(1, firstDeck.Select(code => catalog[code]).ToList());
            player2 = new Field(2, secondDeck.Select(code => catalog[code]).ToList());
            player1.other = player2;
            player2.other = player1;
            first = random.Next(2) == 0 ? player1 : player2;

            Draw(player1, 5);
            Draw(player2, 5);
            Log($"대전 시작 • {first.seat}P 선공");
            SelectPosture(first, allPostures, "Opening");
            steps.Enqueue(() => SelectPosture(first.other, allPostures, "Opening"));
            steps.Enqueue(BeginPlans);
        }

        public DuelSnapshot View(int seat)
        {
            Field field = seat switch
            {
                1 => player1,
                2 => player2,
                _ => throw new ArgumentOutOfRangeException(nameof(seat))
            };
            Request request = field.request;

            return new DuelSnapshot
            {
                seat = seat,
                turn = turn,
                first = first.seat,
                slot = slot,
                revision = revision,
                winner = winner,
                phase = phase,
                reason = request?.reason ?? "",
                request = request?.type ?? "",
                requestId = request?.id ?? 0,
                canOpen = request?.type == "Deploy",
                canTurn = request?.canTurn == true,
                postures = request?.postures ?? 0,
                self = field.View(true),
                opponent = field.other.View(false),
                hand = field.hand.Select(card => card.code).ToArray(),
                log = log.ToArray()
            };
        }

        public bool TryApply(int seat, DuelCommand command)
        {
            if (command == null || phase == "GameOver" || (seat != 1 && seat != 2)) return false;
            Field field = seat == 1 ? player1 : player2;
            Request request = field.request;
            if (request == null || command.requestId != request.id) return false;

            switch (request.type)
            {
                case "Posture":
                    if (command.type != "Posture" || !Single(command.posture) ||
                        (command.posture & request.postures) == 0) return false;

                    ApplyPosture(field, command.posture);
                    break;

                case "Plan":
                    if (command.type != "Plan" || !ConfirmPlan(field, command.cards)) return false;
                    field.request = null;
                    break;

                case "Deploy":
                    if (command.type != "Open" && !(command.type == "Turn" && request.canTurn)) return false;

                    field.request = null;
                    if (command.type == "Open") Open(field);
                    else Turn(field);
                    break;

                default:
                    return false;
            }

            revision++;
            Advance();
            return true;
        }

        private void Advance()
        {
            while (phase != "GameOver" && player1.request == null && player2.request == null)
                steps.Dequeue().Invoke();
        }

        public void Abort()
        {
            if (phase == "GameOver") return;

            revision++;
            EndGame(0);
        }

        private void EndGame(int winningSeat)
        {
            winner = winningSeat;
            phase = "GameOver";
            player1.request = player2.request = null;
            steps.Clear();
            Log(winner == 0 ? "대전 중단" : $"{winner}P 승리");
        }

        private void Draw(Field field, int count)
        {
            if (field.deck.Count < count)
            {
                field.deck.AddRange(field.discards.Select(p => p.original));
                field.discards.Clear();
                Log($"{field.seat}P 사용패를 섞어 덱으로 이동");
            }

            // 남은 카드 가운데 균등하게 한 장씩 뽑으면 미리 섞은 덱과 같은 분포를 얻는다.
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(field.deck.Count);
                field.hand.Add(field.deck[index]);
                field.deck.RemoveAt(index);
            }
        }

        private void BeginPlans()
        {
            phase = "StrategyPlan";
            turnLeader = first;
            slot = 0;
            Log($"{turn}턴 구상 • {first.seat}P 선공");
            // 동시 구상 중 한 쪽이 확정해도 반대쪽 요청은 여전히 유효하다.
            player1.request = new Request { type = "Plan", id = ++requestId };
            player2.request = new Request { type = "Plan", id = ++requestId };
            steps.Enqueue(BeginClash);
        }

        private bool ConfirmPlan(Field field, int[] cards)
        {
            if (cards == null || cards.Length != slotCount || cards.Any(i => i < 0 || i >= field.hand.Count) ||
                cards.Distinct().Count() != slotCount) return false;

            for (int i = 0; i < cards.Length; i++)
                field.plans[i] = new Plan(field.hand[cards[i]]);

            foreach (int index in cards.OrderByDescending(i => i))
                field.hand.RemoveAt(index);
            return true;
        }

        private void BeginClash()
        {
            phase = "Duel";
            Field lead = first;
            Field response = lead.other;
            Log($"{turn}턴 {slot + 1}합 • {lead.seat}P 선공");
            // 자세 선택 중에도 남은 순서를 유지한다. 행엔은 진행 중인 합의 순서를 바꾸지 않는다.
            steps.Enqueue(() => Deploy(lead));
            steps.Enqueue(() => Deploy(response));
            steps.Enqueue(() => ClashStart(lead));
            steps.Enqueue(() => DealDamage(lead));
            steps.Enqueue(() => DealDamage(response));
            steps.Enqueue(() => ActionEffect(lead));
            steps.Enqueue(() => ActionEffect(response));
            steps.Enqueue(() => ClashEnd(lead));
            steps.Enqueue(() => ClashEnd(response));
            steps.Enqueue(NextClash);
        }

        private void NextClash()
        {
            Log($"{slot + 1}합 종료 • 1P {player1.hp} / 2P {player2.hp}");
            if (++slot < slotCount)
            {
                first = nextLeader ?? turnLeader;
                nextLeader = null;
                BeginClash();
                return;
            }

            first = turnLeader.other;
            turn++;
            DiscardAndDraw(player1);
            DiscardAndDraw(player2);
            BeginPlans();
        }

        private void DiscardAndDraw(Field field)
        {
            field.discards.AddRange(field.plans);
            Array.Clear(field.plans, 0, slotCount);
            Draw(field, 3);
        }

        private static bool Single(int mask) => mask > 0 && (mask & (mask - 1)) == 0;

        private void SelectPosture(Field field, int choices, string reason)
        {
            int mask = DeckValidator.AvailablePostures(field.posture, choices);
            if (mask == 0) return;
            if (Single(mask))
            {
                ChangePosture(field, mask);
                return;
            }

            field.request = new Request { type = "Posture", id = ++requestId, postures = mask, reason = reason };
        }

        private void ApplyPosture(Field field, int posture)
        {
            bool attack = field.request.reason == "Turn" && posture == Ochs;
            field.request = null;
            ChangePosture(field, posture);
            if (!attack) return;

            field.plans[slot].card = catalog["OchsAttack"];
            Log($"{field.seat}P 공격 옥스");
        }

        private void ChangePosture(Field field, int posture)
        {
            field.posture = posture;
            string name = posture switch { VomTag => "폼탁", Pflug => "플루크", Ochs => "옥스", _ => "알버" };
            Log($"{field.seat}P 자세 • {name}");
        }

        private void Log(string message)
        {
            if (log.Count == 60) log.Dequeue();
            log.Enqueue(message);
        }
    }
}
