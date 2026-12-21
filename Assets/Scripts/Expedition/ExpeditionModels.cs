using UnityEngine;

namespace VRClub.Expedition
{
    internal static class ExpeditionModels
    {
        public static Shapes Crystal()
        {
            var m=new Shapes();
            m.Band(Vector3.zero,-.46f,.08f,0,.244f,0x126aabf,0x1a8fffa,6);
            m.Band(Vector3.zero,.08f,.52f,.244f,0,0x198e8ff,0x1ffffff,6);
            for(int i=0;i<3;i++)m.Stone(Shapes.Dir(i*2.0944f)*.32f,.045f,.22f,0x178ffed);
            return m;
        }
    }
}
