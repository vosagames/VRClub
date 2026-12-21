using UnityEngine;
using UnityEngine.UI;

// Local-only instructions. The diagram is oriented from the physical entrance.
internal sealed class ArenaEntryGuide : System.IDisposable
{
    RectTransform guide, progress;
    readonly Text[] numbers = new Text[ArenaEntries.Count];
    readonly Image[] pads = new Image[ArenaEntries.Count];
    Text title, instruction, hold;
    RectTransform aim, route;
    int displayed = -1;
    string pressHint, releaseHint, holdingHint;
    readonly Text message;
    readonly Transform eye;
    readonly bool inLobby;

    public ArenaEntryGuide(Transform camera, bool lobby)
    {
        eye = camera;
        inLobby = lobby;
        var panel = new GameObject("Local arena status", typeof(RectTransform), typeof(Canvas));
        panel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var root = (RectTransform)panel.transform;
        root.SetParent(eye, false);
        root.localPosition = new Vector3(0, -0.16f, 1.4f);
        root.localScale = Vector3.one * 0.001f;
        root.sizeDelta = new Vector2(1300, 265);
        message = new GameObject("Status", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        message.rectTransform.SetParent(root, false);
        message.rectTransform.sizeDelta = root.sizeDelta;
        message.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        message.fontSize = 34;
        message.supportRichText = true;
        message.alignment = TextAnchor.MiddleCenter;
        message.raycastTarget = false;
        message.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
        BuildGuide();
    }

    public void Show(string value)
    {
        if (guide && guide.gameObject.activeSelf) guide.gameObject.SetActive(false);
        if (!message) return;
        message.transform.parent.gameObject.SetActive(value.Length != 0);
        if (message.text == value) return;
        message.text = value;
    }

    public void Dispose()
    {
        if (guide) Object.Destroy(guide.gameObject);
        if (message) Object.Destroy(message.transform.parent.gameObject);
    }

    static RectTransform Box(Transform parent, string name, float x, float y, float width, float height, float tone)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.raycastTarget = false;
        image.color = new Color(tone, tone, tone);
        var r = image.rectTransform;
        r.SetParent(parent, false);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(width, height);
        return r;
    }

    Text Caption(float x, float y, float width, int size, string value)
    {
        var t = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(guide, false);
        t.rectTransform.anchoredPosition = new Vector2(x,y);
        t.rectTransform.sizeDelta = new Vector2(width, size * 2);
        t.font = message.font;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.text = value;
        return t;
    }

    RectTransform Arrow(float tone)
    {
        var line = Box(guide,"Arrow",0,0,9,80,tone);
        for (int i = -1; i <= 1; i += 2)
        {
            var wing = Box(line,"Tip",i*10,0,9,37,tone);
            wing.anchorMin = wing.anchorMax = new Vector2(.5f,1);
            wing.anchoredPosition = new Vector2(i*10,-10);
            wing.localRotation = Quaternion.Euler(0,0,i*42);
        }
        return line;
    }

    static void Point(RectTransform arrow, Vector2 from, Vector2 to)
    {
        Vector2 direction = to - from;
        arrow.anchoredPosition = (from + to) * .5f;
        arrow.sizeDelta = new Vector2(9, direction.magnitude);
        arrow.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(direction.x,direction.y)*Mathf.Rad2Deg);
    }

    void BuildGuide()
    {
        guide = (RectTransform)new GameObject("My entry",typeof(RectTransform),typeof(Canvas)).transform;
        guide.SetParent(eye,false);
        guide.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        guide.localPosition = new Vector3(0,inLobby ? -.14f : -.48f,1.35f);
        guide.localScale = Vector3.one * .001f;
        guide.sizeDelta = new Vector2(1120,510);
        Box(guide,"Panel",0,0,1120,510,.065f);
        Box(guide,"Outline",-305,15,400,400,.46f);
        Box(guide,"Room",-305,15,394,394,.13f);
        Box(guide,"Centre",-305,15,34,6,1);
        Box(guide,"Centre",-305,15,6,34,1);
        Caption(-305,-217,260,32,"ВХОД");
        route = Arrow(.66f);
        aim = Arrow(1);
        for (int i = 0; i < ArenaEntries.Count; i++)
        {
            Vector3 p = ArenaEntries.Position(i);
            float x = -305 + p.x*84, y = 15 + p.z*84;
            pads[i] = Box(guide,"Pad",x,y,88,88,.23f).GetComponent<Image>();
            numbers[i] = Caption(x,y,88,44,"0"+(i+1));
        }
        title = Caption(223,177,640,55,"");
        instruction = Caption(223,77,640,36,"");
        Caption(223,4,640,36,"2. Смотри в центр по стрелке");
        hold = Caption(223,-70,650,36,"");
        Box(guide,"Track",223,-134,570,9,.3f);
        progress = Box(guide,"Hold",223,-134,570,9,1);
        progress.pivot = new Vector2(0,.5f);
        progress.anchoredPosition = new Vector2(-62,-134);
        Caption(223,-191,650,28,"Сначала подними шлем и найди номер");
        guide.gameObject.SetActive(false);
    }

    public void Draw(int index, float fraction, bool wrong)
    {
        if (!guide.gameObject.activeSelf)
        {
            message.transform.parent.gameObject.SetActive(false);
            guide.gameObject.SetActive(true);
        }
        if (displayed != index)
        {
            displayed = index;
            for (int i = 0; i < ArenaEntries.Count; i++)
            {
                pads[i].color = i==index ? Color.white : new Color(.24f,.24f,.24f);
                numbers[i].color = i==index ? Color.black : Color.white;
            }
            Vector2 pad = pads[index].rectTransform.anchoredPosition;
            Vector2 centre = new Vector2(-305,15);
            Vector2 entrance = new Vector2(-305,-168);
            Point(route,entrance,pad - (pad-entrance).normalized*63);
            Point(aim,pad + (centre-pad).normalized*65,centre + (pad-centre).normalized*25);
            title.text = "<b>Твоя метка   0"+(index+1)+"</b>";
            instruction.text = "1. Встань на номер 0" + (index + 1) + " на полу";
            string key = ArenaEntries.Buttons[index];
            string side = index == 0 || index == 3 ? "слева" : "справа";
            pressHint = "3. Зажми " + key + " " + side + " на 1 секунду";
            releaseHint = "Отпусти кнопку. Нужна " + key + " " + side;
            holdingHint = "Не двигайся. Держи " + key;
        }
        hold.text = wrong ? releaseHint : fraction > 0 ? holdingHint : pressHint;
        progress.localScale = new Vector3(fraction, 1, 1);
    }
}
