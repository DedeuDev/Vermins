using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Arquivo do Ian. Monta o LoboComEspada, o modelo do Player desde 04/12,
/// a partir do Lobo.fbx da Lyv rigado no Mixamo.
///
/// O rig automatico do Mixamo prendeu a espada grande, que fica solta do
/// lado do lobo no Blender, em 12 ossos do tronco: animada, ela esticava
/// junto com o corpo. Aqui ela vira uma malha rigida presa na mao direita,
/// na mesma pegada da EspadaGrande do Paladino.
///
/// A pegada sai de uma medida, nao de numero digitado: ponho o Paladino e
/// o lobo na mesma pose humanoide (todos os musculos em zero) e copio pro
/// lobo a direcao da lamina, o lado chato e onde a mao fica entre a guarda
/// e o pomo. A espada continua do tamanho que a Lyv desenhou.
///
/// O rig tambem esticava pecas que nao dobram. Medi quanto as arestas de
/// cada ilha da malha mudam nas animacoes: a cauda 47% e as duas espadas
/// das costas 46 a 49%. A cauda passa a ir inteira no Hips, e as espadas
/// das costas viram uma malha so, sem skin, presa na Spine2.
///
/// As cores ficam numa paleta, como nos ratos do LowPolyBaker: os 15
/// materiais de cor lisa do corpo e os 3 de cada espada viram um material
/// so. Os draws do lobo caem de 24 pra 3, e o DamageFlash volta a
/// funcionar nele: o flash pinta o _BaseColor do renderer inteiro com a
/// cor do primeiro material, entao depois do primeiro dano o focinho
/// branco e os olhos amarelos ficavam da cor da armadura ate trocar de
/// cena. Com a cor no _BaseMap e o _BaseColor branco, nada muda de cor.
///
/// Uso: Vermins > Modelos > Montar lobo do Player. Rodar de novo atualiza
/// os mesmos assets (o GUID e os IDs ficam), entao lobo novo da Lyv e so
/// trocar o .fbx e montar de novo.
/// </summary>
public static class WolfModelBuilder
{
    private const string Folder = "Assets/Art/Characters/Player";
    private const string FbxPath = Folder + "/Lobo.fbx";
    private const string PrefabPath = Folder + "/LoboComEspada.prefab";
    private const string SwordMeshPath = Folder + "/Lobo_Espada.asset";
    private const string BodyMeshPath = Folder + "/Lobo_Corpo.asset";
    private const string BackSwordsMeshPath = Folder + "/Lobo_EspadasCostas.asset";
    private const string PalettePath = Folder + "/Lobo_Paleta.png";
    private const string MaterialPath = Folder + "/Lobo_Material.mat";
    private const string PaladinPath = "Assets/Placeholders/Paladino/PaladinoComEspada.prefab";
    private const string Body = "Plane.001";
    private const string LooseSword = "sword";
    private static readonly string[] LooseBackSwords = { "sword.001", "sword.002" };
    private const string HandSword = "Espada";
    private const string BackSwords = "EspadasCostas";
    private const string PouchMaterial = "tailpoint";

    [MenuItem("Vermins/Modelos/Montar lobo do Player")]
    private static void BuildMenu()
    {
        Debug.Log(Build(), AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
    }

    /// <summary>Monta ou atualiza o prefab e devolve um resumo das medidas.</summary>
    public static string Build()
    {
        EnsureImporter();

        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        var paladinAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PaladinPath);
        Scene preview = EditorSceneManager.NewPreviewScene();
        var report = new System.Text.StringBuilder();

        try
        {
            var paladin = (GameObject)PrefabUtility.InstantiatePrefab(paladinAsset, preview);
            var wolf = (GameObject)PrefabUtility.InstantiatePrefab(fbx, preview);

            // A paleta vem primeiro: o UV de cada vertice aponta pro texel
            // da cor dele, e a largura depende de quantas cores existem.
            Palette palette = BuildPalette(wolf, report);
            Mesh bodyMesh = BuildBodyMesh(wolf, palette, report);
            Mesh backSwordsMesh = BuildBackSwordsMesh(wolf, palette, report);
            Grip grip = MeasurePaladinGrip(paladin, report);
            Mesh swordMesh = BuildSwordMesh(wolf, grip, palette, report);
            float scale = MatchHeight(paladin, wolf, report);
            Object.DestroyImmediate(paladin);
            Object.DestroyImmediate(wolf);

            var parts = new Parts
            {
                body = bodyMesh,
                sword = swordMesh,
                backSwords = backSwordsMesh,
                material = palette.material,
            };
            SavePrefab(fbx, paladinAsset, parts, scale, preview);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        // Sem isso as malhas e a paleta ficavam so na memoria do editor ate
        // alguem salvar o projeto.
        AssetDatabase.SaveAssets();
        return "WolfModelBuilder: " + report;
    }

    // Como o Paladino segura a EspadaGrande, em medidas que valem pra
    // outro corpo: direcoes no mundo e distancias em antebracos.
    private struct Grip
    {
        public Vector3 blade;
        public Vector3 width;
        public float handBetweenGuardAndPommel;
        public Vector3 axisFromHand;
    }

    private struct SwordShape
    {
        public Vector3 center;
        public Vector3 blade;
        public Vector3 width;
        public float guard;
        public float pommel;
        public float tip;
    }

    private struct Palette
    {
        public List<Color> colors;
        public int width;
        public Material material;
    }

    // O que o prefab recebe: as tres malhas e o material da paleta.
    private struct Parts
    {
        public Mesh body;
        public Mesh sword;
        public Mesh backSwords;
        public Material material;
    }

    // Uma malha em montagem. "from" guarda, pra cada vertice novo, de qual
    // vertice da malha do .fbx ele veio (o corpo copia o peso por ele).
    private class MeshData
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> triangles = new List<int>();
        public readonly List<int> from = new List<int>();

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };

            if (vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    private static void EnsureImporter()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
        bool changed = false;

        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }

        // O take "mixamo.com" do rig e so a pose parada. As animacoes sao
        // as do Paladino, pelo Humanoid.
        if (importer.importAnimation)
        {
            importer.importAnimation = false;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();
    }

    /// <summary>
    /// A paleta com as cores lisas do corpo e das tres espadas, pelas funcoes
    /// do LowPolyBaker. O brilho e o que o lobo ja tinha (0,5 em todos os
    /// materiais do .fbx): a paleta muda so de onde a cor vem.
    /// </summary>
    private static Palette BuildPalette(GameObject wolf, System.Text.StringBuilder report)
    {
        var colors = new List<Color>();
        float smoothness = 0f;
        int counted = 0;

        foreach (SkinnedMeshRenderer smr in wolf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            foreach (Material material in smr.sharedMaterials)
            {
                LowPolyBaker.ColorIndex(colors, LowPolyBaker.ColorOf(material));

                if (material != null && material.HasProperty("_Smoothness"))
                {
                    smoothness += material.GetFloat("_Smoothness");
                    counted++;
                }
            }
        }

        int width = Mathf.NextPowerOfTwo(colors.Count);
        float shine = counted > 0 ? smoothness / counted : 0.5f;
        Texture2D texture = LowPolyBaker.SavePalette(PalettePath, colors, width);
        Material paletteMaterial = LowPolyBaker.SaveMaterial(MaterialPath, texture, shine);
        report.Append(colors.Count + " cores na paleta, brilho " + shine.ToString("F2") + " | ");
        return new Palette { colors = colors, width = width, material = paletteMaterial };
    }

    /// <summary>
    /// Junta as submalhas de uma peca numa so, levando cada vertice por
    /// "place", com o UV no texel da cor do material dele. O vertice se
    /// repete por submalha, como no LowPolyBaker: a mesma quina pode ser
    /// de duas cores, e aqui cada uma tem o seu UV.
    /// </summary>
    private static void Flatten(MeshData data, Mesh source, Material[] materials, Palette palette, Matrix4x4 place)
    {
        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        Matrix4x4 placeNormal = place.inverse.transpose;

        // Escala negativa no caminho vira o triangulo do avesso.
        bool mirrored = place.determinant < 0f;

        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            Material material = sub < materials.Length ? materials[sub] : null;
            int color = LowPolyBaker.ColorIndex(palette.colors, LowPolyBaker.ColorOf(material));
            var uv = new Vector2((color + 0.5f) / palette.width, 0.5f);
            var remap = new Dictionary<int, int>();
            int[] triangles = source.GetTriangles(sub);

            for (int t = 0; t < triangles.Length; t += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    int original = triangles[t + (mirrored ? 2 - k : k)];

                    if (!remap.TryGetValue(original, out int index))
                    {
                        index = data.vertices.Count;
                        remap[original] = index;
                        data.vertices.Add(place.MultiplyPoint3x4(vertices[original]));
                        Vector3 normal = normals.Length > original ? normals[original] : Vector3.up;
                        data.normals.Add(placeNormal.MultiplyVector(normal).normalized);
                        data.uvs.Add(uv);
                        data.from.Add(original);
                    }

                    data.triangles.Add(index);
                }
            }
        }
    }

    /// <summary>
    /// O corpo na paleta, skinned como antes: mesmos ossos e bindposes, e
    /// cada copia de vertice com o peso do original. Antes troco o peso da
    /// cauda e das pecas da bolsa. As ilhas saem da malha do .fbx, antes de
    /// repetir vertice por cor.
    /// </summary>
    private static Mesh BuildBodyMesh(GameObject wolf, Palette palette, System.Text.StringBuilder report)
    {
        SkinnedMeshRenderer body = FindSkin(wolf, Body);
        Mesh source = body.sharedMesh;
        BoneWeight[] weights = source.boneWeights;
        List<List<int>> islands = Islands(source);

        StiffenTail(wolf, body, islands, weights, report);
        FollowPouch(body, islands, weights, report);

        var data = new MeshData();
        Flatten(data, source, body.sharedMaterials, palette, Matrix4x4.identity);
        var copiedWeights = new BoneWeight[data.vertices.Count];

        for (int i = 0; i < copiedWeights.Length; i++)
            copiedWeights[i] = weights[data.from[i]];

        Mesh mesh = data.ToMesh("Lobo_Corpo");
        mesh.boneWeights = copiedWeights;
        mesh.bindposes = source.bindposes;
        report.Append("corpo: " + source.subMeshCount + " materiais -> 1, " + source.vertexCount + " -> " +
                      data.vertices.Count + " vertices | ");
        return SaveMesh(mesh, BodyMeshPath);
    }

    /// <summary>
    /// As pecas soltas da malha: vertices ligados por triangulo ou na mesma
    /// posicao, porque o .fbx repete o vertice na quina de duas cores.
    /// Vertice fora de triangulo nao entra.
    /// </summary>
    private static List<List<int>> Islands(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        int[] triangles = mesh.triangles;
        var parent = new int[vertices.Length];
        var used = new bool[vertices.Length];

        for (int i = 0; i < parent.Length; i++)
            parent[i] = i;

        int Root(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        void Join(int a, int b)
        {
            a = Root(a);
            b = Root(b);

            if (a != b)
                parent[a] = b;
        }

        for (int t = 0; t < triangles.Length; t += 3)
        {
            Join(triangles[t], triangles[t + 1]);
            Join(triangles[t], triangles[t + 2]);
            used[triangles[t]] = used[triangles[t + 1]] = used[triangles[t + 2]] = true;
        }

        var byPosition = new Dictionary<Vector3, int>();

        for (int i = 0; i < vertices.Length; i++)
        {
            if (byPosition.TryGetValue(vertices[i], out int other))
                Join(i, other);
            else
                byPosition[vertices[i]] = i;
        }

        var groups = new Dictionary<int, List<int>>();

        for (int i = 0; i < vertices.Length; i++)
        {
            if (!used[i])
                continue;

            int root = Root(i);

            if (!groups.TryGetValue(root, out List<int> group))
                groups[root] = group = new List<int>();

            group.Add(i);
        }

        return new List<List<int>>(groups.Values);
    }

    private static Vector3 Center(Vector3[] vertices, List<int> island)
    {
        Vector3 sum = Vector3.zero;

        foreach (int i in island)
            sum += vertices[i];

        return sum / island.Count;
    }

    /// <summary>
    /// A cauda vai inteira no Hips. O Mixamo nao tem osso de cauda e deixou
    /// cada vertice dela num meio-termo diferente entre Spine (63%) e Hips
    /// (36%), entao ela esticava 47%. A cauda e a ilha com o centro mais
    /// atras do Hips, desde que mais atras que metade da distancia do Hips
    /// ao pescoco: no lobo de 04/12, 0,63 m atras pra um tronco de 0,63 m.
    /// Nenhum vertice dela fica a menos de 3 cm de outra peca, entao rigida
    /// ela nao fura nada (medi 0% em todas as animacoes).
    /// </summary>
    private static void StiffenTail(GameObject wolf, SkinnedMeshRenderer body, List<List<int>> islands,
                                    BoneWeight[] weights, System.Text.StringBuilder report)
    {
        var animator = wolf.GetComponent<Animator>();
        Vector3[] vertices = body.sharedMesh.vertices;
        Matrix4x4[] bindposes = body.sharedMesh.bindposes;
        int hips = System.Array.IndexOf(body.bones, Bone(animator, HumanBodyBones.Hips));
        int neck = System.Array.IndexOf(body.bones, Bone(animator, HumanBodyBones.Neck));

        // Tudo no espaco da malha, que e o dos bindposes: a pose atual nao
        // importa.
        Vector3 hipsAt = bindposes[hips].inverse.GetColumn(3);
        Vector3 neckAt = bindposes[neck].inverse.GetColumn(3);
        Vector3 back = body.transform.InverseTransformDirection(-wolf.transform.forward).normalized;
        float farthest = 0.5f * Vector3.Distance(hipsAt, neckAt);
        List<int> tail = null;

        foreach (List<int> island in islands)
        {
            float behind = Vector3.Dot(Center(vertices, island) - hipsAt, back);

            if (behind > farthest)
            {
                farthest = behind;
                tail = island;
            }
        }

        if (tail == null)
        {
            report.Append("cauda: nenhuma ilha atras do Hips | ");
            return;
        }

        foreach (int i in tail)
            weights[i] = new BoneWeight { boneIndex0 = hips, weight0 = 1f };

        report.Append("cauda: " + tail.Count + " vertices no " + body.bones[hips].name + " | ");
    }

    /// <summary>
    /// A fivela fica em cima da bolsa, as duas de tailpoint, e o rig deu a
    /// cada vertice dela um meio-termo diferente entre Spine, Spine1 e Hips:
    /// ela esticava 22%. Agora os vertices dela usam todos o mesmo peso, o
    /// do vertice da bolsa mais perto do centro dela. Com o peso igual ela
    /// para de esticar (medi 2%) e acompanha a bolsa, que continua
    /// deformando: travada 100% na Spine ela abria 6,4 mm de fresta pra
    /// bolsa, assim abre 1,3 mm. A bolsa e a maior ilha so de tailpoint; as
    /// menores sao as pecas presas nela.
    /// </summary>
    private static void FollowPouch(SkinnedMeshRenderer body, List<List<int>> islands, BoneWeight[] weights,
                                    System.Text.StringBuilder report)
    {
        Mesh mesh = body.sharedMesh;
        Vector3[] vertices = mesh.vertices;
        Material[] materials = body.sharedMaterials;
        var onPouch = new bool[vertices.Length];
        var elsewhere = new bool[vertices.Length];

        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            bool isPouch = sub < materials.Length && materials[sub] != null && materials[sub].name == PouchMaterial;

            foreach (int i in mesh.GetTriangles(sub))
            {
                if (isPouch)
                    onPouch[i] = true;
                else
                    elsewhere[i] = true;
            }
        }

        var pieces = new List<List<int>>();

        foreach (List<int> island in islands)
        {
            bool only = true;

            foreach (int i in island)
            {
                if (!onPouch[i] || elsewhere[i])
                {
                    only = false;
                    break;
                }
            }

            if (only)
                pieces.Add(island);
        }

        if (pieces.Count < 2)
        {
            report.Append("bolsa: nenhuma peca presa | ");
            return;
        }

        pieces.Sort((a, b) => b.Count - a.Count);
        List<int> pouch = pieces[0];

        for (int p = 1; p < pieces.Count; p++)
        {
            Vector3 center = Center(vertices, pieces[p]);
            int nearest = pouch[0];

            foreach (int i in pouch)
            {
                if ((vertices[i] - center).sqrMagnitude < (vertices[nearest] - center).sqrMagnitude)
                    nearest = i;
            }

            BoneWeight weight = weights[nearest];

            foreach (int i in pieces[p])
                weights[i] = weight;
        }

        report.Append((pieces.Count - 1) + " peca(s) seguindo a bolsa de " + pouch.Count + " vertices | ");
    }

    /// <summary>
    /// As duas espadas das costas viram uma malha so, sem skin, filha da
    /// Spine2. O rig prendeu o cabo delas na cabeca (93 a 97%) e a lamina
    /// entre Spine, ombro e Hips, e elas esticavam 46 a 49%. O bindpose da
    /// Spine2 leva cada vertice pro espaco desse osso na pose do Blender, e
    /// e um TRS limpo (erro de 7,6e-6), entao a malha filha fica onde o skin
    /// 100% na Spine2 deixaria, em qualquer pose.
    /// </summary>
    private static Mesh BuildBackSwordsMesh(GameObject wolf, Palette palette, System.Text.StringBuilder report)
    {
        Transform spine = BackBone(wolf.GetComponent<Animator>());
        var data = new MeshData();

        foreach (string name in LooseBackSwords)
        {
            SkinnedMeshRenderer smr = FindSkin(wolf, name);
            int bone = System.Array.IndexOf(smr.bones, spine);
            Flatten(data, smr.sharedMesh, smr.sharedMaterials, palette, smr.sharedMesh.bindposes[bone]);
        }

        report.Append("espadas das costas: " + data.vertices.Count + " vertices na " + spine.name + " | ");
        return SaveMesh(data.ToMesh("Lobo_EspadasCostas"), BackSwordsMeshPath);
    }

    /// <summary>O osso das costas das espadas: a Spine2 do Mixamo, UpperChest no Humanoid.</summary>
    private static Transform BackBone(Animator animator)
    {
        Transform bone = Bone(animator, HumanBodyBones.UpperChest);
        return bone != null ? bone : Bone(animator, HumanBodyBones.Chest);
    }

    private static void ZeroPose(GameObject body)
    {
        var animator = body.GetComponent<Animator>();
        var handler = new HumanPoseHandler(animator.avatar, body.transform);
        var pose = new HumanPose
        {
            bodyPosition = Vector3.up,
            bodyRotation = Quaternion.identity,
            muscles = new float[HumanTrait.MuscleCount],
        };

        handler.SetHumanPose(ref pose);
        handler.Dispose();
    }

    private static float Forearm(Animator animator)
    {
        return Vector3.Distance(Bone(animator, HumanBodyBones.RightLowerArm).position,
                                Bone(animator, HumanBodyBones.RightHand).position);
    }

    private static Grip MeasurePaladinGrip(GameObject paladin, System.Text.StringBuilder report)
    {
        ZeroPose(paladin);
        var animator = paladin.GetComponent<Animator>();
        Transform hand = Bone(animator, HumanBodyBones.RightHand);
        var filter = hand.GetComponentInChildren<MeshFilter>();
        var points = new List<Vector3>();

        foreach (Vector3 v in filter.sharedMesh.vertices)
            points.Add(filter.transform.TransformPoint(v));

        SwordShape shape = Shape(points);
        float handAt = Vector3.Dot(hand.position - shape.center, shape.blade);
        Vector3 axisPoint = shape.center + shape.blade * handAt;

        var grip = new Grip
        {
            blade = shape.blade,
            width = shape.width,
            handBetweenGuardAndPommel = (shape.guard - handAt) / (shape.guard - shape.pommel),
            axisFromHand = (axisPoint - hand.position) / Forearm(animator),
        };

        report.Append("Paladino: lamina " + (shape.tip - shape.guard).ToString("F2") + " m, cabo " +
                      (shape.guard - shape.pommel).ToString("F2") + " m, mao a " +
                      (grip.handBetweenGuardAndPommel * 100f).ToString("F0") + "% da guarda pro pomo | ");
        return grip;
    }

    private static Mesh BuildSwordMesh(GameObject wolf, Grip grip, Palette palette, System.Text.StringBuilder report)
    {
        ZeroPose(wolf);
        var animator = wolf.GetComponent<Animator>();
        Transform hand = Bone(animator, HumanBodyBones.RightHand);
        SkinnedMeshRenderer loose = FindSkin(wolf, LooseSword);

        // A malha do skinned esta na pose do Blender, no espaco do objeto
        // dele, que nao e osso: a pose humanoide nao mexe nela.
        Mesh source = loose.sharedMesh;
        Matrix4x4 toWorld = loose.transform.localToWorldMatrix;
        var points = new List<Vector3>(source.vertexCount);

        foreach (Vector3 v in source.vertices)
            points.Add(toWorld.MultiplyPoint3x4(v));

        SwordShape shape = Shape(points);
        float gripAt = shape.guard - grip.handBetweenGuardAndPommel * (shape.guard - shape.pommel);
        Vector3 gripPoint = shape.center + shape.blade * gripAt;
        Vector3 target = hand.position + grip.axisFromHand * Forearm(animator);

        // Gira os eixos da espada do lobo pros da EspadaGrande e leva o
        // ponto da pegada pra mao.
        Quaternion from = Quaternion.LookRotation(shape.blade, shape.width);
        Quaternion to = Quaternion.LookRotation(grip.blade, grip.width);
        Quaternion turn = to * Quaternion.Inverse(from);
        Matrix4x4 place = hand.worldToLocalMatrix * Matrix4x4.TRS(target, turn, Vector3.one) *
                          Matrix4x4.Translate(-gripPoint) * toWorld;

        var data = new MeshData();
        Flatten(data, source, loose.sharedMaterials, palette, place);
        report.Append("lobo: lamina " + (shape.tip - shape.guard).ToString("F2") + ", cabo " +
                      (shape.guard - shape.pommel).ToString("F2") + " (unidades do fbx) | ");
        return SaveMesh(data.ToMesh("Lobo_Espada"), SwordMeshPath);
    }

    /// <summary>
    /// Eixos e marcos de uma espada pelos vertices: a lamina e o eixo mais
    /// comprido, a largura o segundo. A guarda e a fatia mais larga, e a
    /// ponta e a ponta mais longe da guarda (a lamina e maior que o cabo).
    /// </summary>
    private static SwordShape Shape(List<Vector3> points)
    {
        Vector3 center = Vector3.zero;
        foreach (Vector3 p in points)
            center += p;
        center /= points.Count;

        float xx = 0f, xy = 0f, xz = 0f, yy = 0f, yz = 0f, zz = 0f;

        foreach (Vector3 p in points)
        {
            Vector3 d = p - center;
            xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z;
            yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
        }

        var cov = new Matrix4x4();
        cov.SetRow(0, new Vector4(xx, xy, xz, 0f));
        cov.SetRow(1, new Vector4(xy, yy, yz, 0f));
        cov.SetRow(2, new Vector4(xz, yz, zz, 0f));

        Vector3 blade = MainAxis(cov, Vector3.zero);
        Vector3 width = MainAxis(cov, blade);

        float min = float.MaxValue, max = float.MinValue;
        foreach (Vector3 p in points)
        {
            float t = Vector3.Dot(p - center, blade);
            min = Mathf.Min(min, t);
            max = Mathf.Max(max, t);
        }

        const int slices = 64;
        var widest = new float[slices];

        foreach (Vector3 p in points)
        {
            float t = Vector3.Dot(p - center, blade);
            int slice = Mathf.Clamp((int)((t - min) / (max - min) * slices), 0, slices - 1);
            widest[slice] = Mathf.Max(widest[slice], Mathf.Abs(Vector3.Dot(p - center, width)));
        }

        int guardSlice = 0;
        for (int i = 1; i < slices; i++)
        {
            if (widest[i] > widest[guardSlice])
                guardSlice = i;
        }

        float guard = min + (guardSlice + 0.5f) / slices * (max - min);

        if (max - guard < guard - min)
        {
            // A ponta esta do lado negativo: viro o eixo.
            blade = -blade;
            width = -width;
            (min, max) = (-max, -min);
            guard = -guard;
        }

        return new SwordShape { center = center, blade = blade, width = width, guard = guard, pommel = min, tip = max };
    }

    private static Vector3 MainAxis(Matrix4x4 cov, Vector3 exclude)
    {
        Vector3 v = new Vector3(0.57f, 0.61f, 0.55f);

        for (int i = 0; i < 64; i++)
        {
            v = cov.MultiplyVector(v);
            v -= exclude * Vector3.Dot(v, exclude);
            v.Normalize();
        }

        return v;
    }

    /// <summary>
    /// Escala que deixa o osso do topo da cabeca do lobo na altura do do
    /// Paladino, na mesma pose. No lobo o Mixamo pos esse osso na ponta da
    /// orelha, entao a conta iguala a altura total: medi depois no Idle,
    /// 1,61 m o lobo ate a orelha e 1,62 m o Paladino ate o capacete, os
    /// dois com o pe no chao (1,6 cm acima do piso na Sandbox).
    /// </summary>
    private static float MatchHeight(GameObject paladin, GameObject wolf, System.Text.StringBuilder report)
    {
        float paladinHeight = HeadHeight(paladin.GetComponent<Animator>());
        float wolfHeight = HeadHeight(wolf.GetComponent<Animator>());
        float scale = paladinHeight / wolfHeight;
        report.Append("cabeca: Paladino " + paladinHeight.ToString("F2") + " m, lobo " + wolfHeight.ToString("F2") +
                      " -> escala " + scale.ToString("F3"));
        return scale;
    }

    private static float HeadHeight(Animator animator)
    {
        Transform head = Bone(animator, HumanBodyBones.Head);
        Transform top = head;

        foreach (Transform child in head)
        {
            if (child.name.Contains("HeadTop"))
                top = child;
        }
        float foot = Mathf.Min(Bone(animator, HumanBodyBones.LeftFoot).position.y,
                               Bone(animator, HumanBodyBones.RightFoot).position.y);
        Transform toes = Bone(animator, HumanBodyBones.LeftToes);

        if (toes != null)
            foot = Mathf.Min(foot, toes.position.y);

        return (top.position.y - foot) / animator.transform.lossyScale.y;
    }

    /// <summary>
    /// O osso pelo Humanoid. Fora do Play o GetBoneTransform as vezes volta
    /// nulo num prefab aberto pra edicao; ai procuro pelo nome que o avatar
    /// guarda pra aquele osso.
    /// </summary>
    private static Transform Bone(Animator animator, HumanBodyBones bone)
    {
        Transform found = animator.GetBoneTransform(bone);

        if (found != null)
            return found;

        string humanName = HumanTrait.BoneName[(int)bone];

        foreach (HumanBone human in animator.avatar.humanDescription.human)
        {
            if (human.humanName != humanName)
                continue;

            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == human.boneName)
                    return t;
            }
        }

        return null;
    }

    private static SkinnedMeshRenderer FindSkin(GameObject root, string name)
    {
        foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.name == name)
                return smr;
        }

        return null;
    }

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);

        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // Escrevo por cima pra manter o GUID: o prefab continua apontando.
        // Pela API, igual o LowPolyBaker: com o CopySerialized o asset mudava,
        // mas o editor seguia desenhando a malha velha da GPU ate reabrir.
        existing.Clear();
        existing.name = mesh.name;
        existing.indexFormat = mesh.indexFormat;
        existing.vertices = mesh.vertices;
        existing.normals = mesh.normals;
        existing.uv = mesh.uv;
        existing.subMeshCount = mesh.subMeshCount;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
            existing.SetTriangles(mesh.GetTriangles(sub), sub);
        existing.bindposes = mesh.bindposes;
        existing.boneWeights = mesh.boneWeights;
        existing.RecalculateBounds();
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static void SavePrefab(GameObject fbx, GameObject paladinAsset, Parts parts, float scale, Scene preview)
    {
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
        GameObject root = exists
            ? PrefabUtility.LoadPrefabContents(PrefabPath)
            : (GameObject)PrefabUtility.InstantiatePrefab(fbx, preview);

        root.name = "LoboComEspada";
        root.transform.localScale = Vector3.one * scale;

        // O mesmo controller e o mesmo jeito de animar do Paladino.
        var animator = root.GetComponent<Animator>();
        var paladinAnimator = paladinAsset.GetComponent<Animator>();
        animator.runtimeAnimatorController = paladinAnimator.runtimeAnimatorController;
        animator.cullingMode = paladinAnimator.cullingMode;
        animator.applyRootMotion = paladinAnimator.applyRootMotion;
        animator.updateMode = paladinAnimator.updateMode;

        if (root.GetComponent<AnimationEventRelay>() == null)
            root.AddComponent<AnimationEventRelay>();

        // O corpo continua skinned, agora com a malha e o material da paleta.
        SkinnedMeshRenderer body = FindSkin(root, Body);
        body.sharedMesh = parts.body;
        body.sharedMaterials = new[] { parts.material };

        // As tres espadas soltas do .fbx ficam escondidas: a da mao e as das
        // costas voltam como malha rigida presa num osso.
        FindSkin(root, LooseSword).gameObject.SetActive(false);

        foreach (string name in LooseBackSwords)
            FindSkin(root, name).gameObject.SetActive(false);

        Rigid(Bone(animator, HumanBodyBones.RightHand), HandSword, parts.sword, parts.material);
        Rigid(BackBone(animator), BackSwords, parts.backSwords, parts.material);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);

        if (exists)
            PrefabUtility.UnloadPrefabContents(root);
        else
            Object.DestroyImmediate(root);
    }

    /// <summary>Filho com malha rigida no osso, criado na primeira vez e so atualizado depois.</summary>
    private static void Rigid(Transform bone, string name, Mesh mesh, Material material)
    {
        Transform child = bone.Find(name);

        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(bone, false);
            child.gameObject.AddComponent<MeshFilter>();
            child.gameObject.AddComponent<MeshRenderer>();
        }

        child.localPosition = Vector3.zero;
        child.localRotation = Quaternion.identity;
        child.localScale = Vector3.one;
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        child.GetComponent<MeshRenderer>().sharedMaterials = new[] { material };
    }
}
