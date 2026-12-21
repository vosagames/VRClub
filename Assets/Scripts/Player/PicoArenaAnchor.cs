using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.XR.PXR;
using UnityEngine;

// A device-local anchor can restore a surveyed frame. No raw tracking-space
// position is reused across application launches and no map is uploaded.
internal static class PicoArenaAnchor
{
    const string Key = "VRClub.Arena.FloorAnchor.v2";
    const PxrSenseDataProviderType Provider = PxrSenseDataProviderType.SpatialAnchor;
    static ulong handle;
    static bool started, busy, unavailable;
    static int revision, saveTicket;
    static float retryAfter;

    internal static bool Saving { get; private set; }
    internal static bool HasSaved => PlayerPrefs.HasKey(Key);
    internal static bool CanRestore => !unavailable && (handle != 0 || HasSaved);
    internal static bool Stored { get; private set; }

    internal static async Task Prepare()
    {
        if (started || busy || unavailable) return;
        busy = true;
        try
        {
            var result = PXR_MixedReality.GetSenseDataProviderState(Provider, out var state);
            if (result != PxrResult.SUCCESS || state != PxrSenseDataProviderState.Running)
            {
                using var timeout = new CancellationTokenSource(15000);
                result = await PXR_MixedReality.StartSenseDataProvider(Provider, timeout.Token);
            }
            started = result == PxrResult.SUCCESS;
            unavailable = !started;
            Debug.Log("[Arena] Local anchor provider: " + result);
        }
        catch (Exception e) { unavailable = true; Debug.LogWarning("[Arena] Anchor provider: " + e.Message); }
        finally { busy = false; }
    }

    internal static async Task Query()
    {
        if (!started || busy || handle != 0 || Time.unscaledTime < retryAfter ||
            !Guid.TryParse(PlayerPrefs.GetString(Key), out var id)) return;
        int ticket = revision;
        busy = true;
        retryAfter = Time.unscaledTime + 4f;
        try
        {
            using var timeout = new CancellationTokenSource(5000);
            var q = await PXR_MixedReality.QuerySpatialAnchorAsync(new[] { id }, timeout.Token);
            if (q.result != PxrResult.SUCCESS) { Debug.LogWarning("[Arena] Query: " + q.result); return; }
            foreach (ulong h in q.anchorHandleList)
            {
                if (ticket == revision && handle == 0 &&
                    PXR_MixedReality.GetAnchorUuid(h, out var actual) == PxrResult.SUCCESS && actual == id)
                {
                    handle = h;
                    Stored = true;
                }
                else if (h != handle) PXR_MixedReality.DestroyAnchor(h);
            }
        }
        catch (Exception e) { Debug.LogWarning("[Arena] Query: " + e.Message); }
        finally { busy = false; }
    }

    internal static bool Locate(out Vector3 position, out Quaternion orientation)
    {
        position = default;
        orientation = Quaternion.identity;
        if (handle == 0 || !started || Saving) return false;
        try
        {
            var result = PXR_MixedReality.LocateAnchor(handle, out position, out orientation);
            if (result == PxrResult.SUCCESS)
                return position.sqrMagnitude < 10000 && Mathf.Abs(position.y) < 0.18f &&
                       Vector3.Dot(orientation * Vector3.up, Vector3.up) > 0.985f;
            if (result == PxrResult.ERROR_HANDLE_INVALID) handle = 0;
        }
        catch (Exception e) { handle = 0; Debug.LogWarning("[Arena] Locate: " + e.Message); }
        return false;
    }

    internal static void InvalidatePending() => ++revision;

    internal static void Forget()
    {
        ++revision;
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        Stored = false;
        ulong old = handle;
        handle = 0;
        if (old != 0) _ = Release(old);
    }

    static async Task Release(ulong old)
    {
        try
        {
            using var timeout = new CancellationTokenSource(5000);
            await PXR_MixedReality.UnPersistSpatialAnchorAsync(old, timeout.Token);
            PXR_MixedReality.DestroyAnchor(old);
        }
        catch (Exception e) { Debug.LogWarning("[Arena] Release: " + e.Message); }
    }

    internal static async Task Save(Vector3 position, Quaternion orientation)
    {
        Forget();
        int ticket = revision;
        if (unavailable) return;
        saveTicket = ticket;
        Saving = true;
        ulong created = 0;
        try
        {
            using var timeout = new CancellationTokenSource(10000);
            while (busy) await Task.Delay(100, timeout.Token);
            if (!started || ticket != revision) return;
            var a = await PXR_MixedReality.CreateSpatialAnchorAsync(position, orientation, timeout.Token);
            if (a.result != PxrResult.SUCCESS) { Debug.LogWarning("[Arena] Create: " + a.result); return; }
            created = a.anchorHandle;
            if (ticket != revision || a.uuid == Guid.Empty) return;
            var result = await PXR_MixedReality.PersistSpatialAnchorAsync(created, timeout.Token);
            if (ticket != revision) return;
            if (result != PxrResult.SUCCESS) { Debug.LogWarning("[Arena] Persist: " + result); return; }
            handle = created;
            created = 0;
            PlayerPrefs.SetString(Key, a.uuid.ToString("D"));
            PlayerPrefs.Save();
            Stored = true;
            Debug.Log("[Arena] Local anchor saved.");
        }
        catch (Exception e) { Debug.LogWarning("[Arena] Save: " + e.Message); }
        finally
        {
            if (created != 0) _ = Release(created);
            if (ticket == saveTicket) Saving = false;
        }
    }
}
