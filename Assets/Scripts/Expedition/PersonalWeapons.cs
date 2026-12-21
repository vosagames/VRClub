using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Object=UnityEngine.Object;

namespace VRClub.Expedition
{
    // One instance per avatar. Only the owner reads input. Replicas use snapshot
    // timestamps and the already synchronized controller transforms.
    internal sealed class PersonalWeapons : System.IDisposable
    {
        static readonly Mesh[] meshes=new Mesh[3];
        static Material surface, glow;
        static Texture2D detail;
        static int users;
        readonly Barrel primary,secondary;
        readonly InputAction trigger,offhand;
        readonly bool owner;
        WeaponShop shop;
        bool wasDown, leftDown, blocked;
        float lastShop=-1;

        public PersonalWeapons(Transform right,Transform left,bool local)
        {
            owner=local;
            if(users++==0)
            {
                surface=new Material(Resources.Load<Shader>("Expedition/ExpeditionSurface"));
                glow=new Material(Resources.Load<Shader>("Expedition/Induction"));
                detail=DetailMap.Create();
                surface.SetTexture("_DetailTex",detail);
                for(int i=0;i<3;i++)meshes[i]=Sidearm.Model(i);
            }
            primary=new Barrel(right,false);
            secondary=new Barrel(left,true);
            if(!local)return;
            trigger=new InputAction(binding:"<XRController>{RightHand}/trigger");
            offhand=new InputAction(binding:"<XRController>{LeftHand}/trigger");
            trigger.Enable();offhand.Enable();
        }

        static bool Held(InputAction action,XRNode node)
        {
            if(action.ReadValue<float>()>.55f)return true;
            return InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton,out bool down) && down;
        }

        public void Hide()
        {
            primary.Hide();secondary.Hide();shop?.Hide();
        }

        public void Draw(ExpeditionDirector game,int actor,Transform eye,bool rightValid,bool leftValid)
        {
            if(!game || !game.HasSnapshot){Hide();return;}
            var round=game.State;
            bool r=false,l=false;
            if(owner)
            {
                r=Held(trigger,XRNode.RightHand);
                l=Held(offhand,XRNode.LeftHand);
            }
            var p=round.Find(actor);
            if(p==null){Hide();return;}
            bool pressed=r && !wasDown;
            bool pressLeft=l && !leftDown;
            wasDown=r;leftDown=l;
            if(owner && round.level==1 && round.phase==Phase.Passage && p!=null &&
               p.charge==Member.FullGuard && ((rightValid && pressed) || (leftValid && pressLeft)))
                game.Guard(round.run);
            if(owner && round.phase==Phase.Shop && p!=null)
            {
                primary.Hide();secondary.Hide();
                if(lastShop!=round.since){pressed=false;lastShop=round.since;}
                shop??=new WeaponShop(eye,meshes,surface);
                shop.Draw(game,p,rightValid ? primary.Hand : null,rightValid && pressed);
                blocked=r || l;
                return;
            }
            shop?.Hide();
            if(!r && !l)blocked=false;
            if(!round.WeaponsAvailable || (p!=null && p.hp<=0)){Hide();return;}
            int tier=p?.tier??0;
            if(rightValid)primary.Draw(game,actor,tier,owner,r && !blocked,p?.lastShot??-10);
            else primary.Hide();
            if(leftValid && (tier&1)!=0)secondary.Draw(game,actor,tier,owner,l && !blocked,p.lastLeft);
            else secondary.Hide();
        }

        public void Dispose()
        {
            trigger?.Dispose();offhand?.Dispose();
            shop?.Dispose();
            primary.Dispose();secondary.Dispose();
            if(--users!=0)return;
            foreach(var mesh in meshes)Object.Destroy(mesh);
            Object.Destroy(surface);Object.Destroy(detail);Object.Destroy(glow);
        }

        sealed class Barrel
        {
            public readonly Transform Hand;
            readonly bool left;
            readonly MeshFilter gun;
            readonly LineRenderer[] rays=new LineRenderer[7];
            float last=-10, next, fade=-1;
            int family=-1;
            public Barrel(Transform hand,bool leftHand)
            {
                Hand=hand;
                left=leftHand;
                gun=new GameObject(left?"Offhand":"Primary").AddComponent<MeshFilter>();
                var t=gun.transform;
                t.SetParent(hand,false);
                t.localScale=Vector3.one*.58f;
                t.localPosition=new Vector3(0,.077f,.096f);
                var renderer=gun.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=surface;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                gun.gameObject.SetActive(false);
            }
            public void Hide()
            {
                if(gun && gun.gameObject.activeSelf)
                {
                    gun.gameObject.SetActive(false);
                    foreach(var ray in rays)if(ray)ray.enabled=false;
                }
                fade=-1;
            }

            LineRenderer Trace(int i)
            {
                if(rays[i])return rays[i];
                var line=new GameObject("Pulse").AddComponent<LineRenderer>();
                line.transform.SetParent(gun.transform,false);
                line.sharedMaterial=glow;
                line.useWorldSpace=true;
                line.positionCount=2;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows=false;
                return rays[i]=line;
            }

            public void Draw(ExpeditionDirector game,int actor,int tier,bool local,bool held,float stamp)
            {
                if(!gun.gameObject.activeSelf)gun.gameObject.SetActive(true);
                if(family!=tier/2)
                {
                    foreach(var ray in rays)if(ray)ray.enabled=false;
                    family=tier/2;
                    gun.sharedMesh=meshes[family];
                    fade=-1;next=0;
                }
                float time=Time.unscaledTime;
                bool fired=local?held && time>=next:stamp>last && game.Clock-stamp<.48f;
                last=stamp;
                var muzzle=gun.transform.TransformPoint(Vector3.forward*(family==0?.28f:.47f));
                var direction=Hand.forward;
                if(fired)
                {
                    if(local)game.Pulse(muzzle,direction,left);
                    next=time+Arsenal.Interval(tier);
                    fade=time+(family==2?.21f:.105f);
                    if(family!=2)ExpeditionAudio.Current?.Weapon(family,actor,left,muzzle);
                }
                bool live=time<fade && (!local || family!=2 || held);
                if(!live && fade<0)return;
                int count=live?Arsenal.Rays(tier):0;
                if(live && family==2)ExpeditionAudio.Current?.Weapon(family,actor,left,muzzle);
                for(int i=0;i<rays.Length;i++)
                {
                    if(i>=count){if(rays[i])rays[i].enabled=false;continue;}
                    var line=Trace(i);
                    line.enabled=true;
                    if(fired || family==2)
                    {
                        Vector3 ray=Arsenal.Direction(direction,i);
                        float length=game.State.Trace(muzzle,ray,game.Clock);
                        line.SetPosition(0,muzzle);
                        line.SetPosition(1,muzzle+ray*length);
                    }
                    Color color=family==0?new Color(.12f,.85f,1):family==1?new Color(1,.38f,.06f):new Color(.68f,.27f,1);
                    float envelope=family==2?1:Mathf.Clamp01((fade-time)*12);
                    line.startColor=line.endColor=color*envelope;
                    line.startWidth=line.endWidth=(family==0?.021f:family==1?.013f:.042f)*envelope;
                }
                if(!live)fade=-1;
            }
            public void Dispose(){if(gun)Object.Destroy(gun.gameObject);}
        }
    }
}
