using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static VRClub.Expedition.ExpeditionModels;

namespace VRClub.Expedition
{
    internal sealed class ExpeditionView : System.IDisposable
    {
        readonly Transform root;
        readonly Dictionary<string,Mesh> library=new();
        readonly Material[] scenery=new Material[3];
        readonly Material solid,gate,fog;
        readonly Texture2D detail;
        readonly GameObject[] worlds=new GameObject[3];
        readonly LevelTransitionController transition;
        readonly MotionPlayer[] hazards=new MotionPlayer[3];
        readonly Transform[] discs=new Transform[2];
        readonly AttackCue[] warnings=new AttackCue[4],guides=new AttackCue[6],charge=new AttackCue[2];
        readonly AttackCue[] beams=new AttackCue[2],duck=new AttackCue[2];
        readonly SkinnedMeshRenderer[][] hazardSkins=new SkinnedMeshRenderer[3][];
        readonly float[] visibility={1,1,1};
        readonly MaterialPropertyBlock evaporation=new();
        readonly Material mill, vapour;
        readonly AttackCue sweepArc,mouth,ripple;
        readonly AttackCue[] rings=new AttackCue[2],edges=new AttackCue[2];
        readonly Material signal;
        readonly Texture2D noise;
        readonly Renderer mountains;
        readonly MaterialPropertyBlock density=new();
        readonly SkinnedMeshRenderer[] plates;
        float modelScale;
        readonly MaterialPropertyBlock tremor=new();
        float lastStep=-10, lastCue=-1;
        int stepSide;
        static readonly Color jade=new(.08f,.95f,.47f), sonic=new(.045f,.78f,1), amber=new(1,.41f,.025f), coral=new(1,.075f,.032f), violet=new(.82f,.09f,.86f);
        static readonly int Footfall=Shader.PropertyToID("_Footfall");
        readonly Dictionary<int,MotionPlayer> live=new();
        readonly Dictionary<MotionPlayer,GameObject> protection=new();
        readonly Stack<MotionPlayer>[] spare={new(),new(),new(),new()};
        readonly List<int> retired=new();
        readonly MotionPlayer giant,prism;
        readonly Transform crystal,core;
        readonly TrailRenderer sweepTrail;
        readonly Material glow;
        readonly ExpeditionRules authority;
        static readonly string[] actions={"Roar","Kick","Sweep","Clap"};
        static readonly string[] hazardsKeys={"SawRun","BarRun","LaserRun"};
        static readonly string[] bugs={"Roach","Wasp","Beetle","Ant"};
        static readonly string[] bites={"RoachBite","WaspBite","BeetleBite","AntBite"};
        readonly CombatHud interfaceView;
        readonly Transform bossHead;
        int level=-1,revision=-1,second=-1,look=-1;
        bool lastHurt,lastSlide;
        int lastMask=-1;
        static readonly string[] attacks={"КРИК   •   ШАГ ВБОК","ТОПОТ   •   ВЫЙДИ ИЗ КРУГА","ВЗМАХ   •   ПРИСЯДЬ","ХЛОПОК   •   ВЫЙДИ ИЗ КРУГА"};
        static readonly string[] sides={"СЗАДИ","СЛЕВА","СПЕРЕДИ","СПРАВА"};
        static readonly string[] names={"ПОЛЯНА","ЗАЛ ИСПЫТАНИЙ","ОБИТЕЛЬ ВЕЛИКАНОВ"};
        static Material Surface(string name)
        {
            var shader=Resources.Load<Shader>("Expedition/"+name);
            if(!shader)throw new System.InvalidOperationException("Missing shader Expedition/"+name);
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!shader.isSupported)Debug.LogError($"[VRClub/PICO] Unsupported shader {shader.name}");
#endif
            return new Material(shader);
        }

        Transform Node(string name,Transform parent)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        static Transform Model(string asset,Transform parent,string name)
        {
            var original=Resources.Load<GameObject>("Expedition/HD/"+asset);
            var instance=Object.Instantiate(original,parent,false);
            instance.name=name;
            return instance.transform;
        }

        Transform Part(string name,Transform parent,Shapes shape,Material mat=null)
        {
            if(!library.TryGetValue(name,out var mesh))
                library[name]=mesh=shape.Build(name);
            var t=Node(name,parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat?mat:solid;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return t;
        }
        Transform Block(string name,Transform parent,int color)
        {
            var m=new Shapes();
            m.Box(Vector3.zero,Vector3.one,color);
            return Part(name,parent,m);
        }
        public ExpeditionView(Transform owner,ExpeditionRules host)
        {
            authority=host;
            root=Node("Expedition",owner);
            root.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            solid=Surface("ExpeditionSurface");gate=Surface("LiquidGate");fog=Surface("RisingMist");
            detail=DetailMap.Create();
            solid.SetTexture("_DetailTex",detail);
            fog.SetTexture("_DetailTex",detail);
            transition=root.gameObject.AddComponent<LevelTransitionController>();
            var capsule=Object.Instantiate(Resources.Load<GameObject>("Expedition/CapsuleHall"),root,false);
            var shells=new Shapes();
            for(int i=2;i>=0;i--)
            {
                float r=3.92f+i*.52f;
                shells.Band(Vector3.zero,-.2f-i*.3f,3.7f+i*.4f,r,r,0xffffff,-1,64);
                shells.Band(Vector3.zero,3.7f+i*.4f,4.8f+i*.4f,r,0,0xffffff,-1,64);
                shells.Band(Vector3.zero,-.2f-i*.3f,-.2f-i*.3f,r,0,0xffffff,-1,64);
            }
            var screen=Part("Tidal gate",root,shells,gate);
            transition.Setup(capsule,screen.gameObject,gate);
            for(int i=0;i<3;i++)
            {
                var mat=scenery[i]=Surface("Scenery/Landscape");
                mat.SetTexture("_Vista",Resources.Load<Texture2D>("Expedition/Scenery/Vista"+i));
                mat.SetTexture("_Atlas",Resources.Load<Texture2D>("Expedition/Scenery/Atlas"));
#if UNITY_ANDROID && !UNITY_EDITOR
                Debug.Log($"[VRClub/PICO] Landscape {i} passes={mat.passCount} vista={mat.GetTexture("_Vista")?.width} atlas={mat.GetTexture("_Atlas")?.width}");
#endif
                mat.SetTexture("_Grain",detail);
                mat.SetFloat("_Stage",i);
                worlds[i]=Part(names[i],root,Landscapes.Make(i),mat).gameObject;
                worlds[i].SetActive(false);
            }
            var meadow=worlds[0].transform;
            var mist=new Shapes();
            for(int i=1;i>=0;i--)
                mist.Band(Vector3.zero,-.19f,2.7f+i*.68f,8.35f+i*1.36f,8.97f+i*1.4f,0xffffff,-1,72);
            Part("Mist",meadow,mist,fog);
            prism=Node("Crystal",meadow).gameObject.AddComponent<MotionPlayer>();
            crystal=Part("Prism",prism.transform,Crystal());
            var pedestal=new Shapes();
            pedestal.Band(Vector3.zero,0,.14f,.39f,.33f,0x384556,-1,8);
            pedestal.Band(Vector3.zero,.14f,.16f,.33f,0,0x179e6e6,-1,8);
            Part("Plinth",meadow,pedestal);
            glow=Surface("Induction");
            signal=Surface("AttackWave");
            noise=AttackCue.Noise();
            signal.SetTexture("_Perlin",noise);
            mill=Resources.Load<Material>("Expedition/HD/Mill");
#if UNITY_ANDROID && !UNITY_EDITOR
            foreach(var key in new[]{"Mill","Chitin","Basalt","Elytra"})
            {
                var material=Resources.Load<Material>("Expedition/HD/"+key);
                if(!material || !material.shader || !material.shader.isSupported || material.passCount==0 || material.shader.name=="Hidden/InternalErrorShader")
                    Debug.LogError($"[VRClub/PICO] Invalid material {key} shader={material?.shader?.name}");
                else Debug.Log($"[VRClub/PICO] {key} shader={material.shader.name} grain={material.GetTexture("_Grain")?.width}");
            }
#endif
            vapour=new Material(mill){renderQueue=(int)RenderQueue.Transparent};
            vapour.SetOverrideTag("RenderType","Transparent");
            vapour.SetInt("_DepthWrite",0);
            vapour.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            vapour.SetTexture("_Vapour",noise);
            for(int i=0;i<3;i++)hazards[i]=BuildObstacle(i);
            var mountain=worlds[2].transform;
            mountains=mountain.GetComponent<MeshRenderer>();
            giant=Node("Sentinel",mountain).gameObject.AddComponent<MotionPlayer>();
            var rig=Model("Titan",Node("Route",giant.transform),"Rig");
            plates=rig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var chest=rig.Find("Torso/Spine/S1/S2/S3/S4/S5/S6/S7/S8/S9/S10/S11/Chest");
            var head=chest.Find("Neck/Head");
            bossHead=head;
            interfaceView=new CombatHud(root);
            var flare=new Shapes();
            flare.Oval(Vector3.zero,new(.78f,.52f,.36f),0x1ff974a);
            mouth=new AttackCue(Part("Mouth",head,flare),signal,sonic,.8f,.4f,3,1.45f);
            mouth.Anchor.localPosition=new(0,-.095f,.43f);
            core=Part("Heart",chest,Crystal());
            core.localPosition=new(0,-.04f,1.02f);
            core.localScale=Vector3.one*1.82f;
            Node("Reach",rig);
            sweepTrail=rig.Find("Hand0").gameObject.AddComponent<TrailRenderer>();
            sweepTrail.emitting=false;
            sweepTrail.time=.19f;
            sweepTrail.minVertexDistance=.08f;
            sweepTrail.startWidth=.28f;sweepTrail.endWidth=.012f;
            sweepTrail.startColor=new Color(1,.42f,.08f);
            sweepTrail.endColor=Color.black;
            sweepTrail.sharedMaterial=glow;
            sweepTrail.shadowCastingMode=ShadowCastingMode.Off;
            var dust=new Shapes();
            for(int i=0;i<28;i++)
                dust.Stone(Shapes.Dir(i*2.4f)*(1.1f+i%4*.4f)+Vector3.forward*3,.47f,.8f,0xb69887);
            Part("Dust",rig,dust);
            var ring=new Shapes();
            // Curved pressure fronts, carried by the Animator in room coordinates.
            for(int layer=0;layer<3;layer++)
            {
                Vector3 Point(int n,float r)
                {
                    float a=n*Mathf.PI/24;
                    float x=Mathf.Cos(a)*r;
                    return new Vector3(x*Round.WaveRadius,Mathf.Sin(a)*r*1.19f,-.19f*layer-.18f*x*x);
                }
                float radius=1-layer*.24f;
                for(int n=0;n<48;n++)
                    ring.Quad(Point(n,radius),Point(n+1,radius),Point(n+1,radius-.072f),Point(n,radius-.072f),0xffffff);
            }
            ripple=new AttackCue(Part("Ripple",rig,ring),signal,sonic,Round.WaveRadius,1,3,2.4f);
            for(int i=0;i<4;i++)
            {
                float width=i==0?Round.WaveRadius:i==1?Round.StompRadius:i==2?2.65f:.65f;
                float depth=i==0?4:i==1?Round.StompRadius:i==2?1.15f:.65f;
                var line=new Shapes();
                float back=depth;
                line.Quad(new(-width,0,-depth),new(width,0,-depth),new(width,0,back),new(-width,0,back),0xffffff);
                warnings[i]=new AttackCue(Part("Warning"+i,mountain,line),signal,
                    i==0?sonic:i==2?violet:coral,width,depth,i==0?2:i==2?0:1);
            }
            var arc=new Shapes();
            for(int i=0;i<32;i++)
            {
                float u=i/32f;
                arc.Box(new(-2.65f+5.3f*u,1.56f,-.65f+.65f*Mathf.Sin(u*Mathf.PI)),new(.17f,.048f,.1f),0x1ff7435);
            }
            sweepArc=new AttackCue(Part("Sweep arc",mountain,arc),signal,violet,2.74f,1,3,1.45f);
        }
        MotionPlayer BuildObstacle(int index)
        {
            var player=Node(hazardsKeys[index],worlds[1].transform).gameObject.AddComponent<MotionPlayer>();
            var route=Node("Route",player.transform);
            var carrier=Node("Carrier",route);
            var light=Node("Glow",carrier);
            for(int i=0;i<2;i++)
            {
                // Keep the Animator's original guide bindings isolated from the fixed footprint.
                Node("Guide"+i,route);
                float x=index==1?.14f:.38f;
                var strip=new Shapes();
                strip.Quad(new(-x,0,-2.5f),new(x,0,-2.5f),new(x,0,2.5f),new(-x,0,2.5f),0xffffff);
                guides[2*index+i]=new AttackCue(Part("Lane"+index+i,route,strip),signal,
                    index==0?coral:index==1?amber:jade,x,2.5f,4+index);
                if(index==1)
                {
                    // Two down-facing chevrons follow the bottom of the beam.
                    var arrows=new Shapes();
                    for(int row=0;row<2;row++)for(int side=-1;side<=1;side+=2)
                    {
                        float y=-.34f-row*.14f;
                        arrows.Quad(new(0,y,0),new(side*.17f,y+.11f,0),
                            new(side*.17f,y+.16f,0),new(0,y+.05f,0),0xffffff);
                    }
                    duck[i]=new AttackCue(Part("Duck"+i,carrier,arrows),signal,amber,.18f,1,3,3);
                    duck[i].Anchor.localPosition=new((i*2-1)*.83f,0,.15f);
                }
                if(index==0)
                {
                    var hub=Node("Hub"+i,carrier);
                    discs[i]=Model("Saw",hub,"Saw");
                    var rim=new Shapes();
                    rim.Band(Vector3.zero,-.042f,.042f,.37f,.37f,0x1ff5642,-1,36);
                    rings[i]=new AttackCue(Part("Rim"+i,light,rim),signal,coral,.38f,.38f,3,1.9f);
                    rings[i].Anchor.localRotation=Quaternion.Euler(0,0,90);
                }
                if(index==2)
                {
                    var mounts=Node("Emitters"+i,route);
                    for(int end=-1;end<=1;end+=2)
                    {
                        var lens=Model("Emitter",mounts,"Lens"+end);
                        lens.localPosition=Vector3.forward*(end*2.64f);
                        lens.localRotation=Quaternion.LookRotation(-end*Vector3.forward);
                    }
                    charge[i]=new AttackCue(Block("Light"+i,route,0x18d2644),signal,jade,.5f,.5f,0,.75f);
                    beams[i]=new AttackCue(Block("Live"+i,route,0x1ff1755),signal,jade,.5f,.5f,7);
                }
            }
            if(index==1)
            {
                Model("Bar",carrier,"Bar");
                var edge=new Shapes();
                edge.Band(Vector3.zero,-.156f,.156f,.146f,.146f,0x1ff9836,-1,48);
                for(int side=-1;side<=1;side+=2)
                {
                    var pulse=Part("Pulse",light,edge);
                    edges[(side+1)/2]=new AttackCue(pulse,signal,amber,.15f,.15f,3,2);
                    pulse.localPosition=Vector3.right*side*2.52f;
                    pulse.localRotation=Quaternion.Euler(0,0,90);
                }
                var sparks=new Shapes();
                for(int n=0;n<26;n++)sparks.Stone(new(n*.2f-2.5f,.06f*(n%6),.17f*(n%5-2)),.036f,.18f,0x1ffc870);
                Part("Sparks",carrier,sparks,glow);
            }
            hazardSkins[index]=player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            player.gameObject.SetActive(false);
            return player;
        }
        public void Draw(Round s,float now,int actor)
        {
            if(level!=s.level)
            {
                level=s.level;transition.To(worlds[level]);
            }
            transition.Sample(s.phase==Phase.Transfer?Mathf.InverseLerp(s.since,s.until,now):1);
            if(level==0 || live.Count>0) Meadow(s,now);
            if(level==1)
            {
                scenery[1].SetFloat("_Active",s.phase==Phase.Passage?Mathf.SmoothStep(0,1,(now-s.since)/.55f):0);
                Passage(s,now);
            }
            if(level==2) Mountains(s,now);
            Display(s,now,actor);
        }

        MotionPlayer Borrow(Species kind)
        {
            int index=(int)kind;
            if(spare[index].Count>0)
            {
                var item=spare[index].Pop();
                item.gameObject.SetActive(true);return item;
            }
            var player=Node(bugs[index],worlds[0].transform).gameObject.AddComponent<MotionPlayer>();
            var body=Model(bugs[index],Node("Route",player.transform),"Body");
            var flash=new Shapes();
            flash.Oval(Vector3.zero,new(.31f,.22f,.43f),0x166482b,8,4);
            Part("Flash",body,flash,glow);
            if(kind==Species.Beetle)protection[player]=Model("Shell",body,"Shell").gameObject;
            else
            {
                // Additive blue bands leave the silhouette and attack animation readable.
                // All pooled insects share the same mesh, shader and animation hierarchy.
                var shield=new Shapes();
                if(!library.ContainsKey("Barrier"))
                {
                    shield.Oval(Vector3.zero,new(.39f,.27f,.47f),0x1052b40,20,8);
                    for(int i=-1;i<=1;i++)
                    {
                        float y=i*.175f,r=i==0?.39f:.30f;
                        shield.Band(Vector3.zero,y-.024f,y,r,r,0,0x125ceff,24,1.21f);
                        shield.Band(Vector3.zero,y,y+.024f,r,r,0x125ceff,0,24,1.21f);
                    }
                }
                protection[player]=Part("Barrier",body,shield,glow).gameObject;
            }
            return player;
        }

        static float Flinch(float elapsed)=>Mathf.Sin(elapsed*61)*Mathf.Clamp01(1-elapsed/.22f);
        void Meadow(Round s,float now)
        {
            crystal.gameObject.SetActive(s.crystal>0);
            prism.Play("Levitate",now%12);
            retired.Clear();
            foreach(var pair in live)
            {
                bool found=false;
                foreach(var b in s.insects)if(b.id==pair.Key){found=true;break;}
                if(!found)retired.Add(pair.Key);
            }
            foreach(int id in retired)
            {
                var item=live[id];
                item.gameObject.SetActive(false);
                spare[System.Array.IndexOf(bugs,item.name)].Push(item);
                live.Remove(id);
            }
            foreach(var b in s.insects)
            {
                if(!live.TryGetValue(b.id,out var unit))live[b.id]=unit=Borrow(b.kind);
                int i=(int)b.kind;
                var bugPosition=b.At(now);
                unit.Route(bugPosition,Quaternion.LookRotation(b.to-b.from),Flinch(now-b.struck)*(b.armourHit?14:8),b.ModelScale);
                unit.InsectPose(b,bugPosition,now);
                var cover=protection[unit];
                bool show=b.kind==Species.Beetle?b.shell>0:b.Barrier;
                if(cover.activeSelf!=show)cover.SetActive(show);
                if(b.death>=0)unit.Play("Overturn",now-b.death);
                else if(now>=b.Ready)unit.Play(bites[i],now-b.Ready,b.start,b.id,authority,now);
                else
                {
                    float elapsed=now-b.start;
                    float cycle=b.kind switch{Species.Roach=>.74f,Species.Wasp=>.48f,Species.Beetle=>.96f,_=>.24f};
                    if(b.kind==Species.Beetle && b.shell==0)elapsed*=1.75f;
                    if(b.kind==Species.Ant)elapsed+=Mathf.Repeat(b.id*.618034f,1)*cycle;
                    unit.Play(bugs[i],elapsed%cycle);
                }
            }
        }

        // All LODs use Mill. Switch back to depth-writing opaque rendering
        // once materialisation ends. No material allocations during a wave.
        void FadeHazard(int index,float value)
        {
            float old=visibility[index];
            if(value==old)return;
            visibility[index]=value;
            evaporation.SetFloat("_FadeProgress",value);
            evaporation.SetColor("_Rim",index==0?coral:index==1?amber:jade);
            foreach(var skin in hazardSkins[index])
            {
                if((old==1)!=(value==1))skin.sharedMaterial=value==1?mill:vapour;
                skin.SetPropertyBlock(value==1?null:evaporation);
            }
        }

        int configuredRun=-1;
        float configuredSince=-1;
        void Passage(Round s,float now)
        {
            bool fresh=configuredRun!=s.run || configuredSince!=s.since;
            configuredRun=s.run;configuredSince=s.since;
            for(int i=0;i<3;i++)
            {
                int bit=1<<i;
                var motion=hazards[i];
                float elapsed=now-s.Launch(bit);
                float duration=s.Travel(bit);
                bool show=s.phase==Phase.Passage && (s.mask&bit)!=0 && elapsed>=-Round.Warning && elapsed<duration+Round.Dissolve;
                if(!show){motion.gameObject.SetActive(false);continue;}
                float amount=Round.Visibility(elapsed,duration);
                FadeHazard(i,amount);
                for(int j=0;j<2;j++)
                {
                    guides[2*i+j].Sample(elapsed,-Round.Warning,duration,.5f,Round.Dissolve,s.Front(bit,now));
                    if(i==0)rings[j].Sample(elapsed,-Round.Warning,0,.48f,.4f);
                    if(i==1)
                    {
                        edges[j].Sample(elapsed,-Round.Warning,0,.48f,.4f);
                        duck[j].Sample(elapsed,-Round.Warning+.04f,duration-.28f,.48f,.32f);
                    }
                    if(i==2)
                    {
                        charge[j].Sample(elapsed,-Round.Warning,-.21f,.47f,.33f);
                        beams[j].Sample(elapsed,-.21f,duration,.21f,Round.Dissolve);
                    }
                }
                if(fresh || !motion.gameObject.activeSelf)
                {
                    motion.gameObject.SetActive(true);
                    motion.Route(Vector3.zero,Quaternion.LookRotation(s.Approach(bit)));
                    var route=motion.transform.Find("Route");
                    for(int j=0;j<2;j++)
                    {
                        float x=i==1?(j*2-1)*2.31f:s.LaneCenter(bit,j);
                        guides[2*i+j].Anchor.localPosition=new(x,.021f,0);
                        if(i==0)
                        {
                            route.Find("Carrier/Hub"+j).localPosition=new(x,0,0);
                            route.Find("Carrier/Glow/Rim"+j).localPosition=new(x,0,0);
                        }
                        if(i==2)
                        {
                            route.Find("Emitters"+j).localPosition=new(x,1.04f,0);
                            route.Find("Light"+j).localPosition=new(x,1.04f,0);
                            route.Find("Live"+j).localPosition=new(x,1.04f,0);
                        }
                    }

                }
                float clock=elapsed<0?1+elapsed/Round.Warning:elapsed<duration?1+elapsed/duration:2+elapsed-duration;
                motion.Play(hazardsKeys[i],clock,s.since,bit,authority,now);
                if(i!=0)continue;


                foreach(var disc in discs)
                    disc.localRotation=Quaternion.Euler(now*470,0,0)*Quaternion.Euler(0,0,90);
            }
        }

        void Mountains(Round s,float now)
        {
            var pos=s.Giant(now);
            var face=Quaternion.LookRotation(-pos);
            bool wind=s.phase==Phase.Windup,impact=s.phase==Phase.Impact;
            float u=Mathf.InverseLerp(s.since,s.until,now);
            if(modelScale!=s.giantScale)
            {
                modelScale=s.giantScale;
                density.SetFloat("_Metres",modelScale);
                foreach(var skin in plates)skin.SetPropertyBlock(density);
            }
            giant.Route(pos,face,Flinch(now-s.bossHit)*4,modelScale);
            giant.Wave(s,now);
            giant.Aim(Quaternion.Inverse(face)*s.target,s.attack,s.Orbit,now-s.bossHit,s.phase==Phase.Patrol?u:-1);
            core.gameObject.SetActive(s.phase==Phase.Exposed);
            if(wind || impact)
            {
                float t=wind?Mathf.Min(1.001f,(now-s.since)/s.windDuration):1+now-s.since;
                giant.Play(actions[s.attack],t,s.windStart,s.attack,authority,now);
                if(authority!=null && wind && s.attack==0 && s.phase==Phase.Impact)
                    s.mouthOrigin=root.InverseTransformPoint(mouth.Anchor.position);
            }
            else if(s.phase==Phase.Patrol)giant.Play("Patrol",2.4f*u);
            else if(s.phase==Phase.Recover)giant.Play("Open",.38f*u);
            else if(s.phase==Phase.Exposed)giant.Play("Open",.38f+2.62f*u);
            else if(s.phase==Phase.Won)giant.Play("Collapse",now-s.since);
            else giant.Play("Rest",now%2.4f);

            if(authority!=null && s.phase==Phase.Exposed)s.chestPose=core.position;
            bool active=wind || impact;
            if(active && lastCue!=s.windStart)
            {
                lastCue=s.windStart;
                warnings[s.attack].Anchor.SetPositionAndRotation(
                    (s.attack==0?s.WaveCenter:s.target)+Vector3.up*.032f,s.attack==0?Quaternion.LookRotation(s.WaveAxis):face);
                if(s.attack==2)sweepArc.Anchor.SetPositionAndRotation(s.target,face);
            }
            float release=impact?s.since:now;
            for(int i=0;i<4;i++)
                warnings[i].Sample(now,s.windStart,active && i==s.attack?(i==0 && impact?s.until-.3f:release):now-.31f);
            bool roar=active && s.attack==0;
            mouth.Sample(now,s.windStart,roar?release:now-.31f);
            ripple.Sample(now,s.since,roar && impact?s.until-.3f:now-.31f,.18f);
            bool swing=active && s.attack==2;
            sweepArc.Sample(now,s.windStart+.1f,swing?release+.08f:now-.31f,.35f);
            bool sweep=swing && (wind && u>.65f || impact && now-s.since<.24f);
            if(sweep && !sweepTrail.emitting)sweepTrail.Clear();
            sweepTrail.emitting=sweep;
            StepShake(s,now,u);
        }

        void StepShake(Round s,float now,float u)
        {
            // Patrol's two gait cycles have four landings, including the cut to windup.
            if(s.phase==Phase.Patrol)
            {
                int step=Mathf.FloorToInt(u*4);
                if(step>0)
                {
                    lastStep=s.since+step*(s.until-s.since)*.25f;
                    stepSide=(step&1)==0?1:-1;
                }
            }
            else if(s.phase==Phase.Windup)
            {
                lastStep=s.windStart;stepSide=1;
            }
            if(s.phase==Phase.Impact && s.attack==1){lastStep=s.since;stepSide=1;}
            if(s.phase==Phase.Won && now-s.since>=1.38f)
            {
                lastStep=s.since+1.38f;stepSide=1;
            }
            float age=now-lastStep;
            float envelope=Mathf.Clamp01(1-age/.32f);
            float kick=envelope*envelope*Mathf.Sin(age*57)*(s.phase==Phase.Won?2.3f:1);
            tremor.SetVector(Footfall,new Vector4(.026f*stepSide*kick,.086f*kick,0,0));
            mountains.SetPropertyBlock(tremor);
        }

        static readonly string[] seriesNames={"","ВСТРЕЧНЫЙ УДАР","ПЕРЕКРЁСТОК","ЛАЗЕРНЫЙ СТАРТ","ОБРАТНЫЙ ХОД"};

        // Each hazard has its own direction. Only ask for a lateral dodge if
        // the local headset is actually inside the marked lane.
        int PassageThreats(Round s,float now,out int flags)
        {
            flags=0;
            int visible=s.VisibleMask(now);
            var eye=interfaceView.Eye;
            for(int i=0;i<3;i++)
            {
                int bit=1<<i;
                if((visible&bit)==0)continue;
                Vector3 axis=s.Approach(bit);
                if(!s.Incoming(eye.position,bit,now))
                {
                    visible&=~bit;
                    continue;
                }
                var local=eye.InverseTransformDirection(-axis);
                int side=Mathf.Abs(local.x)>Mathf.Abs(local.z)?(local.x>0?3:1):(local.z>0?2:0);
                flags|=side<<(i*2);
                if(s.InLane(eye.position,bit))flags|=bit<<6;
            }
            return visible;
        }

        static string PassageHint(int visible,int flags)
        {
            string hint="";
            for(int i=0;i<3;i++)
            {
                int bit=1<<i;
                if((visible&bit)==0)continue;
                bool danger=(flags&(bit<<6))!=0;
                string what=i==0?"ПИЛЫ":i==1?"БАЛКА":"ЛАЗЕР";
                bool fromSide=(((flags>>(i*2))&3)&1)!=0;
                string action=danger?(bit==2?"ПРИСЯДЬ":fromSide?"ВЫЙДИ ИЗ ПОЛОСЫ":"ШАГ ВБОК"):
                    (bit==2?"НИЖЕ БАЛКИ":"ВНЕ ПОЛОСЫ");
                string color=danger?(i==0?"#FF8066":i==1?"#FFBD55":"#69FFBE"):"#AFE8FA";
                if(hint.Length>0)hint+="\n";
                hint+=$"<color={color}>{what} {sides[(flags>>(i*2))&3]}</color>   •   {action}";
            }
            return hint;
        }

        void Display(Round s,float now,int actor)
        {
            if(!interfaceView.Draw(s,now,crystal,bossHead))return;
            var hud=interfaceView.Status;
            int countdown=Mathf.Max(0,Mathf.CeilToInt(s.until-now));
            var p=s.Find(actor);
            bool damaged=p!=null && now-p.hurt<.45f;
            interfaceView.Guard(s,p,now);
            int incoming=0;
            int visible=p!=null && s.phase==Phase.Passage?PassageThreats(s,now,out incoming):0;
            if(lastSlide==interfaceView.Announcing && hud.text.Length!=0 && lastMask==visible && revision==s.revision && second==countdown && look==incoming && lastHurt==damaged)return;
            lastSlide=interfaceView.Announcing;
            lastMask=visible;
            second=countdown;revision=s.revision;look=incoming;lastHurt=damaged;
            string health=p==null?"":p.hp==0?"   •   ВОССТАНОВЛЕНИЕ":$"   •   HP {p.hp}";
            if(p!=null && s.phase==Phase.Shop){hud.text="";return;}
            if(p!=null && s.level==0)health+=$"   •   {p.points} ОЧК.   •   {p.kills} УБИЙСТВ";
            if(s.phase==Phase.Passage)
            {
                string series=seriesNames[(int)s.formation];
                health+=$"   •   {s.cursor}/{s.seriesCount}"+(series.Length>0?"   •   "+series:"");
            }
            string action=s.phase switch
            {
                Phase.Shop=>$"АРСЕНАЛ   •   {countdown} с",
                Phase.Transfer=>"ПЕРЕНОС",
                Phase.Prepare=>(p==null?"СТАРТ ЧЕРЕЗ":level==0?"ЗАЩИТИ КРИСТАЛЛ":level==1?"УКЛОНЯЙСЯ":"ЦЕЛЬСЯ В ГРУДЬ")+$"   {countdown}",
                Phase.Defence=>p!=null && lastSlide?"ЗАЩИТИ КРИСТАЛЛ":$"ВОЛНА  {s.wave+1} / {s.waveCount}",
                Phase.Passage=>p!=null && visible==0 && lastSlide?"УКЛОНЯЙСЯ":visible==0?$"ВОЛНА  {s.wave+1} / {s.waveCount}":
                    PassageHint(visible,incoming),
                Phase.Retry=>$"ПОВТОР ЧЕРЕЗ  {countdown}",
                Phase.Windup or Phase.Impact=>attacks[s.attack],
                Phase.Recover=>p==null?"ВОССТАНОВЛЕНИЕ":"ПРИГОТОВЬСЯ",
                Phase.Exposed=>p==null?$"БОСС УЯЗВИМ   •   {countdown} с":$"СТРЕЛЯЙ В ГРУДЬ   •   {countdown} с",
                Phase.Won=>"ПОБЕДА",
                _=>"УКЛОНЯЙСЯ"
            };
            hud.color=s.phase==Phase.Windup || damaged?new Color(1,.55f,.37f):Color.white;
            hud.text=$"<size=33>{names[level]}{health}</size>\n{action}";
        }
        public void Dispose()
        {
            interfaceView.Dispose();
            foreach(var m in library.Values)Object.Destroy(m);
            Object.Destroy(vapour);
            Object.Destroy(signal);Object.Destroy(noise);
            Object.Destroy(glow);
            Object.Destroy(detail);
            foreach(var mat in scenery)Object.Destroy(mat);
            Object.Destroy(solid);Object.Destroy(gate);Object.Destroy(fog);
            if(root)Object.Destroy(root.gameObject);
        }
    }
}
