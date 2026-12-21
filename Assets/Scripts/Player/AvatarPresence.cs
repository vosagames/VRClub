// The existing PUN stream contains two ints. Keep the 30 finger bits unchanged.
// A negative heartbeat means the avatar is visible but has no confirmed floor pose.
internal sealed class AvatarPresence
{
    internal const int LeftMissing = 1 << 16;
    internal const int RightMissing = 1 << 17;
    const int TimeoutMs = 800;
    const float Timeout = TimeoutMs / 1000f;
    const float Settle = .2f;

    bool received, tracked;
    int lastStamp;
    float lastPacket, readySince;

    internal int MissingHands { get; private set; }
    internal bool Confirmed { get; private set; }

    internal static int Encode(int time, bool aligned, int missingHands)
    {
        int tick = (1 + ((time >> 8) & 0x7fff)) | missingHands;
        return aligned ? tick : -tick;
    }

    internal bool Receive(int heartbeat, int sent, int serverNow, float now)
    {
        // Signed modular subtraction handles Photon server timestamp rollover.
        int age = unchecked(serverNow - sent);
        if (age >= TimeoutMs || age < -TimeoutMs ||
            (received && unchecked(sent - lastStamp) < 0 && now - lastPacket < Timeout)) return false;

        if (!tracked || now - lastPacket >= Timeout) readySince = now;
        lastPacket = now;
        lastStamp = sent;
        received = true;
        tracked = heartbeat != 0;
        Confirmed = heartbeat > 0;
        int flags = heartbeat < 0 ? unchecked(-heartbeat) : heartbeat;
        MissingHands = flags & (LeftMissing | RightMissing);
        return true;
    }

    internal bool Visible(float now) =>
        tracked && now - lastPacket < Timeout && now - readySince >= Settle;
}
