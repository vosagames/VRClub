using UnityEngine;

namespace VRClub.Expedition
{
    public sealed class LevelTransitionController : MonoBehaviour
    {
        GameObject hall,screen,visible,target;
        Renderer deck;
        Material liquid;

        public void Setup(GameObject shell,GameObject gate,Material surface)
        {
            hall=shell;screen=gate;liquid=surface;
            deck=GameObject.Find("Arena Floor 5x5")?.GetComponent<Renderer>();
            hall.SetActive(true);
            screen.SetActive(false);
        }
        public void To(GameObject destination)=>target=destination;

        // The last fully revealed world stays behind the gate until the cut.
        public void Sample(float fraction)
        {
            float t=Mathf.Clamp01(fraction);
            if(t>=.34f && (hall || visible!=target))
            {
                if(hall)
                {
                    hall.SetActive(false);
                    Destroy(hall);
                    hall=null;
                    if(deck)deck.enabled=false;
                }
                if(visible)visible.SetActive(false);
                visible=target;
                visible.SetActive(true);
            }
            screen.SetActive(t<1);
            if(t>=1)return;
            float aperture=t<.34f?1-t/.34f:(t-.34f)/.66f;
            liquid.SetFloat("_Open",Mathf.SmoothStep(0,1,aperture));
            liquid.SetFloat("_Clock",t*5);
        }
        void OnDestroy(){if(deck)deck.enabled=true;}
    }
}
