using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

public class RoomPlayerHandler : MonoBehaviourPunCallbacks
{
    bool spawned;
    void Awake() => EnsureDirector();
    void Start() => SpawnPlayer();
    public override void OnJoinedRoom()
    {
        EnsureDirector();
        SpawnPlayer();
    }

    void EnsureDirector()
    {
#if UNITY_STANDALONE || UNITY_EDITOR
        if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
            HostFlightCamera.Install();
#endif
        if (PhotonNetwork.InRoom && !GetComponent<VRClub.Expedition.ExpeditionDirector>())
            gameObject.AddComponent<VRClub.Expedition.ExpeditionDirector>();
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (PhotonNetwork.IsMasterClient && !otherPlayer.IsInactive)
            ArenaEntries.Release(PhotonNetwork.CurrentRoom, otherPlayer.ActorNumber);
    }

    public void SpawnPlayer()
    {
        if (spawned || !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) return;
        spawned = PhotonNetwork.Instantiate("PlayerNetwork", transform.position, transform.rotation) != null;
    }
}
