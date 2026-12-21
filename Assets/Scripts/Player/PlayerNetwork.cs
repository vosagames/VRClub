using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public class PlayerNetwork : MonoBehaviourPun, IPunObservable
{
    [SerializeField] private Transform head;
    [SerializeField] private MeshRenderer headVisual;
    [SerializeField] private SkinnedMeshRenderer leftGlove;
    [SerializeField] private SkinnedMeshRenderer rightGlove;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform leftHand;
    [SerializeField] private Transform headNetwork;
    [SerializeField] private Transform rightHandNetwork;
    [SerializeField] private Transform leftHandNetwork;

    [SerializeField] private Mesh bodyMesh;
    TrackedBody body;
    VRClub.Expedition.PersonalWeapons weapons;
    ArenaAvatar avatar;
    int remotePose;
    static readonly HashSet<PlayerNetwork> peers = new();

    Transform pendingBadge;
    Camera viewer;
    readonly AvatarPresence presence = new();
    int missingHands;
    bool local;
    bool remoteReady => presence.Confirmed;
    bool hasRecentPose => presence.Visible(Time.unscaledTime);

    // Both the administrator button and the PUN close callback use this property.
    // Calibration is status information only, including after IsOpen becomes false.
    public static bool AllEntrantsReady => PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient;

    public static bool AtEntry(int actor, int slot)
    {
        foreach (var peer in peers)
            if (peer && peer.photonView.OwnerActorNr == actor && peer.visible && peer.remoteReady &&
                peer.hasRecentPose && peer.alignment &&
                peer.alignment.AtStartPoint(peer.headNetwork.position, slot))
                return true;
        return false;
    }

    public static bool TryTrackedEye(int actor, out Vector3 eye)
    {
        foreach (var peer in peers)
            if (peer && peer.visible && peer.hasRecentPose && peer.remoteReady &&
                peer.photonView.OwnerActorNr == actor)
            {
                eye = peer.headNetwork.position;
                return true;
            }
        eye = default;
        return false;
    }

    public static bool Nearby(Vector3 eye)
    {
        foreach (var peer in peers)
        {
            if (!peer || !peer.visible || !peer.hasRecentPose || !peer.remoteReady) continue;
            var delta = peer.headNetwork.position - eye;
            delta.y = 0;
            if (delta.sqrMagnitude < 1.2f * 1.2f) return true;
        }
        return false;
    }
    PicoArenaAlignment alignment;
    Renderer[] visuals;
    SphereCollider hitbox;
    bool initialHitbox, sentPose, visible;

    public bool HasTrackingReferences => head && leftHand && rightHand;
    public static bool WaitingForPeer
    {
        get
        {
            var room = PhotonNetwork.CurrentRoom;
            if (room == null) return true;
            foreach (var actor in room.Players.Values)
            {
                // In VRClub the room master is the PC administrator.
                if (actor.IsLocal || actor.IsMasterClient) continue;
                bool ready = false;
                foreach (var peer in peers)
                    if (peer && peer.photonView.OwnerActorNr == actor.ActorNumber && peer.visible && peer.hasRecentPose && peer.remoteReady)
                    { ready = true; break; }
                if (!ready) return true;
            }
            return false;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearPeers() => peers.Clear();

    private void Start()
    {
        alignment = GetComponent<PicoArenaAlignment>();
        hitbox = headNetwork.GetComponent<SphereCollider>();
        PhotonNetwork.SendRate = Mathf.Max(30, PhotonNetwork.SendRate);
        PhotonNetwork.SerializationRate = Mathf.Max(25, PhotonNetwork.SerializationRate);
        avatar = new ArenaAvatar(headVisual, leftGlove, rightGlove, photonView.ViewID);
        if (bodyMesh && headVisual) body = new TrackedBody(transform, bodyMesh, headVisual);
        local = photonView.AmOwner;
        if (!local)
        {
            visuals = GetComponentsInChildren<Renderer>(true);
            initialHitbox = hitbox && hitbox.enabled;
            CreateBadge();
            SetVisible(false);
            peers.Add(this);
            return;
        }
        if (headVisual) headVisual.enabled = false;
        if (hitbox) hitbox.enabled = false;
        var rig = GameObject.FindGameObjectWithTag("Controller");
        if (!rig) { Debug.LogError("[Arena] Missing active Controller rig.", this); return; }
        var camera = rig.GetComponentInChildren<Camera>(true);
        if (!camera) { Debug.LogError("[Arena] Missing XR camera.", this); return; }
        head = camera.transform;
        var offset = head.parent;
        // The Server rig uses the Starter Assets names without the MainRoom tag overrides.
        leftHand = offset.Find("Left Controller");
        rightHand = offset.Find("Right Controller");
        foreach (Transform child in offset)
        {
            if (child.CompareTag("LeftHand")) leftHand = child;
            if (child.CompareTag("RightHand")) rightHand = child;
        }
        ArenaAvatar.HideControllerModels(leftHand, rightHand);
        Application.onBeforeRender += FollowRig;
        if (!HasTrackingReferences) Debug.LogWarning("[Arena] Missing controller. Head tracking remains active.", this);
    }

    void CreateBadge()
    {
        var badge = new GameObject("Unconfirmed position", typeof(RectTransform), typeof(Canvas));
        badge.transform.SetParent(headNetwork, false);
        badge.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        badge.transform.localScale = Vector3.one * .001f;
        var pendingLabel = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        pendingLabel.transform.SetParent(badge.transform, false);
        pendingLabel.rectTransform.sizeDelta = new Vector2(640, 90);
        pendingLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        pendingLabel.fontSize = 42;
        pendingLabel.alignment = TextAnchor.MiddleCenter;
        pendingLabel.text = "Позиция не подтверждена";
        pendingLabel.raycastTarget = false;
        pendingLabel.gameObject.AddComponent<Outline>();
        pendingBadge = badge.transform;
        viewer = Camera.main;
        if (!viewer) viewer = FindFirstObjectByType<Camera>();
    }

    void OnDestroy()
    {
        weapons?.Dispose();
        body?.Dispose();
        peers.Remove(this);
        Application.onBeforeRender -= FollowRig;
    }

    void SetVisible(bool state)
    {
        if (!state) { body?.Reset(); weapons?.Hide(); }
        visible = state;
        foreach (var renderer in visuals) renderer.forceRenderingOff = !state;
        pendingBadge.gameObject.SetActive(state && !remoteReady);
        if (hitbox) hitbox.enabled = state && remoteReady && initialHitbox;
    }

    static bool HandTracked(Transform source, XRNode node)
    {
        if (!source || !source.gameObject.activeInHierarchy) return false;
        var device = InputDevices.GetDeviceAtXRNode(node);
        return device.isValid && (!device.TryGetFeatureValue(CommonUsages.isTracked, out bool ok) || ok);
    }

    void ShowHands(int hidden)
    {
        if (leftGlove) leftGlove.forceRenderingOff = (hidden & AvatarPresence.LeftMissing) != 0;
        if (rightGlove) rightGlove.forceRenderingOff = (hidden & AvatarPresence.RightMissing) != 0;
    }

    void SolveBody(int hidden, float dt)
    {
        body?.Solve(headNetwork, leftHandNetwork, rightHandNetwork,
            (hidden & AvatarPresence.LeftMissing) == 0,
            (hidden & AvatarPresence.RightMissing) == 0, dt);
    }

    void DrawWeapons(int hidden)
    {
        var game=VRClub.Expedition.ExpeditionDirector.Current;
        if(!game){weapons?.Hide();return;}
        weapons??=new VRClub.Expedition.PersonalWeapons(rightHandNetwork,leftHandNetwork,local);
        weapons.Draw(game,photonView.OwnerActorNr,headNetwork,
            (hidden & AvatarPresence.RightMissing)==0,(hidden & AvatarPresence.LeftMissing)==0);
    }

    void LateUpdate()
    {
        if (local)
        {
            sentPose = head && alignment && alignment.HasPose;
            missingHands = (HandTracked(leftHand, XRNode.LeftHand) ? 0 : AvatarPresence.LeftMissing) |
                           (HandTracked(rightHand, XRNode.RightHand) ? 0 : AvatarPresence.RightMissing);
            ShowHands(missingHands);
            avatar?.Animate(true, 0);
            CopyTracking();
            if (sentPose)
            {
                SolveBody(missingHands, Time.unscaledDeltaTime);
                DrawWeapons(missingHands);
            }
            else { body?.Reset(); weapons?.Hide(); }
            return;
        }

        bool valid = hasRecentPose;
        if (visible != valid || pendingBadge.gameObject.activeSelf != (valid && !remoteReady))
            SetVisible(valid);
        if (!valid) return;
        ShowHands(presence.MissingHands);
        avatar?.Animate(false, remotePose);
        SolveBody(presence.MissingHands, Time.unscaledDeltaTime);
        DrawWeapons(presence.MissingHands);
        if (!remoteReady && (!viewer || !viewer.isActiveAndEnabled))
            viewer = Camera.main ? Camera.main : FindFirstObjectByType<Camera>();
        if (!remoteReady && viewer)
        {
            pendingBadge.position = headNetwork.position + Vector3.up * .32f;
            pendingBadge.rotation = viewer.transform.rotation;
        }
    }

    // Refresh local hand visuals after XR late pose updates. PUN still sends the
    // three world-space transforms and the packed finger state from LateUpdate.
    [BeforeRenderOrder(200)]
    void FollowRig()
    {
        if (!isActiveAndEnabled || !head || !local) return;
        CopyTracking();
        // Keep the wrists attached after late XR samples without advancing the gait twice.
        if (sentPose) SolveBody(missingHands, 0);
    }

    void CopyTracking()
    {
        if (!head) return;
        headNetwork.SetPositionAndRotation(head.position, head.rotation);
        if (rightHand) rightHandNetwork.SetPositionAndRotation(rightHand.position, rightHand.rotation);
        if (leftHand) leftHandNetwork.SetPositionAndRotation(leftHand.position, leftHand.rotation);
    }

    // Existing PhotonTransformViews still own the head and hands. Add a validity
    // heartbeat so a stationary avatar is distinguishable from a disconnected one.
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            bool valid = local && sentPose && alignment && alignment.HasPose;
            stream.SendNext(valid ? AvatarPresence.Encode(PhotonNetwork.ServerTimestamp,
                alignment.IsAligned, missingHands) : 0);
            stream.SendNext(avatar?.Pose ?? 0);
        }
        else
        {
            int heartbeat = 0, pose = 0;
            stream.Serialize(ref heartbeat);
            stream.Serialize(ref pose);
            if (presence.Receive(heartbeat, info.SentServerTimestamp, PhotonNetwork.ServerTimestamp, Time.unscaledTime))
                remotePose = pose;
        }
    }
}
