using Photon.Pun;
using Photon.Realtime;

// Only poll the master server. A failed join can return via either callback.
public class ClientHandler : MonoBehaviourPunCallbacks
{
    void Awake() => PhotonNetwork.AutomaticallySyncScene = true;

    void Start()
    {
#if UNITY_STANDALONE && !UNITY_EDITOR
        // The shared scene list starts with Client for headsets.
        UnityEngine.SceneManagement.SceneManager.LoadScene("Server");
#else
        if (!PhotonNetwork.IsConnected) PhotonNetwork.ConnectUsingSettings();
        else ScheduleJoin();
#endif
    }

    public override void OnConnectedToMaster() => ScheduleJoin();
    public override void OnJoinedLobby() => ScheduleJoin();
    public override void OnJoinRoomFailed(short returnCode, string message) => ScheduleJoin();
    public override void OnJoinedRoom() => CancelInvoke(nameof(TryJoin));

    void ScheduleJoin()
    {
        if (!PhotonNetwork.InRoom && !IsInvoking(nameof(TryJoin)))
            Invoke(nameof(TryJoin), 3f);
    }

    void TryJoin()
    {
        if (PhotonNetwork.InRoom) return;
        if (!PhotonNetwork.IsConnectedAndReady ||
            (PhotonNetwork.NetworkClientState != ClientState.ConnectedToMasterServer &&
             PhotonNetwork.NetworkClientState != ClientState.JoinedLobby) ||
            !PhotonNetwork.JoinRoom("VRClubArena"))
            Invoke(nameof(TryJoin), 3f);
    }

    public override void OnDisable()
    {
        CancelInvoke(nameof(TryJoin));
        base.OnDisable();
    }
}
