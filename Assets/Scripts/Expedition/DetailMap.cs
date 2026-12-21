using UnityEngine;

namespace VRClub.Expedition
{
    // Periodic value noise, shared by terrain, mist and machined surfaces.
    internal static class DetailMap
    {
        static float Noise(float x,float y,int cells)
        {
            float Hash(int a,int b)
            {
                uint v=unchecked((uint)((a%cells)*92837111 ^ (b%cells)*689287499));
                v=unchecked((v^(v>>13))*1274126177u);
                return (v&65535)/65535f;
            }
            x*=cells;y*=cells;
            int i=(int)x,j=(int)y;
            float u=Mathf.SmoothStep(0,1,x-i),v=Mathf.SmoothStep(0,1,y-j);
            return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(i+1,j),u),Mathf.Lerp(Hash(i,j+1),Hash(i+1,j+1),u),v);
        }

        internal static Texture2D Create()
        {
            const int n=128;
            var map=new Texture2D(n,n,TextureFormat.RGBA32,true,true)
                { name="Strata",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear };
            var pixels=new Color32[n*n];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=i%n/(float)n,y=i/n/(float)n;
                float fine=Noise(x,y,128);
                float cloud=.49f*Noise(x,y,4)+.27f*Noise(x,y,8)+.16f*Noise(x,y,16)+.08f*Noise(x,y,32);
                float vein=Mathf.Clamp01(1-24*Mathf.Abs(cloud-.45f));
                pixels[i]=new Color(cloud,fine,vein,1);
            }
            map.SetPixels32(pixels);map.Apply(true,true);
            return map;
        }
    }
}
