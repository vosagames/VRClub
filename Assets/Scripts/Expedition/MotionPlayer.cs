using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace VRClub.Expedition
{
    // Clip time comes from the room clock. Only an AnimationEvent may request contact.
    [RequireComponent(typeof(Animator))]
    public sealed class MotionPlayer : MonoBehaviour
    {
        static readonly Dictionary<string,AnimationClip> clips=new();
#if UNITY_ANDROID && !UNITY_EDITOR
        static readonly HashSet<string> evaluated=new();
#endif
        PlayableGraph graph;
        AnimationClipPlayable source,previous;
        AnimationMixerPlayable mixer;
        float blendTime;
        bool blendBoss;
        AnimationScriptPlayable pose;
        Animator animator;
        PoseJob job;
        string current;
        float time,stamp;
        int token;
        bool fired,marker;

        public void OpenHitbox()
        {
            if(!fired)marker=true;
        }

        public void Route(Vector3 position,Quaternion facing,float recoil=0,float size=1)
        {
            job.position=position;job.facing=facing;job.recoil=recoil;job.size=size;
        }

        public void Wave(Round state,float now)
        {
            job.flight=state.phase==Phase.Impact && state.attack==0;
            if(!job.flight)return;
            job.wavePosition=state.WavePosition(now);
            job.waveAxis=state.WaveAxis;
            job.waveScale=Mathf.Lerp(.26f,1,Mathf.Clamp01((now-state.since)/Round.Descent));
        }

        public void Aim(Vector3 offset,int attack,float radius,float reactionAge,float gait)
        {
            blendBoss=true;
            job.offset=offset;job.attack=attack;job.radius=radius;job.reactionAge=reactionAge;job.gait=gait;
        }

        public void Play(string key,float seconds,float start=0,int id=0,ExpeditionRules authority=null,float now=0)
        {
            if(!gameObject.activeInHierarchy)return;
            if(current!=key || stamp!=start || token!=id || !graph.IsValid())
            {
                if(!clips.TryGetValue(key,out var clip) || !clip)
                    clips[key]=clip=Resources.Load<AnimationClip>("Expedition/Motion/"+key);
                if(!clip)throw new System.InvalidOperationException("Missing motion "+key);
                if(!graph.IsValid())
                {
                    animator=GetComponent<Animator>();
                    animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    animator.fireEvents=true;
                    animator.applyRootMotion=false;
                    graph=PlayableGraph.Create("Expedition");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    job.Bind(animator);
                    pose=AnimationScriptPlayable.Create(graph,job,1);
                    pose.SetInputWeight(0,1);
                    var output=AnimationPlayableOutput.Create(graph,"Rig",animator);
                    output.SetSourcePlayable(pose);
                    if(blendBoss)
                    {
                        mixer=AnimationMixerPlayable.Create(graph,2);
                        graph.Connect(mixer,0,pose,0);
                        pose.SetInputWeight(0,1);
                    }
                    graph.Play();
                }
                if(source.IsValid())
                {
                    if(blendBoss)
                    {
                        RetirePrevious();
                        graph.Disconnect(mixer,0);
                        previous=source;
                        previous.SetSpeed(0);
                        graph.Connect(previous,0,mixer,1);
                        blendTime=0;
                    }
                    else
                    {
                        graph.Disconnect(pose,0);
                        graph.DestroyPlayable(source);
                    }
                }
                source=AnimationClipPlayable.Create(graph,clip);
                source.SetApplyFootIK(false);
                if(blendBoss)graph.Connect(source,0,mixer,0);
                else {graph.Connect(source,0,pose,0);pose.SetInputWeight(0,1);}
                current=key;stamp=start;token=id;
                time=0;fired=marker=false;
            }
            seconds=Mathf.Clamp(seconds,0,source.GetAnimationClip().length);
            if(seconds<time){source.SetTime(0);time=0;}
            if(blendBoss)
            {
                blendTime+=seconds-time;
                float w=previous.IsValid()?Mathf.SmoothStep(0,1,blendTime/.19f):1;
                mixer.SetInputWeight(0,w);
                mixer.SetInputWeight(1,1-w);
                if(w>=1)RetirePrevious();
            }
            pose.SetJobData(job);
            graph.Evaluate(seconds-time);
#if UNITY_ANDROID && !UNITY_EDITOR
            if(seconds>time && evaluated.Add(key))
            {
                var motion=clips[key];
                Debug.Log($"[VRClub/PICO] Evaluated {key} length={motion.length:F3} empty={motion.empty} animator={animator.isInitialized} time={source.GetTime():F3}");
            }
#endif
            time=seconds;
            if(!marker)return;
            marker=false;fired=true;
            authority?.Contact(id,start,now);
        }

        void RetirePrevious()
        {
            if(!previous.IsValid())return;
            graph.Disconnect(mixer,1);
            graph.DestroyPlayable(previous);
            previous=default;
        }

        void OnDisable()
        {
            if(graph.IsValid())graph.Destroy();
            source=previous=default;
            current=null;
        }

        // Resolve room-space navigation and the fixed attack target inside the Animator
        // stream. Limb endpoints and reach envelopes come from the authored clips.
        // Solve in Route coordinates. Opposing front/rear pairs alternate with
        // the contralateral middle leg. Phase advances in metres, not seconds.
        public void InsectPose(Insect insect,Vector3 position,float now)
        {
            job.species=insect.kind;
            job.prep=now-insect.Ready;
            job.dead=insect.death>=0;
            job.bare=insect.kind==Species.Beetle && insect.shell==0;
            float stride=insect.kind==Species.Beetle?.345f:insect.kind==Species.Ant?.42f:.39f;
            job.stride=stride;
            job.step=(position-insect.from).magnitude/(job.size*stride)+Mathf.Repeat(insect.id*.618034f,1);
            job.wingTime=now-insect.start;
        }

        struct Leg
        {
            TransformStreamHandle hip,knee,foot;
            Vector3 socket,upper,lower;
            float a,b;
            int side,row;
            float phase;

            public void Bind(Animator animator,Transform root,int i)
            {
                side=i<3?-1:1;
                row=i%3-1;
                int group=(i%3+(side>0?1:0))%2;
                Transform h=root.Find("Tripod"+group+"/Hip"+i);
                Transform k=h.Find("Knee"),f=k.Find("Tarsus");
                hip=animator.BindStreamTransform(h);
                knee=animator.BindStreamTransform(k);
                foot=animator.BindStreamTransform(f);
                socket=h.localPosition;upper=k.localPosition;lower=f.localPosition;
                a=upper.magnitude;b=lower.magnitude;
                phase=group*.5f-row*.032f;
            }

            public void Pose(AnimationStream s,Quaternion bodyRotation,Vector3 bodyOffset,
                float cycle,float stride,float lift,float brace,bool flying,float dive,float floor)
            {
                if(flying)
                {
                    float wave=Mathf.Sin(cycle*6.283185f+phase*4);
                    hip.SetLocalRotation(s,Quaternion.Euler(12-14*dive,side*(36-row*8-32*dive+5*wave),-side*(26+6*wave)));
                    knee.SetLocalRotation(s,Quaternion.Euler(39-36*dive+row*7,0,-side*24));
                    foot.SetLocalRotation(s,Quaternion.Euler(21+wave*8,0,side*(12-28*dive)));
                    return;
                }
                const float stance=.61f;
                float u=Mathf.Repeat(cycle+phase,1);
                float swing=Mathf.Clamp01((u-stance)/(1-stance));
                // Continuous forward velocity at toe-off and touch-down.
                float reach=stride*(stance*.5f-u+swing*swing*swing*(10+swing*(-15+6*swing)));
                float arc=Mathf.Sin(swing*Mathf.PI);
                float height=arc*arc*(1-brace);
                var target=new Vector3(side*((row==0?.383f:.336f)+.018f*height+.016f*brace),
                    floor+.029f+height*lift,row*.277f+reach*(1-brace));
                var inv=Quaternion.Inverse(bodyRotation);
                var delta=inv*(target-bodyOffset)-socket;
                var dir=delta.normalized;
                float length=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.0001f);
                float along=(a*a-b*b+length*length)/(2*length);
                var pole=Vector3.ProjectOnPlane(inv*new Vector3(side*.22f,1,row*.18f),dir).normalized;
                var joint=dir*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var thigh=Quaternion.FromToRotation(upper,joint);
                var shin=Quaternion.FromToRotation(lower,dir*length-joint);
                hip.SetLocalRotation(s,thigh);
                knee.SetLocalRotation(s,Quaternion.Inverse(thigh)*shin);
                foot.SetLocalRotation(s,Quaternion.Inverse(shin)*inv*Quaternion.Euler(0,0,-side*13*height));
            }
        }

        struct PoseJob : IAnimationJob
        {
            public Vector3 position,offset;
            public Quaternion facing;
            public float recoil,size,radius,reactionAge,gait;
            public int attack;
            TransformStreamHandle rig,pelvis,shoulder0,shoulder1,spine,neck,route,body,flash,reach,torso,left,right,foot0,foot1;
            Pair arm0,arm1,leg0,leg1;
            bool routed,boss,bug;
            public Species species;
            public float step,stride,prep,wingTime;
            public bool dead,bare;
            Leg l0,l1,l2,r0,r1,r2;
            TransformStreamHandle tripod0,tripod1;

            void AnimateLegs(AnimationStream s)
            {
                tripod0.SetLocalTRS(s,Vector3.zero,Quaternion.identity,Vector3.one,false);
                tripod1.SetLocalTRS(s,Vector3.zero,Quaternion.identity,Vector3.one,false);
                bool flying=species==Species.Wasp;
                float brace=Mathf.SmoothStep(0,1,prep/.22f)*(1-Mathf.SmoothStep(0,1,(prep-.46f)/.08f));
                float dive=Mathf.SmoothStep(0,1,(prep-.34f)/.34f);
                float cycle=flying?wingTime*2.08f:step;
                float beat=cycle*6.283185f;
                float rock=Mathf.Sin(beat);
                float lift=species==Species.Roach?.062f:species==Species.Ant?.082f:bare?.091f:.069f;
                var rot=body.GetLocalRotation(s);
                var offset=body.GetLocalPosition(s);
                if(!flying){
                    float roll=species==Species.Roach?3.4f:bare?2.8f:1.75f;
                    var gait=Quaternion.Euler(1.3f*Mathf.Sin(2*beat),rock*1.65f,roll*rock);
                    float attack=Mathf.SmoothStep(0,1,prep/.16f);
                    rot=Quaternion.Slerp(gait,rot,attack);
                    offset=Vector3.Lerp(new Vector3(.009f*rock,.008f*(1-Mathf.Cos(2*beat)),0),offset,attack);
                    body.SetLocalPosition(s,offset);
                }
                rot*=Quaternion.Euler(recoil*.55f,0,recoil*.42f);
                body.SetLocalRotation(s,rot);
                l0.Pose(s,rot,offset,cycle,stride,lift,brace,flying,dive,-position.y/size);
                l1.Pose(s,rot,offset,cycle,stride,lift,brace,flying,dive,-position.y/size);
                l2.Pose(s,rot,offset,cycle,stride,lift,brace,flying,dive,-position.y/size);
                r0.Pose(s,rot,offset,cycle,stride,lift,brace,flying,dive,-position.y/size);
                r1.Pose(s,rot,offset,cycle,stride,lift,brace,flying,dive,-position.y/size);
                r2.Pose(s,rot,offset,cycle,stride,lift,brace,flying,dive,-position.y/size);
            }
            public bool flight;
            public Vector3 wavePosition,waveAxis;
            public float waveScale;
            TransformStreamHandle ripple;
            struct Pair
            {
                public TransformStreamHandle upper,lower;
                public Quaternion upperRest,lowerRest;
                public float upperLength,lowerLength;
                public void Solve(AnimationStream s,Vector3 a,Vector3 b,Vector3 bend,float width,float roll=0)
                {
                    // Two-bone IK. Preserve the bind length ratio and the authored
                    // pole. Ease into extension when an arena target is out of reach.
                    float distance=Mathf.Max(.001f,Vector3.Distance(a,b));
                    var axis=(b-a)/distance;
                    float rest=upperLength+lowerLength;
                    float over=distance-rest;
                    float stretch=1+.5f*(over+Mathf.Sqrt(over*over+.0256f))/rest;
                    float u=upperLength*stretch,l=lowerLength*stretch;
                    float along=Mathf.Clamp((u*u-l*l+distance*distance)/(2*distance),0,distance);
                    float height=Mathf.Sqrt(Mathf.Max(0,u*u-along*along));
                    var pole=Vector3.ProjectOnPlane(bend,axis);
                    // Fade the bend at pole singularities instead of flipping the elbow.
                    float flex=Mathf.Min(1.05f,Mathf.Max(height,pole.magnitude*.78f));
                    Vector3 joint=a+axis*along+pole*(flex/Mathf.Sqrt(pole.sqrMagnitude+.008f));
                    Link(s,upper,a,joint,width,upperRest,roll*.28f);
                    Link(s,lower,joint,b,width*.85f,lowerRest,roll);
                }
                static void Link(AnimationStream s,TransformStreamHandle bone,Vector3 a,Vector3 b,float width,Quaternion rest,float twist)
                {
                    Vector3 d=b-a;
                    bone.SetLocalTRS(s,(a+b)*.5f,Quaternion.AngleAxis(twist,d)*Quaternion.FromToRotation(rest*Vector3.up,d)*rest,
                        new Vector3(width,d.magnitude+.18f,width),false);
                }
            }

            public void Bind(Animator a)
            {
                TransformStreamHandle Bone(string path)=>a.BindStreamTransform(a.transform.Find("Route/Rig/"+path));
                Pair Bones(string name)=>new Pair{
                    upper=Bone(name+"A"),lower=Bone(name+"B"),
                    upperLength=a.transform.Find("Route/Rig/"+name+"A").localScale.y-.18f,
                    lowerLength=a.transform.Find("Route/Rig/"+name+"B").localScale.y-.18f,
                    upperRest=a.transform.Find("Route/Rig/"+name+"A").localRotation,
                    lowerRest=a.transform.Find("Route/Rig/"+name+"B").localRotation};
                var root=a.transform.Find("Route");
                routed=root!=null;
                if(!routed)return;
                route=a.BindStreamTransform(root);
                bug=root.Find("Body")!=null;
                if(bug)
                {
                    var insect=root.Find("Body");
                    body=a.BindStreamTransform(insect);
                    tripod0=a.BindStreamTransform(insect.Find("Tripod0"));
                    tripod1=a.BindStreamTransform(insect.Find("Tripod1"));
                    l0.Bind(a,insect,0);l1.Bind(a,insect,1);l2.Bind(a,insect,2);
                    r0.Bind(a,insect,3);r1.Bind(a,insect,4);r2.Bind(a,insect,5);
                    flash=a.BindStreamTransform(root.Find("Body/Flash"));
                }
                boss=root.Find("Rig")!=null;
                if(!boss)return;
                const string chest="Torso/Spine/S1/S2/S3/S4/S5/S6/S7/S8/S9/S10/S11/Chest/";
                rig=a.BindStreamTransform(root.Find("Rig"));
                pelvis=Bone("Torso/Pelvis");
                shoulder0=Bone(chest+"Shoulder0");
                shoulder1=Bone(chest+"Shoulder1");
                spine=Bone("Torso/Spine");
                neck=Bone("Torso/Spine/S1/S2/S3/S4/S5/S6/S7/S8/S9/S10/S11/Chest/Neck");
                ripple=Bone("Ripple");reach=Bone("Reach");torso=Bone("Torso");
                left=Bone("Hand0");right=Bone("Hand1");foot0=Bone("Foot0");foot1=Bone("Foot1");
                arm0=Bones("Arm0");arm1=Bones("Arm1");leg0=Bones("Leg0");leg1=Bones("Leg1");
            }
            // Alternate two swings per foot. During stance counter-rotate the foot
            // around the arena centre to keep its world position and yaw fixed.
            Vector3 PatrolFoot(AnimationStream s,TransformStreamHandle foot,int side)
            {
                float beat=gait*4;
                float t=Mathf.Clamp01(beat-(side<0?0:1));
                float v=Mathf.Clamp01(beat-(side<0?2:3));
                float first=side<0?.48f:.52f;
                float anchor=first*Mathf.SmoothStep(0,1,t)+(1-first)*Mathf.SmoothStep(0,1,v);
                float lift=Mathf.Sin(t*Mathf.PI)+Mathf.Sin(v*Mathf.PI);
                Quaternion turn=Quaternion.Euler(0,(anchor-gait)*Round.PatrolArc*Mathf.Rad2Deg,0);
                Vector3 pivot=Vector3.forward*(radius/size);
                // Stagger the crossing steps in depth so the boots clear one another.
                float stagger=side<0?.16f:-.16f;
                float spread=Mathf.SmoothStep(0,1,t)-Mathf.SmoothStep(0,1,v);
                float z=.34f+stagger*spread;
                var sole=new Vector3(side*(.68f+.14f*spread),.32f+.44f*lift,z);
                foot.SetLocalRotation(s,turn*Quaternion.Euler(13*lift,0,0));
                return pivot+turn*(sole-pivot);
            }

            static float Ring(float t)=>t<=0?0:Mathf.Sin(51*t)*Mathf.Clamp01(1-t/.28f);
            public void ProcessRootMotion(AnimationStream stream){}
            public void ProcessAnimation(AnimationStream s)
            {
                if(!routed)return;
                route.SetLocalTRS(s,position,facing,Vector3.one*size,false);
                if(bug)
                {
                    if(!dead)AnimateLegs(s);
                    flash.SetLocalScale(s,Vector3.one*Mathf.Max(.001f,.86f*Mathf.SmoothStep(0,1,Mathf.Abs(recoil)/8)));
                }
                if(!boss)return;
                if(flight)
                {
                    var invFace=Quaternion.Inverse(facing);
                    ripple.SetLocalTRS(s,invFace*(wavePosition-position)/size,
                        invFace*Quaternion.LookRotation(waveAxis),Vector3.one*(waveScale/size),false);
                }
                var control=reach.GetLocalPosition(s);
                float reachWeight=control.x;
                // Map authored contact points to the actual metre-sized strike zone.
                var h0=left.GetLocalPosition(s);
                var h1=right.GetLocalPosition(s);
                var f0=foot0.GetLocalPosition(s);
                var f1=foot1.GetLocalPosition(s);
                if(gait>=0)
                {
                    f0=PatrolFoot(s,foot0,-1);
                    f1=PatrolFoot(s,foot1,1);
                    foot0.SetLocalPosition(s,f0);
                }
                Vector3 adjust=(offset+Vector3.forward*(radius-5.8f*size))/size;
                float inv=1/size-1;
                if(attack==1)f1+=adjust*reachWeight;
                if(attack==2)
                    h0+=(adjust+new Vector3(h0.x,1.57f,h0.z-5.8f)*inv)*reachWeight;
                if(attack==3)
                {
                    h0+=(adjust+new Vector3(h0.x,h0.y,0)*inv)*reachWeight;
                    h1+=(adjust+new Vector3(h1.x,h1.y,0)*inv)*reachWeight;
                }
                spine.SetLocalRotation(s,spine.GetLocalRotation(s)*Quaternion.Euler(-3*Ring(reactionAge-.034f),0,0));
                neck.SetLocalRotation(s,neck.GetLocalRotation(s)*Quaternion.Euler(4*Ring(reactionAge-.078f),0,0));
                left.SetLocalPosition(s,h0);right.SetLocalPosition(s,h1);foot1.SetLocalPosition(s,f1);
                Quaternion q=torso.GetLocalRotation(s)*Quaternion.Euler(-recoil,0,0);
                torso.SetLocalRotation(s,q);
                // Follow the animated shoulder girdle and pelvis, including the
                // breathing, twist and recoil inherited from the spine.
                var inverse=Quaternion.Inverse(rig.GetRotation(s));
                var origin=rig.GetPosition(s);
                var a0=inverse*(shoulder0.GetPosition(s)-origin)/size;
                var a1=inverse*(shoulder1.GetPosition(s)-origin)/size;
                var hip=inverse*(pelvis.GetPosition(s)-origin)/size;
                var span=inverse*pelvis.GetRotation(s)*Vector3.right*.52f;
                float bend=.238f+.31f*reachWeight;
                arm0.Solve(s,a0,h0,new Vector3(-.32f,-bend,-.38f),.84f,-control.z);
                arm1.Solve(s,a1,h1,new Vector3(.32f,-bend,-.38f),.84f,control.z);
                leg0.Solve(s,hip-span,f0,Vector3.forward*.34f,1.03f);
                leg1.Solve(s,hip+span,f1,Vector3.forward*.34f+new Vector3(.22f,.83f,.57f)*control.y,1.03f);
            }
        }
    }
}
