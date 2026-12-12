using Photon.Pun;
using System;
using UnityEngine;

public class ClientHandler : MonoBehaviourPunCallbacks
{
    void Awake()
    {
        // #Critical
        // this makes sure we can use PhotonNetwork.LoadLevel() on the master client and all clients in the same room sync their level automatically
        PhotonNetwork.AutomaticallySyncScene = true;
    }
    private void Start()
    {
        PhotonNetwork.ConnectUsingSettings();
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("cONNECT");
        InvokeRepeating("OnJoinRoom", 1f, 3f);
    }
    public override void OnJoinedRoom()
    {
        Debug.Log("Join!");
    }
    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.Log("Fail"+returnCode+message);
    }
    public override void OnJoinedLobby()
    {
        Debug.Log("jOINLOBBY");
    }
    private void OnJoinRoom()
    {
        PhotonNetwork.JoinRoom("VRClubArena");
    }
}
