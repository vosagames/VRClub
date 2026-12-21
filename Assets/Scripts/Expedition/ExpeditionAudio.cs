using UnityEngine;
using UnityEngine.Audio;
using System.Collections.Generic;

namespace VRClub.Expedition
{
    // Scene-owned bounded voice pool. Higher ranks win. Only interface and
    // score use the head-locked bus. Movement is driven by the room clock.
    public sealed class ExpeditionAudio : MonoBehaviour
    {
        [System.Serializable] class Options
        {
            public int voices=24;
            public float masterGain=.8f;
            public bool spatialize=true,haptics=true;
        }
        public static ExpeditionAudio Current {get;private set;}
        public static ExpeditionAudio Ensure()
        {
            if(!Current)new GameObject("Expedition audio").AddComponent<ExpeditionAudio>();
            return Current;
        }
        enum Bus {SFX,Enemies,Environment,UI,Music}
        sealed class Voice
        {
            public AudioSource source;
            public int id,rank,frame;
            public float gain,target;
            public bool busy;
        }
        Options config;
        Voice[] voices;
        readonly Dictionary<string,AudioClip> clips=new();
        readonly AudioMixerGroup[] groups=new AudioMixerGroup[5];
        AudioReverbZone zone;
        bool spatial;
        int frame,variant;
        readonly string[] beds={"Meadow","Grid","Peaks"},steps={"Grass","Deck","Rock"};
        readonly string[] bugs={"Roach","Wasp","Beetle","Ant"};
        readonly string[] winds={"Inhale","Lift","Draw","Palms"},hits={"Roar","Stomp","Arc","Clap"};
        void Awake()
        {
            if(Current && Current!=this){Destroy(gameObject);return;}
            Current=this;
            config=JsonUtility.FromJson<Options>(Resources.Load<TextAsset>("Expedition/AudioSettings").text);
            spatial=config.spatialize && !string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName());
            var mix=Resources.Load<AudioMixer>("Expedition/ExpeditionMix");
            for(int i=0;i<groups.Length;i++)groups[i]=mix.FindMatchingGroups(((Bus)i).ToString())[0];
            foreach(var c in Resources.LoadAll<AudioClip>("Expedition/Audio"))clips.Add(c.name,c);
            voices=new Voice[Mathf.Clamp(config.voices,4,32)];
            for(int i=0;i<voices.Length;i++)
            {
                var src=new GameObject("Voice "+i).AddComponent<AudioSource>();
                src.transform.SetParent(transform,false);
                src.playOnAwake=false;src.rolloffMode=AudioRolloffMode.Linear;
                src.velocityUpdateMode=AudioVelocityUpdateMode.Dynamic;
                voices[i]=new Voice{source=src};
            }
            zone=gameObject.AddComponent<AudioReverbZone>();
            zone.minDistance=12;zone.maxDistance=20;zone.reverbPreset=AudioReverbPreset.Room;
        }
        void OnDestroy(){if(Current==this)Current=null;}
        static void Stop(Voice v){v.source.Stop();v.busy=false;v.id=0;v.target=v.gain=0;}
        Voice Play(string key,Vector3 pos,float gain,int rank,Bus bus=Bus.Enemies,int id=0,float pitch=1,float age=0,bool doppler=false)
        {
            if(!clips.TryGetValue(key,out var clip))return null;
            if((id==0 && age>=clip.length/pitch) || (id!=0 && gain<=0))return null;
            Voice slot=null;
            foreach(var v in voices)
            {
                if(id!=0 && v.busy && v.id==id && v.source.clip==clip)
                {
                    v.source.transform.position=pos;v.target=gain;v.source.pitch=pitch;v.frame=frame;
                    return v;
                }
                if(slot==null || (slot.busy && (!v.busy || v.rank<slot.rank)))slot=v;
            }
            if(slot.busy && slot.rank>=rank)return null;
            if(slot.busy)Stop(slot);
            var s=slot.source;
            slot.busy=true;slot.id=id;slot.frame=frame;slot.rank=rank;
            slot.target=gain;slot.gain=id==0?gain:0;
            bool world=bus!=Bus.UI && bus!=Bus.Music;
            s.outputAudioMixerGroup=groups[(int)bus];s.priority=255-rank;
            s.spatialBlend=world?1:0;s.spatialize=world && spatial;
            s.minDistance=bus==Bus.Enemies?2:1;s.maxDistance=bus==Bus.SFX?11:bus==Bus.Environment?26:18;
            s.reverbZoneMix=world?(bus==Bus.Enemies?.55f:.28f):0;
            s.dopplerLevel=doppler?1.8f:0;s.pitch=pitch;
            s.transform.position=pos;s.clip=clip;s.loop=id!=0;
            s.volume=Mathf.Min(.44f,slot.gain)*Mathf.Clamp01(config.masterGain);
            s.time=Mathf.Repeat(Mathf.Max(0,age)*pitch,clip.length);
            s.Play();
            return slot;
        }
        void LateUpdate()
        {
            float sum=0;
            foreach(var v in voices)
            {
                if(!v.busy)continue;
                if(v.id==0){if(!v.source.isPlaying){Stop(v);continue;}}
                else
                {
                    if(v.frame!=frame)v.target=0;
                    v.gain=Mathf.MoveTowards(v.gain,v.target,Time.unscaledDeltaTime*1.5f);
                    if(v.target==0 && v.gain<=0){Stop(v);continue;}
                }
                sum+=v.gain*v.gain;
            }
            // Reserve transient headroom before the SFX and master compressors.
            float trim=Mathf.Clamp01(config.masterGain)/Mathf.Max(1,Mathf.Sqrt(sum)*1.42f);
            foreach(var v in voices)if(v.busy)v.source.volume=Mathf.Min(.44f,v.gain)*trim;
            frame++;
        }
        string Pick(string key,int count=3)=>key+(variant++%count);
        public void Notify(string name)=>Play(name,default,.16f,150,Bus.UI,0,.97f+.025f*(variant++%3));
        internal void Weapon(int family,int actor,bool left,Vector3 position)
        {
            float pitch=left?1.06f:1;
            if(family==2)
                Play("ArcDrive",position,.103f,155,Bus.SFX,300000+actor*2+(left?1:0),pitch);
            else Play(family==0?"IonPulse":"SolarBurst",position,family==0?.155f:.205f,155,Bus.SFX,0,pitch);
        }

        public void Gun(Vector3 position)=>Play(Pick("Shot"),position,.19f,155,Bus.SFX);
        void Marker(int id,string key,Vector3 pos,float t,float envelope)
        {
            Play(key,pos,.066f*Mathf.Clamp01(envelope)*(.93f+.07f*Mathf.Sin(8*t)),88,Bus.SFX,id);
        }
        sealed class Trail {public Vector3 last;public float distance;public float hurt=-5,guardEnd=-1,deflected=-1;public int charge=Member.FullGuard;}
        readonly Dictionary<int,Trail> walkers=new();
        void Walk(Round s,int local)
        {
            foreach(var member in s.players)
            {
                if(!walkers.TryGetValue(member.actor,out var track))
                    walkers[member.actor]=track=new Trail{hurt=member.hurt};
                if(member.actor==local && member.hurt>track.hurt)Notify("Notice");
                if(member.actor==local && s.level==1 && s.phase==Phase.Passage)
                {
                    if(member.guardEnd>track.guardEnd)Notify("GuardOn");
                    if(member.deflected>track.deflected)Notify("GuardBlock");
                    if(member.charge==Member.FullGuard && track.charge<Member.FullGuard)Notify("Confirm");
                }
                track.hurt=member.hurt;
                track.guardEnd=member.guardEnd;
                track.deflected=member.deflected;
                track.charge=member.charge;
                if(!ArenaAudioHooks.Eye(member.actor,local,out var eye))continue;
                var floor=Round.Flat(eye);
                float stride=(floor-track.last).magnitude;
                track.last=floor;
                if(member.hp<=0 || stride>.55f || stride<.0015f)continue;
                track.distance+=stride;
                if(track.distance<.64f)continue;
                track.distance=0;
                Play(Pick(steps[s.level]),floor,.096f,45,Bus.SFX);
            }
        }
        int level=-1,epoch,wave=-1,lastCrystal,pattern=-1,stageBits,lastBeat;
        float since=-1,lastHit=-5;
        Phase phase;
        public void Sample(Round s,float now,int actor)
        {
            bool reset=level!=s.level || epoch!=s.epoch || (s.phase==Phase.Transfer && since!=s.since);
            if(reset)
            {
                level=s.level;epoch=s.epoch;wave=-1;pattern=-1;lastCrystal=s.crystal;lastHit=s.bossHit;
                trails.Clear();walkers.Clear();
                foreach(var v in voices)if(v.busy && v.id==0)Stop(v);
                zone.reverbPreset=level==0?AudioReverbPreset.Plain:level==1?AudioReverbPreset.Room:AudioReverbPreset.Mountains;
            }
            bool changed=reset || since!=s.since || phase!=s.phase;
            float age=now-s.since;
            if(changed && age<.48f)
            {
                if(s.phase==Phase.Transfer)Play("Start",default,.21f,140,Bus.Music);
                if(s.phase==Phase.Prepare)Notify("Confirm");
                if(s.phase==Phase.Won)Play("Win",default,.23f,180,Bus.Music);
                if(s.phase==Phase.Retry)Play("Retry",default,.2f,145,Bus.Music);
                if((s.phase==Phase.Defence || s.phase==Phase.Passage) && wave!=s.wave)
                {wave=s.wave;Notify("Round");}
            }
            phase=s.phase;since=s.since;
            Play(beds[level],new Vector3(-3,2,5),.17f,55,Bus.Environment,1,1,now);
            Walk(s,actor);
            if(level==0)Meadow(s,now);
            if(level==1 && phase==Phase.Passage)Passage(s,now,changed);
            if(level==2)Mountain(s,now,age,changed);
        }
        sealed class BugState {public float struck=-1;public bool warn,dead;}
        readonly Dictionary<int,BugState> trails=new();
        readonly List<int> remove=new();
        void Meadow(Round s,float now)
        {
            var crystal=Vector3.up*1.1f;
            if(s.crystal<lastCrystal)
            {
                Play(s.crystal==0?"Shatter":Pick("Crystal"),crystal,.29f,190,Bus.SFX);
                if(s.crystal>0)Play(Pick("Fracture"),crystal,.21f*(1-s.crystal/(float)s.crystalMax),110,Bus.SFX);
            }
            lastCrystal=s.crystal;
            if(s.crystal>0 && s.crystal*3<=s.crystalMax)Play("Critical",crystal,.128f,122,Bus.SFX,2);
            remove.Clear();
            foreach(var pair in trails)remove.Add(pair.Key);
            float swarm=-1;
            foreach(var b in s.insects)
            {
                remove.Remove(b.id);
                var p=b.At(now);
                string key=bugs[(int)b.kind];
                bool group=b.kind==Species.Ant;
                bool leader=!group || swarm!=b.start;
                if(group && b.death<0)swarm=b.start;
                if(!trails.TryGetValue(b.id,out var mem))
                {
                    trails.Add(b.id,mem=new BugState());
                    if(leader && now-b.start<.23f)Play("Entry",p,.096f,42);
                }
                if(b.struck>mem.struck)
                {
                    mem.struck=b.struck;
                    if(now-b.struck<.3f)
                        Play(b.armourHit?(b.shell==0?Pick("Break",2):Pick("Plate")):Pick("Shell"),p,b.death>=0?.22f:.155f,143);
                }
                if(b.death>=0)
                {
                    if(!mem.dead && now-b.death<.34f)
                    {
                        bool contact=b.death>=b.Impact-.003f && b.struck!=b.death;
                        Play(contact?Pick(key+"Hit",2):Pick(key+"End"),p,group?.105f:.21f,contact?181:139);
                        if(leader && !group)Play("Leave",p,.048f,30);
                    }
                    mem.dead=true;continue;
                }
                if(!leader)continue;
                float a=now-b.Ready;
                if(a>=0 && !mem.warn)
                {
                    mem.warn=true;
                    if(a<.68f)Play(key+"Warn",p,.235f,203,Bus.Enemies,0,1,a);
                }
                if(a>=0)Marker(20000+b.id,"Marker",p,a,Mathf.Min(a/.32f,(.75f-a)/.2f));
                float speed=b.kind==Species.Beetle && b.shell==0?1.75f:1;
                Play(key,p,(b.kind==Species.Wasp?.128f:.106f)*Mathf.Clamp01(-a/.16f),92,Bus.Enemies,10000+b.id,speed,now-b.start);
            }
            foreach(int id in remove)trails.Remove(id);
        }
        bool Once(int flag)
        {
            if((stageBits&flag)!=0)return false;
            stageBits|=flag;return true;
        }
        void Passage(Round s,float now,bool changed)
        {
            if(changed || pattern!=s.run){stageBits=0;pattern=s.run;}
            for(int i=0;i<3;i++)
            {
                int bit=1<<i;
                if((s.mask&bit)==0)continue;
                float t=now-s.Launch(bit),end=t-s.Travel(bit);
                if(t< -Round.Warning || end>Round.Dissolve)continue;
                var forward=s.Approach(bit);
                var lateral=Vector3.Cross(Vector3.up,forward);
                var center=forward*s.Front(bit,now);
                float fade=Round.Visibility(t,s.Travel(bit));
                bool warn=t>=-1.2f && Once(bit) && t<-.08f;
                bool fire=(s.triggered&bit)!=0 && Once(bit<<4) && t<.35f;
                bool off=end>=0 && Once(bit<<8) && end<.25f;
                for(int j=0;j<(i==1?1:2);j++)
                {
                    var lane=lateral*s.LaneCenter(bit,j);
                    var p=i==0?center+lane+Vector3.up*.29f:i==1?center+Vector3.up*1.51f:lane+Vector3.up*1.04f;
                    Marker(40+i*2+j,i==2?"Ion":"Marker",p,t,fade);
                    if(i==0)
                    {
                        Play("Motor",p,.137f*fade,136,Bus.SFX,10+j,1,t+Round.Warning,true);
                        Play("Rotor",p,.089f*fade,116,Bus.SFX,12+j,1,t+Round.Warning,true);
                        if(warn)Play("Spin",p,.185f,215,Bus.SFX,0,1,t+1.2f);
                    }
                    if(i==1)
                    {
                        Play("Girder",p,.23f*fade,171,Bus.SFX,14,1,t+Round.Warning,true);
                        if(end>=-.32f && Once(4096))Play("Drop",p,.23f,174,Bus.SFX,0,1,end+.32f);
                        if(end>=.18f && Once(8192))Play(Pick("Metal",2),center,.285f,201,Bus.SFX);
                    }
                    if(i==2)
                    {
                        if(warn)Play("Charge",p-forward*2.6f,.195f,216,Bus.SFX,0,1,t+1.2f);
                        if(fire)Play("Beam",p,.26f,223,Bus.SFX,0,1,t);
                        if(off)Play("Off",p,.14f,142,Bus.SFX);
                    }
                }
            }
        }
        void Mountain(Round s,float now,float age,bool changed)
        {
            Vector3 body=s.Giant(now),chest=body+Vector3.up*(3.3f*s.giantScale);
            var side=Vector3.Cross(Vector3.up,s.Radial);
            if(s.bossHit>lastHit && now-s.bossHit<.26f)Play(Pick("Stone"),s.Core,.285f,168);
            lastHit=s.bossHit;
            if(phase==Phase.Won)
            {
                if(changed && age<3.6f)Play("Fall",body,.436f,239,Bus.Enemies,0,1,age);
                return;
            }
            bool tired=phase==Phase.Recover || phase==Phase.Exposed;
            Play(tired?"Pant":"Breath",chest,tired?.32f:.16f,103,Bus.Enemies,21);
            Play("Slabs",body,tired?.13f:.092f,72,Bus.Enemies,22);
            if(phase==Phase.Patrol)
            {
                int beat=Mathf.FloorToInt(4*age/(s.until-s.since));
                if(changed)lastBeat=beat;
                if(beat>lastBeat){Stride(body,side,beat);lastBeat=beat;}
            }
            if(phase!=Phase.Windup && phase!=Phase.Impact)return;
            int attack=s.attack;
            bool wind=phase==Phase.Windup;
            var target=attack==0?chest:s.target;
            Marker(23,"Pulse",target,now,wind?(now-s.windStart)/.4f:1-age/.3f);
            if(changed && wind && age<s.windDuration)
            {
                if(age<.2f)Stride(body,side,4);
                Play(winds[attack],attack==0?chest:body,.37f,230,Bus.Enemies,0,1,age);
            }
            if(!wind && changed && age<.42f)
            {
                Play(hits[attack],attack==0?s.mouthOrigin:target,.395f,244,Bus.Enemies,0,1,age);
                if(attack==1 && config.haptics)ArenaAudioHooks.Rumble(.25f);
            }
            if(!wind && attack==0)
                Play("Pressure",s.WavePosition(now),.214f*Mathf.Clamp01((s.until-now)/.3f),207,Bus.Enemies,25,1,age,true);
            if(attack==2)
            {
                float u=wind?age/s.windDuration:1+age;
                float arc=Mathf.SmoothStep(0,1,(u-.79f)/.42f);
                var hand=s.target+side*(2.65f-5.3f*arc)+Vector3.up*1.57f;
                if(u>.61f && u<1.42f)Play("Pressure",hand,.15f*Mathf.Sin(Mathf.PI*(u-.61f)/.81f),191,Bus.Enemies,26,1.47f,0,true);
            }
        }
        void Stride(Vector3 p,Vector3 side,int beat)
        {
            Play(Pick("Stride"),p+side*((beat%2==0?-1:1)*.94f),.345f,178);
            if(config.haptics)ArenaAudioHooks.Rumble(.095f);
        }
    }
}

