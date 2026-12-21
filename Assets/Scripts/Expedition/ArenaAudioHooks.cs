using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.SceneManagement;
using System.Collections;

namespace VRClub.Expedition
{
    internal static class ArenaAudioHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded-=Loaded;
            SceneManager.sceneLoaded+=Loaded;
        }
        static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="Client" && scene.name!="Server" && scene.name!="MainRoom")return;
            var pool=ExpeditionAudio.Ensure();
            pool.StartCoroutine(Connect(pool,scene));
        }
        static IEnumerator Connect(ExpeditionAudio pool,Scene scene)
        {
            yield return null; // Lobby binds its capacity buttons in Start.
            if(!Object.FindFirstObjectByType<AudioListener>() && Camera.main)
                Camera.main.gameObject.AddComponent<AudioListener>();
            foreach(var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(b.gameObject.scene!=scene)continue;
                string cue=b.name.Contains("Start") || b.name.Contains("Create")?"Confirm":"Click";
                b.onClick.AddListener(()=>{if(pool)pool.Notify(cue);});
            }
            if(scene.name!="MainRoom")pool.Notify("Entry");
        }
        public static bool Eye(int actor,int local,out Vector3 eye)
        {
            if(actor!=local)return PlayerNetwork.TryTrackedEye(actor,out eye);
            var camera=Camera.main;
            eye=camera?camera.transform.position:default;
            return camera;
        }
        public static void Rumble(float amount)
        {
            Pulse(XRNode.LeftHand,amount);Pulse(XRNode.RightHand,amount);
        }
        static void Pulse(XRNode hand,float amount)
        {
            var device=InputDevices.GetDeviceAtXRNode(hand);
            if(device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0,amount,.066f);
        }
    }
}

