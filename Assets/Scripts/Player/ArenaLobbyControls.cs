using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Keep the serialized PC menu layout. The selected number counts headsets;
// ServerHandler adds one extra Photon slot for the administrator.
internal static class ArenaLobbyControls
{
    public static void Bind(ServerHandler server)
    {
        var canvas = GameObject.Find("Canvas");
        if (!canvas) return;
        var root = canvas.transform;
        var primary = root.Find("ButtonStartGame");
        var copy = root.Find("ButtonStartGame (1)");
        if (primary && copy) copy.gameObject.SetActive(false);

        var capacities = root.Find("MaxPlayer");
        if (capacities)
        {
            foreach (var button in capacities.GetComponentsInChildren<Button>(true))
            {
                var text = button.GetComponentInChildren<TMP_Text>(true);
                if (!text || !int.TryParse(text.text.Trim(), out int limit)) continue;
                TrimHitArea(button);
                if (limit < 1 || limit > ArenaEntries.Count)
                {
                    button.gameObject.SetActive(false);
                    continue;
                }
                button.interactable = true;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => server.OnSetMaxPlayer(limit));
            }
        }

        if (primary && primary.TryGetComponent<Button>(out var start)) TrimHitArea(start);
        var close = root.Find("ButtonCloseLobby");
        if (close && close.TryGetComponent<Button>(out var stop)) TrimHitArea(stop);
        var exit = root.Find("ButtonExit");
        if (exit && exit.TryGetComponent<Button>(out var quit) && quit.onClick.GetPersistentEventCount() == 0)
            quit.onClick.AddListener(Quit);
    }

    static void TrimHitArea(Button button)
    {
        // The artwork is 175 units high; adjacent centres are 104 units apart.
        if (button.targetGraphic)
            button.targetGraphic.raycastPadding = new Vector4(0, 40, 0, 40);
        foreach (var label in button.GetComponentsInChildren<TMP_Text>(true))
            label.raycastTarget = false;
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}

