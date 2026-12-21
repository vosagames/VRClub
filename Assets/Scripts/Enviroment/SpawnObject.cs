using Photon.Pun;
using UnityEngine;

public class SpawnObject : MonoBehaviourPun
{
    [SerializeField] private Transform pos1, pos2, pos3;

    private void Start()
    {
        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) return;
        // The first pickup has a persistent scene PhotonView.
        for (int side = 0; side < 2; side++)
            for (int row = 0; row < 3; row++)
            {
                if (side == 0 && row == 0) continue;
                var point = pos3.position + new Vector3(side * 4.24f, 0, row * 1.52f);
                point.y = 1.14f;
                PhotonNetwork.Instantiate("Pistol", point, Quaternion.identity);
            }
    }
}
