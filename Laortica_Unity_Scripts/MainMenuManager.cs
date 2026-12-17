using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// LAORTICA beta 0.1 demo. SINGLE PLAYER ONLY.
// No multiplayer features in this script.
public class MainMenuManager : MonoBehaviour
{
    public const string Version = "beta 0.1 demo";

    public enum MenuPage
    {
        Home,
        Difficulty,
        Settings,
        Language,
        Records,
        Credits,
        NewConfirmation,
        QuitConfirmation
    }

    public MenuPage page = MenuPage.Home;
    public string firstScene = "Forest";
    public string menuScene = "MainMenu";
    public string developer = "Levko Shevchuk";

    public string difficulty = "Normal";
    public string language = "English";
    public bool speedrun;

    public float music = 1f;
    public float sound = 1f;
    public AudioSource[] musicSources;
    public AudioSource[] soundSources;
    public bool fullScreen;

    public string status = "";
    private bool sceneLoading;
    private Vector2 scroll;

    private string Tr(string uk, string en)
    {
        return language == "Ukrainian" ? uk : en;
    }

    void Awake()
    {
        LaorticaDifficultyRuntime.Create(menuScene);
    }

    void Start()
    {
        LoadSettings();
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (page == MenuPage.Home)
            {
                page = MenuPage.QuitConfirmation;
            }
            else
            {
                BackToMenu();
            }
        }

        if (Input.GetKeyDown(KeyCode.F1) && page == MenuPage.Home)
        {
            PlayGame();
        }
    }

    public void SaveSettings()
    {
        PlayerPrefs.SetString("Difficulty", difficulty);
        PlayerPrefs.SetString("Language", language);
        PlayerPrefs.SetInt("Speedrun", speedrun ? 1 : 0);
        PlayerPrefs.SetFloat("MusicVolume", music);
        PlayerPrefs.SetFloat("SoundVolume", sound);
        PlayerPrefs.SetInt("Fullscreen", fullScreen ? 1 : 0);
        PlayerPrefs.Save();
        ApplyAudio();
    }

    private void ApplyAudio()
    {
        if (musicSources != null)
        {
            foreach (AudioSource source in musicSources)
            {
                if (source != null)
                {
                    source.volume = Mathf.Clamp01(music);
                }
            }
        }

        if (soundSources != null)
        {
            foreach (AudioSource source in soundSources)
            {
                if (source != null)
                {
                    source.volume = Mathf.Clamp01(sound);
                }
            }
        }
    }

    public void LoadSettings()
    {
        difficulty = PlayerPrefs.GetString("Difficulty", "Normal");
        if (difficulty != "VeryEasy" &&
            difficulty != "Easy" &&
            difficulty != "Normal" &&
            difficulty != "Hard" &&
            difficulty != "Hardcore")
        {
            difficulty = "Normal";
        }

        language = PlayerPrefs.GetString("Language", "English") == "Ukrainian"
            ? "Ukrainian"
            : "English";

        speedrun = PlayerPrefs.GetInt("Speedrun", 0) == 1;
        music = Mathf.Clamp01(PlayerPrefs.GetFloat("MusicVolume", 1f));
        sound = Mathf.Clamp01(PlayerPrefs.GetFloat("SoundVolume", 1f));
        fullScreen = PlayerPrefs.GetInt("Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        Screen.fullScreen = fullScreen;

        ApplyAudio();
    }

    public void ResetSettings()
    {
        difficulty = "Normal";
        language = "English";
        speedrun = false;
        music = 1f;
        sound = 1f;
        SaveSettings();
    }

    public void SetDifficulty(string value)
    {
        if (value != "VeryEasy" &&
            value != "Easy" &&
            value != "Normal" &&
            value != "Hard" &&
            value != "Hardcore")
        {
            return;
        }

        difficulty = value;
        SaveSettings();
    }

    public void SetVeryEasy() { SetDifficulty("VeryEasy"); }
    public void SetEasy() { SetDifficulty("Easy"); }
    public void SetNormal() { SetDifficulty("Normal"); }
    public void SetHard() { SetDifficulty("Hard"); }
    public void SetHardcore() { SetDifficulty("Hardcore"); }

    public void SetUkrainian()
    {
        language = "Ukrainian";
        SaveSettings();
    }

    public void SetEnglish()
    {
        language = "English";
        SaveSettings();
    }

    public string GetLanguage() { return language; }
    public string GetVersion() { return Version; }
    public bool IsUkrainian() { return language == "Ukrainian"; }
    public bool IsEnglish() { return language == "English"; }

    public void ToggleSpeedrun()
    {
        speedrun = !speedrun;
        SaveSettings();
    }

    public void MusicVolume(float value)
    {
        music = Mathf.Clamp01(value);
        SaveSettings();
    }

    public void SoundVolume(float value)
    {
        sound = Mathf.Clamp01(value);
        SaveSettings();
    }

    public void SetFullscreen(bool value)
    {
        fullScreen = value;
        Screen.fullScreen = value;
        SaveSettings();
    }

    public void FullscreenOn() { SetFullscreen(true); }
    public void FullscreenOff() { SetFullscreen(false); }
    public void Resolution720p() { Screen.SetResolution(1280, 720, fullScreen); }
    public void Resolution1080p() { Screen.SetResolution(1920, 1080, fullScreen); }
    public void Resolution1440p() { Screen.SetResolution(2560, 1440, fullScreen); }

    public void OpenMainMenu()
    {
        page = MenuPage.Home;
        status = "";
        scroll = Vector2.zero;
    }

    public void BackToMenu() { OpenMainMenu(); }
    public void OpenDifficulty() { page = MenuPage.Difficulty; status = ""; }
    public void OpenSettings() { page = MenuPage.Settings; status = ""; }
    public void OpenLanguage() { page = MenuPage.Language; status = ""; }
    public void OpenCredits() { page = MenuPage.Credits; status = ""; }
    public void OpenRecords() { page = MenuPage.Records; status = ""; }
    public void OpenQuitConfirmation() { page = MenuPage.QuitConfirmation; status = ""; }
    public void QuitGame() { OpenQuitConfirmation(); }
    public void CancelQuit() { BackToMenu(); }
    public void RequestNewGame() { page = MenuPage.NewConfirmation; status = ""; }

    public void ConfirmQuit()
    {
        SaveSettings();
        Application.Quit();
    }

    public void NewGame()
    {
        PlayerPrefs.DeleteKey("LastScene");
        PlayerPrefs.DeleteKey("HasSave");
        PlayerPrefs.DeleteKey("HardcoreDead");
        PlayerPrefs.Save();
        LoadGameScene(firstScene);
    }

    public void PlayGame()
    {
        if (difficulty == "Hardcore" && PlayerPrefs.GetInt("HardcoreDead", 0) == 1)
        {
            status = Tr("У хардкорі одне життя. Почни нову гру.", "One life in Hardcore. Start a new game.");
            return;
        }

        LoadGameScene(firstScene);
    }

    public void ContinueGame()
    {
        if (PlayerPrefs.GetInt("HardcoreDead", 0) == 1 || !PlayerPrefs.HasKey("LastScene"))
        {
            status = Tr("Немає збереженої гри", "No saved game");
            return;
        }

        LoadGameScene(PlayerPrefs.GetString("LastScene", firstScene));
    }

    public void SaveCurrentScene(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return;
        }

        PlayerPrefs.SetString("LastScene", name);
        PlayerPrefs.SetInt("HasSave", 1);
        PlayerPrefs.Save();
    }

    private void LoadGameScene(string name)
    {
        if (sceneLoading)
        {
            return;
        }

        if (string.IsNullOrEmpty(name) || !Application.CanStreamedLevelBeLoaded(name))
        {
            status = Tr("Сцену не знайдено у збірці: ", "Scene missing from build: ") + name;
            return;
        }

        SaveSettings();
        sceneLoading = true;
        SceneManager.LoadScene(name);
    }

    public void SaveSpeedrunRecord(float seconds)
    {
        if (seconds < 0f || float.IsNaN(seconds) || float.IsInfinity(seconds))
        {
            return;
        }

        float best = PlayerPrefs.GetFloat("BestSpeedrunTime", -1f);
        if (best < 0f || seconds < best)
        {
            PlayerPrefs.SetFloat("BestSpeedrunTime", seconds);
            PlayerPrefs.Save();
        }
    }

    public string GetSpeedrunRecord()
    {
        float t = PlayerPrefs.GetFloat("BestSpeedrunTime", -1f);
        if (t < 0f || float.IsNaN(t) || float.IsInfinity(t))
        {
            return Tr("Немає рекорду", "No record");
        }

        int min = Mathf.FloorToInt(t / 60f);
        return string.Format("{0:00}:{1:00.00}", min, t - 60f * min);
    }

    public void ShowSpeedrunRecord()
    {
        Debug.Log(GetSpeedrunRecord());
    }

    private string DifficultyName()
    {
        switch (difficulty)
        {
            case "VeryEasy": return Tr("Дуже легкий", "Very easy");
            case "Easy": return Tr("Легкий", "Easy");
            case "Hard": return Tr("Важкий", "Hard");
            case "Hardcore": return Tr("Хардкорний", "Hardcore");
            default: return Tr("Нормальний", "Normal");
        }
    }

    private string DifficultyInfo()
    {
        switch (difficulty)
        {
            case "VeryEasy":
                return Tr("Моби: швидкість -40%, HP -20%.", "Mobs: speed -40%, HP -20%.");
            case "Easy":
                return Tr("Моби: швидкість -20%, HP -10%.", "Mobs: speed -20%, HP -10%.");
            case "Hard":
                return Tr("Моби: швидкість +20%, HP +25%, шкода +10%.", "Mobs: speed +20%, HP +25%, damage +10%.");
            case "Hardcore":
                return Tr("Як важкий, але 1 життя. Після смерті — меню.", "Like Hard, but 1 life. Death returns to menu.");
            default:
                return Tr("Звичайні швидкість, HP та шкода мобів.", "Normal mob speed, HP and damage.");
        }
    }

    void OnGUI()
    {
        float w = Mathf.Min(470f, Mathf.Max(120f, Screen.width - 20f));
        float h = Mathf.Min(620f, Mathf.Max(120f, Screen.height - 20f));

        GUILayout.BeginArea(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);

        GUILayout.Label("LAORTICA | " + Version);
        GUILayout.Space(8f);

        switch (page)
        {
            case MenuPage.Home:
                if (GUILayout.Button(Tr("Грати", "Play"))) { PlayGame(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Нова гра", "New game"))) { RequestNewGame(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Продовжити", "Continue"))) { ContinueGame(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Складність", "Difficulty"))) { OpenDifficulty(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Налаштування", "Settings"))) { OpenSettings(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Мова", "Language"))) { OpenLanguage(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Рекорди", "Records"))) { OpenRecords(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Автори", "Credits"))) { OpenCredits(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Вийти", "Quit"))) { OpenQuitConfirmation(); EndMenuGUI(); return; }
                break;

            case MenuPage.Difficulty:
                if (GUILayout.Button(Tr("Дуже легкий", "Very easy"))) SetVeryEasy();
                if (GUILayout.Button(Tr("Легкий", "Easy"))) SetEasy();
                if (GUILayout.Button(Tr("Нормальний", "Normal"))) SetNormal();
                if (GUILayout.Button(Tr("Важкий", "Hard"))) SetHard();
                if (GUILayout.Button(Tr("Хардкорний", "Hardcore"))) SetHardcore();
                GUILayout.Label(Tr("Обрано: ", "Selected: ") + DifficultyName());
                GUILayout.Label(DifficultyInfo());
                break;

            case MenuPage.Language:
                if (GUILayout.Button("Українська")) SetUkrainian();
                if (GUILayout.Button("English")) SetEnglish();
                break;

            case MenuPage.Settings:
                GUILayout.Label(Tr("Музика", "Music") + ": " + Mathf.RoundToInt(music * 100) + "%");
                float m = GUILayout.HorizontalSlider(music, 0f, 1f);
                if (Mathf.Abs(m - music) > 0.005f) MusicVolume(m);

                GUILayout.Label(Tr("Звуки", "Sounds") + ": " + Mathf.RoundToInt(sound * 100) + "%");
                float v = GUILayout.HorizontalSlider(sound, 0f, 1f);
                if (Mathf.Abs(v - sound) > 0.005f) SoundVolume(v);

                if (GUILayout.Button(fullScreen
                    ? Tr("Повний екран: так", "Fullscreen: on")
                    : Tr("Повний екран: ні", "Fullscreen: off")))
                {
                    SetFullscreen(!fullScreen);
                }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("720p")) Resolution720p();
                if (GUILayout.Button("1080p")) Resolution1080p();
                if (GUILayout.Button("1440p")) Resolution1440p();
                GUILayout.EndHorizontal();

                if (GUILayout.Button(speedrun
                    ? Tr("Спідран: так", "Speedrun: on")
                    : Tr("Спідран: ні", "Speedrun: off")))
                {
                    ToggleSpeedrun();
                }

                if (GUILayout.Button(Tr("Скинути налаштування", "Reset settings")))
                {
                    ResetSettings();
                }
                break;

            case MenuPage.Records:
                GUILayout.Label(Tr("Найкращий час: ", "Best time: ") + GetSpeedrunRecord());
                break;

            case MenuPage.Credits:
                GUILayout.Label(Tr("Розробник: ", "Developer: ") + developer);
                break;

            case MenuPage.NewConfirmation:
                GUILayout.Label(Tr("Почати нову гру?", "Start a new game?"));
                if (GUILayout.Button(Tr("Так", "Yes"))) { NewGame(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Ні", "No"))) { BackToMenu(); EndMenuGUI(); return; }
                break;

            case MenuPage.QuitConfirmation:
                GUILayout.Label(Tr("Вийти з гри?", "Quit the game?"));
                if (GUILayout.Button(Tr("Так", "Yes"))) { ConfirmQuit(); EndMenuGUI(); return; }
                if (GUILayout.Button(Tr("Ні", "No"))) { BackToMenu(); EndMenuGUI(); return; }
                break;
        }

        if (page != MenuPage.Home &&
            page != MenuPage.NewConfirmation &&
            page != MenuPage.QuitConfirmation)
        {
            if (GUILayout.Button(Tr("Назад", "Back")))
            {
                BackToMenu();
                EndMenuGUI();
                return;
            }
        }

        if (!string.IsNullOrEmpty(status))
        {
            GUILayout.Label(status);
        }

        EndMenuGUI();
    }

    private void EndMenuGUI()
    {
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}

internal class LaorticaDifficultyRuntime : MonoBehaviour
{
    private static LaorticaDifficultyRuntime instance;
    private readonly HashSet<ForestMobs> applied = new HashSet<ForestMobs>();
    private string menuScene = "MainMenu";
    private float nextScan;
    private PlayerStats player;
    private bool hardcoreDead;

    public static void Create(string sceneName)
    {
        if (instance != null)
        {
            return;
        }

        GameObject obj = new GameObject("Laortica Difficulty Runtime");
        instance = obj.AddComponent<LaorticaDifficultyRuntime>();
        instance.menuScene = sceneName;
        DontDestroyOnLoad(obj);
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += NewSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= NewSceneLoaded;
    }

    void NewSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        applied.Clear();
        player = null;
        hardcoreDead = false;
        nextScan = 0f;
    }

    void Update()
    {
        if (SceneManager.GetActiveScene().name == menuScene)
        {
            return;
        }

        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 0.5f;
            applied.RemoveWhere(m => m == null);

            if (player == null)
            {
                player = FindObjectOfType<PlayerStats>();
            }

            foreach (ForestMobs mob in FindObjectsOfType<ForestMobs>())
            {
                if (mob == null || applied.Contains(mob))
                {
                    continue;
                }

                SetMobDifficulty(mob);
                applied.Add(mob);
            }
        }

        if (!hardcoreDead &&
            PlayerPrefs.GetString("Difficulty", "Normal") == "Hardcore" &&
            player != null &&
            player.currentHP <= 0)
        {
            hardcoreDead = true;
            PlayerPrefs.SetInt("HardcoreDead", 1);
            PlayerPrefs.DeleteKey("LastScene");
            PlayerPrefs.DeleteKey("HasSave");
            PlayerPrefs.Save();

            if (Application.CanStreamedLevelBeLoaded(menuScene))
            {
                SceneManager.LoadScene(menuScene);
            }
            else
            {
                Debug.LogError("Add the MainMenu scene to build settings for Hardcore death.");
            }
        }
    }

    private void SetMobDifficulty(ForestMobs mob)
    {
        float speedFactor = 1f;
        float hpFactor = 1f;
        float damageFactor = 1f;

        switch (PlayerPrefs.GetString("Difficulty", "Normal"))
        {
            case "VeryEasy":
                speedFactor = 0.6f;
                hpFactor = 0.8f;
                break;

            case "Easy":
                speedFactor = 0.8f;
                hpFactor = 0.9f;
                break;

            case "Hard":
            case "Hardcore":
                speedFactor = 1.2f;
                hpFactor = 1.25f;
                damageFactor = 1.1f;
                break;
        }

        ForestMobs.Stats normal = ForestMobs.GetStats(mob.type);
        mob.maxHP = Mathf.Max(1, Mathf.RoundToInt(normal.hp * hpFactor));
        mob.currentHP = mob.maxHP;
        mob.damage = Mathf.Max(0, Mathf.RoundToInt(normal.damage * damageFactor));
        mob.speed *= speedFactor;
    }
}
