using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Visual-only reconstruction from the three poses already replicated by PUN.
// All joint targets and planted feet are in arena space (floor Y = 0).
public sealed class TrackedBody : System.IDisposable
{
    static readonly string[] Names = {
        "Pelvis", "Chest", "Neck",
        "UpperArm.L", "Forearm.L", "Thigh.L", "Shin.L", "Foot.L",
        "UpperArm.R", "Forearm.R", "Thigh.R", "Shin.R", "Foot.R"
    };

    struct Joint
    {
        public Vector3 position, scale;
        public Quaternion rotation;
    }

    struct BodyJob : IAnimationJob
    {
        public NativeArray<TransformStreamHandle> handles;
        [ReadOnly] public NativeArray<Joint> joints;
        public void ProcessRootMotion(AnimationStream stream) {}
        public void ProcessAnimation(AnimationStream stream)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                Joint j = joints[i];
                var h = handles[i];
                h.SetLocalTRS(stream, j.position, j.rotation, j.scale, false);
                handles[i] = h;
            }
        }
    }

    readonly Transform root;
    readonly SkinnedMeshRenderer skin;
    PlayableGraph graph;
    BodyJob job;
    readonly Vector3[] feet = new Vector3[2];
    readonly float[] angles = new float[2];
    Vector3 previous, velocity, start, end;
    float yaw, height, phase, startYaw, endYaw;
    int stepping = -1, next;
    bool ready;

    public TrackedBody(Transform parent, Mesh mesh, Renderer helmet)
    {
        root = new GameObject("Contour body").transform;
        root.SetParent(parent, false);
        var bones = new Transform[Names.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i] = new GameObject(Names[i]).transform;
            bones[i].SetParent(root, false);
        }
        skin = root.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.enabled = false;
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = root;
        skin.sharedMaterial = helmet.sharedMaterial;
        var block = new MaterialPropertyBlock();
        helmet.GetPropertyBlock(block);
        skin.SetPropertyBlock(block);
        skin.quality = SkinQuality.Bone1;
        skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        skin.skinnedMotionVectors = false;

        var animator = root.gameObject.AddComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        job.handles = new NativeArray<TransformStreamHandle>(bones.Length, Allocator.Persistent);
        job.joints = new NativeArray<Joint>(bones.Length, Allocator.Persistent);
        for (int i = 0; i < bones.Length; i++) job.handles[i] = animator.BindStreamTransform(bones[i]);
        graph = PlayableGraph.Create("Contour IK");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(graph, "Body", animator);
        output.SetSourcePlayable(AnimationScriptPlayable.Create(graph, job));
        graph.Play();
    }

    public void Dispose()
    {
        if (graph.IsValid()) graph.Destroy();
        if (job.handles.IsCreated) job.handles.Dispose();
        if (job.joints.IsCreated) job.joints.Dispose();
        if (root) Object.Destroy(root.gameObject);
    }

    public void Reset()
    {
        ready = false;
        skin.enabled = false;
    }

    void Place(int index, Vector3 p, Quaternion q, Vector3 scale)
    {
        job.joints[index] = new Joint {
            position = root.InverseTransformPoint(p), rotation = Quaternion.Inverse(root.rotation) * q, scale = scale
        };
    }

    void Segment(int index, Vector3 a, Vector3 b, Vector3 face, float width)
    {
        Vector3 axis = b - a;
        float length = axis.magnitude;
        axis = length > .0001f ? axis / length : Vector3.up;
        Vector3 front = Vector3.ProjectOnPlane(face, axis);
        if (front.sqrMagnitude < .0001f) front = Vector3.Cross(axis, Vector3.right);
        Place(index, a, Quaternion.LookRotation(front, axis), new Vector3(width, Mathf.Max(.001f, length), width));
    }

    // Analytic two-link solution. Extend to the actual tracked wrist at full reach.
    void Chain(int index, Vector3 a, Vector3 goal, Vector3 pole, Vector3 face, float upper, float lower, float width)
    {
        Vector3 delta = goal - a;
        float d = Mathf.Max(.001f, delta.magnitude);
        Vector3 axis = delta.sqrMagnitude < .000001f ? Vector3.down : delta / d;
        Vector3 bend = Vector3.ProjectOnPlane(pole, axis);
        if (bend.sqrMagnitude < .001f) bend = Vector3.ProjectOnPlane(face, axis);
        float along = (d*d + upper*upper - lower*lower) / (2*d);
        along = Mathf.Clamp(along, 0, d);
        float lift = Mathf.Sqrt(Mathf.Max(0, upper*upper - along*along));
        Vector3 joint = a + axis * along + bend.normalized * lift;
        Segment(index, a, joint, face, width);
        Segment(index+1, joint, goal, face, width);
    }

    void Walk(Vector3 center, Vector3 side, float scale, float dt)
    {
        if (!ready)
        {
            feet[0] = center - side;
            feet[1] = center + side;
            angles[0] = angles[1] = yaw;
            velocity = Vector3.zero;
            stepping = -1;
        }
        else if (dt > 0)
        {
            velocity = Vector3.Lerp(velocity, (center - previous) / dt, 1 - Mathf.Exp(-12 * dt));
            if (stepping < 0)
            {
                float best = .16f * scale;
                for (int j = 0; j < 2; j++)
                {
                    int i = (next + j) % 2;
                    Vector3 target = center + (i == 0 ? -side : side);
                    float error = Vector3.Distance(feet[i], target) + .002f * Mathf.Abs(Mathf.DeltaAngle(angles[i], yaw));
                    if (error <= best) continue;
                    best = error;
                    stepping = i;
                    start = feet[i];
                    end = target + Vector3.ClampMagnitude(velocity * .19f, .29f * scale);
                    startYaw = angles[i];
                    endYaw = yaw;
                    phase = 0;
                }
            }
            if (stepping >= 0)
            {
                phase = Mathf.Min(1, phase + dt * Mathf.Clamp(3.6f + velocity.magnitude * 2, 4, 8));
                float t = Mathf.SmoothStep(0, 1, phase);
                feet[stepping] = Vector3.Lerp(start, end, t) + Vector3.up * (.074f * scale * Mathf.Sin(Mathf.PI * t));
                angles[stepping] = Mathf.LerpAngle(startYaw, endYaw, t);
                if (phase >= 1) { next = 1 - stepping; stepping = -1; }
            }
        }
        previous = center;
    }

    public void Solve(Transform head, Transform left, Transform right, bool showLeft, bool showRight, float dt)
    {
        if (!head || head.position.y < .5f) { Reset(); return; }
        Vector3 eye = head.position;
        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (flat.sqrMagnitude < .06f)
            flat = ready ? Quaternion.Euler(0,yaw,0) * Vector3.forward : Vector3.ProjectOnPlane(head.up, Vector3.up);
        float aim = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        if (ready && Vector3.ProjectOnPlane(eye - previous, Vector3.up).sqrMagnitude > 1f) ready = false;
        if (!ready) { yaw = aim; height = Mathf.Clamp(eye.y, 1.36f, 1.95f); }
        height = Mathf.Clamp(Mathf.Max(height, eye.y), 1.36f, 1.95f);
        float s = height / 1.65f;
        float turn = Mathf.DeltaAngle(yaw, aim);
        yaw += (turn - Mathf.Clamp(turn,-14,14)) * (1 - Mathf.Exp(-9 * dt));
        Quaternion facing = Quaternion.Euler(0, yaw, 0);
        Vector3 front = facing * Vector3.forward, side = facing * Vector3.right, up = Vector3.up;
        float squat = Mathf.Clamp01((height - eye.y) / (.64f*s));
        Vector3 center = Vector3.ProjectOnPlane(eye, up) - front * (.075f*s) + up * (.08f*s);
        Walk(center, side * (.117f*s), s, dt);
        Vector3 shoulders = eye - (.22f*up + .083f*front)*s;
        Vector3 hips = center + up * Mathf.Max(.09f*s, eye.y - .82f*s + squat*.12f*s) - front * (.19f*s*squat);
        Place(0, hips, facing, Vector3.one*s);
        Segment(1, hips, shoulders, front, s);
        Segment(2, shoulders, eye - (.074f*up + .067f*front)*s, front, s);
        for (int i = 0; i < 2; i++)
        {
            int k = 3 + 5*i;
            Vector3 outward = i == 0 ? -side : side;
            Transform hand = i == 0 ? left : right;
            if (hand && (i == 0 ? showLeft : showRight))
            {
                Vector3 shoulder = shoulders + outward * (.19f*s);
                Vector3 wrist = hand.position - hand.forward*.079f;
                Chain(k, shoulder, wrist, outward*.73f - up - front*.68f, front, .315f*s, .275f*s, s);
            }
            else
            {
                Place(k, shoulders, facing, Vector3.one*.0001f);
                Place(k+1, shoulders, facing, Vector3.one*.0001f);
            }
            Chain(k+2, hips + outward*(.089f*s), feet[i], front + outward*.19f, front, .43f*s, .42f*s, s);
            Place(k+4, feet[i], Quaternion.Euler(0, angles[i] + (i == 0 ? -7 : 7), 0), Vector3.one*s);
        }
        ready = true;
        skin.localBounds = new Bounds(root.InverseTransformPoint(center + up * .94f), new Vector3(3.6f, 4, 3.6f));
        graph.Evaluate(dt);
        skin.enabled = true;
    }
}
