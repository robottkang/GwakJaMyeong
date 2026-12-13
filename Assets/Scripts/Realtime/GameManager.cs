#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class GameManager : SingletonMonoBehaviour<GameManager>
{
    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        var decks = FindObjectOfType<Strategium.DeckManager>();
        if (decks != null && decks.IsUsingEscape) return;

        Room.RoomManager room = FindObjectOfType<Room.RoomManager>();
        if (room != null)
        {
            room.LeaveRoom();
            return;
        }
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
