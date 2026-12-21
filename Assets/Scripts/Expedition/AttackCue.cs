using UnityEngine;

namespace VRClub.Expedition
{
    internal sealed class AttackCue
    {
        static readonly int Progress=Shader.PropertyToID("_FadeProgress");
        static readonly int Front=Shader.PropertyToID("_Front");
        static readonly int Clock=Shader.PropertyToID("_Clock");
        readonly MaterialPropertyBlock properties=new();
        readonly Renderer renderer;
        public Transform Anchor {get;}
        public AttackCue(Transform anchor,Material material,Color color,float x,float z,int mode=0,float intensity=1)
        {
            Anchor=anchor;
            renderer=anchor.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            properties.SetColor("_LightColor",color);
            properties.SetVector("_Shape",new Vector4(x,z,mode,intensity));
            renderer.enabled=false;
        }

        // Evaluate from timestamps, including when joining in the middle of a wind-up.
        public void Sample(float now,float since,float release,float rise=.4f,float decay=.3f,float front=-4)
        {
            float t=Mathf.Min((now-since)/rise,1-(now-release)/decay);
            float progress=Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
            if(progress<=0 && !renderer.enabled)return;
            properties.SetFloat(Progress,progress);
            properties.SetFloat(Clock,now);
            properties.SetFloat(Front,front);
            renderer.SetPropertyBlock(properties);
            renderer.enabled=progress>0;
        }

        public static Texture2D Noise()
        {
            const int n=128;
            var tex=new Texture2D(n,n,TextureFormat.R8,true,true)
                {name="Perlin ripple",wrapMode=TextureWrapMode.Repeat};
            var bytes=new byte[n*n];
            for(int j=0;j<n;j++)for(int i=0;i<n;i++)
            {
                float u=i/(float)n,v=j/(float)n;
                float Row(float y)=>Mathf.Lerp(Mathf.PerlinNoise(10+u*9,y),Mathf.PerlinNoise(1+u*9,y),u);
                bytes[j*n+i]=(byte)(255*Mathf.Clamp01(Mathf.Lerp(Row(10+v*9),Row(1+v*9),v)));
            }
            tex.SetPixelData(bytes,0);tex.Apply(true,true);
            return tex;
        }
    }
}
