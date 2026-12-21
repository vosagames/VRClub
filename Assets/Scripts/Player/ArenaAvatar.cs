using Photon.Pun;
using UnityEngine;
using UnityEngine.XR;

// All geometry, materials and bones are serialized in the two Resources prefabs.
internal sealed class ArenaAvatar
{
    readonly Glove left, right;
    public int Pose { get; private set; }

    public ArenaAvatar(Renderer helmet, SkinnedMeshRenderer l, SkinnedMeshRenderer r, int viewID)
    {
        left = Glove.Bind(l, 1);
        right = Glove.Bind(r, -1);
        var props = new MaterialPropertyBlock();
        props.SetFloat("_Phase", (float)(PhotonNetwork.Time % 4.0) - Time.time + (viewID % 11) * .23f);
        if (helmet) helmet.SetPropertyBlock(props);
        if (l) l.SetPropertyBlock(props);
        if (r) r.SetPropertyBlock(props);
    }

    public static void HideControllerModels(Transform l, Transform r)
    {
        HideController(l, "Left Controller Visual");
        HideController(r, "Right Controller Visual");
    }

    static void HideController(Transform hand, string name)
    {
        if (!hand) return;
        var model = hand.Find(name);
        if (!model) return;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
    }

    static int Read(XRNode node)
    {
        var d=InputDevices.GetDeviceAtXRNode(node);
        d.TryGetFeatureValue(CommonUsages.trigger, out float index);
        d.TryGetFeatureValue(CommonUsages.grip, out float grip);
        bool thumb = (d.TryGetFeatureValue(CommonUsages.primary2DAxisTouch,out bool touch) && touch)
            || (d.TryGetFeatureValue(CommonUsages.primaryTouch,out touch) && touch)
            || (d.TryGetFeatureValue(CommonUsages.secondaryTouch,out touch) && touch)
            || (d.TryGetFeatureValue(CommonUsages.primaryButton,out touch) && touch)
            || (d.TryGetFeatureValue(CommonUsages.secondaryButton,out touch) && touch)
            || (d.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out touch) && touch);
        return Pack(index,grip,thumb);
    }

    internal static int Pack(float trigger,float grip,bool thumb) =>
        Mathf.RoundToInt(Mathf.Clamp01(trigger)*127) |
        (Mathf.RoundToInt(Mathf.Clamp01(grip)*127)<<7) | (thumb ? 16384 : 0);

    public void Animate(bool local,int networkPose)
    {
        Pose=local ? Read(XRNode.LeftHand) | (Read(XRNode.RightHand)<<15) : networkPose;
        left?.Set(Pose & 32767);
        right?.Set((Pose>>15)&32767);
    }

    sealed class Glove
    {
        readonly Transform[] joints = new Transform[15];
        readonly int sign;
        float trigger, grip, thumb;

        public static Glove Bind(SkinnedMeshRenderer skin, int side)
        {
            if (!skin) return null;
            // Palm, followed by three bones each for index, middle, ring, little and thumb.
            Transform[] bones = skin.bones;
            if (bones.Length != 16 || System.Array.Exists(bones, bone => !bone))
            {
                Debug.LogError("[Arena] Missing finger bones on " + skin.name, skin);
                return null;
            }
            return new Glove(bones, side);
        }

        Glove(Transform[] bones, int side)
        {
            sign = side;
            System.Array.Copy(bones, 1, joints, 0, joints.Length);
        }

        public void Set(int bits)
        {
            float k=1-Mathf.Exp(-22*Time.unscaledDeltaTime);
            trigger=Mathf.Lerp(trigger,(bits&127)/127f,k);
            grip=Mathf.Lerp(grip,((bits>>7)&127)/127f,k);
            thumb=Mathf.Lerp(thumb,(bits&16384)!=0?1f:grip*.3f,k);
            for(int i=0;i<4;i++)
            {
                float curl=i==0?trigger:Mathf.Clamp01(grip*(.96f+.025f*i));
                float rest=i==0?3f:7f+2*i;
                joints[3*i].localRotation=Quaternion.Euler((i-1.35f)*3.2f*(1-curl),sign*(rest+curl*59),0);
                joints[3*i+1].localRotation=Quaternion.Euler(0,sign*(rest+curl*78),0);
                joints[3*i+2].localRotation=Quaternion.Euler(0,sign*(rest*.6f+curl*52),0);
            }
            joints[12].localRotation=Quaternion.Euler(-42+thumb*36,sign*(27+thumb*23),0);
            joints[13].localRotation=Quaternion.Euler(8+thumb*39,-sign*(4+thumb*20),0);
            joints[14].localRotation=Quaternion.Euler(6+thumb*43,-sign*12,0);
        }
    }
}
