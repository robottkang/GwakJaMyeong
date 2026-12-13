using System;
using System.Collections.Generic;
using System.Linq;
using Card;
using Card.Posture;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace Strategium
{
    public partial class DeckManager
    {
        [Header("덱 구성")]
        [SerializeField] private Transform cardTable;
        [SerializeField] private TMP_Text count, hint;
        [SerializeField] private Button profile, preset, manage, enter, clear, copyCode, pasteCode;
        [SerializeField] private Button[] bots, types, postures;

        [Header("덱 관리")]
        [SerializeField] private GameObject board;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private TMP_Text pageNumber, status, selection, emptyList;
        [SerializeField] private Button refresh, copyUserId, close, save, previous, next;
        [SerializeField] private Button load, rename, duplicate, delete;
        [SerializeField] private Button[] rows;

        [Header("확인 창")]
        [SerializeField] private GameObject dialog;
        [SerializeField] private TMP_Text prompt;
        [SerializeField] private Button cancel, accept;

        [Header("상태별 색상")]
        [SerializeField] private Color slate = new Color32(49, 66, 82, 255);
        [SerializeField] private Color accent = new Color32(29, 109, 102, 255);
        [SerializeField] private Color gold = new Color32(238, 200, 135, 255);
        [SerializeField] private Color pale = new Color32(211, 222, 228, 255);
        [SerializeField] private Color warning = new Color32(255, 169, 143, 255);

        private CardGenerator[] slots;
        private bool? attack;
        private PostureType posture;

        private void BindView()
        {
            slots = cardTable.GetComponentsInChildren<CardGenerator>(true);
            profile.onClick.AddListener(SwitchProfile);
            preset.onClick.AddListener(() => Replace(DeckRules.StarterDeck, "기본 덱"));
            manage.onClick.AddListener(() => SetActiveBoard(true));
            enter.onClick.AddListener(connector.JoinLobby);
            clear.onClick.AddListener(() => Confirm("현재 덱의 카드를 모두 뺄까요?", inventory.Clear));
            copyCode.onClick.AddListener(CopyCode);
            pasteCode.onClick.AddListener(PasteCode);

            for (int i = 0; i < bots.Length; i++)
            {
                int level = i;
                bots[i].onClick.AddListener(() => connector.PlayBot(level));
            }
            for (int i = 0; i < types.Length; i++)
            {
                int index = i;
                types[i].onClick.AddListener(() => Filter(index == 0 ? null : index == 1, posture));
            }
            for (int i = 0; i < postures.Length; i++)
            {
                PostureType value = i == 0 ? PostureType.None : (PostureType)(1 << (i - 1));
                postures[i].onClick.AddListener(() => Filter(attack, value));
            }

            refresh.onClick.AddListener(GetDeckList);
            copyUserId.onClick.AddListener(CopyUserId);
            close.onClick.AddListener(() => SetActiveBoard(false));
            previous.onClick.AddListener(() => ShowPage(page - 1));
            next.onClick.AddListener(() => ShowPage(page + 1));
            save.onClick.AddListener(() => Save(false));
            load.onClick.AddListener(Load);
            rename.onClick.AddListener(Rename);
            duplicate.onClick.AddListener(() => Save(true));
            delete.onClick.AddListener(Delete);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].onClick.AddListener(() => SelectDeck(decks[page * rows.Length + row]));
            }

            cancel.onClick.AddListener(Cancel);
            accept.onClick.AddListener(() =>
            {
                Action action = confirmed;
                Cancel();
                action?.Invoke();
            });
            SelectDeck(null);
            SetActiveBoard(false);
        }

        public void Filter(bool? isAttack, PostureType required)
        {
            attack = isAttack;
            posture = required;
            foreach (var slot in slots)
                slot.gameObject.SetActive(DeckRules.Matches(slot.CardData, attack, posture));

            foreach (var button in types) button.image.color = slate;
            foreach (var button in postures) button.image.color = slate;
            types[attack == null ? 0 : attack.Value ? 1 : 2].image.color = accent;
            postures[Array.IndexOf(Enum.GetValues(typeof(PostureType)), posture)].image.color = accent;
        }

        private void RefreshInventory()
        {
            List<CardData> cards = inventory.Cards;
            int attacks = cards.Count(data => data.IsAttack);
            count.text = $"내 덱   {cards.Count} / {DeckRules.CardCount}      공격 {attacks}    행동 {cards.Count - attacks}";
            count.color = cards.Count == DeckRules.CardCount ? gold : pale;
            bool valid = DeckRules.IsValid(inventory.Codes);
            save.interactable = copyCode.interactable = valid;
            profile.interactable = !connector.Connection.Online;
            profile.GetComponentInChildren<TMP_Text>().text =
                connector.Connection.Profile.Temporary ? "임시 프로필" : "기본 프로필";
            enter.interactable = valid && !connector.Connection.Online;
            foreach (var bot in bots) bot.interactable = enter.interactable;
            clear.interactable = cards.Count > 0;
            hint.text = cards.Count == DeckRules.CardCount ? "덱 완성! 봇 난이도를 선택하거나 온라인 로비에 입장하세요." :
                "클릭 또는 드래그로 선택   •   우클릭으로 상세 보기   •   종류별 최대 3장";
            hint.color = pale;
            foreach (var slot in slots)
            {
                int copies = cards.Count(card => card.ThisCardCode == slot.CardData.ThisCardCode);
                slot.ShowCount(copies, copies > 0 ? gold : pale);
            }
        }
    }
}
