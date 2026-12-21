using Photon.Realtime;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.XR;

[DisallowMultipleComponent, DefaultExecutionOrder(-100)]
public sealed class PicoArenaAlignment : MonoBehaviourPun
{
    [SerializeField] Vector2 arenaCenterXZ = Vector2.zero;
    [SerializeField] float arenaYaw = 0f;
    public bool IsAligned { get; private set; }

    // Only carry an uninterrupted tracking session across a short scene/respawn gap.
    static XRInputSubsystem sessionInput;
    static Vector3 sessionTranslation;
    static Room sessionRoom;
    static int sessionSlot, sessionActor;
    static float sessionYaw, sessionUntil;
    static int originVersion;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession()
    {
        if (sessionInput != null) sessionInput.trackingOriginUpdated -= OriginChanged;
        sessionInput = null;
        sessionRoom = null;
        sessionUntil = 0;
        originVersion = 0;
    }

    static void OriginChanged(XRInputSubsystem _)
    {
        sessionUntil = 0;
        ++originVersion;
    }

    readonly List<XRInputSubsystem> inputs = new();
    Transform rig;
    ArenaEntryGuide guide;
    PlayerNetwork player;
    XRInputSubsystem input;
    Vector3 startPoint, sum;
    float startYaw, sumYaw, sampleStart, resetHeld, nextHint, nextProvider, noticeUntil;
    int sampleCount, version, candidate = -1, slot = -1;
    bool local, paused, resetting, hadTracking, waitRelease, inLobby;
    Transform eye;
    int preview = -1;
    int assignedSlot = -1;
    public bool HasPose => isActiveAndEnabled && !paused && Application.isFocused &&
        hadTracking && version == originVersion && (IsAligned || preview >= 0);
    public int Slot => IsAligned ? slot : -1;

    void Start()
    {
        if (!photonView.AmOwner) { enabled = false; return; }

        local = true;
        inLobby = gameObject.scene.name == "Server";
        player = GetComponent<PlayerNetwork>();
        rig = GameObject.FindWithTag("Controller")?.transform;
        var cam = rig ? rig.GetComponentInChildren<Camera>() : null;
        if (!cam || !player || (rig.lossyScale - Vector3.one).sqrMagnitude > 0.000001f)
        {
            Debug.LogError("[Arena] Missing XR camera/player or non-unit XR scale.", this);
            enabled = false;
            return;
        }
        ArenaSession.DisableLocomotion(rig);
        eye = cam.transform;
        guide = new ArenaEntryGuide(eye, inLobby);
        Show("Ожидание позиционного трекинга PICO…");
    }

    void Show(string value) => guide?.Show(value);
    void OnDestroy() => guide?.Dispose();

    void OnApplicationPause(bool value)
    {
        paused = value;
        if (value && local) LoseTracking();
    }

    void OnApplicationFocus(bool value)
    {
        if (!value && local) LoseTracking();
    }

    void LoseTracking()
    {
        if (hadTracking || IsAligned || sessionUntil > 0) OriginChanged(input);
        preview = -1;
        waitRelease = true;
        resetting = false;
        hadTracking = IsAligned = false;
        sampleCount = 0;
        candidate = -1;
        resetHeld = noticeUntil = 0;
        Show("Остановитесь. Восстанавливаем трекинг PICO…");
    }

    // The camera uses the XRI centre-eye actions. Take position and orientation
    // from the same space and reject incomplete or non-finite poses.
    static bool ReadHead(out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = default;
        var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
        if (!device.isValid ||
            !device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked ||
            (device.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state) &&
             (state & required) != required)) return false;

        bool centre = device.TryGetFeatureValue(CommonUsages.centerEyePosition, out position) &&
                      device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rotation);
        if (!centre && (!device.TryGetFeatureValue(CommonUsages.devicePosition, out position) ||
                        !device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation))) return false;
        float length = Quaternion.Dot(rotation, rotation);
        if (!(position.sqrMagnitude < 10000f && length > .9f && length < 1.1f)) return false;
        rotation = rotation.normalized;
        return true;
    }

    static bool Key(XRNode node, bool top) =>
        InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(top ? CommonUsages.secondaryButton : CommonUsages.primaryButton, out bool key) && key;

    bool CheckTracking(out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = default;
        if (input == null || !input.running)
        {
            if (hadTracking || (input != null && sessionUntil > 0)) LoseTracking();
            if (Time.unscaledTime < nextProvider) return false;
            nextProvider = Time.unscaledTime + 0.5f;
            SubsystemManager.GetSubsystems(inputs);
            input = inputs.Find(x => x.running);
            if (input == null) { LoseTracking(); return false; }
            if (sessionInput != input)
            {
                if (sessionInput != null) sessionInput.trackingOriginUpdated -= OriginChanged;
                sessionInput = input;
                sessionInput.trackingOriginUpdated += OriginChanged;
                OriginChanged(input);
            }
            version = originVersion;
        }
        if (version != originVersion)
        {
            version = originVersion;
            waitRelease = true;
            resetting = false;
            resetHeld = 0;
            noticeUntil = 0;
            preview = -1;
            IsAligned = hadTracking = false;
            sampleCount = 0;
            candidate = -1;
        }
        if ((input.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor) == 0)
        {
            if (hadTracking || sessionUntil > 0) LoseTracking();
            if (Time.unscaledTime >= nextProvider)
            {
                nextProvider = Time.unscaledTime + 2;
                input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }
            Show("Остановитесь. Проверьте уровень пола в настройках PICO.");
            return false;
        }
        // Floor tracking already includes the user's full eye height.
        if (eye.parent && eye.parent.parent == rig && Mathf.Abs(eye.parent.localPosition.y) > .0001f)
        {
            Vector3 offset = eye.parent.localPosition;
            offset.y = 0;
            eye.parent.localPosition = offset;
        }
        if (!ReadHead(out position, out rotation))
        {
            LoseTracking();
            return false;
        }
        hadTracking = true;
        return true;
    }

    static int Button(out bool reset, out bool any)
    {
        bool x = Key(XRNode.LeftHand, false), y = Key(XRNode.LeftHand, true);
        bool a = Key(XRNode.RightHand, false), b = Key(XRNode.RightHand, true);
        reset = y && b;
        any = x || y || a || b;
        if ((x ? 1 : 0) + (y ? 1 : 0) + (a ? 1 : 0) + (b ? 1 : 0) != 1) return -1;
        return x ? 0 : a ? 1 : b ? 2 : 3;
    }

    Vector3 Target(int index) => new Vector3(arenaCenterXZ.x, 0, arenaCenterXZ.y) +
        Quaternion.Euler(0, arenaYaw, 0) * ArenaEntries.Position(index);

    public bool AtStartPoint(Vector3 position, int index)
    {
        Vector3 delta = position - Target(index);
        delta.y = 0;
        return delta.sqrMagnitude <= 0.4f * 0.4f;
    }

    bool NearEdge(Vector3 eyePosition)
    {
        var relative = eyePosition - new Vector3(arenaCenterXZ.x, 0, arenaCenterXZ.y);
        var localEye = Quaternion.Euler(0, -arenaYaw, 0) * relative;
        return Mathf.Max(Mathf.Abs(localEye.x), Mathf.Abs(localEye.z)) > 2.15f;
    }

    void Update()
    {
        if (!local || !rig || !eye || guide == null || paused || !Application.isFocused) return;
        var room = PhotonNetwork.CurrentRoom;
        if (room == null) { LoseTracking(); Show("СТОП    •    Нет соединения с комнатой"); return; }
        int actor = PhotonNetwork.LocalPlayer.ActorNumber;
        int assigned = ArenaEntries.Find(room, actor);
        if (assignedSlot != assigned)
        {
            if (assignedSlot >= 0) LoseTracking();
            assignedSlot = assigned;
            waitRelease = true;
        }
        if (assigned < 0)
        {
            if (HasPose || sampleCount != 0) LoseTracking();
            waitRelease = true;
            Show(ArenaEntries.Owner(room, 0) < 0 ? "Обновите сервер и шлемы до одной версии."
                : "Назначаем свободную точку. Оставайтесь на месте.");
            return;
        }
        if (!CheckTracking(out Vector3 p, out Quaternion orientation)) return;
        p.y = 0;
        Vector3 forward = orientation * Vector3.forward;
        float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        int held = Button(out bool reset, out bool any);
        if (reset)
        {
            sampleCount = 0;
            resetHeld += Mathf.Min(0.1f, Time.unscaledDeltaTime);
            if (!resetting && resetHeld >= 2)
            {
                resetting = true;
                preview = -1;
                IsAligned = false;
                sessionUntil = 0;
                Show("Повторная привязка. Точка " + ArenaEntries.Labels[assigned] + " сохранена. Отпустите Y и B.");
            }
            if (resetting) return;
        }
        else
        {
            resetHeld = 0;
            if (resetting)
            {
                resetting = false;
                waitRelease = true;
                noticeUntil = 0;
            }
        }

        if (!IsAligned && ReferenceEquals(sessionRoom, room) && sessionActor == actor &&
            Time.realtimeSinceStartup < sessionUntil && assigned == sessionSlot)
            Apply(sessionSlot, sessionTranslation, sessionYaw);

        // Place each headset in its own preview corner. This is not a shared
        // physical reference until the player confirms the real floor marker.
        if (!IsAligned && preview != assigned && Mathf.Abs(forward.y) < .95f)
        {
            PlaceRig(assigned, p, heading);
            preview = assigned;
        }

        if (IsAligned)
        {
            sessionUntil = Time.realtimeSinceStartup + 30;
            if (Time.unscaledTime >= nextHint)
            {
                nextHint = Time.unscaledTime + 0.1f;
                if (PlayerNetwork.Nearby(eye.position)) Show("<b>СТОП</b>    •    Игрок рядом");
                else if (NearEdge(eye.position))
                    Show("<b>СТОП</b>    •    Край площадки");
                else if (!player.HasTrackingReferences) Show("Проверь подключение контроллеров.");
                else if (inLobby && !AtStartPoint(eye.position, slot))
                    Show("Вернитесь на свою метку " + ArenaEntries.Labels[slot] + " и дождитесь старта.");
                else if (PlayerNetwork.WaitingForPeer) Show("Стой на месте. Не все позиции игроков подтверждены.");
                else if (inLobby) Show("Точка " + ArenaEntries.Labels[slot] + "    •    Готово. Оставайтесь на месте до старта.");
                else if (Time.unscaledTime < noticeUntil) Show("Точка " + ArenaEntries.Labels[slot] + "    •    Привязка готова");
                else Show("");
            }
            return;
        }

        // Only the assigned button confirms calibration. No headset writes ownership.
        if (held != assigned || waitRelease || reset)
        {
            if (!any) waitRelease = false;
            candidate = -1;
            sampleCount = 0;
            guide.Draw(assigned, 0, any);
            return;
        }
        if (Mathf.Abs(forward.y) > 0.70f)
        {
            sampleCount = 0;
            Show("Смотри прямо по стрелке на метке.");
            return;
        }
        if (candidate != held || sampleCount == 0 || Time.unscaledDeltaTime > .2f || (startPoint - p).sqrMagnitude > 0.0036f ||
            Mathf.Abs(Mathf.DeltaAngle(startYaw, heading)) > 4f)
        {
            candidate = held;
            sampleStart = Time.unscaledTime;
            startPoint = p;
            startYaw = heading;
            sum = Vector3.zero;
            sumYaw = 0;
            sampleCount = 0;
        }
        sum += p;
        sumYaw += Mathf.DeltaAngle(startYaw, heading);
        ++sampleCount;
        guide.Draw(assigned, Mathf.Clamp01(Time.unscaledTime - sampleStart), false);
        if (Time.unscaledTime - sampleStart < 1f || sampleCount < 20) return;

        float measuredYaw = startYaw + sumYaw / sampleCount;
        PlaceRig(assigned, sum / sampleCount, measuredYaw, true);
    }

    void PlaceRig(int index, Vector3 position, float heading, bool confirmed = false)
    {
        float yaw = arenaYaw + ArenaEntries.Facing(index) - heading;
        var rotation = Quaternion.Euler(0, yaw, 0);
        Vector3 translation = Target(index) - rotation * position;
        if (confirmed) Apply(index, translation, yaw);
        else rig.SetPositionAndRotation(translation, rotation);
    }

    void Apply(int index, Vector3 translation, float angle)
    {
        rig.SetPositionAndRotation(translation, Quaternion.Euler(0, angle, 0));
        sessionRoom = PhotonNetwork.CurrentRoom;
        sessionActor = PhotonNetwork.LocalPlayer.ActorNumber;
        slot = sessionSlot = index;
        sessionTranslation = translation;
        sessionYaw = angle;
        sessionUntil = Time.realtimeSinceStartup + 30;
        sampleCount = 0;
        IsAligned = true;
        Show("");
        noticeUntil = Time.unscaledTime + 3;
        nextHint = 0;
        Debug.Log($"[Arena] Actor {sessionActor}, entry {index+1}, origin {translation:F3}, yaw {angle:F2}");
    }
}
