using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;

public class ServerUILogMenu : MonoBehaviour
{
    [SerializeField] private ServerHandler serverHandler;
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private GameObject buttonWriteMaxPlayers, buttonOpenLobby, buttonStartGame, buttonExit, playersListPanel, buttonCloseRoom;
    [SerializeField] private List<GameObject> playerList = new List<GameObject>();
    private int counter = -1;
    private bool monitoring;
    private bool canStart, starting;
    private int shownZones = -1;

    private void Update()
    {
        if (!monitoring || !PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) return;
        var room = PhotonNetwork.CurrentRoom;
        int count = room.PlayerCount - 1;
        bool ready = PlayerNetwork.AllEntrantsReady;
        int zones = 0;
        for (int i = 0; i < ArenaEntries.Count; ++i)
        {
            int owner = ArenaEntries.Owner(room, i);
            if (owner <= 0 || !room.Players.ContainsKey(owner)) continue;
            zones |= (PlayerNetwork.AtEntry(owner, i) ? 2 : 1) << (2 * i);
        }
        if (counter == count && canStart == ready && shownZones == zones && starting == serverHandler.Starting) return;
        counter = count;
        canStart = ready;
        shownZones = zones;
        starting = serverHandler.Starting;
        int row = 0;
        for (int i = 0; i < ArenaEntries.Count && row < playerList.Count; ++i)
        {
            int state = (zones >> (2 * i)) & 3;
            if (state == 0) continue;
            var item = playerList[row++];
            item.SetActive(true);
            var label = item.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = ArenaEntries.Labels[i] + (state == 2 ? "   Готов" : "   Ждём");
        }
        for (; row < playerList.Count; ++row) playerList[row].SetActive(false);
        buttonStartGame.GetComponent<Button>().interactable = ready && !starting;
        buttonCloseRoom.GetComponent<Button>().interactable = !starting;
        infoText.text = starting ? "Запускаем сессию…" :
            count == 0 ? "Нет игроков. Можно запустить без шлемов." :
            $"Игроков {count} из {room.MaxPlayers - 1}. " + (ready ? "Можно запускать." : "Ждём привязки к точкам.");
    }
    private void OnEnable()
    {
        serverHandler.ConnectedToMaster += OnServerConnection;
        serverHandler.MaxPlayerWrite += OnMaxPlayerWrite;
        serverHandler.CreatedLobby += OnCreatedLobby;

        serverHandler.CreateLobby += OnCreateLobby;
        serverHandler.PlayerJoined += OnPlayerJoined;
        serverHandler.LeaveRoom += OnCloseRoom;
    }
    private void OnDisable()
    {
        serverHandler.ConnectedToMaster -= OnServerConnection;
        serverHandler.MaxPlayerWrite -= OnMaxPlayerWrite;
        serverHandler.CreatedLobby -= OnCreatedLobby;

        serverHandler.CreateLobby -= OnCreateLobby;
        serverHandler.PlayerJoined -= OnPlayerJoined;
        serverHandler.LeaveRoom -= OnCloseRoom;
    }
    private void Start()
    {
        infoText.text = "Подключаемся к серверам...";
        buttonWriteMaxPlayers.gameObject.SetActive(false);
        buttonOpenLobby.gameObject.SetActive(false);
        buttonStartGame.gameObject.SetActive(false);
    }
    private void OnServerConnection()
    {
        StopAllCoroutines();
        monitoring = false;
        buttonStartGame.SetActive(false);
        buttonCloseRoom.SetActive(false);
        playersListPanel.SetActive(false);
        infoText.text = "Выберите лимит игроков — 2 или 4.";
        foreach (var button in buttonWriteMaxPlayers.GetComponentsInChildren<Button>(true))
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label && int.TryParse(label.text.Trim(), out int count) && count > ArenaEntries.Count)
                button.interactable = false;
        }
        buttonOpenLobby.gameObject.SetActive(false);
        buttonWriteMaxPlayers.gameObject.SetActive(true);
    }
    private void OnMaxPlayerWrite()
    {
        infoText.text = "Готово! Теперь можно открыть лобби!";
        buttonOpenLobby.GetComponent<Button>().interactable = true;
        buttonWriteMaxPlayers.GetComponent<Animator>().SetTrigger("Hide");
        StartCoroutine(ControlObject(buttonWriteMaxPlayers, 0.5f, false));
        StartCoroutine(ControlObject(buttonOpenLobby, 0.5f, true));
    }
    private IEnumerator ControlObject(GameObject obj, float delay, bool state)
    {
        yield return new WaitForSeconds(delay);
        obj.SetActive(state);
    }
    private void OnCloseRoom()
    {
        monitoring = false;
        infoText.text = "Закрываем лобби...";
        buttonStartGame.SetActive(false);
        buttonCloseRoom.GetComponent<Button>().interactable = false;
        buttonStartGame.GetComponent<Button>().interactable = false;
        StartCoroutine(ControlObject(buttonCloseRoom, 0.25f, false));
        StartCoroutine(ControlObject(buttonOpenLobby, 0.25f, false));
        playersListPanel.SetActive(false);
    }

    private void OnCreatedLobby()
    {
        StopAllCoroutines();
        buttonOpenLobby.SetActive(false);
        infoText.text = "Лобби открыто.";
        buttonCloseRoom.GetComponent<Button>().interactable = true;
        monitoring = true;
        counter = -1;
        buttonStartGame.GetComponent<Button>().interactable = false;
        buttonStartGame.gameObject.SetActive(true);
        StartCoroutine(ControlObject(buttonCloseRoom, 0.25f, true));
        playersListPanel.SetActive(true);
    }
    private void OnCreateLobby()
    {
        buttonOpenLobby.GetComponent<Button>().interactable = false;
        StartCoroutine(ControlObject(buttonOpenLobby, 0.5f, false));
        infoText.text = "Открываем лобби...";
    }
    private void OnPlayerJoined()
    {
        infoText.text = "Ждем когда админ запустит игру...";
        buttonExit.SetActive(false);
    }
    

}
