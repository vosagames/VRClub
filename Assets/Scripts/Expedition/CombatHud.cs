using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace VRClub.Expedition
{
    // One world canvas for the whole swarm. No raycasters or input colliders.
    internal sealed class CombatHud
    {
        static readonly Color Ink=new(.038f,.049f,.061f,.93f), Gold=new(1,.75f,.36f),
            Red=new(1,.29f,.19f), Mint=new(.36f,1,.76f), Ice=new(.28f,.87f,1);
        internal static RectTransform Box(Transform parent,string name,float x,float y,float width,float height)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.sizeDelta=new Vector2(width,height);
            rect.anchoredPosition=new Vector2(x,y);
            return rect;
        }
        internal static Image Panel(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var image=Box(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
            image.raycastTarget=false;
            image.color=color;
            return image;
        }
        internal static Text Label(Transform parent,string name,float x,float y,float w,int size,Color color)
        {
            var text=Box(parent,name,x,y,w,size*1.35f).gameObject.AddComponent<Text>();
            text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=size;
            text.fontStyle=FontStyle.Bold;
            text.color=color;
            text.raycastTarget=false;
            text.alignment=TextAnchor.MiddleCenter;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            return text;
        }
        static Image Track(Transform parent,string name,float y,float width,float height,Color color)
        {
            var img=Panel(parent,name,-width*.5f,y,width,height,color);
            var rect=img.rectTransform;
            rect.pivot=new Vector2(0,.5f);
            rect.anchoredPosition=new Vector2(-width*.5f,y);
            return img;
        }

        sealed class Vital
        {
            readonly RectTransform root;
            readonly Image fill,delay,plate;
            readonly Text title,value;
            readonly float width;
            float tail;
            int lastId=-1,lastHp=-1,lastMax=-1;
            public Vital(Transform parent,bool small,string name)
            {
                width=small?300:740;
                root=Box(parent,name,0,0,width+22,small?51:134);
                Panel(root,"Frame",0,0,width+22,small?51:134,Ink);
                float y=small?-5:-39;
                float h=small?23:32;
                Panel(root,"Empty",0,y,width,h,new Color(.19f,.2f,.23f));
                delay=Track(root,"Lost",y,width,h,new Color(1,.86f,.65f));
                fill=Track(root,"Health",y,width,h,Red);
                if(small)plate=Track(root,"Shell",15,width,8,Gold);
                else
                {
                    title=Label(root,"Name",-152,21,420,58,Gold);
                    value=Label(root,"Count",214,21,309,55,Color.white);
                    for(int i=1;i<10;i++)
                        Panel(root,"Division",width*(i*.1f-.5f),y,3,h,Ink);
                }
                Hide();
            }
            public void Hide()
            {
                if(root.gameObject.activeSelf)root.gameObject.SetActive(false);
                lastId=-1;
            }
            public void Draw(Transform eye,Vector3 position,float metres,int id,int hp,int max,
                Color color,string caption=null,float armor=0,bool barrier=false)
            {
                var ray=position-eye.position;
                if(max<=0 || hp<=0 || Vector3.Dot(ray,eye.forward)<.35f){Hide();return;}
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                root.SetPositionAndRotation(position,Quaternion.LookRotation(ray,Vector3.up));
                float size=Mathf.Min(metres,ray.magnitude*(plate?.175f:.46f));
                root.localScale=Vector3.one*(size/width);
                float fraction=Mathf.Clamp01(hp/(float)max);
                if(id!=lastId || hp>lastHp)tail=fraction;
                tail=Mathf.MoveTowards(tail,fraction,Time.unscaledDeltaTime*1.12f);
                delay.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width*tail);
                if(id!=lastId || hp!=lastHp || max!=lastMax)
                {
                    fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width*fraction);
                    if(value)value.text=hp+" / "+max;
                    lastId=id;lastHp=hp;lastMax=max;
                }
                fill.color=color;
                if(title){title.text=caption;title.color=color;}
                if(plate)
                {
                    plate.color=barrier?Ice:Gold;
                    plate.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width*Mathf.Clamp01(armor));
                }
            }
        }

        readonly RectTransform world;
        readonly Vital giant,crystal;
        readonly List<Vital> insects=new();
        int used,lastWave=-1;
        RectTransform anchor,banner,under;
        CanvasGroup slide;
        Text wave;
        public bool Announcing => slide && slide.gameObject.activeSelf;
        public Text Status {get;private set;}
        RectTransform guardPanel;
        Text guardLabel;
        readonly Image[] charges=new Image[Member.FullGuard];
        Image duration;
        int guardMode=-1;
        public Transform Eye {get;private set;}
        public CombatHud(Transform parent)
        {
            world=Box(parent,"World vitals",0,0,30,30);
            world.gameObject.AddComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            giant=new Vital(world,false,"Titan health");
            crystal=new Vital(world,false,"Crystal health");
        }
        void Attach(Transform eye)
        {
            if(anchor)Object.Destroy(anchor.gameObject);
            Eye=eye;
            anchor=Box(eye,"Expedition HUD",0,0,1600,960);
            anchor.gameObject.AddComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            anchor.localPosition=new Vector3(0,.405f,1.58f);
            anchor.localScale=Vector3.one*.001f;
            Status=Label(anchor,"Action",0,0,1480,46,Color.white);
            Status.gameObject.AddComponent<Outline>().effectDistance=new Vector2(2,-2);
            guardPanel=Box(anchor,"Rune guard",0,-736,750,94);
            Panel(guardPanel,"Plate",0,0,750,94,Ink);
            guardLabel=Label(guardPanel,"Status",0,10,730,32,Ice);
            for(int i=0;i<charges.Length;i++)
                charges[i]=Panel(guardPanel,"Rune",226*(i-1),-26,214,8,Ice);
            duration=Track(guardPanel,"Parry window",-26,666,8,Mint);
            guardPanel.gameObject.SetActive(false);
            var stage=Box(anchor,"Announcement",0,246,800,154);
            slide=stage.gameObject.AddComponent<CanvasGroup>();
            slide.blocksRaycasts=false;
            banner=Box(stage,"Wave slide",0,0,664,138);
            Panel(banner,"Slate",0,0,664,138,Ink);
            Panel(banner,"Edge",-329,0,6,138,Gold);
            Panel(banner,"Edge",329,0,6,138,Gold);
            wave=Label(banner,"Wave",0,2,646,89,Color.white);
            under=Box(stage,"Counter slide",0,-72,640,8);
            for(int i=-1;i<=1;i+=2)Panel(under,"Fillet",i*163,0,286,4,Gold);
            Panel(under,"Seal",0,0,16,16,Gold).rectTransform.localRotation=Quaternion.Euler(0,0,45);
            slide.gameObject.SetActive(false);
        }
        public void Guard(Round s,Member member,float now)
        {
            bool show=s.level==1 && (s.phase==Phase.Passage || s.phase==Phase.Prepare) &&
                      member!=null && member.hp>0;
            if(guardPanel.gameObject.activeSelf!=show)guardPanel.gameObject.SetActive(show);
            if(!show){guardMode=-1;return;}
            float left=Mathf.Clamp01((member.guardEnd-now)/Member.GuardDuration);
            duration.rectTransform.localScale=new Vector3(left,1,1);
            int mode=member.deflected>=0 && now-member.deflected<.58f?5:left>0?4:member.charge;
            if(mode==Member.FullGuard && s.phase==Phase.Passage && s.GuardWindow(Eye.position,now))mode=6;
            if(mode==guardMode)return;
            guardMode=mode;
            bool ready=mode==Member.FullGuard;
            guardLabel.color=mode>3?Mint:ready?Ice:Gold;
            guardLabel.text=mode==6?"ЩИТ СЕЙЧАС   •   КУРОК":mode==5?"УДАР ОТРАЖЁН":mode==4?"ЩИТ АКТИВЕН":
                ready?"ЩИТ   •   НАЖМИ ЛЮБОЙ КУРОК":
                $"ЩИТ   •   СЕРИЙ БЕЗ УРОНА   {member.charge} / {Member.FullGuard}";
            for(int i=0;i<charges.Length;i++)
                charges[i].color=i<member.charge?Ice:new Color(.15f,.23f,.31f);
        }

        void Announce(Round state,float now)
        {
            bool first=state.phase==Phase.Defence || (state.phase==Phase.Passage && state.cursor==1);
            float age=now-state.since;
            bool show=first && age>=0 && age<2.1f;
            if(show && (!Announcing || lastWave!=state.wave))
            {
                lastWave=state.wave;
                wave.text="ВОЛНА  <color=#FFBF5C>"+(state.wave+1).ToString("00")+"</color>";
            }
            if(show!=slide.gameObject.activeSelf)
            {
                slide.gameObject.SetActive(show);

            }
            if(!show)return;
            float enter=Mathf.SmoothStep(0,1,age/.41f);
            float exit=Mathf.SmoothStep(0,1,(age-1.68f)/.42f);
            float x=enter-1+exit;
            banner.anchoredPosition=new Vector2(x*550,0);
            under.anchoredPosition=new Vector2(-x*370,-72);
            slide.alpha=enter*(1-exit);
        }
        public bool Draw(Round s,float now,Transform prism,Transform head)
        {
            var camera=Camera.main;
            if(!camera && (!Eye || !Eye.gameObject.activeInHierarchy))camera=Object.FindFirstObjectByType<Camera>();
            if(camera && (!anchor || Eye!=camera.transform))Attach(camera.transform);
            if(!Eye || !anchor)return false;
            Announce(s,now);
            if(s.level==0 && s.phase!=Phase.Transfer && s.crystal>0)
                crystal.Draw(Eye,prism.position+Vector3.up*.71f,1.02f,0,s.crystal,s.crystalMax,
                    s.crystal*3<=s.crystalMax?Red:Ice,"КРИСТАЛЛ");
            else crystal.Hide();
            if(s.level==2 && s.boss>0 && s.phase!=Phase.Transfer && s.phase!=Phase.Retry)
            {
                bool open=s.phase==Phase.Exposed;
                giant.Draw(Eye,head.position+Vector3.up*(1.04f*s.giantScale),3.7f,0,s.boss,s.bossMax,
                    open?Mint:Red,open?"УЯЗВИМ":"ВЕЛИКАН");
            }
            else giant.Hide();
            int index=0;
            if(s.level==0)foreach(var bug in s.insects)
            {
                if(bug.death>=0 || bug.hp<=0)continue;
                if(index==insects.Count)insects.Add(new Vital(world,true,"Insect health"));
                float height=bug.kind switch{Species.Ant=>.23f,Species.Wasp=>.34f,Species.Roach=>.45f,_=>.39f};
                float width=bug.kind==Species.Ant?.32f:bug.kind==Species.Wasp?.42f:.58f;
                insects[index++].Draw(Eye,bug.At(now)+Vector3.up*(height*bug.growth),width*bug.growth,bug.id,bug.hp,bug.hpMax,Red,
                    armor:bug.shellMax>0?bug.shell/(float)bug.shellMax:0,barrier:bug.Barrier);
            }
            for(int i=index;i<used;i++)insects[i].Hide();
            used=index;
            return true;
        }
        public void Dispose()
        {
            if(anchor)Object.Destroy(anchor.gameObject);
            if(world)Object.Destroy(world.gameObject);
        }
    }
}