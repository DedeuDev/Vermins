using UnityEngine;

public class PocaVeneno : MonoBehaviour
{
    [SerializeField] private float duracaoPoca = 5f;     // Tempo que a poça fica no chão
    [SerializeField] private float danoPorSegundo = 5f;  // Dano contínuo
    [SerializeField] private float raioArea = 2.5f;       // Tamanho visual/collider

    private float proximoDano; // Ian: Time.time do proximo tique

    // Ian: mesmo caso da flecha. Sem Rigidbody na poca nem no Player, o
    // OnTriggerStay nunca era chamado. O sleepThreshold em zero impede
    // o corpo de dormir: dormindo, o Stay para de chegar com o Player
    // parado em cima da poca.
    void Awake()
    {
        if (GetComponent<Rigidbody>() == null)
        {
            Rigidbody corpo = gameObject.AddComponent<Rigidbody>();
            corpo.isKinematic = true;
            corpo.useGravity = false;
            corpo.sleepThreshold = 0f;
        }
    }

    void Start()
    {
        // Ian: aqui so se ajustava um SphereCollider, mas o prefab tem um
        // cilindro com CapsuleCollider de raio 0,5 na escala 3: o raioArea
        // de 2,5 era ignorado e a area real era de 1,5 m. Agora o raioArea
        // vale pro desenho e pro collider juntos: escalo o x e o z e deixo
        // o collider com 0,5, a borda do cilindro.
        Vector3 escala = transform.localScale;
        escala.x = raioArea * 2f;
        escala.z = raioArea * 2f;
        transform.localScale = escala;

        SphereCollider esfera = GetComponent<SphereCollider>();
        if (esfera != null) esfera.radius = 0.5f;

        CapsuleCollider capsula = GetComponent<CapsuleCollider>();
        if (capsula != null) capsula.radius = 0.5f;

        // Destroi a poça automaticamente após a duração configurada
        Destroy(gameObject, duracaoPoca);
    }

    // Ian: o tique so saia depois de 1 s seguido em cima e o timer nao
    // zerava na saida. Cruzando a poca a 3,8 m/s (0,79 s dentro), o Player
    // passava sem dano. Agora o primeiro tique e na entrada e os outros a
    // cada 1 s; sair e entrar de novo nao adianta o proximo.
    private void OnTriggerEnter(Collider other)
    {
        OnTriggerStay(other);
    }

    private void OnTriggerStay(Collider other)
    {
        // Aplica dano contínuo enquanto o Player estiver sobre a poça
        if (other.CompareTag("Player"))
        {
            if (Time.time >= proximoDano) // A cada 1 segundo
            {
                proximoDano = Time.time + 1f;
                Debug.Log("Player está recebendo dano de VENENO!");

                // Ian: o bloco comentado aqui procurava um PlayerHealth, que
                // nao existe. A vida do Player e o Health. Sem origem, o
                // sangue sai pra cima em vez de pro lado.
                var vida = other.GetComponentInParent<Health>();

                if (vida != null)
                    vida.TakeDamage(danoPorSegundo);
            }
        }
    }
}