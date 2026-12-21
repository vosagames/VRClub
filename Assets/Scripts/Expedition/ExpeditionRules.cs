using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRClub.Expedition
{
    [Serializable] public class Rules
    {
        [Serializable] public class Bug { public int hp, damage; public float speed; }
        [Serializable] public class Wave { public int packs, barriers; public string mix; public float interval, hp, speed; }
        [Serializable] public class Lane { public float speed, gap; public string patterns; }
        [Serializable] public class Pattern { public int side, mask; public Formation formation; }
        public static int PatternIndex(char key) => key>='0' && key<='9'?key-'0':
            key>='A' && key<='Z'?10+key-'A':-1;
        public float[] scale;
        public int crystalHP, playerHP, bossHP, bossDamage, obstacleDamage, shieldHP, swarm, shot;
        public float giantHeightMultiplier=4;
        public float respawn, transition, warning, opening;
        public Bug[] bugs;
        public Wave[] waves;
        public Lane[] lanes;
        public Pattern[] presets;
        public float Factor(int players) => scale[Mathf.Clamp(players,1,4)-1];

        public void Validate()
        {
            if (scale.Length!=4 || bugs.Length!=4 || waves.Length<18 || waves.Length%3!=0 || lanes.Length<10 ||
                transition<2 || warning<.5f || warning>1 || opening<=0 || shot<=0 || swarm<2 ||
                bossHP<=0 || playerHP<=0 || crystalHP<=0 || respawn<=0 || shieldHP<=0 ||
                bossDamage<=0 || obstacleDamage<=0 || swarm>8)
                throw new ArgumentException("Invalid expedition settings");
            foreach (var x in scale) if (x<=0) throw new ArgumentException("scale");
            foreach (var b in bugs) if (b.hp<=0 || b.speed<=0 || b.damage<=0) throw new ArgumentException("bugs");
            foreach (var w in waves)
            {
                if (w.packs<1 || w.barriers<0 || w.barriers>w.packs || w.interval<.3f || w.hp<=0 || w.speed<=0 || string.IsNullOrEmpty(w.mix))
                    throw new ArgumentException("waves");
                foreach (var c in w.mix) if (c<'0' || c>'3') throw new ArgumentException("mix");
            }
            foreach (var l in lanes)
            {
                if (l.speed<=0 || l.gap<0 || string.IsNullOrEmpty(l.patterns)) throw new ArgumentException("lanes");
                foreach (var c in l.patterns) if (PatternIndex(c)<0 || PatternIndex(c)>=presets.Length) throw new ArgumentException("patterns");
            }
            foreach (var p in presets) if (p.side<0 || p.side>3 || p.mask<1 || p.mask>7 || (uint)p.formation>4)
                throw new ArgumentException("presets");
        }
    }

    public enum Formation { Standard, Opposed, Cross, LaserFirst, BarFirst }
    public enum Phase { Transfer, Prepare, Defence, Passage, Patrol, Windup, Impact, Exposed, Retry, Won, Recover, Shop }
    public enum Species { Roach, Wasp, Beetle, Ant }

    // Even tiers occupy the right hand, odd tiers add an independent left weapon.
    public static class Arsenal
    {
        public static readonly string[] Names = { "Пистолет", "Два пистолета", "Дробовик", "Два дробовика", "Луч", "Два луча" };
        public static readonly int[] Price = { 0, 130, 315, 595, 960, 1470 };
        public static float Interval(int tier) => (tier/2) switch { 0=>.20f, 1=>.46f, _=>.125f };
        public static int Reward(Species kind) => kind switch {
            Species.Ant=>4, Species.Wasp=>10, Species.Beetle=>20, _=>14 };
        public static int Rays(int tier) => tier/2==1 ? 7 : 1;
        public static Vector3 Direction(Vector3 aim,int ray)
        {
            if(ray==0)return aim;
            var right=Vector3.Cross(Mathf.Abs(aim.y)>.98f?Vector3.right:Vector3.up,aim).normalized;
            var up=Vector3.Cross(aim,right);
            float a=(ray-1)*Mathf.PI/3;
            return (aim+.052f*(right*Mathf.Cos(a)+up*Mathf.Sin(a))).normalized;
        }
    }

    [Serializable] public class Member
    {
        public int actor, hp, points, kills, tier, unlocked;
        public bool ready;
        [NonSerialized] public int startPoints, startKills;
        public float lastLeft=-10;
        public float revive, hurt;
        [NonSerialized] public bool tracked;
        [NonSerialized] public Vector3 eye;
        public float lastShot=-10;
        [NonSerialized] public int touched;
        public bool waveHit;
        public const int FullGuard=3;
        public const float GuardDuration=1.25f;
        public int charge=FullGuard;
        public float guardEnd=-1, deflected=-1;
        [NonSerialized] public bool clean;
        public void ResetGuard()
        {
            charge=FullGuard;guardEnd=deflected=-1;clean=false;
        }
    }

    [Serializable] public class Insect
    {
        public int id, hp, hpMax, shell, shellMax, damage;
        public Species kind;
        public float growth=1;
        public bool Barrier => kind!=Species.Beetle && shell>0 && death<0;
        public float Radius => (kind==Species.Ant?.235f:kind==Species.Wasp?.3f:.42f)*growth;
        public float ModelScale => (kind==Species.Ant?.54f:kind==Species.Roach?1.27f:1)*growth;
        public float start, duration, struck=-1, death=-1;
        public bool armourHit;
        public float Impact => start+duration;
        public float Ready => Impact-.75f;
        public Vector3 from, to;
        public Vector3 At(float now)
        {
            if(death>=0)now=Mathf.Min(now,death);
            float prep=Mathf.Clamp01((now-Ready)/.75f);
            float rush=Mathf.Clamp01((prep-.68f)/.32f);
            float approach=Mathf.Clamp01((now-start)/(duration-.75f));
            float stop=kind==Species.Wasp?.78f:kind==Species.Roach?.81f:.91f;
            float t=stop*approach+(1-stop)*rush*rush;
            if(kind==Species.Wasp)t+=.024f*Mathf.Sin(approach*6*Mathf.PI);
            var p=Vector3.Lerp(from,to,t);
            if (kind==Species.Wasp)
            {
                float fade=Mathf.Sin(t*Mathf.PI);
                p+=Vector3.Cross(Vector3.up,(to-from).normalized)*(.54f*fade*Mathf.Sin(t*12+id));
                p.y+=fade*(.5f+.24f*Mathf.Sin(t*16))+.31f*Mathf.Sin(prep*Mathf.PI);
            }
            return p;
        }
    }

    [Serializable] public class Round
    {
        public int epoch, revision, level, wave, waveCount, cursor, crystal, crystalMax, boss, bossMax, attack, side, mask, run;
        public float since, until, speed, angle, factor, lane, bossHit=-5, windStart, windDuration;
        [NonSerialized] public int armed;
        public int triggered;
        public const float Materialize=.5f, Hold=1f, Warning=Materialize+Hold, Dissolve=.95f;
        public float bias;
        public Formation formation;
        public int seriesCount;
        public Vector3 Approach(int bit)
        {
            if(bit==2)
            {
                if(formation==Formation.Opposed || formation==Formation.BarFirst)return -Direction;
                if(formation==Formation.LaserFirst)return Vector3.Cross(Vector3.up,Direction);
            }
            if(bit==4 && (formation==Formation.Cross || formation==Formation.BarFirst || formation==Formation.LaserFirst))
                return Vector3.Cross(Direction,Vector3.up);
            return Direction;
        }
        public float LaneCenter(int bit,int index) => (index==0?-lane:lane)+(bit==4?-bias:bias);
        public static float Visibility(float elapsed,float duration) =>
            Mathf.SmoothStep(0,1,Mathf.Min((elapsed+Warning)/Materialize,1-(elapsed-duration)/Dissolve));
        public float Launch(int bit)
        {
            float first=since+Warning;
            // Each carrier gets its full warning. In a relay the next warning
            // can overlap the previous crossing, never two active lateral lanes.
            if(formation==Formation.LaserFirst)
                return first+(bit==4?0:bit==1?1.30f:2.25f);
            if(formation==Formation.BarFirst)
                return bit==2?first:bit==1?first+.85f:first+Mathf.Max(Travel(2),.85f+Travel(1))+.6f;
            if(formation==Formation.Cross && bit==4)
                return first+Travel((mask&1)!=0?1:2)+.55f;
            float bar=first+((mask&1)!=0?.75f:0);
            if(bit==1)return first;
            if(bit==2)return bar;
            // The stationary beam covers the entire lane. Let the preceding
            // moving obstacle clear the far edge before charging the laser.
            if((mask&2)!=0)return bar+Travel(2)+Warning;
            if((mask&1)!=0)return first+Travel(1)+Warning;
            return first;
        }
        public int VisibleMask(float now)
        {
            int result=0;
            for(int bit=1;bit<=4;bit*=2)
            {
                if((mask&bit)==0)continue;
                float t=now-Launch(bit);
                if(t>=-Warning && t<Travel(bit))result|=bit;
            }
            return result;
        }
        public bool Incoming(Vector3 eye,int bit,float now)
        {
            if(bit==4)return true;
            return Vector3.Dot(eye,Approach(bit))+(bit==1?.36f:.17f)>=Front(bit,now);
        }

        public bool GuardWindow(Vector3 eye,float now)
        {
            int visible=VisibleMask(now);
            for(int bit=1;bit<=4;bit*=2)
            {
                if((visible&bit)==0 || !Incoming(eye,bit,now) || !InLane(eye,bit))continue;
                float impact=Launch(bit);
                if(bit!=4)impact+=Travel(bit)*Mathf.Clamp01((3.1f+Vector3.Dot(eye,Approach(bit)))/6.2f);
                if(impact-now<Member.GuardDuration-.18f)return true;
            }
            return false;
        }
        public float Travel(int bit) => bit==4?.56f:6.2f/(speed*(bit==1?1:
            formation==Formation.Opposed?.96f:formation==Formation.BarFirst?.91f:.82f));
        public float Front(int bit,float now) => -3.1f+6.2f*Mathf.Clamp01((now-Launch(bit))/Travel(bit));
        public Phase phase;
        public Vector3 target;
        public List<Member> players=new();
        public List<Insect> insects=new();
        public Member Find(int id)
        {
            foreach (var p in players) if (p.actor==id) return p;
            return null;
        }
        public bool WeaponsAvailable => (level==0 || level==2) && phase!=Phase.Transfer && phase!=Phase.Won && phase!=Phase.Shop && phase!=Phase.Retry;
        internal static float Ray(Vector3 origin,Vector3 dir,Vector3 center,float radius)
        {
            var delta=center-origin;
            float d=Vector3.Dot(delta,dir);
            return d>=0 && (delta-dir*d).sqrMagnitude<=radius*radius ? d : float.PositiveInfinity;
        }
        public float Trace(Vector3 origin,Vector3 direction,float now)
        {
            float length=direction.y<-.001f?Mathf.Min(20,-origin.y/direction.y):20;
            if(level==2)length=Mathf.Min(length,Ray(origin,direction,Core,.83f*giantScale));
            foreach(var b in insects)
            {
                if(b.start>now || (b.death>=0 && now-b.death>.12f))continue;
                length=Mathf.Min(length,Ray(origin,direction,b.At(now),b.Radius));
            }
            return Mathf.Max(.02f,length);
        }
        public Vector3 Radial => new(Mathf.Sin(angle),0,Mathf.Cos(angle));
        public Vector3 Direction => side switch {0=>Vector3.forward,1=>Vector3.right,2=>Vector3.back,_=>Vector3.left};
        public float Bearing(float now) => phase==Phase.Patrol ? angle+PatrolArc*Mathf.Clamp01((now-since)/(until-since)) : angle;
        public float giantScale=1;
        // A shorter boss stays on the same perimeter rather than moving closer.
        public float Orbit => 5.8f+1.85f*(Mathf.Max(giantScale,8.75f/4.968379f)-1);
        public const float PatrolArc=1.05f;
        [NonSerialized] internal Vector3 chestPose;
        public Vector3 Giant(float now) => new Vector3(Mathf.Sin(Bearing(now)),0,Mathf.Cos(Bearing(now)))*Orbit;
        public Vector3 Core => chestPose.sqrMagnitude>.01f?chestPose:
            Radial*(Orbit-1.6f*giantScale)+Vector3.up*(2.92f*giantScale);
        public static Vector3 Flat(Vector3 p) => new(p.x,0,p.z);
        public const float WaveRadius=.68f, StompRadius=1.08f, Flight=1.76f, Descent=.44f;
        public Vector3 mouthOrigin;
        public Vector3 WaveAxis => (target-Radial*Orbit).normalized;
        public Vector3 WaveCenter => target-WaveAxis*Vector3.Dot(target,WaveAxis);
        public float WaveFront(float now)=>-4+8*Mathf.Clamp01((now-since-Descent)/(Flight-Descent));
        public Vector3 WavePosition(float now)
        {
            var front=WaveCenter+WaveAxis*WaveFront(now)+Vector3.up*1.25f;
            return Vector3.Lerp(mouthOrigin,front,Mathf.Clamp01((now-since)/Descent));
        }
        public bool InStrike(Vector3 head)
        {
            var delta=Flat(head)-target;
            float depth=Vector3.Dot(delta,Radial);
            float lateral=Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,Radial)));
            return attack switch
            {
                0 => Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,WaveAxis)))<WaveRadius,
                1 => delta.sqrMagnitude<StompRadius*StompRadius,
                2 => head.y>1.25f && Mathf.Abs(depth)<1.15f && lateral<2.65f,
                _ => delta.sqrMagnitude<.65f*.65f
            };
        }
        public bool InLane(Vector3 head) => InLane(head,mask);
        public bool InLane(Vector3 head,int bits)
        {
            bool OnTrack(int bit)
            {
                var axis=Approach(bit);
                float across=Vector3.Dot(head,Vector3.Cross(Vector3.up,axis));
                if(bit==2)return Mathf.Abs(across)<=2.8f && head.y>1.26f;
                if(bit==4 && Mathf.Abs(Vector3.Dot(head,axis))>2.63f)return false;
                return Mathf.Abs(across-LaneCenter(bit,0))<=.38f || Mathf.Abs(across-LaneCenter(bit,1))<=.38f;
            }
            return ((bits&2)!=0 && OnTrack(2)) || ((bits&1)!=0 && OnTrack(1)) || ((bits&4)!=0 && OnTrack(4));
        }
    }

    // No Unity objects or network calls. Only the room master advances this clock.
    public sealed class ExpeditionRules
    {
        public readonly Round S=new();
        readonly Rules cfg;
        float nextPack;
        readonly float[] previous={-4,-4,-4};
        int nextId, targetIndex, eligiblePacks, barrierProgress;
        float durability,packInterval;
        public bool dirty;
        public ExpeditionRules(Rules config,int epoch)
        {
            cfg=config;
            cfg.Validate();
            S.epoch=epoch;
            S.giantScale=1.75f*Mathf.Clamp(cfg.giantHeightMultiplier>0?cfg.giantHeightMultiplier:4,4,8)/4.968379f;
            S.crystalMax=cfg.crystalHP;
            Transfer(0,0);
        }
        public void Add(int actor)
        {
            if (S.Find(actor)!=null) return;
            S.players.Add(new Member{actor=actor,hp=cfg.playerHP,hurt=-5});
            dirty=true;
        }
        public void Remove(int actor)
        {
            var p=S.Find(actor);
            if (p!=null) { S.players.Remove(p); dirty=true; }
        }
        void Set(Phase phase,float now,float length)
        {
            S.chestPose=Vector3.zero; S.phase=phase; S.since=now; S.until=now+length; dirty=true;
        }
        void Transfer(int level,float now)
        {
            S.level=level; S.waveCount=level==0?cfg.waves.Length:level==1?cfg.lanes.Length:0; S.wave=0; S.cursor=0; S.attack=0;
            S.crystal=cfg.crystalHP; S.insects.Clear();
            S.formation=Formation.Standard;
            foreach(var p in S.players)p.ResetGuard();
            foreach (var p in S.players) { p.hp=cfg.playerHP; p.revive=0; }
            Set(Phase.Transfer,now,cfg.transition);
        }
        internal void RestartStage(int level,float now)
        {
            if(level<0 || level>2)return;
            S.angle=0; S.target=Vector3.zero; S.run=S.side=S.mask=S.boss=S.bossMax=0;
            S.speed=S.lane=S.bias=0;
            S.bossHit=-5; S.armed=S.triggered=0; targetIndex=0;
            foreach(var p in S.players){p.touched=0;p.hurt=-5;p.lastShot=p.lastLeft=-10;}
            Transfer(level,now);
        }

        void Begin(float now)
        {
            S.factor=cfg.Factor(S.players.Count);
            S.cursor=0;
            if (S.level==0)
            {
                foreach(var p in S.players){p.startPoints=p.points;p.startKills=p.kills;}
                // Lock durability for this wave. Late-game weapons scale with team
                // size much faster than the original contact damage multiplier.
                var wave=cfg.waves[S.wave];
                float progress=S.wave/(float)(cfg.waves.Length-1);
                int team=Mathf.Clamp(S.players.Count,1,4);
                durability=Mathf.Lerp(S.factor,cfg.scale[0]*team,progress);
                // Coordinated teams can cover parallel approaches. Keep the
                // opening three waves and the solo cadence unchanged.
                float pressure=Mathf.Clamp01((S.wave-2)/15f)*(team-1)/3f;
                packInterval=wave.interval*(1-.18f*pressure);
                eligiblePacks=0;
                for(int i=0;i<wave.packs;i++)
                    if(wave.mix[i%wave.mix.Length]!='2')eligiblePacks++;
                barrierProgress=eligiblePacks/2;
                Set(Phase.Defence,now,0); nextPack=now;
            }
            else if (S.level==1) Pattern(now);
            else
            {
                S.bossMax=S.boss=Mathf.RoundToInt(cfg.bossHP*Mathf.Max(1,S.players.Count));
                Set(Phase.Patrol,now,2.6f);
            }
        }
        void Pattern(float now)
        {
            var wave=cfg.lanes[S.wave];
            var preset=cfg.presets[Rules.PatternIndex(wave.patterns[S.cursor])];
            S.formation=preset.formation;
            S.seriesCount=wave.patterns.Length;
            S.side=preset.side; S.mask=preset.mask; S.speed=wave.speed;
            // Paired lanes alternate between centre, sides and offset openings.
            // Opposite offsets make follow-up beams cover different ground.
            int layout=S.run++%6;
            S.lane=layout switch {0=>1.22f,1=>.86f,2 or 3=>.68f,4=>1.39f,_=>1.04f};
            S.bias=S.wave==0?0:layout switch{2=>.68f,3=>-.68f,5=>S.wave%2==0?.33f:-.33f,_=>0};
            // Challenge the outer lanes too. Leave the centre open on this pass.
            if(S.wave>=2 && layout==4)S.lane=1.77f;
            if(S.wave>=2)S.speed*=layout switch{1=>.88f,3=>1.08f,5=>.94f,_=>1f};
            S.armed=S.triggered=0;
            S.since=now;
            float end=now;
            for(int i=0;i<3;i++)
            {
                previous[i]=-3.1f;
                int bit=1<<i;
                if((S.mask&bit)!=0)end=Mathf.Max(end,S.Launch(bit)+S.Travel(bit)+Round.Dissolve);
            }
            foreach(var p in S.players)
            {
                p.touched=0;
                p.clean=p.tracked && p.hp>0;
            }
            Set(Phase.Passage,now,end-now+wave.gap);
            S.cursor++;
        }
        void NextWave(float now,int count)
        {
            if (++S.wave==count) Transfer(S.level+1,now);
            else Set(Phase.Prepare,now,3.5f);
        }
        Member Aim()
        {
            for (int i=0;i<S.players.Count;i++)
            {
                var p=S.players[targetIndex++%S.players.Count];
                if (p.tracked && p.hp>0) return p;
            }
            return null;
        }
        void Spawn(float now,Rules.Wave wave)
        {
            var kind=(Species)(wave.mix[S.cursor%wave.mix.Length]-'0');
            var b=cfg.bugs[(int)kind];
            int count=kind==Species.Ant?cfg.swarm:1;
            // Space shields across eligible packs. Protect at most one ant in
            // each swarm and never stack a barrier on top of a beetle shell.
            int protectedIndex=-1;
            if(kind!=Species.Beetle)
            {
                barrierProgress+=Math.Min(wave.barriers,eligiblePacks);
                if(barrierProgress>=eligiblePacks && eligiblePacks>0)
                {
                    barrierProgress-=eligiblePacks;
                    protectedIndex=count/2;
                }
            }
            float growth=1+.36f*Mathf.Clamp01((Mathf.Sqrt(wave.hp)-1)/(Mathf.Sqrt(8)-1));
            int maxHealth=Mathf.CeilToInt(b.hp*durability*wave.hp);
            float strength=cfg.shieldHP*durability*Mathf.Sqrt(wave.hp);
            float bearing=(nextId+1)*2.39996f;
            for(int i=0;i<count;i++)
            {
                float a=bearing+.145f*(i-(count-1)*.5f);
                var dir=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                float h=kind==Species.Wasp?1.42f:(kind==Species.Ant?.16f:.29f)*growth;
                var from=dir*7.25f+Vector3.up*h;
                var to=dir*.32f+Vector3.up*h;
                if(kind==Species.Wasp) to=Aim()?.eye ?? Vector3.up*1.5f;
                int maxShell=kind==Species.Beetle?Mathf.CeilToInt(strength):
                    i==protectedIndex?Mathf.CeilToInt(strength*.8f):0;
                S.insects.Add(new Insect{id=++nextId,kind=kind,growth=growth,from=from,to=to,start=now,
                    duration=Mathf.Max(1.35f,Vector3.Distance(from,to)/(b.speed*wave.speed)),
                    hp=maxHealth,hpMax=maxHealth,damage=Mathf.RoundToInt(b.damage*S.factor),
                    shell=maxShell,shellMax=maxShell});
            }
            S.cursor++; nextPack=now+packInterval; dirty=true;
        }
        void Hurt(Member p,int amount,float now)
        {
            if (!p.tracked || p.hp<=0) return;
            p.hp=Mathf.Max(0,p.hp-amount); p.hurt=now;
            if (p.hp==0) p.revive=now+cfg.respawn;
            dirty=true;
        }
        void Defence(float now)
        {
            var wave=cfg.waves[S.wave];
            if (now>=nextPack && S.cursor<wave.packs) Spawn(now,wave);
            for(int i=S.insects.Count-1;i>=0;i--)
            {
                var bug=S.insects[i];
                if(bug.death<0 || now-bug.death<.46f)continue;
                S.insects.RemoveAt(i);dirty=true;
            }
            if(S.crystal==0)
            {
                foreach(var p in S.players){p.points=p.startPoints;p.kills=p.startKills;}
                S.insects.Clear(); Set(Phase.Retry,now,4);
            }
            else if(S.insects.Count==0 && S.cursor==wave.packs)
            {
                if((S.wave+1)%3==0)
                {
                    foreach(var p in S.players)p.ready=false;
                    Set(Phase.Shop,now,20);
                }
                else NextWave(now,cfg.waves.Length);
            }
        }
        // Entry points only invoked by the authoritative Animator. Stamp rejects
        // callbacks from a previous pooled actor or a cancelled stage.
        internal void Contact(int token,float stamp,float now)
        {
            if(S.phase==Phase.Defence)
            {
                foreach(var bug in S.insects)
                {
                    if(bug.id!=token || bug.start!=stamp || bug.death>=0 || now<bug.Impact-.002f)continue;
                    if(bug.kind==Species.Wasp)
                    {
                        foreach(var p in S.players)
                            if((p.eye-bug.to).sqrMagnitude<.52f*.52f)Hurt(p,bug.damage,now);
                    }
                    else S.crystal=Mathf.Max(0,S.crystal-bug.damage);
                    bug.death=now;dirty=true;return;
                }
            }
            if(S.since!=stamp)return;
            if(S.phase==Phase.Windup && S.attack==token && now>=S.until-.002f)
            {
                if(token==0)
                {
                    foreach(var player in S.players)player.waveHit=false;
                    previousFront=-4;
                    Set(Phase.Impact,now,Round.Flight+.3f);
                    return;
                }
                foreach(var p in S.players)
                    if(S.InStrike(p.eye))Hurt(p,Mathf.RoundToInt(cfg.bossDamage*S.factor),now);
                Set(Phase.Impact,now,.57f);
            }
            if(S.phase==Phase.Passage && (token==1 || token==2 || token==4) &&
                (S.mask&token)!=0 && (S.triggered&token)==0 && now>=S.Launch(token)-.002f)
            {
                S.triggered|=token;
                S.armed|=token;
            }
        }

        public bool Guard(int actor,int run,float now)
        {
            var p=S.Find(actor);
            if(S.level!=1 || S.phase!=Phase.Passage || S.run!=run ||
               p==null || !p.tracked || p.hp<=0 || p.charge<Member.FullGuard ||
               S.VisibleMask(now)==0)return false;
            p.clean=false;
            p.charge=0;
            p.guardEnd=now+Member.GuardDuration;
            dirty=true;
            return true;
        }

        void Passage(float now)
        {
            foreach(var p in S.players)if(!p.tracked || p.hp<=0)p.clean=false;
            for(int i=0;i<3;i++)
            {
                int bit=1<<i;
                if((S.armed&bit)==0)continue;
                if(bit==4 && now>=S.Launch(bit)+S.Travel(bit)){S.armed&=~bit;continue;}
                float front=S.Front(bit,now);
                foreach(var p in S.players)
                {
                    float d=Vector3.Dot(p.eye,S.Approach(bit));
                    if(!p.tracked || (p.touched&bit)!=0 || !S.InLane(p.eye,bit))continue;
                    // Sweep the full disc or beam between host frames, even if the player stands still.
                    float reach=bit==1?.36f:.17f;
                    if(bit!=4 && (d<previous[i]-reach || d>front+reach))continue;
                    p.touched|=bit;
                    p.clean=false;
                    if(now<p.guardEnd){p.deflected=now;dirty=true;}
                    else Hurt(p,Mathf.RoundToInt(cfg.obstacleDamage*S.factor),now);
                }
                previous[i]=front;
                if(now>=S.Launch(bit)+S.Travel(bit))S.armed&=~bit;
            }
            if(now<S.until)return;
            foreach(var p in S.players)
                if(p.clean && p.charge<Member.FullGuard && S.triggered==S.mask)p.charge++;
            if(S.cursor==cfg.lanes[S.wave].patterns.Length) NextWave(now,cfg.lanes.Length);
            else Pattern(now);
        }
        float previousFront;
        void AdvanceRoar(float now)
        {
            if(now<S.since+Round.Descent)return;
            float front=S.WaveFront(now);
            foreach(var p in S.players)
            {
                if(p.waveHit || !p.tracked || p.hp<=0 || !S.InStrike(p.eye))continue;
                float along=Vector3.Dot(p.eye,S.WaveAxis);
                if(along<previousFront-.15f || along>front+.15f)continue;
                p.waveHit=true;
                Hurt(p,Mathf.RoundToInt(cfg.bossDamage*S.factor),now);
            }
            previousFront=front;
        }

        public void Step(float now)
        {
            foreach(var p in S.players)
                if(p.hp==0 && now>=p.revive){p.hp=cfg.playerHP;dirty=true;}
            if(S.level>0 && S.phase!=Phase.Transfer && S.phase!=Phase.Won && S.phase!=Phase.Retry && S.players.Count>0)
            {
                bool wiped=true;
                foreach(var p in S.players) if(p.hp>0){wiped=false; break;}
                if(wiped){Set(Phase.Retry,now,3);return;}
            }
            if(S.phase==Phase.Shop)
            {
                if(now<S.until)
                    foreach(var member in S.players)if(!member.ready)return;
                NextWave(now,cfg.waves.Length);
                return;
            }
            if(S.phase==Phase.Defence){ Defence(now); return; }
            if(S.phase==Phase.Passage){ Passage(now); return; }
            if(S.phase==Phase.Impact && S.attack==0)AdvanceRoar(now);
            if(now<S.until) return;
            switch(S.phase)
            {
                case Phase.Transfer: Set(Phase.Prepare,now,5);break;
                case Phase.Retry:
                    S.crystal=cfg.crystalHP; S.attack=0;
                    foreach(var p in S.players){p.hp=cfg.playerHP;p.revive=0;p.ResetGuard();}
                    Set(Phase.Prepare,now,3);break;
                case Phase.Prepare: Begin(now);break;
                case Phase.Patrol:
                    S.angle=S.Bearing(now);
                    S.target=Round.Flat(Aim()?.eye ?? Vector3.zero);
                    S.windStart=now;
                    S.windDuration=Mathf.Max(cfg.warning,S.attack switch
                    {
                        0=>.8f, 1=>1f, 2=>.94f, _=>.92f
                    });
                    Set(Phase.Windup,now,S.windDuration); break;
                case Phase.Windup: break; // Wait for the impact marker.
                case Phase.Impact:
                    // Keep the last strike locked through recovery. No next attack
                    // can be scheduled until the vulnerability window closes.
                    if(S.attack>=3)Set(Phase.Recover,now,.78f);
                    else {S.attack++;Set(Phase.Patrol,now,2.2f);}
                    break;
                case Phase.Recover: Set(Phase.Exposed,now,cfg.opening);break;
                case Phase.Exposed: S.attack=0; Set(Phase.Patrol,now,2.4f);break;
            }
        }

        // A purchase unlocks every lower tier. Re-equipping never refunds points.
        public bool Buy(int actor,int tier,float stamp,float now)
        {
            var p=S.Find(actor);
            if(S.level!=0 || S.phase!=Phase.Shop || !(Mathf.Abs(stamp-S.since)<.002f) || now>=S.until ||
               p==null || p.ready || tier< -1 || tier>=Arsenal.Price.Length)return false;
            if(tier==-1)p.ready=true;
            else
            {
                int cost=Mathf.Max(0,Arsenal.Price[tier]-Arsenal.Price[p.unlocked]);
                if(cost>p.points)return false;
                p.points-=cost;
                p.unlocked=Mathf.Max(p.unlocked,tier);
                p.tier=tier;
            }
            dirty=true;
            return true;
        }

        public bool Shoot(int actor,Vector3 origin,Vector3 direction,float sent,float now,bool left=false)
        {
            var p=S.Find(actor);
            if(!S.WeaponsAvailable || p==null || !p.tracked || p.hp<=0 || (left && (p.tier&1)==0) ||
               !(sent-(left?p.lastLeft:p.lastShot)>=Arsenal.Interval(p.tier)-.012f) ||
               !((origin-p.eye).sqrMagnitude<2.56f && Mathf.Abs(direction.sqrMagnitude-1)<.03f))return false;
            if(left)p.lastLeft=sent;else p.lastShot=sent;
            dirty=true;
            int damage=(p.tier/2) switch {1=>16, 2=>56, _=>cfg.shot};
            for(int ray=0;ray<Arsenal.Rays(p.tier);ray++)
                ResolveRay(p,origin,Arsenal.Direction(direction,ray),sent,now,damage);
            return true;
        }

        void ResolveRay(Member p,Vector3 origin,Vector3 direction,float sent,float now,int damage)
        {
            if(S.phase==Phase.Exposed && sent>=S.since && sent<=S.until && Round.Ray(origin,direction,S.Core,.83f*S.giantScale)<20)
            {
                S.bossHit=now;
                S.boss=Mathf.Max(0,S.boss-damage);
                dirty=true;
                if(S.boss==0)Set(Phase.Won,now,0);
            }
            if(S.phase!=Phase.Defence)return;
            float best=20;
            Insect hit=null;
            foreach(var b in S.insects)
            {
                if(sent<b.start || b.death>=0)continue;
                float distance=Round.Ray(origin,direction,b.At(sent),b.Radius);
                if(distance<best){best=distance;hit=b;}
            }
            if(hit==null)return;
            hit.struck=now;hit.armourHit=hit.shell>0;
            if(hit.shell>0)hit.shell=Mathf.Max(0,hit.shell-damage);
            else if((hit.hp-=damage)<=0)
            {
                hit.hp=0;
                hit.death=now;
                p.kills++;
                p.points+=Arsenal.Reward(hit.kind)*Mathf.Max(1,S.players.Count);
            }
            dirty=true;
        }
    }
}
