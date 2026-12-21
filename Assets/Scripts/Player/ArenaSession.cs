using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using Table = ExitGames.Client.Photon.Hashtable;

// One receiver per scene. A room can change membership while PUN pauses
// dispatch for LoadLevel, before the next scene has even spawned an avatar.
[DisallowMultipleComponent]
public sealed class ArenaSession : MonoBehaviourPunCallbacks
{
    ClientHandler client;
    ServerHandler lobby;
    bool headset, inGame, returning, quitting;
    float nextAssignmentCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        // The editor can enter Play with the initial scene already loaded.
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (!scene.isLoaded) return;
        MonoBehaviour owner = scene.name switch
        {
            "Client" => FindFirstObjectByType<ClientHandler>(),
            "Server" => FindFirstObjectByType<ServerHandler>(),
            "MainRoom" => FindFirstObjectByType<RoomPlayerHandler>(),
            _ => null
        };
        if (!owner || owner.GetComponent<ArenaSession>()) return;
        var session = owner.gameObject.AddComponent<ArenaSession>();
        session.client = owner as ClientHandler;
        session.lobby = owner as ServerHandler;
        session.inGame = owner is RoomPlayerHandler;
        session.headset = session.client || (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient);

        if (session.lobby && !session.headset) ArenaLobbyControls.Bind(session.lobby);
        if (session.client || session.inGame)
        {
            var rig = GameObject.FindWithTag("Controller");
            if (rig) DisableLocomotion(rig.transform);
        }
    }

    internal static void DisableLocomotion(Transform rig)
    {
        var locomotion = rig.Find("Locomotion");
        if (locomotion) locomotion.gameObject.SetActive(false);
        if (rig.TryGetComponent<CharacterController>(out var body)) body.enabled = false;
    }

    void Update()
    {
        if (!inGame || headset || !PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient ||
            Time.unscaledTime < nextAssignmentCheck) return;
        nextAssignmentCheck = ArenaEntries.AssignFreeSlots(PhotonNetwork.CurrentRoom)
            ? Time.unscaledTime + 1f : float.PositiveInfinity;
    }

    public override void OnRoomPropertiesUpdate(Table changes) => nextAssignmentCheck = 0;
    public override void OnPlayerEnteredRoom(Player player) => nextAssignmentCheck = 0;
    public override void OnPlayerLeftRoom(Player player) => nextAssignmentCheck = 0;

    public override void OnJoinedRoom()
    {
        // ClientHandler polls only while there is no open room.
        if (client) client.CancelInvoke();
        CancelInvoke(nameof(RetryConnection));
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        if (!lobby || headset) return;
        CancelInvoke(nameof(RestoreMenu));
        // Allow the existing hide animation to finish before resetting the menu.
        Invoke(nameof(RestoreMenu), .6f);
    }

    void RestoreMenu()
    {
        if (lobby && !PhotonNetwork.InRoom && PhotonNetwork.IsConnectedAndReady)
            lobby.OnConnectedToMaster();
    }

    public override void OnMasterClientSwitched(Player master)
    {
        // A headset must not silently become the PC administrator when it leaves.
        if (headset && !client && !returning) PhotonNetwork.Disconnect();
    }

    void OnApplicationQuit() => quitting = true;

    public override void OnDisconnected(DisconnectCause cause)
    {
        if (quitting || returning) return;
        if (client) client.CancelInvoke();
        CancelInvoke(nameof(RetryConnection));
        if (client)
        {
            if (cause != DisconnectCause.DisconnectByClientLogic)
                Invoke(nameof(RetryConnection), 3f);
            return;
        }
        returning = true;
        Invoke(nameof(ReturnToLobby), 3f);
    }

    void RetryConnection()
    {
        if (quitting || PhotonNetwork.IsConnected) return;
        if (!PhotonNetwork.ConnectUsingSettings()) Invoke(nameof(RetryConnection), 5f);
    }

    void ReturnToLobby()
    {
        if (quitting || PhotonNetwork.IsConnected) return;
        SceneManager.LoadScene(headset ? "Client" : "Server");
    }
}

