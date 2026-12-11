using System;
using System.Collections.Generic;
using UnityEngine;

// ======================================================
// ESTADO DE UMA QUEST
// ======================================================

public enum QuestState
{
    NotStarted,
    Active,
    ReadyToTurnIn,
    Completed
}

// ======================================================
// IDS DAS QUESTS
// ======================================================

public enum QuestId
{
    SewerInvestigation,
    DeeperIntoSewers,
    RatPriest
}

// ======================================================
// IDS DOS OBJETIVOS
// ======================================================

public enum QuestObjectiveId
{
    // QUEST 1
    FindDeadGuard,
    DefeatBoss1,

    // QUEST 2
    DefeatBoss2,
    InterrogateBoss2,

    // QUEST 3
    DefeatRatPriest
}

// ======================================================
// COMPATIBILIDADE COM A QUEST 1 ANTIGA
// ======================================================

public enum SewerQuestObjective
{
    FindDeadGuard,
    DefeatDungeonBoss
}

// ======================================================
// OBJETIVO
// ======================================================

[Serializable]
public class QuestObjectiveProgress
{
    [SerializeField]
    private QuestObjectiveId objectiveId;

    [SerializeField]
    private string description;

    [SerializeField]
    private bool completed;

    public QuestObjectiveId ObjectiveId =>
        objectiveId;

    public string Description =>
        description;

    public bool Completed =>
        completed;

    public QuestObjectiveProgress(
        QuestObjectiveId objectiveId,
        string description
    )
    {
        this.objectiveId =
            objectiveId;

        this.description =
            description;

        completed =
            false;
    }

    public bool Complete()
    {
        if (completed)
            return false;

        completed =
            true;

        return true;
    }

    public void ResetObjective()
    {
        completed =
            false;
    }

    // Ian: ponho direto o valor salvo pelo SaveSystem, sem disparar evento.
    public void RestoreCompleted(
        bool savedCompleted
    )
    {
        completed =
            savedCompleted;
    }

    public void SetDescription(
        string newDescription
    )
    {
        description =
            newDescription;
    }
}

// ======================================================
// QUEST
// ======================================================

[Serializable]
public class QuestProgress
{
    [SerializeField]
    private QuestId questId;

    [SerializeField]
    private string title;

    [SerializeField]
    private QuestState state =
        QuestState.NotStarted;

    [SerializeField]
    private List<QuestObjectiveProgress> objectives =
        new List<QuestObjectiveProgress>();

    public QuestId QuestId =>
        questId;

    public string Title =>
        title;

    public QuestState State =>
        state;

    public IReadOnlyList<QuestObjectiveProgress> Objectives =>
        objectives;

    public QuestProgress(
        QuestId questId,
        string title
    )
    {
        this.questId =
            questId;

        this.title =
            title;

        state =
            QuestState.NotStarted;

        objectives =
            new List<QuestObjectiveProgress>();
    }

    public void SetTitle(
        string newTitle
    )
    {
        title =
            newTitle;
    }

    public void EnsureObjective(
        QuestObjectiveId objectiveId,
        string description
    )
    {
        QuestObjectiveProgress existing =
            FindObjective(
                objectiveId
            );

        if (existing != null)
        {
            existing.SetDescription(
                description
            );

            return;
        }

        objectives.Add(
            new QuestObjectiveProgress(
                objectiveId,
                description
            )
        );
    }

    public QuestObjectiveProgress FindObjective(
        QuestObjectiveId objectiveId
    )
    {
        foreach (
            QuestObjectiveProgress objective
            in objectives
        )
        {
            if (objective == null)
                continue;

            if (
                objective.ObjectiveId ==
                objectiveId
            )
            {
                return objective;
            }
        }

        return null;
    }

    public bool StartQuest()
    {
        if (
            state !=
            QuestState.NotStarted
        )
        {
            return false;
        }

        foreach (
            QuestObjectiveProgress objective
            in objectives
        )
        {
            objective?.ResetObjective();
        }

        state =
            QuestState.Active;

        return true;
    }

    public bool CompleteObjective(
        QuestObjectiveId objectiveId
    )
    {
        if (
            state !=
            QuestState.Active
        )
        {
            return false;
        }

        QuestObjectiveProgress objective =
            FindObjective(
                objectiveId
            );

        if (objective == null)
            return false;

        bool changed =
            objective.Complete();

        if (!changed)
            return false;

        if (AreAllObjectivesComplete())
        {
            state =
                QuestState.ReadyToTurnIn;
        }

        return true;
    }

    public bool AreAllObjectivesComplete()
    {
        if (
            objectives == null ||
            objectives.Count == 0
        )
        {
            return false;
        }

        foreach (
            QuestObjectiveProgress objective
            in objectives
        )
        {
            if (objective == null)
                continue;

            if (!objective.Completed)
                return false;
        }

        return true;
    }

    public bool TurnInQuest()
    {
        if (
            state !=
            QuestState.ReadyToTurnIn
        )
        {
            return false;
        }

        state =
            QuestState.Completed;

        return true;
    }

    public void ResetQuest()
    {
        state =
            QuestState.NotStarted;

        foreach (
            QuestObjectiveProgress objective
            in objectives
        )
        {
            objective?.ResetObjective();
        }
    }

    // Ian: ponho direto o estado salvo pelo SaveSystem, sem passar pelas
    // travas de StartQuest ou TurnInQuest.
    public void RestoreState(
        QuestState savedState
    )
    {
        state =
            savedState;
    }
}

// ======================================================
// QUEST MANAGER
// ======================================================

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance
    {
        get;
        private set;
    }

    [Header("Quests")]
    [SerializeField]
    private List<QuestProgress> quests =
        new List<QuestProgress>();

    public event Action OnQuestUpdated;

    // Ian: true so durante o aviso de um load do save ou de um New Game.
    // O QuestToast le isto pra nao anunciar como novidade o que so foi
    // restaurado ou zerado.
    public bool IsRestoring { get; private set; }

    // ==================================================
    // COMPATIBILIDADE QUEST 1
    // ==================================================

    public QuestState SewerQuestState =>
        GetQuestState(
            QuestId.SewerInvestigation
        );

    public bool FoundDeadGuard =>
        IsObjectiveCompleted(
            QuestId.SewerInvestigation,
            QuestObjectiveId.FindDeadGuard
        );

    public bool DefeatedDungeonBoss =>
        IsObjectiveCompleted(
            QuestId.SewerInvestigation,
            QuestObjectiveId.DefeatBoss1
        );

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
            Destroy(
                gameObject
            );

            return;
        }

        Instance =
            this;

        DontDestroyOnLoad(
            gameObject
        );

        EnsureQuestDefinitions();
    }

    // ==================================================
    // ON VALIDATE
    // ==================================================

    private void OnValidate()
    {
        EnsureQuestDefinitions();
    }

    // ==================================================
    // DEFINIÇÕES
    // ==================================================

    private void EnsureQuestDefinitions()
    {
        if (quests == null)
        {
            quests =
                new List<QuestProgress>();
        }

        // ==============================================
        // QUEST 1
        // ==============================================

        QuestProgress quest1 =
            EnsureQuest(
                QuestId.SewerInvestigation,
                "Investigação nos Esgotos"
            );

        // Ian: os textos dizem a acao e o lugar. O jogador ficava
        // perdido: "Investigue o que esta acontecendo" nao
        // dizia que era pra derrotar o chefe. O lugar usa o mesmo nome
        // do botao da DungeonSelectionUI.
        quest1.EnsureObjective(
            QuestObjectiveId.FindDeadGuard,
            "Encontre o guarda desaparecido nos Esgotos Superiores."
        );

        quest1.EnsureObjective(
            QuestObjectiveId.DefeatBoss1,
            "Derrote o chefe no fim dos Esgotos Superiores."
        );

        // ==============================================
        // QUEST 2
        // ==============================================

        QuestProgress quest2 =
            EnsureQuest(
                QuestId.DeeperIntoSewers,
                "Mais Fundo nos Esgotos"
            );

        quest2.EnsureObjective(
            QuestObjectiveId.DefeatBoss2,
            "Derrote o líder nas Profundezas dos Esgotos."
        );

        quest2.EnsureObjective(
            QuestObjectiveId.InterrogateBoss2,
            "Interrogue o líder derrotado sobre a união dos clãs."
        );

        // ==============================================
        // QUEST 3
        // ==============================================

        QuestProgress quest3 =
            EnsureQuest(
                QuestId.RatPriest,
                "O Rato Sacerdote"
            );

        quest3.EnsureObjective(
            QuestObjectiveId.DefeatRatPriest,
            "Derrote o Rato Sacerdote no Templo Subterrâneo."
        );
    }

    // ==================================================
    // GARANTE QUEST
    // ==================================================

    private QuestProgress EnsureQuest(
        QuestId questId,
        string title
    )
    {
        QuestProgress existing =
            FindQuest(
                questId
            );

        if (existing != null)
        {
            existing.SetTitle(
                title
            );

            return existing;
        }

        QuestProgress newQuest =
            new QuestProgress(
                questId,
                title
            );

        quests.Add(
            newQuest
        );

        return newQuest;
    }

    // ==================================================
    // FIND
    // ==================================================

    public QuestProgress FindQuest(
        QuestId questId
    )
    {
        if (quests == null)
            return null;

        foreach (
            QuestProgress quest
            in quests
        )
        {
            if (quest == null)
                continue;

            if (
                quest.QuestId ==
                questId
            )
            {
                return quest;
            }
        }

        return null;
    }

    // ==================================================
    // STATE
    // ==================================================

    public QuestState GetQuestState(
        QuestId questId
    )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
        {
            return QuestState.NotStarted;
        }

        return quest.State;
    }

    // ==================================================
    // TITLE
    // ==================================================

    public string GetQuestTitle(
        QuestId questId
    )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
            return string.Empty;

        return quest.Title;
    }

    // ==================================================
    // OBJECTIVES
    // ==================================================

    public IReadOnlyList<QuestObjectiveProgress>
        GetQuestObjectives(
            QuestId questId
        )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
            return null;

        return quest.Objectives;
    }

    // ==================================================
    // OBJECTIVE COMPLETED?
    // ==================================================

    public bool IsObjectiveCompleted(
        QuestId questId,
        QuestObjectiveId objectiveId
    )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
            return false;

        QuestObjectiveProgress objective =
            quest.FindObjective(
                objectiveId
            );

        if (objective == null)
            return false;

        return objective.Completed;
    }

    // ==================================================
    // START QUEST
    // ==================================================

    public bool StartQuest(
        QuestId questId
    )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
        {
            Debug.LogError(
                $"QuestManager: Quest '{questId}' não encontrada.",
                this
            );

            return false;
        }

        if (!CanStartQuest(questId))
        {
            Debug.LogWarning(
                $"QuestManager: Quest '{questId}' " +
                "ainda não pode ser iniciada.",
                this
            );

            return false;
        }

        bool started =
            quest.StartQuest();

        if (!started)
            return false;

        Debug.Log(
            $"QUEST INICIADA: {quest.Title}",
            this
        );

        NotifyQuestUpdated();

        return true;
    }

    // ==================================================
    // CAN START
    // ==================================================

    public bool CanStartQuest(
        QuestId questId
    )
    {
        switch (questId)
        {
            case QuestId.SewerInvestigation:

                return true;

            case QuestId.DeeperIntoSewers:

                return
                    GetQuestState(
                        QuestId.SewerInvestigation
                    ) ==
                    QuestState.Completed;

            case QuestId.RatPriest:

                return
                    GetQuestState(
                        QuestId.DeeperIntoSewers
                    ) ==
                    QuestState.Completed;
        }

        return false;
    }

    // ==================================================
    // COMPLETE OBJECTIVE
    // ==================================================

    public bool CompleteObjective(
        QuestId questId,
        QuestObjectiveId objectiveId
    )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
        {
            Debug.LogError(
                $"QuestManager: Quest '{questId}' não encontrada.",
                this
            );

            return false;
        }

        QuestObjectiveProgress objective =
            quest.FindObjective(
                objectiveId
            );

        if (objective == null)
        {
            Debug.LogError(
                $"QuestManager: objetivo '{objectiveId}' " +
                $"não existe na Quest '{questId}'.",
                this
            );

            return false;
        }

        bool completed =
            quest.CompleteObjective(
                objectiveId
            );

        if (!completed)
            return false;

        Debug.Log(
            "OBJETIVO CONCLUÍDO: " +
            objective.Description,
            this
        );

        if (
            quest.State ==
            QuestState.ReadyToTurnIn
        )
        {
            Debug.Log(
                "QUEST PRONTA PARA ENTREGA: " +
                quest.Title,
                this
            );
        }

        NotifyQuestUpdated();

        return true;
    }

    // ==================================================
    // TURN IN
    // ==================================================

    public bool TurnInQuest(
        QuestId questId
    )
    {
        QuestProgress quest =
            FindQuest(
                questId
            );

        if (quest == null)
            return false;

        bool completed =
            quest.TurnInQuest();

        if (!completed)
            return false;

        Debug.Log(
            $"QUEST CONCLUÍDA: {quest.Title}",
            this
        );

        NotifyQuestUpdated();

        return true;
    }

    // ==================================================
    // COMPATIBILIDADE QUEST 1
    // ==================================================

    public void StartSewerQuest()
    {
        StartQuest(
            QuestId.SewerInvestigation
        );
    }

    public void CompleteObjective(
        SewerQuestObjective objective
    )
    {
        switch (objective)
        {
            case SewerQuestObjective.FindDeadGuard:

                CompleteObjective(
                    QuestId.SewerInvestigation,
                    QuestObjectiveId.FindDeadGuard
                );

                break;

            case SewerQuestObjective.DefeatDungeonBoss:

                CompleteObjective(
                    QuestId.SewerInvestigation,
                    QuestObjectiveId.DefeatBoss1
                );

                break;
        }
    }

    public bool TurnInSewerQuest()
    {
        return TurnInQuest(
            QuestId.SewerInvestigation
        );
    }

    // ==================================================
    // EVENT
    // ==================================================

    private void NotifyQuestUpdated()
    {
        OnQuestUpdated?.Invoke();
    }

    // ==================================================
    // DEBUG - QUEST 1
    // ==================================================

    [ContextMenu("DEBUG/Q1 - Start")]
    private void DebugQuest1Start()
    {
        StartQuest(
            QuestId.SewerInvestigation
        );
    }

    [ContextMenu("DEBUG/Q1 - Find Dead Guard")]
    private void DebugQuest1Guard()
    {
        CompleteObjective(
            QuestId.SewerInvestigation,
            QuestObjectiveId.FindDeadGuard
        );
    }

    [ContextMenu("DEBUG/Q1 - Defeat Boss")]
    private void DebugQuest1Boss()
    {
        CompleteObjective(
            QuestId.SewerInvestigation,
            QuestObjectiveId.DefeatBoss1
        );
    }

    [ContextMenu("DEBUG/Q1 - Turn In")]
    private void DebugQuest1TurnIn()
    {
        TurnInQuest(
            QuestId.SewerInvestigation
        );
    }

    // ==================================================
    // DEBUG - QUEST 2
    // ==================================================

    [ContextMenu("DEBUG/Q2 - Start")]
    private void DebugQuest2Start()
    {
        StartQuest(
            QuestId.DeeperIntoSewers
        );
    }

    [ContextMenu("DEBUG/Q2 - Defeat Boss")]
    private void DebugQuest2Boss()
    {
        CompleteObjective(
            QuestId.DeeperIntoSewers,
            QuestObjectiveId.DefeatBoss2
        );
    }

    [ContextMenu("DEBUG/Q2 - Interrogate Boss")]
    private void DebugQuest2Interrogate()
    {
        CompleteObjective(
            QuestId.DeeperIntoSewers,
            QuestObjectiveId.InterrogateBoss2
        );
    }

    [ContextMenu("DEBUG/Q2 - Turn In")]
    private void DebugQuest2TurnIn()
    {
        TurnInQuest(
            QuestId.DeeperIntoSewers
        );
    }

    // ==================================================
    // DEBUG - QUEST 3
    // ==================================================

    [ContextMenu("DEBUG/Q3 - Start")]
    private void DebugQuest3Start()
    {
        StartQuest(
            QuestId.RatPriest
        );
    }

    [ContextMenu("DEBUG/Q3 - Defeat Rat Priest")]
    private void DebugQuest3Boss()
    {
        CompleteObjective(
            QuestId.RatPriest,
            QuestObjectiveId.DefeatRatPriest
        );
    }

    [ContextMenu("DEBUG/Q3 - Turn In")]
    private void DebugQuest3TurnIn()
    {
        TurnInQuest(
            QuestId.RatPriest
        );
    }

    // ==================================================
    // DEBUG - RESET
    // ==================================================

    // Ian: expus o reset de todas as quests sem o log de debug para o New Game
    // do menu principal limpar o progresso deixado no singleton da sessao.
    public void ResetAllQuests()
    {
        foreach (
            QuestProgress quest
            in quests
        )
        {
            quest?.ResetQuest();
        }

        IsRestoring = true;
        NotifyQuestUpdated();
        IsRestoring = false;
    }

    // Ian: exporto e importo o estado das quests pelo nome dos enums para o
    // SaveSystem gravar no JSON sem depender da ordem numerica.
    public void ExportProgress(
        out string[] states,
        out string[] completedObjectives
    )
    {
        EnsureQuestDefinitions();

        List<string> stateList =
            new List<string>(
                quests.Count
            );

        List<string> objectiveList =
            new List<string>();

        foreach (
            QuestProgress quest
            in quests
        )
        {
            if (quest == null)
                continue;

            stateList.Add(
                $"{quest.QuestId}={quest.State}"
            );

            foreach (
                QuestObjectiveProgress objective
                in quest.Objectives
            )
            {
                if (
                    objective != null &&
                    objective.Completed
                )
                {
                    objectiveList.Add(
                        objective.ObjectiveId.ToString()
                    );
                }
            }
        }

        states =
            stateList.ToArray();

        completedObjectives =
            objectiveList.ToArray();
    }

    public void ImportProgress(
        string[] states,
        string[] completedObjectives
    )
    {
        EnsureQuestDefinitions();

        foreach (
            QuestProgress quest
            in quests
        )
        {
            quest?.ResetQuest();
        }

        if (states != null)
        {
            foreach (
                string entry
                in states
            )
            {
                if (string.IsNullOrEmpty(entry))
                    continue;

                int separator =
                    entry.IndexOf('=');

                if (
                    separator <= 0 ||
                    separator >= entry.Length - 1
                )
                {
                    continue;
                }

                string questName =
                    entry.Substring(
                        0,
                        separator
                    );

                string stateName =
                    entry.Substring(
                        separator + 1
                    );

                if (
                    !Enum.TryParse(
                        questName,
                        out QuestId questId
                    )
                )
                {
                    continue;
                }

                if (
                    !Enum.TryParse(
                        stateName,
                        out QuestState questState
                    )
                )
                {
                    continue;
                }

                QuestProgress quest =
                    FindQuest(
                        questId
                    );

                quest?.RestoreState(
                    questState
                );
            }
        }

        if (completedObjectives != null)
        {
            foreach (
                string objectiveName
                in completedObjectives
            )
            {
                if (string.IsNullOrEmpty(objectiveName))
                    continue;

                if (
                    !Enum.TryParse(
                        objectiveName,
                        out QuestObjectiveId objectiveId
                    )
                )
                {
                    continue;
                }

                foreach (
                    QuestProgress quest
                    in quests
                )
                {
                    if (quest == null)
                        continue;

                    QuestObjectiveProgress objective =
                        quest.FindObjective(
                            objectiveId
                        );

                    objective?.RestoreCompleted(
                        true
                    );
                }
            }
        }

        IsRestoring = true; // Ian: ver o IsRestoring
        NotifyQuestUpdated();
        IsRestoring = false;
    }

    [ContextMenu("DEBUG/Reset All Quests")]
    private void DebugResetAllQuests()
    {
        ResetAllQuests();

        Debug.Log(
            "Todas as quests foram resetadas.",
            this
        );
    }
}