using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("VR Club/Waiting Graphic")]
public sealed class VRWaitingGraphic : MaskableGraphic
{
    [SerializeField] bool spinner = false;
    [SerializeField] bool connected = false;

    void Update()
    {
        if (spinner && Application.isPlaying) rectTransform.Rotate(0, 0, -100f * Time.unscaledDeltaTime);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (spinner)
        {
            float radius = r.width * 0.47f;
            for (int j = 0; j < 96; ++j)
            {
                float a = j * Mathf.PI / 48, b = (j + 1) * Mathf.PI / 48;
                Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 v = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                float glow = 1 - Mathf.SmoothStep(0, 1, j / 78f);
                byte tone = (byte)(65 + 190 * glow);
                Quad(vh, u*(radius-8), v*(radius-8), v*radius, u*radius, Gray(tone));
            }
            return;
        }

        Plate(vh, r, 30, Gray(119));
        r.xMin += 2; r.yMin += 2; r.xMax -= 2; r.yMax -= 2;
        Plate(vh, r, 28, new Color32(23, 24, 25, 255));
        Bar(vh, -277, -87, 2, 174, 76);
        Bar(vh, 344, 82, 64, 6, 233);
        Bar(vh, 418, 82, 64, 6, connected ? (byte)233 : (byte)76);
    }

    static Color32 Gray(byte v) => new Color32(v,v,v,255);

    static void Bar(VertexHelper h, float x, float y, float w, float height, byte tone)
    {
        Quad(h, new Vector2(x,y), new Vector2(x,y+height),
            new Vector2(x+w,y+height), new Vector2(x+w,y), Gray(tone));
    }

    static void Quad(VertexHelper h, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
    {
        int n = h.currentVertCount;
        h.AddVert(a,col,Vector2.zero); h.AddVert(b,col,Vector2.zero);
        h.AddVert(c,col,Vector2.zero); h.AddVert(d,col,Vector2.zero);
        h.AddTriangle(n,n+1,n+2); h.AddTriangle(n,n+2,n+3);
    }

    static void Plate(VertexHelper h, Rect r, float rad, Color32 col)
    {
        int n = h.currentVertCount;
        h.AddVert(r.center,col,Vector2.zero);
        for (int k = 0; k < 4; k++)
        {
            var c = new Vector2(k == 0 || k == 3 ? r.xMax-rad : r.xMin+rad,
                                k < 2 ? r.yMax-rad : r.yMin+rad);
            for (int j = 0; j <= 10; j++)
            {
                float a = (k + j/10f) * Mathf.PI * 0.5f;
                h.AddVert(c + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*rad,col,Vector2.zero);
                int i = h.currentVertCount-1;
                if (i > n+1) h.AddTriangle(n,i,i-1);
            }
        }
        h.AddTriangle(n,n+1,h.currentVertCount-1);
    }
}
