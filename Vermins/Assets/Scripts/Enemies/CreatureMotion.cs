using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Arquivo do Ian. Da vida por codigo aos modelos de inimigo, que vieram
/// do Blender sem esqueleto nem animacao (04/12). Sem isto o rato deslizava
/// pelo chao feito estatua.
///
/// Mexo so no transform do modelo (filho), nunca na raiz: a raiz e do
/// NavMeshAgent e da IA do Leonardo, e o collider da capsula continua
/// sendo o que o golpe e o clique acertam.
///
/// - Andar: o modelo pula e balanca de um lado pro outro no ritmo do
///   passo, proporcional a velocidade do agente.
/// - Atacar: quando o Player leva dano com este inimigo como fonte, o
///   modelo avanca e volta. Nao tem evento de ataque na IA, entao escuto
///   o OnDamaged do Player, que ja diz de quem veio o golpe.
/// - Levar dano: o modelo achata e estica rapido, junto do DamageFlash.
/// - Morrer: o modelo tomba pra tras e afunda um pouco.
///
/// Sem lixo de memoria por frame: tudo e campo e conta, sem new.
/// </summary>
[RequireComponent(typeof(Health))]
public class CreatureMotion : MonoBehaviour
{
    [Tooltip("O modelo, filho da raiz. E so ele que se mexe.")]
    [SerializeField] private Transform model;

    [Header("Andar")]
    [Tooltip("Passos por segundo na velocidade maxima do agente.")]
    [SerializeField] private float stepsPerSecond = 3.2f;

    [Tooltip("Altura do pulo de cada passo, em fracao da altura do modelo.")]
    [SerializeField] private float hopHeight = 0.035f;

    [Tooltip("Quanto o corpo balanca pros lados a cada passo, em graus.")]
    [SerializeField] private float swayDegrees = 7f;

    [Header("Ataque")]
    [SerializeField] private float lungeDistance = 0.35f;
    [SerializeField] private float lungeDuration = 0.28f;

    [Header("Dano")]
    [SerializeField] private float squashAmount = 0.12f;
    [SerializeField] private float squashDuration = 0.18f;

    [Header("Morte")]
    [SerializeField] private float fallDegrees = 80f;
    [SerializeField] private float fallDuration = 0.5f;

    [Tooltip("Quanto afunda ao tombar, em fracao da altura do modelo.")]
    [SerializeField] private float fallSink = 0.12f;

    private Health health;
    private Health playerHealth;
    private NavMeshAgent agent;
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private Vector3 baseScale;
    private float height;
    private float stepPhase;
    private float walkBlend;
    private float lungeTime = -1f;
    private float squashTime = -1f;
    private float deathTime = -1f;
    private Vector3 lastPosition;

    private void Awake()
    {
        health = GetComponent<Health>();
        agent = GetComponent<NavMeshAgent>();

        if (model == null)
            return;

        basePosition = model.localPosition;
        baseRotation = model.localRotation;
        baseScale = model.localScale;

        // O modelo sai do LowPolyBaker com 1 m de altura, entao a escala Y
        // e a altura em metros.
        height = Mathf.Max(0.1f, baseScale.y);
        lastPosition = transform.position;
    }

    private void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
        health.OnDied += HandleDied;
    }

    private void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player != null && player != gameObject)
        {
            playerHealth = player.GetComponent<Health>();

            if (playerHealth != null)
                playerHealth.OnDamaged += HandlePlayerDamaged;
        }
    }

    private void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
        health.OnDied -= HandleDied;
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
            playerHealth.OnDamaged -= HandlePlayerDamaged;
    }

    private void HandleDamaged(float amount, GameObject source)
    {
        if (deathTime < 0f)
            squashTime = 0f;
    }

    private void HandleDied(Health _)
    {
        deathTime = 0f;
        lungeTime = -1f;
        squashTime = -1f;
    }

    private void HandlePlayerDamaged(float amount, GameObject source)
    {
        if (source == gameObject && deathTime < 0f)
            lungeTime = 0f;
    }

    private void LateUpdate()
    {
        if (model == null)
            return;

        float dt = Time.deltaTime;

        if (dt <= 0f)
            return;

        if (deathTime >= 0f)
        {
            ApplyDeath(dt);
            return;
        }

        // Velocidade do agente quando tem; sem agente, a do transform.
        float speed;
        float maxSpeed;

        if (agent != null && agent.enabled)
        {
            speed = agent.velocity.magnitude;
            maxSpeed = Mathf.Max(0.1f, agent.speed);
        }
        else
        {
            speed = (transform.position - lastPosition).magnitude / dt;
            maxSpeed = 3.5f;
        }

        lastPosition = transform.position;
        float targetBlend = Mathf.Clamp01(speed / maxSpeed);
        walkBlend = Mathf.MoveTowards(walkBlend, targetBlend, dt * 6f);
        stepPhase += dt * stepsPerSecond * Mathf.Max(walkBlend, 0.0001f);

        // Um passo por meia volta do seno: sobe e desce duas vezes por ciclo
        // e balanca pra um lado e pro outro.
        float step = Mathf.Sin(stepPhase * Mathf.PI);
        float hop = Mathf.Abs(step) * hopHeight * height * walkBlend;
        float sway = step * swayDegrees * walkBlend;

        float lunge = 0f;

        if (lungeTime >= 0f)
        {
            lungeTime += dt;
            float t = lungeTime / lungeDuration;
            lunge = t < 1f ? Mathf.Sin(t * Mathf.PI) * lungeDistance : 0f;

            if (t >= 1f)
                lungeTime = -1f;
        }

        float squash = 0f;

        if (squashTime >= 0f)
        {
            squashTime += dt;
            float t = squashTime / squashDuration;
            squash = t < 1f ? Mathf.Sin(t * Mathf.PI) * squashAmount : 0f;

            if (t >= 1f)
                squashTime = -1f;
        }

        model.localPosition = basePosition + new Vector3(0f, hop, lunge);
        model.localRotation = baseRotation * Quaternion.Euler(lunge * 20f, 0f, sway);
        model.localScale = new Vector3(baseScale.x * (1f + squash), baseScale.y * (1f - squash),
                                       baseScale.z * (1f + squash));
    }

    private void ApplyDeath(float dt)
    {
        deathTime += dt;
        float t = Mathf.Clamp01(deathTime / fallDuration);

        // Comeca devagar e acelera, como quem perde o equilibrio.
        float fall = t * t;
        model.localPosition = basePosition + new Vector3(0f, -fall * fallSink * height, 0f);
        model.localRotation = baseRotation * Quaternion.Euler(-fall * fallDegrees, 0f, 0f);
        model.localScale = baseScale;
    }
}
