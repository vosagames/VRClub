using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Both the pistol and the props use the same XR events and the same PUN lock.
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody), typeof(PhotonView))]
public class GrabObject : MonoBehaviourPunCallbacks, IGrable, IOnPhotonViewControllerChange
{
    protected XRGrabInteractable Grab { get; private set; }
    Rigidbody body;
    PhotonTransformView motion;
    int holder;
    bool localGrip, allowThrow, taken, suspended;

    // Leave PhotonView registered even when this stage has no pickups.
    protected void SuspendPickup(bool hide,Vector3 origin,Quaternion rotation)
    {
        bool returning=suspended && !hide;
        suspended=hide;
        if(hide)
        {
            Grab.enabled=false;
            OnDrop();
            holder=0;
            taken=false;
            motion.enabled=false;
            body.isKinematic=true;
            body.detectCollisions=false;
            transform.SetPositionAndRotation(origin,rotation);
        }
        else
        {
            // XR can finish its detach at end of frame, after the initial hide.
            if(returning)
            {
                body.position=origin;
                body.rotation=rotation;
                transform.SetPositionAndRotation(origin,rotation);
            }
            body.detectCollisions=true;
            motion.enabled=!localGrip;
            Grab.enabled=holder==0 || localGrip;
            RefreshPhysics();
        }
    }
    protected virtual bool HoverOnSpawn => false;
    protected bool Hovering => HoverOnSpawn && !taken;
    protected bool ShowHalo => Hovering && !localGrip;

    protected bool LocalGrip => localGrip;
    protected bool CanUse => localGrip && PhotonNetwork.InRoom &&
        holder == PhotonNetwork.LocalPlayer.ActorNumber;

    protected virtual void Awake()
    {
        Grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        allowThrow = Grab.throwOnDetach;
        motion = NetworkMotion.UseTransform(photonView);
    }

    public override void OnEnable()
    {
        base.OnEnable();
        photonView.AddCallbackTarget(this);
    }

    public override void OnDisable()
    {
        photonView.RemoveCallbackTarget(this);
        base.OnDisable();
    }

    protected virtual void Start() => RefreshPhysics();

    internal void ReleaseTestGrip()
    {
        if (!localGrip) return;
        // Let XR finish its detach before another participant selects this pickup.
        Grab.enabled = false;
        OnDrop();
        Grab.enabled = true;
    }

    public void OnGrab()
    {
        if (suspended || !PhotonNetwork.InRoom || localGrip) return;
        localGrip = true;
        motion.enabled = false; // XR drives the selected pose until release.
        photonView.RPC(nameof(SetHeld), RpcTarget.AllViaServer, true);
    }

    // Existing Sphere.prefab uses this serialized event name.
    public void OnGrabObject() => OnGrab();

    public virtual void OnDrop()
    {
        if (!localGrip) return;
        localGrip = false;
        motion.enabled = true;
        RefreshPhysics();
        if (PhotonNetwork.InRoom)
            photonView.RPC(nameof(SetHeld), RpcTarget.AllViaServer, false);
    }

    // Photon orders competing requests identically on all instances. Only the
    // first grab can transfer ownership, and a losing drop cannot unlock it.
    [PunRPC]
    public void SetHeld(bool held, PhotonMessageInfo info)
    {
        if (suspended || info.Sender == null) return;
        int actor = info.Sender.ActorNumber;
        if (held)
        {
            if (holder != 0) return;
            taken = true;
            holder = actor;
            if (info.Sender.IsLocal)
            {
                if (!photonView.IsMine) photonView.TransferOwnership(info.Sender);
            }
            else OnDeactive();
        }
        else if (holder == actor)
        {
            holder = 0;
            OnActive();
        }
        RefreshPhysics();
    }

    // A newly loaded headset has not seen earlier non-buffered grab events.
    internal void SyncHolder(Player newcomer)
    {
        if (PhotonNetwork.IsMasterClient && taken && holder!=newcomer.ActorNumber)
            photonView.RPC(nameof(ReceiveHolder),newcomer,holder);
    }

    [PunRPC]
    public void ReceiveHolder(int actor,PhotonMessageInfo info)
    {
        if (suspended || info.Sender==null || !info.Sender.IsMasterClient ||
            !PhotonNetwork.InRoom || (actor!=0 && !PhotonNetwork.CurrentRoom.Players.ContainsKey(actor))) return;
        taken=true;
        if(actor==0){ RefreshPhysics(); return; }
        if (holder!=0 || localGrip) return;
        holder=actor;
        OnDeactive();
        RefreshPhysics();
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (holder != otherPlayer.ActorNumber) return;
        holder = 0;
        OnActive();
        RefreshPhysics();
    }

    public void OnControllerChange(Player current, Player previous) => RefreshPhysics();
    public void OnDeactive() => Grab.enabled = false;
    public void OnActive() => Grab.enabled = !suspended;

    void RefreshPhysics()
    {
        Grab.throwOnDetach = allowThrow && photonView.IsMine;
        if (localGrip) return;
        // The XR release callback runs after XR restores its original kinematic state.
        body.isKinematic = suspended || Hovering || !photonView.IsMine;
    }
}

internal static class NetworkMotion
{
    // These prefabs contain two pose writers. Keep the same single observed
    // component on every peer, including the scene pistol and pooled instances.
    internal static PhotonTransformView UseTransform(PhotonView view)
    {
        var motion = view.GetComponent<PhotonTransformView>();
        motion.m_UseLocal = false;
        if (view.TryGetComponent<PhotonRigidbodyView>(out var redundant))
        {
            redundant.enabled = false;
            view.observableSearch = PhotonView.ObservableSearch.Manual;
            view.ObservedComponents.Remove(redundant);
        }
        return motion;
    }
}
