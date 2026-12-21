using Photon.Pun;
using UnityEngine;

public sealed class HealthPlayer : MonoBehaviourPun
{
    [SerializeField] int health = 100;

    internal void ReportHit(int bulletViewId)
    {
        if (photonView.Owner != null && !photonView.IsMine)
            photonView.RPC(nameof(ApplyBulletHit), photonView.Owner, bulletViewId);
    }

    [PunRPC]
    void ApplyBulletHit(int bulletViewId, PhotonMessageInfo info)
    {
        if (!photonView.IsMine || health <= 0 || !PhotonNetwork.InRoom) return;
        var shot = PhotonView.Find(bulletViewId);
        if (!shot || !shot.TryGetComponent<Bullet>(out var bullet)) return;
        int damage = bullet.ConsumeDamage(info.Sender);
        if (damage <= 0) return;
        health -= damage;
        if (health > 0) return;

        var ghost = PhotonNetwork.Instantiate("GhostNetwork", transform.position, transform.rotation);
        if (ghost) PhotonNetwork.Destroy(gameObject);
        else health = 1; // Preserve the tracked avatar if the ghost could not be created.
    }
}
