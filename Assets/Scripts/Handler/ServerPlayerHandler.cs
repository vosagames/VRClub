using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

public class ServerPlayerHandler : MonoBehaviourPunCallbacks
{
    [SerializeField] private Transform spawnPosition;
    [SerializeField] private GameObject canvas;
    [SerializeField] private GameObject mainCamera;
    [SerializeField] private GameObject controller;
    bool spawned;
    void Start() => SpawnPlayer();
    public override void OnJoinedRoom() => SpawnPlayer();

    public void SpawnPlayer()
    {
        if (spawned || !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) return;
        mainCamera.SetActive(false);
        canvas.SetActive(false);
        controller.SetActive(true);
        spawned = PhotonNetwork.Instantiate("GhostNetwork", spawnPosition.position, spawnPosition.rotation) != null;
    }
}
