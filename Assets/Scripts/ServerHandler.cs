using Photon.Pun;
using Photon.Realtime;
using System;
using UnityEngine;

public class ServerHandler : MonoBehaviourPunCallbacks
{
    [SerializeField] private string roomName = "VRClubArena";
    [SerializeField] private int maxPlayers = 2;
    [SerializeField] private string gameVersion = "1.0.0";

    public event Action ConnectedToMaster;
    public event Action MaxPlayerWrite;
    public event Action CreatedLobby;
    public event Action CreateLobby;
    public event Action EnteredPlayer;
    public event Action PlayerJoined;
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
        maxPlayers = count;
        MaxPlayerWrite?.Invoke();
    }

    // вешается на кнопку "Создать лобби" (сервер/админ)
    public void OnCreateRoom()
    {
        PhotonNetwork.CreateRoom(roomName, new RoomOptions{MaxPlayers = maxPlayers });
        CreateLobby?.Invoke();
    }

    public override void OnCreatedRoom()
    {
        Debug.Log($"Лобби {PhotonNetwork.CurrentRoom.Name} создано. Ожидаем игроков...");
        CreatedLobby?.Invoke();
    }
    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        base.OnCreateRoomFailed(returnCode, message);
        Debug.Log("фаил"+returnCode+message);
    }
    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        base.OnPlayerEnteredRoom(newPlayer);
        EnteredPlayer?.Invoke();
    }
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        base.OnPlayerLeftRoom(otherPlayer);
        OnLoadMainRoom();
    }
    public void OnLoadMainRoom()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogError("PhotonNetwork : Trying to Load a level but we are not the master Client");
            return;
        }
        PhotonNetwork.LoadLevel(2);
    }
}
