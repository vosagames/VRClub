#if UNITY_STANDALONE || UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

// Local scene camera only. It has no PhotonView, player slot or tracked pose driver.
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class HostFlightCamera : MonoBehaviour
{
    float yaw, pitch, speed = 3f;
    Vector3 velocity;
    bool looking, previousVisibility, rightHeld;
    CursorLockMode previousLock;

    public static void Install()
    {
        if (FindFirstObjectByType<HostFlightCamera>()) return;
        foreach (var rig in GameObject.FindGameObjectsWithTag("Controller"))
            rig.SetActive(false);

        var node = new GameObject("Host Observer") { tag = "MainCamera" };
        var cam = node.AddComponent<Camera>();
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.nearClipPlane = .035f;
        cam.farClipPlane = 500f;
        cam.fieldOfView = 70f;
        node.AddComponent<AudioListener>();
        node.AddComponent<HostFlightCamera>().Home();
    }

    void Home()
    {
        velocity = Vector3.zero;
        speed = 3f;
        yaw = 0;
        pitch = 24;
        transform.SetPositionAndRotation(new Vector3(0, 2.65f, -3.45f), Quaternion.Euler(pitch, yaw, 0));
    }

    void Release()
    {
        if (!looking) return;
        looking = false;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
    }

    void OnDisable() { Release(); velocity = Vector3.zero; }
    void OnApplicationFocus(bool focused) { if (!focused) { Release(); velocity = Vector3.zero; } }

    void Update()
    {
        if (!Application.isFocused) return;
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        if (keys != null && keys.homeKey.isPressed) { Home(); return; }
        bool right = mouse != null && mouse.rightButton.isPressed;
        bool startLook = right && !rightHeld;
        rightHeld = right;
        if (!right || (keys != null && keys.escapeKey.isPressed))
            Release();
        else if (startLook && !looking)
        {
            previousLock = Cursor.lockState;
            previousVisibility = Cursor.visible;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            looking = true;
        }
        else if (looking)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * .12f;
            pitch = Mathf.Clamp(pitch - delta.y * .12f, -89, 89);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        if (mouse != null)
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0) speed = Mathf.Clamp(speed * (wheel > 0 ? 1.25f : .8f), .4f, 16f);
        }
        if (keys == null) { velocity = Vector3.zero; return; }
        Vector3 direction = transform.forward * (keys.wKey.ReadValue() - keys.sKey.ReadValue())
                          + transform.right * (keys.dKey.ReadValue() - keys.aKey.ReadValue())
                          + Vector3.up * (keys.eKey.ReadValue() - keys.qKey.ReadValue());
        float rate = keys.shiftKey.isPressed ? 3f : keys.ctrlKey.isPressed ? .25f : 1f;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .06f);
        velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(direction, 1) * (speed * rate), 1 - Mathf.Exp(-16 * dt));
        transform.position += velocity * dt;
    }
}
#endif
