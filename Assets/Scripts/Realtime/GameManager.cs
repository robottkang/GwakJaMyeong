#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class GameManager : SingletonMonoBehaviour<GameManager>
{
    [SerializeField]
    private PlayMode playMode = PlayMode.Solo;
    [SerializeField]
    private bool enabledDebug = false;

    public PlayMode PlayMode => Photon.Pun.PhotonNetwork.InRoom ? PlayMode.Multi : playMode;
    public bool EnabledDebug => enabledDebug;

    private void Update()
    {
        if (Strategium.DeckManager.IsUsingEscape) return;
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.Escape))
            EditorApplication.isPlaying = false;
#else
        if (Input.GetKeyDown(KeyCode.Escape))
            Application.Quit();
#endif
    }
}

public enum UserType
{
    None = 0,
    Player1 = 1,
    Player2 = 2,
    Observer = 4,
}

public static class UserTypeExtension
{
    public static UserType GetOpponent(this UserType userType)
    {
        return userType ^ (UserType.Player1 | UserType.Player2);
    }
}

public enum DuelEventCode
{
    SetActionToken = 1,
    ConfirmPlan = 3,
    SendPosture = 4,
    SetCardDeployment = 5,
    ResolvedSlot = 8,
    Abort = 9,
}

public enum PlayMode
{
    Solo = 0,
    Multi = 2,
}
