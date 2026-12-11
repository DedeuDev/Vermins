using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DungeonSelectionUI : MonoBehaviour
{
    public static DungeonSelectionUI Instance
    {
        get;
        private set;
    }

    [Header("Panel")]
    [SerializeField]
    private GameObject selectionPanel;

    [Header("Dungeon 1")]
    [SerializeField]
    private Button dungeon1Button;

    [SerializeField]
    private TMP_Text dungeon1ButtonText;

    [SerializeField]
    private string dungeon1SceneName =
        "Teste";

    [SerializeField]
    private string dungeon1DisplayName =
        "Esgotos Superiores";

    [Header("Dungeon 2")]
    [SerializeField]
    private Button dungeon2Button;

    [SerializeField]
    private TMP_Text dungeon2ButtonText;

    [SerializeField]
    private string dungeon2SceneName =
        "Dungeon2";

    [SerializeField]
    private string dungeon2DisplayName =
        "Profundezas dos Esgotos";

    [Header("Dungeon 3")]
    [SerializeField]
    private Button dungeon3Button;

    [SerializeField]
    private TMP_Text dungeon3ButtonText;

    [SerializeField]
    private string dungeon3SceneName =
        "Dungeon3";

    [SerializeField]
    private string dungeon3DisplayName =
        "Templo Subterrâneo";

    [Header("Close")]
    [SerializeField]
    private Button closeButton;

    // Ian: o PlayerInteractor le isto pra nao interagir com a escolha aberta.
    public bool IsOpen =>
        selectionPanel != null &&
        selectionPanel.activeSelf;

    // ==================================================
    // AWAKE
    // ==================================================

    private void Awake()
    {
        if (
            Instance != null &&
            Instance != this
        )
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        RegisterButtons();

        EscapeClose.Watch(selectionPanel, Close); // Ian: o Esc faz o mesmo que o fechar, sem abrir a pausa

        // Ian: o Canvas e o DontDestroyOnLoad da QuestUI, entao o painel
        // aberto ia junto pra proxima cena. Abrir a escolha na HUB e ir pro
        // MainMenu deixava os botoes de dungeon por cima do menu, e dava
        // pra entrar numa dungeon dali. Toda cena nova fecha o painel.
        SceneManager.sceneLoaded += HandleSceneLoaded;

        Close();
    }

    private void HandleSceneLoaded(Scene cena, LoadSceneMode modo)
    {
        Close();
    }

    // ==================================================
    // BOTÕES
    // ==================================================

    private void RegisterButtons()
    {
        if (dungeon1Button != null)
        {
            dungeon1Button.onClick.AddListener(
                LoadDungeon1
            );
        }

        if (dungeon2Button != null)
        {
            dungeon2Button.onClick.AddListener(
                LoadDungeon2
            );
        }

        if (dungeon3Button != null)
        {
            dungeon3Button.onClick.AddListener(
                LoadDungeon3
            );
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(
                Close
            );
        }
    }

    // ==================================================
    // OPEN
    // ==================================================

    public void Open()
    {
        if (selectionPanel == null)
        {
            Debug.LogError(
                "DungeonSelectionUI: " +
                "Selection Panel não foi definido.",
                this
            );

            return;
        }

        RefreshDungeonButtons();

        while (EscapeClose.CloseTop()) { } // Ian: fecha inventario e loja para nao cobrirem a escolha da dungeon

        selectionPanel.SetActive(
            true
        );
    }

    // ==================================================
    // CLOSE
    // ==================================================

    public void Close()
    {
        if (selectionPanel == null)
            return;

        selectionPanel.SetActive(
            false
        );
    }

    // ==================================================
    // REFRESH
    // ==================================================

    private void RefreshDungeonButtons()
    {
        if (QuestManager.Instance == null)
        {
            SetDungeonButton(
                dungeon1Button,
                dungeon1ButtonText,
                dungeon1DisplayName,
                false,
                false,
                dungeon1SceneName
            );

            SetDungeonButton(
                dungeon2Button,
                dungeon2ButtonText,
                dungeon2DisplayName,
                false,
                false,
                dungeon2SceneName
            );

            SetDungeonButton(
                dungeon3Button,
                dungeon3ButtonText,
                dungeon3DisplayName,
                false,
                false,
                dungeon3SceneName
            );

            return;
        }

        QuestState quest1State =
            QuestManager.Instance.GetQuestState(
                QuestId.SewerInvestigation
            );

        QuestState quest2State =
            QuestManager.Instance.GetQuestState(
                QuestId.DeeperIntoSewers
            );

        QuestState quest3State =
            QuestManager.Instance.GetQuestState(
                QuestId.RatPriest
            );

        // ========================================
        // DESBLOQUEIOS
        // ========================================

        bool dungeon1Unlocked =
            quest1State !=
            QuestState.NotStarted;

        // Ian: abria quando a quest anterior fechava, antes de aceitar a
        // proxima com o Capitao. Dava pra matar o boss 2 sem a quest 2
        // ativa, e o BossQuestObjective nao conta nada sem ela. Agora a
        // dungeon abre quando a quest dela ja foi aceita.
        bool dungeon2Unlocked =
            quest2State !=
            QuestState.NotStarted;

        bool dungeon3Unlocked =
            quest3State !=
            QuestState.NotStarted;

        // ========================================
        // MISSÃO ATUAL
        // ========================================

        bool dungeon1CurrentQuest =
            quest1State ==
            QuestState.Active ||
            quest1State ==
            QuestState.ReadyToTurnIn;

        bool dungeon2CurrentQuest =
            quest2State ==
            QuestState.Active ||
            quest2State ==
            QuestState.ReadyToTurnIn;

        bool dungeon3CurrentQuest =
            quest3State ==
            QuestState.Active ||
            quest3State ==
            QuestState.ReadyToTurnIn;

        // ========================================
        // BUTTONS
        // ========================================

        SetDungeonButton(
            dungeon1Button,
            dungeon1ButtonText,
            dungeon1DisplayName,
            dungeon1Unlocked,
            dungeon1CurrentQuest,
            dungeon1SceneName
        );

        SetDungeonButton(
            dungeon2Button,
            dungeon2ButtonText,
            dungeon2DisplayName,
            dungeon2Unlocked,
            dungeon2CurrentQuest,
            dungeon2SceneName
        );

        SetDungeonButton(
            dungeon3Button,
            dungeon3ButtonText,
            dungeon3DisplayName,
            dungeon3Unlocked,
            dungeon3CurrentQuest,
            dungeon3SceneName
        );
    }

    // ==================================================
    // CONFIGURA UM BOTÃO
    // ==================================================

    private void SetDungeonButton(
        Button button,
        TMP_Text buttonText,
        string displayName,
        bool unlocked,
        bool currentQuest,
        string sceneName
    )
    {
        if (button == null)
            return;

        bool sceneAvailable =
            IsSceneAvailable(
                sceneName
            );

        button.interactable =
            unlocked &&
            sceneAvailable;

        if (buttonText == null)
            return;

        // Ian: o estado virou uma linha menor com a cor da HUD da
        // quest: amarelo pra missao atual, cinza pro que nao abre.
        // "Cena nao configurada" e texto de dev; pro jogador e "em
        // breve".
        if (!unlocked)
        {
            buttonText.text =
                "<color=#8C8C8C>" +
                displayName +
                "\n<size=70%>BLOQUEADO</size></color>";

            return;
        }

        if (!sceneAvailable)
        {
            buttonText.text =
                "<color=#8C8C8C>" +
                displayName +
                "\n<size=70%>EM BREVE</size></color>";

            return;
        }

        if (currentQuest)
        {
            buttonText.text =
                displayName +
                "\n<size=70%><color=#FFD24D>MISSÃO ATUAL</color></size>";

            return;
        }

        buttonText.text =
            displayName;
    }

    // ==================================================
    // SCENE DISPONÍVEL?
    // ==================================================

    private bool IsSceneAvailable(
        string sceneName
    )
    {
        if (
            string.IsNullOrWhiteSpace(
                sceneName
            )
        )
        {
            return false;
        }

        return
            Application.CanStreamedLevelBeLoaded(
                sceneName
            );
    }

    // ==================================================
    // DUNGEON 1
    // ==================================================

    private void LoadDungeon1()
    {
        LoadDungeon(
            dungeon1SceneName
        );
    }

    // ==================================================
    // DUNGEON 2
    // ==================================================

    private void LoadDungeon2()
    {
        LoadDungeon(
            dungeon2SceneName
        );
    }

    // ==================================================
    // DUNGEON 3
    // ==================================================

    private void LoadDungeon3()
    {
        LoadDungeon(
            dungeon3SceneName
        );
    }

    // ==================================================
    // LOAD
    // ==================================================

    private void LoadDungeon(
        string sceneName
    )
    {
        if (!IsSceneAvailable(sceneName))
        {
            Debug.LogError(
                "DungeonSelectionUI: " +
                $"a Scene '{sceneName}' " +
                "não pode ser carregada.",
                this
            );

            return;
        }

        Close();

        // Ian: guarda vida, pocoes, ouro e joias do Player antes de trocar
        // de cena, igual o SceneTransitionInteractable faz. Sem isso o
        // Player da dungeon nasce zerado: medi saindo da cidade com 40 de
        // vida, 3 pocoes, 37 de ouro e 2 joias e chegando com 100, 0, 0, 0.
        CrossSceneState.Capture();

        SceneManager.LoadScene(
            sceneName
        );
    }

    // ==================================================
    // DESTROY
    // ==================================================

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded; // Ian

        if (dungeon1Button != null)
        {
            dungeon1Button.onClick.RemoveListener(
                LoadDungeon1
            );
        }

        if (dungeon2Button != null)
        {
            dungeon2Button.onClick.RemoveListener(
                LoadDungeon2
            );
        }

        if (dungeon3Button != null)
        {
            dungeon3Button.onClick.RemoveListener(
                LoadDungeon3
            );
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(
                Close
            );
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }
}