using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Table = ExitGames.Client.Photon.Hashtable;

public static class ArenaEntries
{
    public const float Offset = 1.25f;
    public const int Count = 4;
    public static readonly string[] Labels = { "01   X", "02   A", "03   B", "04   Y" };
    // Separate keys keep older clients with manual seat selection from taking an assigned spot.
    static readonly string[] Keys = { "pad01", "pad02", "pad03", "pad04" };
    public static readonly string[] Buttons = { "X", "A", "B", "Y" };
    static readonly System.Random random = new();

    public static Vector3 Position(int slot) => new Vector3(
        slot == 0 || slot == 3 ? -Offset : Offset, 0, slot < 2 ? -Offset : Offset);

    public static float Facing(int slot) => slot switch
    {
        0 => 45f, 1 => -45f, 2 => -135f, 3 => 135f,
        _ => throw new System.ArgumentOutOfRangeException(nameof(slot))
    };

    public static Table EmptySlots()
    {
        var t = new Table();
        foreach (var key in Keys) t[key] = 0;
        return t;
    }

    public static int Owner(Room room, int slot) =>
        room != null && slot >= 0 && slot < Count && room.CustomProperties[Keys[slot]] is int id ? id : -1;

    public static int Find(Room room, int actor)
    {
        if (actor <= 0) return -1;
        for (int i = 0; i < Count; ++i)
            if (Owner(room, i) == actor) return i;
        return -1;
    }

    // Called only by the PC host. Keep every live reservation, even while a
    // headset is uncalibrated. A claim becomes visible only after the PUN echo.
    public static bool AssignFreeSlots(Room room)
    {
        int[] next = new int[Count];
        int[] free = new int[Count];
        int available = 0;
        var expected = new Table();
        for (int i = 0; i < Count; ++i)
        {
            int owner = Owner(room, i);
            if (owner < 0) return false;
            expected[Keys[i]] = owner;
            if (owner > 0 && owner != room.MasterClientId && room.Players.ContainsKey(owner)
                && System.Array.IndexOf(next, owner) < 0)
                next[i] = owner;
            else
                free[available++] = i;
        }

        foreach (int actor in room.Players.Keys)
        {
            if (available == 0) break;
            if (actor == room.MasterClientId || System.Array.IndexOf(next, actor) >= 0) continue;
            int pick = random.Next(available);
            next[free[pick]] = actor;
            free[pick] = free[--available];
        }

        var changes = new Table();
        for (int i = 0; i < Count; ++i)
            if (next[i] != Owner(room, i)) changes[Keys[i]] = next[i];
        if (changes.Count == 0) return false;

        // Compare ALL four owners together. A delayed or concurrent write can
        // neither evict a new owner nor allocate a second spot to the same actor.
        room.SetCustomProperties(changes, expected);
        return true; // Recheck the confirmed snapshot, including after a CAS conflict.
    }

    public static void Release(Room room, int actor)
    {
        if (room == null || room.Players.ContainsKey(actor)) return;
        int slot = Find(room, actor);
        if (slot < 0) return;
        room.SetCustomProperties(new Table { [Keys[slot]] = 0 }, new Table { [Keys[slot]] = actor });
    }
}
