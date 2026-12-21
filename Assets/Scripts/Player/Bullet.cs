using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(PhotonView))]
public sealed class Bullet : MonoBehaviourPun
{
    [SerializeField] int valueDamage = 20;
    const float Lifetime = 4f;
    bool spent;
    float expires;

    void Awake()
    {
        NetworkMotion.UseTransform(photonView);
        // The original half-metre sphere intersected the barrel at spawn.
        transform.localScale = Vector3.one * .06f;
    }

    void OnEnable()
    {
        VRClub.Expedition.ExpeditionAudio.Current?.Gun(transform.position);
        spent = false;
        expires = Time.time + Lifetime;
        bool simulate = photonView.IsMine;
        GetComponent<SphereCollider>().enabled = simulate;
        var body = GetComponent<Rigidbody>();
        body.isKinematic = !simulate;
        if (simulate) body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    void Update()
    {
        if (!spent && photonView.IsMine && Time.time >= expires && PhotonNetwork.InRoom)
            Despawn();
    }

    void OnCollisionEnter(Collision hit)
    {
        if (spent || !photonView.IsMine || !PhotonNetwork.InRoom) return;
        if (!VRClub.Expedition.ExpeditionDirector.Current && hit.collider.TryGetComponent<HealthPlayer>(out var target))
            target.ReportHit(photonView.ViewID);
        Despawn();
    }

    void Despawn()
    {
        spent = true;
        PhotonNetwork.Destroy(gameObject);
    }

    // Called on the victim's replica before the ordered destroy event arrives.
    internal int ConsumeDamage(Photon.Realtime.Player sender)
    {
        if (spent || sender == null || sender != photonView.Owner) return 0;
        spent = true;
        return valueDamage;
    }
}
