using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MainMenu : MonoBehaviour
{
    /// <summary>The GameObject that contains the background image.</summary>
    [SerializeField] private GameObject background;
    /// <summary>The GameObject that contains the title text.</summary>
    [SerializeField] private GameObject title;
    /// <summary>The GameObject parent for the UI for the main menu.</summary>
    public GameObject pcMainMenuUI;
    /// <summary>The mobile version GameObject parent for the UI for the main menu.</summary>
    public GameObject mobileMainMenuUI;
    /// <summary>The GameObject for Play/every level completed button.</summary>
    [SerializeField] private Button playButton;
    /// <summary>The mobile menuGameObject for Play/every level completed button.</summary>
    [SerializeField] private Button mobilePlayButton;
    /// <summary>The GameObject for Play/every level completed button.</summary>
    [SerializeField] private TextMeshProUGUI playButtonText;
    /// <summary>The GameObject for Play/every level completed button.</summary>
    [SerializeField] private TextMeshProUGUI mobilePlayButtonText;
    /// <summary>The GameObject parent for the UI for the level select menu.</summary>
    [SerializeField] private GameObject levelSelectUI;
    /// <summary>The GameObject parent for the UI for the options menu.</summary>
    [SerializeField] private GameObject optionsUI;
    /// <summary>The GameObject that contains the opt in/out button.</summary>
    [SerializeField] private GameObject optButton;
    /// <summary>Time of day behind the menu, as a level number: 0 is W1L1's dawn, 23 is W4L6's night.</summary>
    [SerializeField, Range(0f, 23f)] private float menuTimeOfDay = 23f;
    /// <summary>How many screens wide the menu's city is. Levels are about 2.4.</summary>
    [SerializeField, Range(1f, 2.4f)] private float menuZoom = 2f;
    /// <summary>How fast the menu's city pans, in canvas units per second.</summary>
    [SerializeField] private float menuScrollSpeed = 60f;
    /// <summary>Singleton instance for the Main menu</summary>
    public static MainMenu instance;


    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            instance.gameObject.SetActive(true);
            Destroy(gameObject);
            return;
        }
        
        DontDestroyOnLoad(gameObject);
        BuildBackground();
    }

    /// <summary>Gives the menu the same generated sky and window lights as the levels.</summary>
    private void BuildBackground()
    {
        // The background field is the City image; the sky and windows sit beside it.
        Transform parent = background.transform.parent;
        Image city = background.GetComponent<Image>();
        Image windows = parent.Find("Windows").GetComponent<Image>();
        ProceduralSky sky = ProceduralSky.BuildBackground(
            parent.Find("BG").GetComponent<Image>(), city, windows, SkyPalette.At(menuTimeOfDay), 17);
        gameObject.AddComponent<MenuSkylineScroll>().Set(city, windows, sky, menuZoom, menuScrollSpeed);
    }

    private void Start() {
        StartCoroutine(SetPlayButton());
    }

    /// <summary>
    /// Toggles what the opt button says and does based on whether currently
    /// opted in or out.
    /// </summary>
    public void ToggleOpt()
    {
        if (!OnlineServices.online)
        {
            Debug.Log("Offline, can't toggle Opt status");
            return;
        }

        if (optButton.GetComponentInChildren<TextMeshProUGUI>().text == "Opt In")
        {
            OptIn();
        }
        else
        {
            OptOut();
        }
    }
    
    /// <summary>Opt out of game data collection.</summary>
    public void OptOut()
    {
        Settings.instance.optedIn = false;
        Debug.Log("Opted out of analytics");

        // var choice = new Dictionary<string, object>{ { "AnalyticsOptChoice", "Opt Out" } };
        // await CloudSaveService.Instance.Data.Player.SaveAsync(choice);
        OnlineServices.ChangeDataCollection(false);
        string optLabel;
        if (OnlineServices.online) optLabel = "Opt In";
        else optLabel = "Opted in (Offline)";
        optButton.GetComponentInChildren<TextMeshProUGUI>().text = optLabel;
    }

    /// <summary>Opt into game data collection.</summary>
    public void OptIn()
    {
        Settings.instance.optedIn = true;
        Debug.Log("Opted in to analytics");

        // var choice = new Dictionary<string, object>{ { "AnalyticsOptChoice", "Opt In" } };
        // await CloudSaveService.Instance.Data.Player.SaveAsync(choice);
        OnlineServices.ChangeDataCollection(true);
        string optLabel;
        if (OnlineServices.online) optLabel = "Opt Out";
        else optLabel = "Opted out (Offline)";
        optButton.GetComponentInChildren<TextMeshProUGUI>().text = optLabel;
    }

    /// <summary>
    /// Request your data be deleted.
    /// </summary>
    public void RequestDataDelection()
    {
        if (!OnlineServices.online)
        {
            Debug.Log("Offline, can't request data deletion");
            return;
        }
        OnlineServices.RequestDataDeletion();
    }

    /// <summary>Start the unbeaten level or open level select if nothing unbeaten.</summary>
    public void Play()
    {
        Timer.instance.ResetInactivityTimer();
        if (LevelSelect.instance.loading)
            return;
        Level nextLevel = LevelSelect.instance.GetNextUnbeatenLevel();
        if (nextLevel == null) 
            OpenLevelSelect();
        else 
        {
            StartCoroutine(LevelSelect.instance.LoadLevel(nextLevel));
        }
    }

    public void OpenMainMenu()
    {
        Timer.instance.ResetInactivityTimer();
        pcMainMenuUI.SetActive(Settings.instance.platform == PlatformType.Computer);
        mobileMainMenuUI.SetActive(Settings.instance.platform == PlatformType.Phone);
        StartCoroutine(SetPlayButton());
        levelSelectUI.SetActive(false);
        optionsUI.SetActive(false);
    }

    public IEnumerator SetPlayButton()
    {
        while (!LevelSelect.instance || LevelSelect.instance.loading) yield return null;
        Level nextLevel = LevelSelect.instance.GetNextUnbeatenLevel();

        if (nextLevel != null)
        {
            playButton.interactable = true;
            playButtonText.text = "Play";   
            playButton.GetComponent<RectTransform>().sizeDelta = new Vector2(700, 250);

            mobilePlayButton.interactable = true;
            mobilePlayButtonText.text = "Play";   
            mobilePlayButton.GetComponent<RectTransform>().sizeDelta = new Vector2(600, 300);
        }
        else
        {
            playButton.interactable = false;
            playButtonText.text = "All Levels Completed";
            playButton.GetComponent<RectTransform>().sizeDelta = new Vector2(1850, 250);
            mobilePlayButton.interactable = false;
            mobilePlayButtonText.text = "All Levels Completed";
            mobilePlayButton.GetComponent<RectTransform>().sizeDelta = new Vector2(2000, 300);
        }
    }

    public void OpenLevelSelect()
    {
        Timer.instance.ResetInactivityTimer();
        pcMainMenuUI.SetActive(false);
        mobileMainMenuUI.SetActive(false);
        levelSelectUI.SetActive(true);
        LevelSelect.instance.UnselectLevel();
        optionsUI.SetActive(false);
        foreach (Level level in LevelSelect.instance.levelsToReload)
        {
            LevelSelect.instance.ReloadLevelTime(level);
        }
        LevelSelect.instance.levelsToReload.Clear();
    }

    /// <summary>Open the Options menu.</summary>
    public void OpenOptions()
    {
        Timer.instance.ResetInactivityTimer();
        pcMainMenuUI.SetActive(false);
        mobileMainMenuUI.SetActive(false);
        levelSelectUI.SetActive(false);
        optionsUI.SetActive(true);
        Settings.instance.MakeSettingsUIMatchSaved();
    }
    
    /// <summary>Tries to quit/close the game.</summary>
    public void Quit()
    {
        Application.Quit();
    }
}
