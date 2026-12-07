using UnityEditor;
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
    Ready,
    SetActionToken,
    RequestCardData,
    SendCardData,
    SendPosture,
    SetCardDepolyment,
    CompleteCardAction,
    TakeDamage,
    ResolvedSlot,
}

public enum PlayMode
{
    Solo,
    Bot,
    Multi,
}
