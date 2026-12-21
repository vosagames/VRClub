using Photon.Pun;
using Photon.Realtime;
using System;
using Table = ExitGames.Client.Photon.Hashtable;
using UnityEngine;

public class ServerHandler : MonoBehaviourPunCallbacks
{
    [SerializeField] private string roomName = "VRClubArena";
    [SerializeField] private int maxPlayers = 2;
    [SerializeField] private string gameVersion = "1.0.0";

    bool hosting, awaitingClose;
    float nextAssignmentCheck = float.PositiveInfinity;
    float closeDeadline;
    public bool Starting { get; private set; }

    public event Action ConnectedToMaster;
    public event Action MaxPlayerWrite;
    public event Action CreatedLobby;
    public event Action CreateLobby;
    public event Action EnteredPlayer;
    public event Action PlayerJoined;
    public event Action LeaveRoom;
    private void Awake()
    {
        PhotonNetwork.AutomaticallySyncScene = true;
    }
    private void Start()
    {
        if(PhotonNetwork.IsConnected == false)
        {
            PhotonNetwork.GameVersion = gameVersion;
            PhotonNetwork.ConnectUsingSettings();
        }
        else
        {
            if (PhotonNetwork.IsMasterClient == false)
            {
                PlayerJoined?.Invoke();
            }
        }
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("Готов к созданию лобби");
        ConnectedToMaster?.Invoke();
    }
    public void OnSetMaxPlayer(int count)
    {
        if (PhotonNetwork.InRoom) return;
        maxPlayers = Mathf.Clamp(count, 1, ArenaEntries.Count);
        MaxPlayerWrite?.Invoke();
    }

    // вешается на кнопку "Создать лобби" (сервер/админ)
    public void OnCreateRoom()
    {
        if (PhotonNetwork.InRoom || !PhotonNetwork.IsConnectedAndReady) return;
        if (!PhotonNetwork.CreateRoom(roomName, new RoomOptions
        {
            MaxPlayers = Mathf.Clamp(maxPlayers, 1, ArenaEntries.Count) + 1,
            CustomRoomProperties = ArenaEntries.EmptySlots(),
            BroadcastPropsChangeToAll = true
        })) return;
        CreateLobby?.Invoke();
    }
    public void OnCloseRoom()
    {
        if (Starting || !hosting || !PhotonNetwork.LeaveRoom()) return;
        LeaveRoom?.Invoke();
    }

    public override void OnCreatedRoom()
    {
        Debug.Log($"Лобби {PhotonNetwork.CurrentRoom.Name} создано. Ожидаем игроков...");
        hosting = true;
        nextAssignmentCheck = 0;
        CreatedLobby?.Invoke();
    }
    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogWarning($"[Arena] Lobby creation failed ({returnCode}): {message}");
    }
    public override void OnLeftRoom()
    {
        hosting = Starting = awaitingClose = false;
        nextAssignmentCheck = float.PositiveInfinity;
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        nextAssignmentCheck = 0;
        EnteredPlayer?.Invoke();
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        nextAssignmentCheck = 0;
    }

    void Update()
    {
        if (!hosting || !PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) return;
        var room = PhotonNetwork.CurrentRoom;
        if (Starting)
        {
            if (awaitingClose && Time.unscaledTime >= closeDeadline)
            {
                Debug.LogWarning("[Arena] No room close acknowledgement. Please retry start.");
                CancelStart(room);
            }
            return;
        }
        // Batch joins/leaves in the same frame and recover if a CAS request lost a race.
        if (Time.unscaledTime < nextAssignmentCheck) return;
        nextAssignmentCheck = ArenaEntries.AssignFreeSlots(room) ?
            Time.unscaledTime + 1f : float.PositiveInfinity;
    }

    public void OnLoadMainRoom()
    {
        if (!hosting || Starting || !PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient ||
            !PhotonNetwork.CurrentRoom.IsOpen || !PlayerNetwork.AllEntrantsReady) return;

        // IsOpen changes locally immediately. Wait for the Photon event so a
        // headset admitted just before the close is included in the final check.
        Starting = awaitingClose = true;
        closeDeadline = Time.unscaledTime + 5f;
        PhotonNetwork.CurrentRoom.IsOpen = false;
    }

    public override void OnRoomPropertiesUpdate(Table changes)
    {
        if (!hosting || !PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) return;
        nextAssignmentCheck = 0;
        if (!awaitingClose || !(changes[GamePropertyKey.IsOpen] is bool open) || open) return;
        awaitingClose = false;
        var room = PhotonNetwork.CurrentRoom;
        if (room.IsOpen || !PlayerNetwork.AllEntrantsReady)
        {
            CancelStart(room);
            return;
        }
        PhotonNetwork.LoadLevel("MainRoom");
    }

    void CancelStart(Room room)
    {
        Starting = awaitingClose = false;
        room.IsOpen = true;
        nextAssignmentCheck = 0;
    }
}
