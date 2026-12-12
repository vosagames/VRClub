using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ServerUILogMenu : MonoBehaviour
{
    [SerializeField] private ServerHandler serverHandler;
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private GameObject buttonWriteMaxPlayers, buttonOpenLobby, buttonStartGame, buttonExit;
    [SerializeField] private List<GameObject> playerList = new List<GameObject>();
    private int counter;
    private void OnEnable()
    {
        serverHandler.ConnectedToMaster += OnServerConnection;
        serverHandler.MaxPlayerWrite += OnMaxPlayerWrite;
        serverHandler.CreatedLobby += OnCreatedLobby;
        serverHandler.EnteredPlayer += OnEnteredPlayer;
        serverHandler.CreateLobby += OnCreateLobby;
        serverHandler.PlayerJoined += OnPlayerJoined;
    }
    private void OnDisable()
    {
        serverHandler.ConnectedToMaster -= OnServerConnection;
        serverHandler.MaxPlayerWrite -= OnMaxPlayerWrite;
        serverHandler.CreatedLobby -= OnCreatedLobby;
        serverHandler.EnteredPlayer -= OnEnteredPlayer;
        serverHandler.CreateLobby -= OnCreateLobby;
        serverHandler.PlayerJoined -= OnPlayerJoined;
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
        infoText.text = "Подключились! Укажите количество игроков.";
        buttonOpenLobby.gameObject.SetActive(false);
        buttonWriteMaxPlayers.gameObject.SetActive(true);
    }
    private void OnMaxPlayerWrite()
    {
        infoText.text = "Готово! Теперь можно открыть лобби!";
        buttonOpenLobby.gameObject.SetActive(true);
        buttonWriteMaxPlayers.gameObject.SetActive(false);
    }
    private void OnCreatedLobby()
    {
        infoText.text = "Лобби открыто! Ожидаем игроков.";
        buttonOpenLobby.gameObject.SetActive(false);
        buttonStartGame.gameObject.SetActive(true);
    }
    private void OnEnteredPlayer()
    {
        playerList[counter].gameObject.SetActive(true);
        counter++;
    }
    private void OnCreateLobby()
    {
        buttonOpenLobby.gameObject.SetActive(false);
        infoText.text = "Открываем лобби...";
    }
    private void OnPlayerJoined()
    {
        infoText.text = "Ждем когда админ запустит игру...";
        buttonExit.SetActive(false);
    }
    

}
