using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace Strategium
{
    public partial class DeckManager : MonoBehaviour
    {
        [SerializeField]
        private TMP_InputField userSearchField;
        private Inventory inventory;
        private DeckService service;
        private readonly List<SavedDeck> decks = new();
        private SavedDeck selected;
        private int page;
        private bool busy;
        private Action confirmed;
        private static DeckManager current;
        private int escapeFrame = -1;

        public static bool IsUsingEscape => current != null && (current.board.activeSelf ||
            current.dialog.activeSelf || current.escapeFrame == Time.frameCount);

        public void Initialize(Inventory target)
        {
            inventory = target;
            gameObject.SetActive(true);
            service = new DeckService(destroyCancellationToken);
            BuildView();
            current = this;
            inventory.OnChanged += RefreshInventory;
            RefreshInventory();
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            if (inventory != null) inventory.OnChanged -= RefreshInventory;
        }

        private void Update()
        {
            if (!IsUsingEscape || busy || !Input.GetKeyDown(KeyCode.Escape)) return;

            // GameManager가 같은 프레임에 종료 입력으로 처리하지 않도록 한다.
            escapeFrame = Time.frameCount;
            if (confirmed != null) Cancel();
            else SetActiveBoard(false);
        }

        public void SetActiveBoard(bool value)
        {
            if (busy) return;

            Cancel();
            board.SetActive(value);
            if (value) GetDeckList();
        }

        public void GetDeckList()
        {
            Run(async () =>
            {
                SavedDeck[] list = await service.List();
                decks.Clear();
                decks.AddRange(list);
                SelectDeck(null);
                Show(decks.Count == 0 ? "저장된 덱이 없습니다. 이름을 입력하고 현재 덱을 저장하세요." :
                    "목록에서 덱을 선택하면 불러오기와 편집이 가능합니다.");
            }).Forget();
        }

        private async UniTask Run(Func<UniTask> operation)
        {
            if (busy) return;
            busy = true;
            panel.interactable = false;
            Show("덱 서버에 연결 중...");
            try
            {
                await operation();
            }
            catch (OperationCanceledException) { }
            catch (DeckService.Error error)
            {
                Show(error.Message, true);
            }
            catch (Exception)
            {
                Show("요청을 완료하지 못했습니다. 덱 목록을 새로고침해 주세요.", true);
            }
            finally
            {
                busy = false;
                if (panel != null) panel.interactable = true;
            }
        }

        private void SelectDeck(SavedDeck deck)
        {
            selected = deck;
            userSearchField.text = deck?.name ?? string.Empty;
            ShowPage(decks.IndexOf(deck) / rows.Length);
        }

        private void ShowPage(int index)
        {
            emptyList.gameObject.SetActive(decks.Count == 0);
            int last = Mathf.Max(0, (decks.Count - 1) / rows.Length);
            page = Mathf.Clamp(index, 0, last);
            for (int i = 0; i < rows.Length; i++)
            {
                int slot = page * rows.Length + i;
                rows[i].gameObject.SetActive(slot < decks.Count);
                if (slot >= decks.Count) continue;
                rows[i].GetComponentInChildren<TMP_Text>().text = decks[slot].name;
                rows[i].image.color = decks[slot] == selected ? accent : slate;
            }

            pageNumber.text = $"{page + 1} / {last + 1}";
            previous.interactable = page > 0;
            next.interactable = page < last;
            selection.text = selected == null ? "선택한 덱 없음" : "선택한 덱   " + selected.name;
            foreach (var button in editButtons) button.interactable = selected != null;
        }

        private bool TryName(out string name)
        {
            if (DeckRules.TryName(userSearchField.text, out name)) return true;
            Show("이름은 한글, 영문, 숫자, 공백, _와 -를 사용해 1~24자로 입력하세요.", true);
            return false;
        }

        private void Save(bool copy)
        {
            if (!TryName(out string name)) return;

            string[] cards = copy ? selected.cards : Inventory.Codes;
            if (!DeckRules.IsValid(cards))
            {
                Show("카드 11장을 선택하면 저장할 수 있습니다.", true);
                return;
            }

            SavedDeck existing = decks.Find(deck => deck.name == name);
            if (existing != null && (copy || existing != selected))
            {
                Show("이미 사용 중인 이름입니다. 다른 이름을 입력하거나 저장할 덱을 선택하세요.", true);
                return;
            }

            void SaveDeck() => Run(async () =>
            {
                SavedDeck deck = await service.Save(name, cards, existing != null);
                if (existing != null) decks.Remove(existing);
                decks.Add(deck);
                SelectDeck(deck);
                Show(copy ? "선택한 덱을 복제했습니다." : "현재 덱을 저장했습니다.");
            }).Forget();

            if (existing == null) SaveDeck();
            else Confirm($"'{name}'의 카드 구성을 현재 덱으로 덮어쓸까요?", SaveDeck);
        }

        private void Rename()
        {
            if (!TryName(out string name)) return;
            if (decks.Exists(deck => deck.name == name))
            {
                Show("사용 중인 이름입니다. 새 이름을 입력하세요.", true);
                return;
            }
            Run(async () =>
            {
                SavedDeck deck = await service.Rename(selected.name, name);
                decks[decks.IndexOf(selected)] = deck;
                SelectDeck(deck);
                Show("덱 이름을 변경했습니다.");
            }).Forget();
        }

        private void Delete()
        {
            Confirm($"저장된 덱 '{selected.name}'을 삭제할까요?", () => Run(async () =>
            {
                await service.Delete(selected.name);
                decks.Remove(selected);
                SelectDeck(null);
                Show("저장된 덱을 삭제했습니다.");
            }).Forget());
        }

        private void Load()
        {
            Run(async () =>
            {
                SavedDeck deck = await service.Load(selected.name);
                Replace(deck.cards, deck.name);
            }).Forget();
        }

        private void Replace(string[] codes, string name)
        {
            void Apply()
            {
                if (!inventory.TryLoad(codes))
                {
                    Show("덱 구성을 확인할 수 없습니다. 기존 덱을 유지합니다.", true);
                    return;
                }
                board.SetActive(false);
                Show($"'{name}' 적용 완료");
            }

            if (Inventory.Content.Length == 0) Apply();
            else Confirm($"현재 카드 구성을 '{name}'으로 교체할까요?", Apply);
        }

        private void CopyCode()
        {
            string code = DeckRules.Encode(Inventory.Codes);
            if (code.Length == 0) return;
            GUIUtility.systemCopyBuffer = code;
            Show("덱 코드를 클립보드에 복사했습니다.");
        }

        private void PasteCode()
        {
            if (DeckRules.TryDecode(GUIUtility.systemCopyBuffer, out string[] cards))
                Replace(cards, "공유 덱");
            else
                Show("클립보드에 올바른 덱 코드가 없습니다.", true);
        }

        private void Confirm(string message, Action action)
        {
            confirmed = action;
            prompt.text = message;
            dialog.SetActive(true);
        }

        private void Cancel()
        {
            confirmed = null;
            dialog.SetActive(false);
        }

        private void Show(string message, bool error = false)
        {
            TMP_Text label = board.activeSelf ? status : hint;
            label.text = message;
            label.color = error ? new Color32(255, 169, 143, 255) : pale;
        }
    }
}
