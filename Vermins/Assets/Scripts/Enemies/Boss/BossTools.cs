using UnityEngine;

/// <summary>
/// Contas que os bosses e os projeteis do Ladino repetiam, cada um do seu
/// jeito: achar o chao embaixo de um ponto, ver se tem parede no meio e
/// pintar os avisos.
///
/// O jeito antigo errava de dois modos. O Sacerdote somava 0,05 no y do
/// Player, que fica no meio do corpo (~1,04 m), entao os avisos boiavam a
/// 1 m do chao. O frasco do Ladino usava RaycastAll sem ignorar trigger e
/// parava no PlacementBounds de cada sala, um trigger com o topo a 3 m:
/// a poca nascia no ar.
///
/// Uso um buffer fixo pra nao gerar lixo: a linha livre do veneno do
/// Ladino roda todo frame enquanto uma parede tapa o Player.
/// </summary>
public static class BossTools
{
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static Material warningMaterial;
    private static bool warningMaterialLoaded;
    private static MaterialPropertyBlock block;

    /// <summary>
    /// O chao mais alto embaixo do ponto, ignorando trigger e quem anda
    /// (Player, inimigo e boss). Sem chao, devolve o ponto com y = fallbackY.
    /// </summary>
    public static Vector3 GroundBelow(Vector3 ponto, float fallbackY)
    {
        // Saio 2 m acima do ponto: o pivo do Player fica a ~1 m do chao,
        // entao o raio comeca a ~3 m, abaixo do teto das salas.
        Vector3 origem = ponto + Vector3.up * 2f;

        int total = Physics.RaycastNonAlloc(
            origem, Vector3.down, hits, 10f, ~0, QueryTriggerInteraction.Ignore);

        float melhor = float.MaxValue;
        Vector3 chao = new Vector3(ponto.x, fallbackY, ponto.z);

        for (int i = 0; i < total; i++)
        {
            if (hits[i].distance >= melhor || IsActor(hits[i].collider.transform))
                continue;

            melhor = hits[i].distance;
            chao = hits[i].point;
        }

        return chao;
    }

    /// <summary>
    /// Se nao tem parede nem prop entre os dois pontos. Quem anda e trigger
    /// nao contam.
    /// </summary>
    public static bool HasClearLine(Vector3 de, Vector3 ate)
    {
        Vector3 delta = ate - de;
        float distancia = delta.magnitude;

        if (distancia < 0.001f)
            return true;

        int total = Physics.RaycastNonAlloc(
            de, delta / distancia, hits, distancia, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < total; i++)
        {
            if (!IsActor(hits[i].collider.transform))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Pinta um primitivo de aviso ou de efeito do boss. Antes cada um fazia
    /// renderer.material.color, que clona o material e nunca e destruido:
    /// uma Chuva de Fogo vazava ate 20 materiais. E o Lit opaco ignorava o
    /// alfa, entao o aviso "semitransparente" saia solido. Agora todos
    /// dividem o AvisoDoBoss (Resources, URP Unlit transparente) e a cor vai
    /// num MaterialPropertyBlock.
    /// </summary>
    public static void Paint(Renderer alvo, Color cor)
    {
        if (alvo == null)
            return;

        if (!warningMaterialLoaded)
        {
            warningMaterial = Resources.Load<Material>("AvisoDoBoss");
            warningMaterialLoaded = true;
        }

        // Sem o asset, fica o material padrao do primitivo, sem clonar.
        if (warningMaterial != null)
            alvo.sharedMaterial = warningMaterial;

        if (block == null)
            block = new MaterialPropertyBlock();

        block.SetColor(BaseColorId, cor);
        alvo.SetPropertyBlock(block);
    }

    /// <summary>
    /// Se o collider e de alguem que anda. Subo pelos pais porque o collider
    /// do modelo do boss e filho Untagged; so a raiz tem a tag Boss.
    /// </summary>
    public static bool IsActor(Transform quem)
    {
        for (Transform t = quem; t != null; t = t.parent)
        {
            if (t.CompareTag("Player") || t.CompareTag("Enemy") || t.CompareTag("Boss"))
                return true;
        }

        return false;
    }
}
