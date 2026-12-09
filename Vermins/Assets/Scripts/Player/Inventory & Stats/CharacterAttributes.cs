using UnityEngine;

/// <summary>
/// Pega uma build e escreve os numeros dela nos componentes que fazem o
/// combate acontecer.
///
/// Este script nao guarda nada. Ele traduz: o BuildAttributes sabe as
/// contas, o Health sabe vida, o MeleeAttack sabe dano, o PlayerCombat
/// sabe cooldown e alcance. Ninguem passou a depender de atributo -
/// tudo continua funcionando com o componente removido, so que com os
/// valores que estiverem gravados na cena.
///
/// Foi assim de proposito. O Health e o MeleeAttack tambem sao dos
/// inimigos do Leonardo, e eu nao ia fazer o arquivo dele passar a
/// exigir um asset de build pra funcionar.
///
/// O bonus do nivel tambem passa por aqui, e nao pelo CharacterLevel.
/// Build e nivel mexem nos mesmos dois numeros, entao quem escreve tem
/// que ser um so: com dois scripts escrevendo, o resultado dependeria de
/// qual chegou por ultimo.
///
/// O equipamento entra pelo mesmo motivo. A conta e (build + pontos do
/// equipamento) x bonus do nivel: o equipamento soma no ponto, antes do
/// nivel, entao um ponto de anel no nivel 10 vale o mesmo que um ponto
/// de build no nivel 10.
///
/// Os pontos livres que o jogador gasta ao subir de nivel (CharacterLevel)
/// entram junto com os do equipamento, na mesma soma.
/// </summary>
[DisallowMultipleComponent]
public class CharacterAttributes : MonoBehaviour
{
    [Tooltip("Qual build este personagem esta jogando. Trocar este asset " +
             "muda dano, cadencia, vida e alcance de uma vez. Vazio " +
             "significa 'usa o que estiver na cena' - nao e erro.")]
    [SerializeField] private BuildAttributes build;

    [Tooltip("Se a vida deve encher ao aplicar a build. Ligado pro comeco " +
             "da partida, que e quando o personagem tem que nascer inteiro. " +
             "Quem for aplicar buff no meio da luta desliga isto, senao " +
             "equipar e desequipar um anel vira cura infinita.")]
    [SerializeField] private bool refillHealthOnApply = true;

    // Opcional: um inimigo que use este componente nao tem nivel, e ai o
    // bonus fica em 1.
    private CharacterLevel level;

    // Opcional pelo mesmo motivo: sem ele, os pontos extras ficam em zero.
    private CharacterEquipment equipment;

    public BuildAttributes Build => build;

    /// <summary>
    /// Quanto a Celeridade encurta a recarga das habilidades: 1 na
    /// celeridade neutra (5), menor que 1 acima dela. E a mesma proporcao
    /// que encurta o golpe, entao um ponto de anel acelera os dois na
    /// mesma medida. Fica em 1 sem build ligada.
    /// </summary>
    public float AbilityCooldownScale { get; private set; } = 1f;

    /// <summary>Os tres numeros que a build vira: dano, vida maxima e tempo entre golpes.</summary>
    public readonly struct Numbers
    {
        public readonly float Damage;
        public readonly float MaxHealth;
        public readonly float AttackCooldown;

        public Numbers(float damage, float maxHealth, float attackCooldown)
        {
            Damage = damage;
            MaxHealth = maxHealth;
            AttackCooldown = attackCooldown;
        }
    }

    /// <summary>
    /// Os numeros que o personagem teria com estes pontos a mais, sem
    /// escrever nada. E a previa do botao de gastar ponto: o Apply usa a
    /// mesma conta, entao a previa nunca discorda do que o clique faz.
    /// Precisa de build ligada.
    /// </summary>
    public Numbers NumbersWith(BonusPoints maisPontos)
    {
        // Sempre a partir dos numeros da build, nunca do que esta no
        // Health ou no MeleeAttack: ali ja tem o bonus do nivel anterior,
        // e multiplicar em cima faria os 10% por nivel virarem composto.
        // No nivel 10 seriam +136% em vez de +90%.
        float bonus = level != null ? level.Multiplier : 1f;
        BonusPoints extra = equipment != null ? equipment.TotalBonus : default;

        if (level != null)
            extra += level.SpentPoints;

        extra += maisPontos;

        return new Numbers(
            build.DamageWith(extra.Power) * bonus,
            build.MaxHealthWith(extra.Vitality) * bonus,
            build.CooldownWith(extra.Haste));
    }

    private void Awake()
    {
        level = GetComponent<CharacterLevel>();
        equipment = GetComponent<CharacterEquipment>();
    }

    private void OnEnable()
    {
        if (level != null)
            level.OnLevelChanged += HandleLevelChanged;

        if (equipment != null)
            equipment.OnEquipmentChanged += HandleEquipmentChanged;
    }

    private void OnDisable()
    {
        if (level != null)
            level.OnLevelChanged -= HandleLevelChanged;

        if (equipment != null)
            equipment.OnEquipmentChanged -= HandleEquipmentChanged;
    }

    /// <summary>
    /// Aplico no Start e nao no Awake. O Health zera a vida atual no
    /// Awake dele, e a ordem entre dois Awake e indefinida no Unity - se
    /// eu chegasse antes, ele sobrescrevia meu numero logo em seguida.
    /// Todo Awake termina antes do primeiro Start, entao aqui e seguro.
    ///
    /// O bonus do nivel vai junto, neste mesmo Start, e nao num Start do
    /// CharacterLevel: a ordem entre dois Start tambem e indefinida, e
    /// o que chegasse por ultimo apagaria o outro.
    /// </summary>
    private void Start()
    {
        Apply();
    }

    [ContextMenu("Aplicar agora")]
    public void Apply()
    {
        Apply(refillHealthOnApply);
    }

    /// <summary>
    /// Subir de nivel jogando enche a vida, como no Path of Exile. O XP
    /// que volta do save ou da passagem de cena nao enche: quem restaura
    /// devolve a vida que estava logo depois.
    /// </summary>
    private void HandleLevelChanged(bool subiuJogando)
    {
        Apply(subiuJogando);
    }

    /// <summary>
    /// Trocar de equipamento nunca enche a vida: o teto muda e a vida
    /// atual fica onde estava. Se enchesse, tirar e por um anel no meio
    /// da luta viraria cura infinita.
    /// </summary>
    private void HandleEquipmentChanged()
    {
        Apply(false);
    }

    private void Apply(bool encherAVida)
    {
        if (build == null)
        {
            // Sem build eu nao tenho de que numero partir. Multiplicar o
            // que esta na cena faria o bonus compor a cada nivel, entao
            // prefiro avisar a aplicar errado.
            if (level != null)
            {
                Debug.LogWarning(
                    $"[{name}] Tem CharacterLevel mas nenhuma build ligada, " +
                    "entao o bonus de nivel nao vale. Arrasta uma build no " +
                    "CharacterAttributes.", this);
            }

            return;
        }

        var vida = GetComponent<Health>();
        var arma = GetComponent<MeleeAttack>();
        var combate = GetComponent<PlayerCombat>();

        Numbers numeros = NumbersWith(default);

        // Guardo a escala em vez de escrever nas habilidades: a Ability le
        // na hora do uso, e uma habilidade nova nao precisa entrar aqui.
        AbilityCooldownScale = numeros.AttackCooldown / BuildAttributes.NeutralCooldown;

        // Morto nao enche: uma onda de choque em voo pode matar um
        // inimigo e fazer o lobo subir de nivel nos 1,2 s antes da Game
        // Over, e a vida cheia ressuscitava o lobo. Medi 226 frames vivo,
        // com 120 de vida.
        if (vida != null)
            vida.SetMaxHealth(numeros.MaxHealth, encherAVida && !vida.IsDead);

        if (arma != null)
            arma.Damage = numeros.Damage;

        // O PlayerCombat so existe no jogador. Um inimigo pode usar este
        // mesmo componente pra vida e dano sem ter os outros dois.
        if (combate != null)
        {
            combate.AttackCooldown = numeros.AttackCooldown;
            combate.AttackRange = build.RangeInMeters;
        }

        if (vida == null && arma == null && combate == null)
        {
            Debug.LogWarning(
                $"[{name}] Tem uma build ligada mas nenhum componente pra ela " +
                "mexer. Falta Health, MeleeAttack ou PlayerCombat neste objeto.",
                this);
        }
    }
}
