using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRClub.Expedition
{
    // A scene-owned channel on the existing RoomHandler.
    [DisallowMultipleComponent]
    public sealed class ExpeditionDirector : MonoBehaviourPunCallbacks
    {
        const int Channel=918;
        public static ExpeditionDirector Current { get; private set; }
        ExpeditionRules master;
        Round state;
        ExpeditionView view;
        ExpeditionAudio sound;
        float retry, nextSend;
        bool initialized;
        float Now => unchecked(PhotonNetwork.ServerTimestamp-state.epoch)*.001f;

        void Awake()
        {
            if (PhotonView.Find(Channel)!=null)
            {
                Debug.LogError("[Expedition] Scene PhotonView 918 is occupied.");
                enabled=false;
                return;
            }
            var pv=gameObject.AddComponent<PhotonView>();
            pv.Synchronization=ViewSynchronization.Off;
            pv.ViewID=Channel;
            Current=this;
        }

        static Rules ReadRules()
        {
            var fallback=JsonUtility.FromJson<Rules>(Resources.Load<TextAsset>("Expedition/Expedition").text);
            fallback.Validate();
            if(!PhotonNetwork.IsMasterClient) return fallback;
            var path=System.IO.Path.Combine(Application.persistentDataPath,"Expedition.json");
            if(!System.IO.File.Exists(path)) return fallback;
            try
            {
                var custom=JsonUtility.FromJson<Rules>(System.IO.File.ReadAllText(path));
                custom.Validate();
                Debug.Log("[Expedition] Loaded "+path);
                return custom;
            }
            catch(System.Exception ex)
            {
                Debug.LogWarning("[Expedition] Invalid override, using packaged rules. "+ex.Message);
                return fallback;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static readonly int StageGrade=Shader.PropertyToID("_VRClubStageGrade");
#else
        Volume grading;
        VolumeProfile profile;
        ColorAdjustments tone;
#endif
        UniversalAdditionalCameraData gradedCamera;
        bool originalPost;
        int gradedLevel=-1;
        float gradeStart,gradeEnd;
        Vector3 gradeFrom,gradeTarget,displayedGrade;

        // Exposure (EV), contrast and saturation all follow the same room clock.
        static Vector3 Palette(int level)=>level switch
        {
            0=>new Vector3(.32f,5,5),
            1=>new Vector3(-.38f,9,-7),
            _=>new Vector3(.02f,5,-2)
        };

        Vector3 SampleGrade(float now)
        {
            float progress=Mathf.InverseLerp(gradeStart,gradeEnd,now);
            return Vector3.Lerp(gradeFrom,gradeTarget,Mathf.SmoothStep(0,1,progress));
        }

        void Grade(Round round,float now)
        {
            if(!gradedCamera || !gradedCamera.isActiveAndEnabled)
            {
                var cam=Camera.main;
                if(!cam)cam=Object.FindFirstObjectByType<Camera>();
                if(!cam)return;
                if(gradedCamera)gradedCamera.renderPostProcessing=originalPost;
                gradedCamera=cam.GetUniversalAdditionalCameraData();
                originalPost=gradedCamera.renderPostProcessing;
#if UNITY_ANDROID && !UNITY_EDITOR
                // Keep the XR camera off the fullscreen LUT path. Grade only world materials.
                gradedCamera.renderPostProcessing=false;
                Debug.Log($"[VRClub/PICO] Material grading on {cam.name}, camera post off");
#else
                gradedCamera.renderPostProcessing=true;
#endif
            }
#if !UNITY_ANDROID || UNITY_EDITOR
            if(!grading)
            {
                var node=new GameObject("Expedition color");
                node.transform.SetParent(transform,false);
                grading=node.AddComponent<Volume>();
                grading.isGlobal=true;
                grading.priority=50;
                profile=ScriptableObject.CreateInstance<VolumeProfile>();
                tone=profile.Add<ColorAdjustments>(false);
                grading.sharedProfile=profile;
            }
#endif
            bool transfer=round.phase==Phase.Transfer;
            bool changed=gradedLevel!=round.level || (transfer && gradeStart!=round.since);
            if(!changed && gradeEnd==gradeStart)return;
            if(changed)
            {
                // A new simulator jump may interrupt a blend. Begin at the
                // displayed values so the previous destination never flashes.
                gradeFrom=displayedGrade;
                gradedLevel=round.level;
                gradeTarget=Palette(gradedLevel);
                gradeStart=round.since;
                gradeEnd=transfer?round.until:gradeStart;
            }
            bool finished=!transfer || now>=gradeEnd;
            Vector3 grade=finished?gradeTarget:SampleGrade(now);
            displayedGrade=grade;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Store deltas so a zero vector leaves previews and lobby materials unchanged.
            float contrast=grade.y*.01f;
            Shader.SetGlobalVector(StageGrade,new Vector4(Mathf.Pow(2,grade.x)*(1+contrast)-1,
                -.18f*contrast,grade.z*.01f,0));
#else
            tone.postExposure.Override(grade.x);
            tone.contrast.Override(grade.y);
            tone.saturation.Override(grade.z);
#endif
            if(finished)gradeEnd=gradeStart;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        float roundDeadline;
        int loggedLevel=-1;
#endif
        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            roundDeadline=Time.realtimeSinceStartup+6;
            var pipeline=GraphicsSettings.currentRenderPipeline;
            Debug.Log($"[VRClub/PICO] build={Application.buildGUID} GPU={SystemInfo.graphicsDeviceName} API={SystemInfo.graphicsDeviceVersion} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} pipeline={(pipeline ? pipeline.name : "Built-in")}");
#endif
            var cfg=ReadRules();
            if(PhotonNetwork.IsMasterClient)master=new ExpeditionRules(cfg,PhotonNetwork.ServerTimestamp);
            sound=ExpeditionAudio.Ensure();
            view=new ExpeditionView(transform,master);
            initialized=true;
            if (PhotonNetwork.IsMasterClient)
            {
                state=master.S;
                foreach (var player in PhotonNetwork.PlayerListOthers) master.Add(player.ActorNumber);
                Publish();
                // AutomaticallySyncScene has already set the room level. Admit replacements.
                PhotonNetwork.CurrentRoom.IsOpen=true;
            }
            else
            {
                retry=Time.unscaledTime+1.5f;
                photonView.RPC(nameof(RequestRound),RpcTarget.MasterClient);
            }
        }

        void OnDestroy()
        {
            if(gradedCamera)gradedCamera.renderPostProcessing=originalPost;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Current==this)Shader.SetGlobalVector(StageGrade,Vector4.zero);
#else
            if(grading)Destroy(grading.gameObject);
            if(tone)Destroy(tone);
            if(profile)Destroy(profile);
#endif
            if (Current==this) Current=null;
            view?.Dispose();
        }

        public override void OnPlayerEnteredRoom(Player player)
        {
            master?.Add(player.ActorNumber);
        }
        public override void OnPlayerLeftRoom(Player player)
        {
            master?.Remove(player.ActorNumber);
        }

        void Update()
        {
            if (!initialized || !PhotonNetwork.InRoom) return;
            if (state==null)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if(Time.realtimeSinceStartup>=roundDeadline)
                {
                    roundDeadline=float.PositiveInfinity;
                    Debug.LogWarning("[VRClub/PICO] No round snapshot after 6s. Waiting for host before drawing or animating.");
                }
#endif
                if (Time.unscaledTime>=retry)
                {
                    retry=Time.unscaledTime+1.5f;
                    photonView.RPC(nameof(RequestRound),RpcTarget.MasterClient);
                }
                return;
            }
            float now=Now;
            if (master!=null && PhotonNetwork.IsMasterClient)
            {
                foreach (var p in state.players)
                {
                    p.tracked=PlayerNetwork.TryTrackedEye(p.actor,out p.eye);
                }
                Phase phase=state.phase;
                master.Step(now);
                if (master.dirty && (phase!=state.phase || now>=nextSend)) Publish();
            }
            int previousTriggers=state.triggered;
            bool windingUp=state.phase==Phase.Windup;
            Grade(state,now);
            view.Draw(state,now,PhotonNetwork.LocalPlayer.ActorNumber);
#if UNITY_ANDROID && !UNITY_EDITOR
            if(loggedLevel!=state.level)
            {
                loggedLevel=state.level;
                Debug.Log($"[VRClub/PICO] Draw level={loggedLevel} phase={state.phase} clock={now:F2}");
            }
#endif
            // OpenHitbox fires while evaluating the Animator. Publish the launch
            // position and timestamp together in this frame, even under throttling.
            if(master!=null && PhotonNetwork.IsMasterClient &&
                ((windingUp && state.phase==Phase.Impact) || previousTriggers!=state.triggered))
                Publish();
            sound.Sample(state,now,PhotonNetwork.LocalPlayer.ActorNumber);
        }

        void Publish()
        {
            state.revision++;
            master.dirty=false;
            nextSend=Now+.065f;
            photonView.RPC(nameof(ReceiveRound),RpcTarget.Others,JsonUtility.ToJson(state));
        }

        [PunRPC] void RequestRound(PhotonMessageInfo info)
        {
            if (master==null || info.Sender==null || !PhotonNetwork.IsMasterClient) return;
            master.Add(info.Sender.ActorNumber);
            foreach(var prop in FindObjectsByType<GrabObject>(FindObjectsSortMode.None))
                prop.SyncHolder(info.Sender);
            master.dirty=true;
        }

        [PunRPC] void ReceiveRound(string json,PhotonMessageInfo info)
        {
            if (info.Sender==null || !info.Sender.IsMasterClient || master!=null) return;
            var snapshot=JsonUtility.FromJson<Round>(json);
            if (state==null || snapshot.revision>state.revision) state=snapshot;
        }

        internal bool WeaponsAvailable => state!=null && state.WeaponsAvailable;
        internal bool HasSnapshot => state!=null;

        internal Round State => state;
        internal float Clock => Now;

        internal void Choose(int tier,float stamp)
        {
            if(master!=null) master.Buy(PhotonNetwork.LocalPlayer.ActorNumber,tier,stamp,Now);
            else photonView.RPC(nameof(RequestTier),RpcTarget.MasterClient,tier,stamp);
        }

        [PunRPC] void RequestTier(int tier,float stamp,PhotonMessageInfo info)
        {
            if(master!=null && PhotonNetwork.IsMasterClient && info.Sender!=null)
                master.Buy(info.Sender.ActorNumber,tier,stamp,Now);
        }

        internal void Guard(int run)
        {
            if(master!=null)master.Guard(PhotonNetwork.LocalPlayer.ActorNumber,run,Now);
            else photonView.RPC(nameof(RequestGuard),RpcTarget.MasterClient,run);
        }

        [PunRPC] void RequestGuard(int run,PhotonMessageInfo info)
        {
            if(master!=null && PhotonNetwork.IsMasterClient && info.Sender!=null)
                master.Guard(info.Sender.ActorNumber,run,Now);
        }

        internal void Pulse(Vector3 origin,Vector3 direction,bool left)
        {
            if(master!=null)
            {
                float now=Now;
                master.Shoot(PhotonNetwork.LocalPlayer.ActorNumber,origin,direction,now,now,left);
            }
            else photonView.RPC(nameof(RequestPulse),RpcTarget.MasterClient,origin,direction,left);
        }

        [PunRPC] void RequestPulse(Vector3 origin,Vector3 direction,bool left,PhotonMessageInfo info)
        {
            if(master==null || !PhotonNetwork.IsMasterClient || info.Sender==null)return;
            float age=unchecked(PhotonNetwork.ServerTimestamp-info.SentServerTimestamp)*.001f;
            if(age<-.025f || age>.65f)return;
            float now=Now;
            master.Shoot(info.Sender.ActorNumber,origin,direction,now-Mathf.Max(0,age),now,left);
        }
    }
}
