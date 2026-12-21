using Photon.Pun;
using UnityEngine;

public sealed class GunPistol : GrabObject
{
    [SerializeField] Transform firePosition;

    VRClub.Expedition.Sidearm skin;
    float triggerUntil = -1f;
    protected override bool HoverOnSpawn => true;

    protected override void Awake()
    {
        base.Awake();
        skin = new VRClub.Expedition.Sidearm(transform);
    }

    void LateUpdate()
    {
        var game=VRClub.Expedition.ExpeditionDirector.Current;
        // Expedition stages exclusively use personal equipment.
        if (game) { gameObject.SetActive(false); return; }
        skin.Draw(ShowHalo,(float)(PhotonNetwork.Time%120));
        if (!LocalGrip) return;
        if (!CanUse || triggerUntil < Time.unscaledTime) return;
        triggerUntil = -1f;
        Shoot();
    }
    void OnDestroy() => skin?.Dispose();

    public override void OnDrop()
    {
        triggerUntil = -1f;
        base.OnDrop();
    }

    // XRI may activate before SetHeld returns from AllViaServer. Keep a single
    // short-lived press, never a shot after losing or releasing the grip.
    public void OnFire()
    {
        if (LocalGrip) triggerUntil = Time.unscaledTime + .35f;
    }

    void Shoot()
    {
        var game = VRClub.Expedition.ExpeditionDirector.Current;
        if (!CanUse || !firePosition || game) return;
        var shot = PhotonNetwork.Instantiate("Bullet", firePosition.position, firePosition.rotation);
        if (!shot) return;
        var projectile = shot.GetComponent<Collider>();
        foreach (var part in Grab.colliders)
            if (part) Physics.IgnoreCollision(projectile, part);
        shot.GetComponent<Rigidbody>().AddForce(firePosition.forward * 30f, ForceMode.Impulse);
    }
}
