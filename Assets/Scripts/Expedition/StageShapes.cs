using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRClub.Expedition
{
    // Flat-shaded vertex colours let a whole landscape share one material.
    internal sealed class Shapes
    {
        readonly List<Vector3> vertices=new();
        readonly List<Color> colors=new();
        readonly List<int> indices=new();

        static Color Paint(int rgb)
        {
            var c=new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,
                rgb>=0x2000000?(rgb>>24)*.1f:(rgb&0x1000000)==0?1:0);
            return QualitySettings.activeColorSpace==ColorSpace.Linear ? c.linear : c;
        }

        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color,int upper=-1)
        {
            int n=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            Color low=Paint(color),high=upper<0?low:Paint(upper);
            colors.Add(low);colors.Add(low);colors.Add(high);colors.Add(high);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        public void Box(Vector3 p,Vector3 size,int color,float tilt=0,float yaw=0)
        {
            Quaternion q=Quaternion.Euler(0,yaw,tilt);
            var x=q*Vector3.right*(size.x*.5f);
            var y=q*Vector3.up*(size.y*.5f);
            var z=q*Vector3.forward*(size.z*.5f);
            Face(p-x-y+z,p+x-y+z,p+x+y+z,p-x+y+z,color);
            Face(p+x-y-z,p-x-y-z,p-x+y-z,p+x+y-z,color);
            Face(p-x-y-z,p-x-y+z,p-x+y+z,p-x+y-z,color);
            Face(p+x-y+z,p+x-y-z,p+x+y-z,p+x+y+z,color);
            Face(p-x+y+z,p+x+y+z,p+x+y-z,p-x+y-z,color);
            Face(p-x-y-z,p+x-y-z,p+x-y+z,p-x-y+z,color);
        }
        public static Vector3 Dir(float angle)=>new(Mathf.Sin(angle),0,Mathf.Cos(angle));
        public void Band(Vector3 p,float low,float high,float r,float top,int color,int upper=-1,int sides=8,float depth=1)
        {
            Vector3 Point(int i,float y,float radius)
            {
                var d=Dir(i*Mathf.PI*2/sides);
                return p+new Vector3(d.x*radius,y,d.z*radius*depth);
            }
            for(int i=0;i<sides;i++)
                Face(Point(i,low,r),Point(i+1,low,r),Point(i+1,high,top),Point(i,high,top),color,upper);
        }
        public void Rod(Vector3 a,Vector3 b,float radius,float tip,int color,int sides=10)
        {
            var axis=b-a;
            var rot=Quaternion.FromToRotation(Vector3.up,axis.sqrMagnitude>0?axis:Vector3.forward);
            for(int j=0;j<sides;j++)
            {
                var u=rot*Dir(2*Mathf.PI*j/sides);
                var v=rot*Dir(2*Mathf.PI*(j+1)/sides);
                Face(a+u*radius,a+v*radius,b+v*tip,b+u*tip,color);
            }
        }

        public void Oval(Vector3 center,Vector3 radius,int color,int sides=12,int rows=7)
        {
            for(int j=0;j<rows;j++)
            {
                float a=Mathf.PI*(j/(float)rows-.5f),b=a+Mathf.PI/rows;
                Band(center,Mathf.Sin(a)*radius.y,Mathf.Sin(b)*radius.y,
                     Mathf.Max(0,Mathf.Cos(a))*radius.x,Mathf.Max(0,Mathf.Cos(b))*radius.x,
                     color,-1,sides,radius.z/radius.x);
            }
        }

        public void Stone(Vector3 p,float r,float height,int color,float depth=1,int sides=7)
        {
            Band(p,-height*.5f,-height*.17f,.05f*r,r,color,-1,sides,depth);
            Band(p,-height*.17f,height*.25f,r,r*.88f,color,-1,sides,depth);
            Band(p,height*.25f,height*.5f,r*.88f,0,color,-1,sides,depth);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color,int top=-1)=>Face(a,b,c,d,color,top);

        public Mesh Build(string name)
        {
            Mesh m=new(){name=name};
            if(vertices.Count>65534)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(vertices);m.SetColors(colors);m.SetTriangles(indices,0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.UploadMeshData(true);
            return m;
        }
    }

    internal static class Landscapes
    {
        const int Glow=0x1000000;
        public static Shapes Make(int stage)
        {
            var m=new Shapes();
            var random=new System.Random(2381+stage);
            float Range(float a,float b)=>a+(float)random.NextDouble()*(b-a);
            const int Sky=0x2000000,Floor=0x3000000,Bark=0x4ffffff,Leaf=0x5000000,Mote=0x6000000,Rune=0x7000000,Rock=0x8ffffff;
            var up=Vector3.up;
            float radius=stage==1?7:stage==0?13:46;
            m.Band(Vector3.zero,-radius,radius*1.42f,radius,radius,Sky,-1,96);
            m.Band(Vector3.zero,radius*1.42f,radius*1.43f,radius,0,Sky,-1,96);
            m.Band(Vector3.zero,-radius,-radius-.1f,radius,0,Sky,-1,96);
            float ground=stage==2?9.7f:radius+.05f;
            m.Band(Vector3.zero,-.003f,-.003f,ground,0,Floor,-1,96);
            int rim=stage==0?0x1ffdf95:stage==1?0x1ffbe74:0x1ffb45e;
            if(stage==0)
            {
                for(int i=0;i<7;i++)
                {
                    float a=i*.8976f;
                    var p=Shapes.Dir(a)*Range(10,11.8f);
                    m.Rod(p,p+up*2,.65f,.38f,Bark,15);
                    m.Rod(p+up*2,p+up*6,.38f,.31f,Bark,15);
                    for(int j=0;j<7;j++)
                    {
                        var d=Shapes.Dir(j*.9f);
                        m.Rod(p+up*.62f,p+d*1.76f,.38f,.055f,Bark,7);
                        var tip=p+d*2.7f+up*Range(6,9);
                        m.Rod(p+up*Range(3.3f,5),tip,.32f,.085f,Bark,8);
                        var vine=tip;
                        for(int n=1;n<=7;n++){
                            var v=tip-up*(n*.42f)+d*(.18f*Mathf.Sin(n*.75f));
                            m.Rod(vine,v,.019f,.015f,0x495929,4);
                            vine=v;
                        }
                    }
                }
                for(int i=0;i<1650;i++){
                    var p=Shapes.Dir(i*2.4f)*Range(3.6f,10.8f);
                    for(int j=0;j<4;j++){
                        var x=Shapes.Dir(j*1.6f+i)*.016f;
                        var h=p+up*Range(.08f,.32f)+Vector3.Cross(x,up)*6;
                        m.Quad(p-x,p+x,h,h,Leaf+0x344c21,Leaf+(i%2==0?0xc6ce65:0x829642));
                    }
                    if(i%9!=0)continue;
                    var bud=p+up*Range(.18f,.38f);
                    m.Rod(p,bud,.006f,.004f,0x456324,4);
                    for(int n=0;n<6;n++){
                        var d=Shapes.Dir(n*1.0472f)*.041f;
                        var x=Vector3.Cross(up,d)*.34f;
                        m.Quad(bud,bud+d*.52f-x,bud+d+up*.012f,bud+d*.52f+x,i%4==0?0xc8aeeb:0xfff6dc);
                    }
                    m.Band(bud,.001f,.012f,.014f,0,0xffb532,-1,6);
                }
                for(int i=0;i<24;i++){
                    var p=Shapes.Dir(i*2.4f)*Range(7.9f,11);
                    m.Stone(p,Range(.28f,1.02f),Range(.5f,1.7f),Rock,1.3f,10);
                }
            }
            else if(stage==1)
            {
                for(int i=0;i<8;i++){
                    float a=i*Mathf.PI*.25f;
                    var d=Shapes.Dir(a);var x=Vector3.Cross(up,d);
                    var p=d*5.62f;
                    m.Band(p,0,.58f,.52f,.42f,0x57473b,-1,12);
                    m.Band(p,.58f,.67f,.47f,.48f,0xaa7c44,-1,12);
                    m.Rod(p+up*.63f,p+up*1.27f-d*.33f,.049f,.04f,0x746459);
                    m.Rod(p+up*1.27f-d*.33f-x*.19f,p+up*1.27f-d*.33f+x*.19f,.068f,.068f,0xc59558);
                    for(int j=0;j<20;j++){
                        var c=p+up*(2.28f+j*.27f)+x*.65f;
                        var axis=j%2==0?x:d;
                        for(int k=0;k<8;k++){
                            Vector3 Link(int z)=>c+up*(.18f*Mathf.Cos(z*.7854f))+axis*(.089f*Mathf.Sin(z*.7854f));
                            m.Rod(Link(k),Link(k+1),.022f,.022f,0x65594f,5);
                        }
                    }
                    if(i%2==0)continue;
                    var crate=p-x*.98f+up*.4f;
                    m.Box(crate,new(.83f,.8f,.8f),0x805537,0,i*45);
                    for(int j=-1;j<=1;j+=2)m.Box(crate+x*j*.32f,new(.066f,.84f,.84f),0x393438,0,i*45);
                }
                for(int j=0;j<32;j++){
                    var d=Shapes.Dir(j*.19635f);
                    m.Box(d*1.29f+up*.001f,new(.236f,.005f,.068f),0x927446,0,j*11.25f);
                    for(int k=-1;k<=1;k+=2)
                        m.Box(d*(1.12f+k*.033f)+up*.002f,new(k==0?.11f:.021f,.004f,k==0?.021f:.077f),Rune+0xffad48,0,j*11.25f+k*31);
                }
            }
            else
            {
                for(int i=0;i<54;i++){
                    var p=Shapes.Dir(i*2.4f)*Range(13,27);
                    float y=Range(-7,-1.1f);
                    m.Band(p,-19,y,5.6f,1.75f,Rock,-1,9);
                    m.Band(p,y,y+.53f,1.75f,0,Rock,-1,9);
                    for(int j=0;j<5;j++){
                        var q=p+Shapes.Dir(j*1.25f)*1.3f;
                        m.Band(q,y-8,y+Range(.04f,1.35f),1.85f,.16f,Rock,-1,7);
                    }
                    if(i%3!=0)continue;
                    float h=Range(1.3f,3.2f);
                    for(int j=0;j<5;j++)m.Band(p,y+.32f+j*h*.15f,y+.35f+(j*.15f+.48f)*h,h*(.23f-j*.033f),0,0x243c40,-1,10);
                }
            }
            for(int i=0;i<210;i++){
                var p=Shapes.Dir(i*2.4f)*Range(3.8f,stage==1?6.7f:9)+up*Range(.4f,stage==2?8:4);
                var x=Shapes.Dir(i)*.009f;
                m.Quad(p-x,p+x,p+x+up*.018f,p-x+up*.018f,Mote+(stage==2?0xddeafa:0xffe4a2));
            }

            for(int j=0;j<4;j++)
            {
                var d=Shapes.Dir(j*Mathf.PI*.5f);
                var t=Vector3.Cross(Vector3.up,d);
                for(int k=-6;k<=6;k++)
                    m.Box(d*2.48f+t*(k*.38f)+Vector3.up*.005f,new(.34f,.009f,.024f),rim,0,j*90);
            }
            return m;
        }
    }
}
