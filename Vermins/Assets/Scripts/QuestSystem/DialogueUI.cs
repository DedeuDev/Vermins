using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }

    [Header("References")]
    [SerializeField]
    private GameObject dialoguePanel;

    [SerializeField]
    private TMP_Text speakerNameText;

    [SerializeField]
    private TMP_Text dialogueText;

    [SerializeField]
    private Button closeButton;

    public bool IsOpen =>
        dialoguePanel != null &&
        dialoguePanel.activeSelf;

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

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(
                HideDialogue
            );
        }

        EscapeClose.Watch(dialoguePanel, HideDialogue); // Ian: o Esc faz o mesmo que o fechar, sem abrir a pausa

        // Ian: o Canvas e o DontDestroyOnLoad da QuestUI, entao a fala do
        // boss 2 ou do Capitao ficava aberta por cima da HUB, do MainMenu ou
        // da proxima dungeon. Toda cena nova fecha a fala. Quem abre fala no
        // Start da cena nova continua abrindo: o sceneLoaded vem antes.
        SceneManager.sceneLoaded += HandleSceneLoaded;

        HideDialogue();
    }

    private void HandleSceneLoaded(Scene cena, LoadSceneMode modo)
    {
        HideDialogue();
    }

    // ==================================================
    // SHOW
    // ==================================================

    public void ShowDialogue(
        string speakerName,
        string text
    )
    {
        if (dialoguePanel == null)
        {
            Debug.LogError(
                "DialogueUI: Dialogue Panel não foi definido.",
                this
            );

            return;
        }

        if (speakerNameText != null)
        {
            speakerNameText.text =
                speakerName;
        }

        if (dialogueText != null)
        {
            dialogueText.text =
                text;
        }

        while (EscapeClose.CloseTop()) { } // Ian: fecha inventario e loja para nao cobrirem o dialogo

        dialoguePanel.SetActive(
            true
        );
    }

    // ==================================================
    // HIDE
    // ==================================================

    public void HideDialogue()
    {
        if (dialoguePanel == null)
            return;

        dialoguePanel.SetActive(
            false
        );
    }

    // ==================================================
    // DESTROY
    // ==================================================

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded; // Ian

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(
                HideDialogue
            );
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }
}