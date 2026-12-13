using System;

namespace Swordcraft
{
    public sealed partial class DuelEngine
    {
        private const int downwardCut = 1, upwardCut = 2, stab = 4;

        // 복사 카드와 공격 옥스는 현재 합에만 사용한다. 사용패에는 원래 카드 한 장만 넣는다.
        private sealed class Plan
        {
            public readonly CardDefinition original;
            public CardDefinition card;
            public int deployment, previousPosture, damageBuff, damageDebuff, stabBuff;
            public bool protectedCard, cannotTurn, disabled, invalidated, resisted, stoppedAttack;

            public Plan(CardDefinition card)
            {
                original = this.card = card;
            }

            public bool IsOpen => deployment == opened && !disabled && !invalidated;
            public bool IsOchs => deployment == turned && card.code == "OchsAttack";
            public bool IsAttack => (IsOpen && card.attack != 0) || (IsOchs && !disabled && !invalidated);
            public int Damage => card.damage + damageBuff + (card.attack == stab ? stabBuff : 0) -
                (card.code == "Jonhau" ? 0 : damageDebuff);

            public string OriginalCode(bool owner) => owner || deployment == opened ? original.code : "";
            public string CurrentCode(bool owner) => owner || deployment == opened || IsOchs ? card.code : "";
        }

        private void Deploy(Field field)
        {
            Plan plan = field.plans[slot];
            if (plan.disabled || plan.cannotTurn && !DeckValidator.CanOpen(plan.card, field.posture))
            {
                plan.deployment = disabled;
                plan.disabled = true;
                Log($"{field.seat}P 비활성화 • 이번 구상 건너뜀");
            }
            else if (!DeckValidator.CanOpen(plan.card, field.posture))
            {
                Turn(field);
            }
            else
            {
                field.request = new Request { type = "Deploy", id = ++requestId, canTurn = !plan.cannotTurn };
            }
        }

        private void Turn(Field field)
        {
            Plan plan = field.plans[slot];
            plan.deployment = turned;
            plan.previousPosture = field.posture;
            Log($"{field.seat}P 카드 꺾기");
            SelectPosture(field, allPostures, "Turn");
        }

        private void Open(Field field)
        {
            Plan plan = field.plans[slot];
            plan.deployment = opened;
            Log($"{field.seat}P {plan.card.name} 공개");

            // 선공의 가드와 상시 효과가 후공의 공개 효과보다 우선한다.
            Match(field.other);
            if (!plan.IsOpen) return;

            switch (plan.card.code)
            {
                case "Velpuren":
                case "Dupliaren":
                    Plan target = field.other.plans[slot];
                    if (target.deployment == 0 && !target.disabled && !target.cannotTurn)
                    {
                        target.cannotTurn = true;
                        Log($"{field.other.seat}P 이번 합 꺾기 금지");
                    }
                    if (plan.card.code != "Dupliaren" || slot == 0) break;

                    CardDefinition previous = field.plans[slot - 1].original;
                    if (previous.code == "Dupliaren" || !DeckValidator.CanOpen(previous, field.posture))
                    {
                        Log($"{field.seat}P 복사할 수 없음");
                        break;
                    }
                    plan.card = previous;
                    Log($"{field.seat}P 듀플리에렌 • 이전 구상 복사");
                    Open(field);
                    return;

                case "Shulschel":
                    ChangePosture(field, Pflug);
                    if (slot + 1 < slotCount)
                    {
                        field.plans[slot + 1].stabBuff += 2;
                        Log($"{field.seat}P 다음 찌르기 피해 +2");
                    }
                    break;
            }

            if (field.other.plans[slot].IsOpen) Match(field);
        }

        private void Match(Field owner)
        {
            Plan plan = owner.plans[slot];
            Field opponent = owner.other;
            Plan target = opponent.plans[slot];
            if (!plan.IsOpen || target.disabled || target.invalidated) return;

            bool attack = target.IsAttack;
            bool invalidate = attack && (plan.card.guardPoint & target.card.attack) != 0;
            if (invalidate) Log($"{owner.seat}P {plan.card.name} 가드 포인트");

            switch (plan.card.code)
            {
                case "Boudun":
                    invalidate |= target.deployment == turned || target.IsOpen && !attack;
                    break;
                case "Shaitelhau":
                    invalidate |= attack && target.card.attack == upwardCut;
                    break;
                case "Johnhoot":
                    if (attack && (target.card.attack == upwardCut || target.card.attack == downwardCut)
                        && target.card.code != "Jonhau")
                    {
                        target.damageDebuff += 2;
                        Log($"{opponent.seat}P 피해 -2");
                    }
                    break;
                case "Zverkhau":
                    invalidate |= attack && opponent.posture == VomTag;
                    break;
                case "Krumphau":
                    invalidate |= attack && target.Damage <= 2;
                    break;
            }

            if (!invalidate || !Invalidate(opponent)) return;
            if (attack) plan.stoppedAttack = true;
            if (plan.card.code == "Boudun" && target.deployment == turned)
                ChangePosture(opponent, target.previousPosture);
        }

        private bool Invalidate(Field field)
        {
            Plan plan = field.plans[slot];
            if (plan.protectedCard || plan.disabled || plan.invalidated || plan.resisted) return false;
            if (plan.IsOpen && (plan.card.code == "Duhbacel" || plan.card.code == "Velpuren"))
            {
                plan.resisted = true;
                if (plan.card.code == "Duhbacel") plan.damageBuff += 2;
                Log($"{field.seat}P 무효화 저항" + (plan.card.code == "Duhbacel" ? " • 피해 +2" : ""));
                return false;
            }

            plan.invalidated = true;
            Log($"{field.seat}P 구상 카드 무효화");
            return true;
        }

        private void ClashStart(Field lead)
        {
            Plan a = lead.plans[slot];
            Plan b = lead.other.plans[slot];
            if (a.deployment == turned) Match(lead.other);
            if (b.deployment == turned) Match(lead);

            if (a.deployment == opened && b.deployment == opened && a.card.code == b.card.code)
            {
                Log("같은 구상 카드");
                Invalidate(lead);
                Invalidate(lead.other);
            }
        }

        private void DealDamage(Field owner)
        {
            Plan attack = owner.plans[slot];
            if (!attack.IsAttack) return;

            Field opponent = owner.other;
            Plan target = opponent.plans[slot];
            int damage = attack.Damage;
            if (opponent.posture == Pflug && attack.card.code != "Jonhau") damage--;

            string name = attack.IsOchs ? "공격 옥스" : attack.card.name;
            Log($"{owner.seat}P {name} 피해 {Math.Max(0, damage)}");
            if (damage <= 0 || ApplyDamage(opponent, damage)) return;

            if (target.IsOpen && target.card.code == "Shulschel")
            {
                Log($"{opponent.seat}P 반사 피해 1");
                if (ApplyDamage(owner, 1)) return;
            }

            target.disabled = true;
            Log($"{opponent.seat}P 피해로 이번 카드 비활성화");
            SelectPosture(owner, attack.card.finishingPosture, "Finish");
        }

        private bool ApplyDamage(Field field, int damage)
        {
            field.hp = Math.Max(0, field.hp - damage);
            if (field.hp > 0) return false;
            EndGame(field.other.seat);
            return true;
        }

        private void ActionEffect(Field owner)
        {
            Plan plan = owner.plans[slot];
            if (!plan.IsOpen) return;
            switch (plan.card.code)
            {
                case "Velpuren":
                    if (plan.resisted) SelectPosture(owner, allPostures, "Effect");
                    break;
                case "Boudun":
                    SelectPosture(owner, allPostures, "Effect");
                    break;
                case "Johnhoot":
                    ChangePosture(owner, VomTag);
                    if (slot + 1 >= slotCount) return;
                    Plan next = owner.plans[slot + 1];
                    next.protectedCard = true;
                    next.damageBuff++;
                    Log($"{owner.seat}P 다음 카드 무효화 방지 • 피해 +1");
                    break;
                case "Krumphau":
                    if (plan.stoppedAttack) DisableNext(owner.other);
                    break;
                case "Haeng":
                    if (!plan.stoppedAttack) return;
                    ChangePosture(owner.other, Alber);
                    // 행엔의 공개 순서는 다음 구상 한 장에만 적용한다.
                    if (slot + 1 >= slotCount) return;
                    nextLeader = owner;
                    Log($"{owner.seat}P 다음 합 선공");
                    break;
            }
        }

        private void ClashEnd(Field owner)
        {
            Plan plan = owner.plans[slot];
            if (!plan.IsOpen) return;

            if (plan.card.code == "Boudun") ChangePosture(owner.other, owner.posture);
            if (plan.card.code == "Aufschtraechen" && !plan.stoppedAttack) DisableNext(owner);
        }

        private void DisableNext(Field field)
        {
            if (slot + 1 >= slotCount) return;
            field.plans[slot + 1].disabled = true;
            Log($"{field.seat}P 다음 구상 카드 비활성화");
        }
    }
}
