using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using static VRClub.Expedition.CombatHud;

namespace VRClub.Expedition
{
    // Private world-space menu. No colliders or EventSystem that could steal XR focus.
    internal sealed class WeaponShop : System.IDisposable
    {
        static readonly Color Ink=new(.035f,.055f,.085f,1f), Gold=new(1,.77f,.35f);
        static readonly Color[] hues={new(.2f,.88f,1),new(1,.56f,.2f),new(.8f,.55f,1)};
        static readonly string[] modes={"Импульс","7 лучей за выстрел","Непрерывный луч"};
        readonly RectTransform root,cursor;
        readonly Text status,hint,wallet,timer;
        readonly Transform eye;
        readonly Image[] marks=new Image[6];
        readonly Image remaining;
        PlayableGraph spin;
        Vector3 anchor;
        Quaternion facing=Quaternion.identity;
        bool following;
        readonly Text[] price=new Text[7];
        readonly Image[] cards=new Image[7];
        int previous=-1,previousPoints=-1,previousSecond=-1;
        float refused;

        public WeaponShop(Transform head,Mesh[] models,Material finish)
        {
            eye=head;
            root=Box(null,"Personal armory",0,0,990,1000);
            var canvas=root.gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            // Draw the solid slate after transparent meadow mist, preserving
            // depth testing for the rotating weapons in front of the canvas.
            canvas.sortingOrder=10;
            root.localScale=Vector3.one*.001f;
            Panel(root,"Slate",0,0,990,1000,Ink);
            status=Label(root,"Wave",-248,446,448,33,Color.white);
            wallet=Label(root,"Wallet",107,446,370,38,Gold);
            timer=Label(root,"Countdown",390,446,158,36,Color.white);
            Panel(root,"Time track",0,398,942,4,new Color(.15f,.2f,.25f));
            remaining=Panel(root,"Time left",0,398,942,4,Gold);
            remaining.rectTransform.pivot=new Vector2(0,.5f);
            remaining.rectTransform.anchoredPosition=new Vector2(-471,398);

            // A single Animator drives all nine miniatures. The in-game meshes and
            // material are shared, so the previews need no cameras or render textures.
            var rack=new GameObject("Showcase").transform;
            rack.SetParent(root,false);
            int index=0;
            for(int i=0;i<6;i++)
            {
                int family=i/2;
                float y=328-118*i;
                var tile=cards[i]=Panel(root,Arsenal.Names[i],0,y,944,108,Ink);
                marks[i]=Panel(tile.transform,"Type",-469,0,6,108,hues[family]);
                Label(tile.transform,"Key",-431,0,50,27,hues[family]).text=(i+1).ToString("00");
                Panel(tile.transform,"Divider",-121,0,2,70,new Color(.65f,.83f,1,.23f));
                var title=Label(tile.transform,"Weapon",63,18,320,36,Color.white);
                title.alignment=TextAnchor.MiddleLeft;
                title.text=Arsenal.Names[i];
                var mode=Label(tile.transform,"Mode",63,-22,320,25,hues[family]);
                mode.alignment=TextAnchor.MiddleLeft;
                mode.text=modes[family];
                price[i]=Label(tile.transform,"Price",334,0,222,31,Gold);
                price[i].alignment=TextAnchor.MiddleRight;

                int copies=1+(i&1);
                for(int n=0;n<copies;n++)
                {
                    var pivot=new GameObject("Display "+index++).transform;
                    pivot.SetParent(rack,false);
                    float offset=copies==1?0:n==0?-65:65;
                    pivot.localPosition=new Vector3(-246+offset,y*.94f+(copies==1?17:12),-91);
                    float size=copies==1?174:138;
                    pivot.localScale=Vector3.one*size;
                    var icon=new GameObject("Miniature",typeof(MeshFilter),typeof(MeshRenderer));
                    icon.transform.SetParent(pivot,false);
                    icon.transform.localPosition=new Vector3(0,0,family==0?0:-.10f);
                    icon.transform.localRotation=Quaternion.Euler(-6,0,0);
                    icon.GetComponent<MeshFilter>().sharedMesh=models[family];
                    var renderer=icon.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=finish;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                }
            }
            cards[6]=Panel(root,"Ready",0,-379,582,80,Ink);
            price[6]=Label(cards[6].transform,"Confirm",0,0,550,36,Color.white);
            hint=Label(root,"Help",0,-458,950,25,Color.white);
            cursor=Box(root,"Aim",0,0,20,20);
            for(int edge=-1;edge<=1;edge+=2)
            {
                Panel(cursor,"Reticle",edge*10,0,3,13,Color.white);
                Panel(cursor,"Reticle",0,edge*10,13,3,Color.white);
            }
            cursor.localRotation=Quaternion.Euler(0,0,45);
            var animator=rack.gameObject.AddComponent<Animator>();
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            spin=PlayableGraph.Create("Armory turntable");
            spin.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
            var output=AnimationPlayableOutput.Create(spin,"Preview",animator);
            output.SetSourcePlayable(AnimationClipPlayable.Create(spin,
                Resources.Load<AnimationClip>("Expedition/ArmoryTurntable")));
            root.gameObject.SetActive(false);
        }

        public void Hide()
        {
            if(!root || !root.gameObject.activeSelf)return;
            spin.Stop();
            root.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if(spin.IsValid())spin.Destroy();
            if(root)Object.Destroy(root.gameObject);
        }

        // Keep the list still while reading. Recenter only after walking away or
        // turning past the panel, so small head movements never drag the target.
        void Position()
        {
            var forward=Vector3.ProjectOnPlane(eye.forward,Vector3.up);
            var yaw=forward.sqrMagnitude>.04f?Quaternion.LookRotation(forward):facing;
            bool opening=!root.gameObject.activeSelf;
            if(opening)
            {
                facing=yaw;
                anchor=eye.position;
                following=false;
                root.gameObject.SetActive(true);
                spin.Play();
                spin.Evaluate(0);
            }
            float distance=Vector3.Distance(eye.position,anchor);
            float angle=Quaternion.Angle(facing,yaw);
            if(distance>.36f || angle>34)following=true;
            if(!following && !opening)return;
            float t=1-Mathf.Exp(-7*Time.unscaledDeltaTime);
            anchor=Vector3.Lerp(anchor,eye.position,t);
            facing=Quaternion.Slerp(facing,yaw,t);
            root.SetPositionAndRotation(anchor+facing*new Vector3(0,-.074f,1.52f),facing);
            if(distance<.025f && angle<1)following=false;
        }

        public void Draw(ExpeditionDirector game,Member p,Transform hand,bool pressed)
        {
            Position();
            var s=game.State;
            int seconds=Mathf.Max(0,Mathf.CeilToInt(s.until-game.Clock));
            remaining.rectTransform.localScale=new Vector3(Mathf.Clamp01((s.until-game.Clock)/Mathf.Max(.01f,s.until-s.since)),1,1);
            if(previous!=p.tier || previousPoints!=p.points || previousSecond!=seconds)
            {
                if(previous>=0 && previous!=p.tier)ExpeditionAudio.Current?.Notify("Confirm");
                status.text=$"АРСЕНАЛ   /   ВОЛНА {s.wave+1:00}";
                wallet.text=$"{p.points} ОЧК.";
                timer.text=$"{seconds} с";
                timer.color=seconds<=5?new Color(1,.49f,.31f):Color.white;
                previous=p.tier;previousPoints=p.points;previousSecond=seconds;
                for(int i=0;i<6;i++)
                {
                    int cost=Arsenal.Price[i]-Arsenal.Price[p.unlocked];
                    price[i].text=i==p.tier?"В РУКАХ":cost<=0?"ВЫБРАТЬ":cost+" ОЧК.";
                    price[i].color=cost>p.points?new Color(.98f,.54f,.48f):Gold;
                }
            }
            Vector3 start=hand?root.InverseTransformPoint(hand.position):Vector3.zero;
            Vector3 dir=hand?root.InverseTransformDirection(hand.forward):Vector3.zero;
            Vector2 point=dir.z>.01f && start.z<0?start-dir*(start.z/dir.z):Vector3.one*9999;
            // Keep the pointer visible over the real 3D silhouettes.
            var origin=root.InverseTransformPoint(eye.position);
            cursor.localPosition=Vector3.Lerp((Vector3)point,origin,Mathf.Clamp01(190/Mathf.Max(1,-origin.z)));
            cursor.gameObject.SetActive(!p.ready && root.rect.Contains(point));
            int choose=-2;
            for(int i=0;i<7;i++)
            {
                var rect=cards[i].rectTransform;
                bool hover=!p.ready && rect.rect.Contains(point-rect.anchoredPosition);
                cards[i].color=hover?new Color(.22f,.36f,.46f):i==p.tier||i==6?new Color(.045f,.32f,.30f):new Color(.105f,.14f,.20f);
                if(i<6)marks[i].color=hover?Color.white:hues[i/2];
                if(hover && pressed)choose=i==6?-1:i;
            }
            string help="Наведи и нажми курок";
            if(!p.ready && choose>=-1)
            {
                if(choose>=0 && Arsenal.Price[choose]-Arsenal.Price[p.unlocked]>p.points)
                    refused=Time.unscaledTime+1.25f;
                else game.Choose(choose,s.since);
            }
            price[6].text=p.ready?"ГОТОВО":"Я ГОТОВ";
            hint.text=p.ready?"Ждём остальных игроков":Time.unscaledTime<refused?"Недостаточно очков":help;
        }
    }
}
