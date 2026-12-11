using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Arquivo do Ian. Junta as pecas de um modelo low poly numa malha so,
/// com uma textura de paleta no lugar dos materiais de cor lisa.
///
/// Os modelos da Lyv vem do Blender em 4 a 28 pecas, cada uma com 1 a 3
/// materiais de cor lisa, sem textura: de 11 a 22 materiais por bicho.
/// Com 78 inimigos no Templo isso passava de mil draws so de inimigo.
/// Aqui cada cor vira um texel de uma textura de 1 pixel de altura, e o
/// UV de cada triangulo aponta pro texel da cor dele. Sai 1 renderer e 1
/// material por modelo.
///
/// O material e o URP Lit com a paleta no _BaseMap e o _BaseColor branco.
/// O DamageFlash pinta o _BaseColor por MaterialPropertyBlock e a luz da
/// dungeon chega pelo SH, como em qualquer ator, entao os dois continuam
/// valendo sem mudar nada.
///
/// A malha sai com o pe no zero, o corpo centrado em X e Z no zero (pela
/// mediana dos vertices, pra cauda nao puxar) e 1 m de altura. Quem usa
/// escolhe o tamanho pela escala do objeto.
///
/// Uso: selecione um ou mais .fbx e rode Vermins > Modelos > Juntar pecas
/// low poly. Na mesma pasta saem nome_Baked.prefab, nome_Malha.asset,
/// nome_Paleta.png e nome_Material.mat. Rodar de novo atualiza os mesmos
/// arquivos (o GUID fica), entao modelo novo da Lyv e so trocar o .fbx e
/// juntar de novo.
/// </summary>
public static class LowPolyBaker
{
    // Cores a menos de meio passo de 8 bits sao a mesma cor.
    private const float ColorTolerance = 0.5f / 255f;

    // Pecas que ficam soltas no ar nos .fbx de 04/12 e por isso saem da
    // malha: o machado do rataobombado fica a 6 m do corpo, na altura do
    // ombro, e a granada do ratoarqueiro (com a chama, "Plane") flutua a
    // 2 m dele. Quando a Lyv puser na mao, e so tirar daqui e juntar de novo.
    private static readonly Dictionary<string, string[]> SkippedPieces = new Dictionary<string, string[]>
    {
        { "rataobombado", new[] { "axe" } },
        { "ratoarqueiro", new[] { "granada", "Plane" } },
    };

    [MenuItem("Vermins/Modelos/Juntar pecas low poly")]
    private static void BakeSelected()
    {
        foreach (Object obj in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(obj);

            if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                Debug.Log(Bake(path), AssetDatabase.LoadAssetAtPath<GameObject>(path));
        }
    }

    /// <summary>Junta o modelo e devolve um resumo do que saiu.</summary>
    public static string Bake(string fbxPath)
    {
        // So leio os vertices; a malha final e outra, entao o .fbx pode
        // continuar sem Read/Write no jogo. Antes eu ligava e esquecia
        // ligado: os 4 .fbx dos ratos ficaram com Read/Write. Agora desligo
        // no fim, mesmo se der erro no meio.
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        bool turnedOn = false;

        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
            turnedOn = true;
        }

        try
        {
            return BakeReadable(fbxPath);
        }
        finally
        {
            if (turnedOn)
            {
                importer.isReadable = false;
                importer.SaveAndReimport();
            }

            // A malha e o material ficavam so na memoria ate salvar o projeto.
            AssetDatabase.SaveAssets();
        }
    }

    private static string BakeReadable(string fbxPath)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        string folder = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
        string baseName = Path.GetFileNameWithoutExtension(fbxPath);

        var colors = new List<Color>();
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colorOfVertex = new List<int>();
        var triangles = new List<int>();
        int pieces = 0;
        int materials = 0;
        var skipped = new List<string>();
        SkippedPieces.TryGetValue(baseName, out string[] skip);
        Matrix4x4 toRoot = source.transform.worldToLocalMatrix;

        foreach (MeshRenderer piece in source.GetComponentsInChildren<MeshRenderer>(true))
        {
            var filter = piece.GetComponent<MeshFilter>();

            if (filter == null || filter.sharedMesh == null)
                continue;

            if (skip != null && System.Array.IndexOf(skip, piece.name) >= 0)
            {
                skipped.Add(piece.name);
                continue;
            }

            Mesh mesh = filter.sharedMesh;
            Matrix4x4 toModel = toRoot * piece.transform.localToWorldMatrix;
            Matrix4x4 toModelNormal = toModel.inverse.transpose;

            // Peca espelhada no Blender (escala negativa) vira do avesso
            // se eu nao inverter a ordem dos triangulos.
            bool mirrored = toModel.determinant < 0f;
            Vector3[] pieceVertices = mesh.vertices;
            Vector3[] pieceNormals = mesh.normals;
            Material[] pieceMaterials = piece.sharedMaterials;
            pieces++;
            materials += pieceMaterials.Length;

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                Material material = sub < pieceMaterials.Length ? pieceMaterials[sub] : null;
                int color = ColorIndex(colors, ColorOf(material));

                // Vertice repetido por submalha: a mesma quina pode ser de
                // duas cores no Blender, e aqui cada uma tem o seu UV.
                var remap = new Dictionary<int, int>();
                int[] subTriangles = mesh.GetTriangles(sub);

                for (int t = 0; t < subTriangles.Length; t += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int original = subTriangles[t + (mirrored ? 2 - k : k)];

                        if (!remap.TryGetValue(original, out int index))
                        {
                            index = vertices.Count;
                            remap[original] = index;
                            vertices.Add(toModel.MultiplyPoint3x4(pieceVertices[original]));
                            Vector3 normal = pieceNormals.Length > original ? pieceNormals[original] : Vector3.up;
                            normals.Add(toModelNormal.MultiplyVector(normal).normalized);
                            colorOfVertex.Add(color);
                        }

                        triangles.Add(index);
                    }
                }
            }
        }

        if (vertices.Count == 0)
            return "LowPolyBaker: " + fbxPath + " sem malha.";

        // Pe no zero, centro no zero e 1 m de altura.
        var bounds = new Bounds(vertices[0], Vector3.zero);
        foreach (Vector3 v in vertices)
            bounds.Encapsulate(v);

        // O centro em X e Z e a mediana dos vertices, nao o meio da caixa.
        // A cauda comprida dos ratos puxava o meio da caixa pra tras: o
        // corpo ficava de 0,55 m (Ladino) a 3,2 m (Sacerdote) na frente da
        // raiz, onde ficam o agent e a capsula, e o inimigo parado a 1,5 m
        // do Player enfiava o focinho no lobo. A cauda e fina, entao quase
        // nao tem vertice, e a mediana cai no corpo.
        var xs = new float[vertices.Count];
        var zs = new float[vertices.Count];

        for (int i = 0; i < vertices.Count; i++)
        {
            xs[i] = vertices[i].x;
            zs[i] = vertices[i].z;
        }

        System.Array.Sort(xs);
        System.Array.Sort(zs);

        float scale = 1f / Mathf.Max(bounds.size.y, 0.0001f);
        var pivot = new Vector3(xs[xs.Length / 2], bounds.min.y, zs[zs.Length / 2]);
        int width = Mathf.NextPowerOfTwo(colors.Count);
        var uvs = new Vector2[vertices.Count];

        for (int i = 0; i < vertices.Count; i++)
        {
            vertices[i] = (vertices[i] - pivot) * scale;
            uvs[i] = new Vector2((colorOfVertex[i] + 0.5f) / width, 0.5f);
        }

        Texture2D palette = SavePalette(folder + "/" + baseName + "_Paleta.png", colors, width);
        Material bakedMaterial = SaveMaterial(folder + "/" + baseName + "_Material.mat", palette);
        Mesh bakedMesh = SaveMesh(folder + "/" + baseName + "_Malha.asset", baseName, vertices, normals, uvs, triangles);

        var model = new GameObject(baseName + "_Baked");
        model.AddComponent<MeshFilter>().sharedMesh = bakedMesh;
        var renderer = model.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = bakedMaterial;
        PrefabUtility.SaveAsPrefabAsset(model, folder + "/" + baseName + "_Baked.prefab");
        Object.DestroyImmediate(model);

        return "LowPolyBaker: " + baseName + " | " + pieces + " pecas, " + materials + " materiais -> 1 malha, " +
               (skipped.Count > 0 ? "fora: " + string.Join(", ", skipped) + ", " : "") +
               colors.Count + " cores | " + vertices.Count + " vertices, " + triangles.Count / 3 + " triangulos | " +
               "tamanho original " + bounds.size.ToString("F2") + " (proporcao " +
               (bounds.size.x * scale).ToString("F2") + " x 1 x " + (bounds.size.z * scale).ToString("F2") + ")";
    }

    // As quatro funcoes da paleta sao internal porque o WolfModelBuilder
    // faz a mesma paleta pro lobo do Player.
    internal static Color ColorOf(Material material)
    {
        if (material == null)
            return Color.white;

        if (material.HasProperty("_BaseColor"))
            return material.GetColor("_BaseColor");

        return material.HasProperty("_Color") ? material.color : Color.white;
    }

    internal static int ColorIndex(List<Color> colors, Color color)
    {
        for (int i = 0; i < colors.Count; i++)
        {
            Color c = colors[i];

            if (Mathf.Abs(c.r - color.r) < ColorTolerance && Mathf.Abs(c.g - color.g) < ColorTolerance &&
                Mathf.Abs(c.b - color.b) < ColorTolerance)
                return i;
        }

        colors.Add(color);
        return colors.Count - 1;
    }

    internal static Texture2D SavePalette(string path, List<Color> colors, int width)
    {
        var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false);

        for (int x = 0; x < width; x++)
            texture.SetPixel(x, 0, x < colors.Count ? colors[x] : Color.white);

        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        // Ponto, sem mipmap e sem compressao: a cor de cada texel tem que
        // chegar exata, e filtro ou mipmap misturariam as vizinhas.
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.filterMode = FilterMode.Point;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.sRGBTexture = true;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // O 0,25 dos ratos e fosco: as cores do Blender sao chapadas, e brilho
    // alto fazia reflexo branco em todo canto com a luz da tocha. O lobo
    // passa o brilho que ja tinha.
    internal static Material SaveMaterial(string path, Texture2D palette, float smoothness = 0.25f)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetTexture("_BaseMap", palette);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Mesh SaveMesh(string path, string name, List<Vector3> vertices, List<Vector3> normals,
                                 Vector2[] uvs, List<int> triangles)
    {
        // Escrevo na malha que ja existe pra manter o GUID: os prefabs que
        // usam a malha continuam apontando pra ela. Antes eu copiava por cima
        // com o CopySerialized, mas a Unity seguia desenhando a malha velha
        // ate reabrir o editor (a vista de cima dos ratos saiu igual byte a
        // byte depois de mudar o centro). Pela API a malha vai pra GPU na hora.
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool exists = mesh != null;

        if (exists)
            mesh.Clear();
        else
            mesh = new Mesh();

        mesh.name = name;
        mesh.indexFormat = vertices.Count > 65535
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        if (exists)
            EditorUtility.SetDirty(mesh);
        else
            AssetDatabase.CreateAsset(mesh, path);

        return mesh;
    }
}
