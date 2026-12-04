using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Stopwatch = System.Diagnostics.Stopwatch;

/// <summary>
/// Arquivo do Ian. Junto o cenario da dungeon em static batching uma vez,
/// na carga, depois que ela fica pronta.
///
/// A dungeon nasce em Play, entao a marcacao de estatico do editor nao
/// vale pra ela: a Unity so junta sozinha o que ja esta na cena na build.
/// Sem isto, cada malha era um draw separado, e sao umas 2200 por dungeon
/// (1815 so nos props, que sao feitos de varias pecas pequenas).
/// Medi na Dungeon 1, na mesma dungeon e nas mesmas poses, antes e depois
/// de juntar: os batches cairam de 396 pra 156, 787 pra 253, 309 pra 125
/// e 528 pra 185 (60% a 68% a menos). SetPass e tempo de frame ficaram
/// iguais no editor. Juntar leva de 7 a 17 ms, uma vez, na carga.
///
/// Espero o DungeonLightMap ficar Ready: ele e o ultimo a mexer no
/// cenario (os props chegam no terceiro frame depois do NavMesh, o tema
/// ja trocou o material) e a foto de cima dele precisa das malhas soltas.
/// Sem DungeonLightMap, espero o NavMesh e mais seis frames.
///
/// Fica de fora o que se mexe depois: quem tem Health, NavMeshAgent,
/// Rigidbody, Animator ou Animation nele ou num pai (inimigo e boss), e o
/// bau, cuja tampa gira ao abrir. O que esta desligado na hora tambem fica
/// de fora (a escada da sala do boss) e desenha sozinho quando liga.
/// Depois de juntar, nada do que entrou pode mudar de lugar; ligar,
/// desligar e trocar material continua funcionando.
/// </summary>
[RequireComponent(typeof(RuntimeDungeonNavMesh))]
public class DungeonStaticBatching : MonoBehaviour
{
    [Tooltip("Junta o cenario sozinho quando a dungeon fica pronta. " +
             "Desligado, so pelo CombineNow: uso pra medir antes e depois " +
             "na mesma dungeon.")]
    [SerializeField] private bool combineOnLoad = true;

    [Tooltip("Frames que espero a dungeon ficar pronta antes de desistir.")]
    [SerializeField, Min(1)] private int maxFramesWaiting = 600;

    /// <summary>Quantos renderers entraram no batching.</summary>
    public int CombinedCount { get; private set; }

    /// <summary>Malhas sem Read/Write, que a Unity nao junta em Play.</summary>
    public int SkippedUnreadable { get; private set; }

    public double CombineMilliseconds { get; private set; }

    private IEnumerator Start()
    {
        var lightMap = GetComponent<DungeonLightMap>();
        int waited = 0;

        if (lightMap != null)
        {
            while (!lightMap.Ready && waited++ < maxFramesWaiting)
                yield return null;

            if (!lightMap.Ready)
            {
                Debug.LogError("DungeonStaticBatching: a dungeon nao ficou pronta.", this);
                yield break;
            }
        }
        else
        {
            var navMesh = GetComponent<RuntimeDungeonNavMesh>();
            while (!navMesh.HasBuiltNavMesh && waited++ < maxFramesWaiting)
                yield return null;

            if (!navMesh.HasBuiltNavMesh)
            {
                Debug.LogError("DungeonStaticBatching: o NavMesh nao ficou pronto.", this);
                yield break;
            }

            for (int i = 0; i < 6; i++)
                yield return null;
        }

        if (combineOnLoad)
            CombineNow();
    }

    /// <summary>
    /// Junta o cenario parado que mora no gerador e devolve quantos
    /// renderers entraram. Roda uma vez so; chamar de novo nao junta nada.
    /// </summary>
    public int CombineNow()
    {
        if (CombinedCount > 0)
            return 0;

        var stopwatch = Stopwatch.StartNew();
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(false);
        var chosen = new List<GameObject>(renderers.Length);
        SkippedUnreadable = 0;

        foreach (MeshRenderer meshRenderer in renderers)
        {
            if (!meshRenderer.enabled || Moves(meshRenderer.transform))
                continue;

            var filter = meshRenderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                continue;

            if (!filter.sharedMesh.isReadable)
            {
                SkippedUnreadable++;
                continue;
            }

            chosen.Add(meshRenderer.gameObject);
        }

        if (chosen.Count > 0)
            StaticBatchingUtility.Combine(chosen.ToArray(), gameObject);

        stopwatch.Stop();
        CombinedCount = chosen.Count;
        CombineMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
        return CombinedCount;
    }

    private static bool Moves(Transform piece)
    {
        return piece.GetComponentInParent<Health>(true) != null
            || piece.GetComponentInParent<NavMeshAgent>(true) != null
            || piece.GetComponentInParent<Rigidbody>(true) != null
            || piece.GetComponentInParent<Animator>(true) != null
            || piece.GetComponentInParent<Animation>(true) != null
            || piece.GetComponentInParent<TreasureChest>(true) != null;
    }
}
