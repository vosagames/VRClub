using UnityEngine;
using UnityEngine.Rendering;

namespace VRClub.Expedition
{
    // In local metres. Grip and muzzle follow the original XR attach and fire transforms.
    internal sealed class Sidearm
    {
        const int Steel=0x56687b, Dark=0x1c2330, White=0xd9e2e4, Cyan=0x15ffaff, Gold=0xe09e51;
        static Mesh pistol,ring;
        static Texture2D texture;
        static Material finish,light;
        static int references;
        readonly Transform halo;
        readonly MotionPlayer motion;

        internal static Mesh Model(int family=0)
        {
            int glow=family==0?Cyan:family==1?0x1ff8a26:0x1cc78ff;
            var m=new Shapes();
            Vector3 Z(float z)=>new(0,0,z);
            void Sleeve(float start,float end,float r,float r2,int color)
                =>m.Rod(Z(start),Z(end),r,r2,color,24);
            Sleeve(-.265f,.198f,.052f,.052f,Dark);
            Sleeve(-.265f,-.265f,.052f,0,Steel);
            Sleeve(.18f,.204f,.067f,.055f,White);
            Sleeve(.204f,.271f,.051f,.051f,Steel);
            Sleeve(.26f,.277f,.056f,.05f,Dark);
            Sleeve(.277f,.277f,.05f,.032f,Steel);
            Sleeve(.277f,.277f,.032f,.026f,glow);
            Sleeve(.277f,.277f,.026f,0,0x060b13);
            for(int i=0;i<4;i++)
                Sleeve(.207f+i*.013f,.214f+i*.013f,.053f,.053f,i==1?glow:Dark);
            m.Box(new(0,.041f,-.038f),new(.089f,.042f,.42f),White);
            m.Box(new(0,-.041f,-.038f),new(.085f,.039f,.42f),Steel);
            m.Box(new(0,.065f,-.03f),new(.05f,.008f,.38f),Dark);
            m.Box(new(0,.078f,.143f),new(.015f,.023f,.022f),glow);
            for(int k=-1;k<=1;k+=2)
            {
                m.Box(new(.024f*k,.078f,-.205f),new(.012f,.028f,.022f),Steel);
                m.Box(new(.024f*k,.083f,-.218f),new(.008f,.008f,.006f),glow);
                m.Box(new(.046f*k,0,.074f),new(.018f,.085f,.221f),White);
                m.Box(new(.056f*k,.01f,.074f),new(.006f,.022f,.187f),Dark);
                m.Box(new(.06f*k,.01f,.072f),new(.004f,.009f,.157f),glow);
                for(int j=0;j<7;j++)
                    m.Box(new(.051f*k,0,-.21f+.021f*j),new(.013f,.079f,.011f),Steel);
                m.Box(new(.054f*k,-.012f,-.065f),new(.014f,.044f,.027f),Gold);
            }
            var top=new Vector3(0,-.038f,-.13f);
            var end=new Vector3(0,-.259f,-.26f);
            m.Rod(top,end,.065f,.052f,Dark,12);
            for(int i=0;i<9;i++)
            {
                float t=i*.09f+.16f;
                float r=.067f-.012f*t;
                m.Rod(Vector3.Lerp(top,end,t),Vector3.Lerp(top,end,t+.046f),r,r,i==7?Gold:Steel,12);
            }
            m.Rod(end,end+new Vector3(0,-.015f,-.009f),.066f,.061f,White,12);
            m.Rod(end+new Vector3(0,-.015f,-.009f),end+new Vector3(0,-.018f,-.0108f),.061f,0,Dark,12);
            m.Rod(new(0,-.05f,-.049f),new(0,-.105f,-.072f),.012f,.008f,Gold);
            m.Rod(new(0,-.05f,.011f),new(0,-.126f,-.021f),.012f,.012f,Dark);
            m.Rod(new(0,-.126f,-.021f),new(0,-.126f,-.144f),.012f,.012f,Dark);
            if(family==1)
            {
                m.Box(new(0,.002f,.105f),new(.167f,.138f,.29f),Steel);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 p=new(.050f*side,0,0);
                    m.Rod(p+Z(.23f),p+Z(.46f),.048f,.048f,Dark,16);
                    m.Rod(p+Z(.46f),p+Z(.47f),.049f,.035f,glow,16);
                    m.Rod(p+Z(.47f),p+Z(.47f),.035f,0,Dark,16);
                    for(int i=0;i<5;i++)m.Box(new(.085f*side,0,.03f+i*.041f),new(.008f,.082f,.014f),glow);
                }
                m.Box(new(0,-.076f,.19f),new(.12f,.048f,.26f),Dark);
            }
            if(family==2)
            {
                m.Rod(Z(.277f),Z(.462f),.032f,.018f,glow,16);
                for(int i=0;i<4;i++)
                {
                    float z=.27f+i*.052f;
                    m.Rod(Z(z),Z(z+.014f),.082f,.082f,Steel,24);
                    m.Rod(Z(z+.014f),Z(z+.023f),.082f,.059f,glow,24);
                    m.Rod(Z(z+.023f),Z(z+.023f),.059f,.044f,Dark,24);
                }
                for(int side=-1;side<=1;side+=2)
                    m.Box(new(.078f*side,0,.24f),new(.022f,.048f,.44f),White);
            }
            return m.Build(family==0?"Ion sidearm":family==1?"Scattergun":"Arc emitter");
        }

        static Mesh Halo()
        {
            var m=new Shapes();
            // Soft additive falloff without six per-pixel lights.
            m.Band(Vector3.zero,0,0,.145f,.205f,0,0x107677c,64);
            m.Band(Vector3.zero,0,0,.205f,.295f,0x107677c,0,64);
            m.Band(Vector3.zero,0,.33f,.19f,.136f,0x1054b62,0,48);
            m.Band(Vector3.zero,0,.003f,.21f,.2f,Cyan,-1,64);
            m.Band(Vector3.zero,.018f,.021f,.16f,.156f,0x1c6fffa,-1,48);
            for(int i=0;i<36;i++)
            {
                var d=Shapes.Dir(i*Mathf.PI/18);
                m.Box(d*.235f,new(.008f,.006f,i%3==0?.05f:.015f),i%3==0?Cyan:White,0,i*10);
                if(i%3==0)m.Stone(d*.19f+Vector3.up*(.05f+.03f*(i%5)),.006f,.032f,Cyan);
            }
            return m.Build("Induction halo");
        }

        public Sidearm(Transform parent)
        {
            foreach(var r in parent.GetComponentsInChildren<MeshRenderer>())r.enabled=false;
            if(!pistol)
            {
                pistol=Model();ring=Halo();
                finish=new Material(Resources.Load<Shader>("Expedition/ExpeditionSurface"));
                light=new Material(Resources.Load<Shader>("Expedition/Induction"));
                texture=DetailMap.Create();
                finish.SetTexture("_DetailTex",texture);
            }
            references++;
            Transform Attach(Mesh geometry)
            {
                var part=new GameObject(geometry.name);
                part.transform.SetParent(parent,false);
                part.AddComponent<MeshFilter>().sharedMesh=geometry;
                var renderer=part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=geometry==ring?light:finish;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                return part.transform;
            }
            Attach(pistol);
            motion=parent.gameObject.AddComponent<MotionPlayer>();
            halo=Attach(ring);
            halo.localPosition=Vector3.down*.35f;
        }
        public void Draw(bool hover,float time)
        {
            halo.gameObject.SetActive(hover);
            motion.Play(hover?"Hover":"Held",hover?time%4:0);
        }
        public void Dispose()
        {
            if(--references!=0)return;
            Object.Destroy(pistol);Object.Destroy(ring);Object.Destroy(light);Object.Destroy(finish);Object.Destroy(texture);
            pistol=ring=null;
        }
    }
}
