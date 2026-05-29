// ─────────────────────────────────────────────────────────────────────────────
// PlaceMenuModels.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Colocar Modelos 3D nos Botões
//
// Substitui o ícone primitivo de cada botão da MainMenu pelo modelo 3D real,
// ajustando a ESCALA automaticamente (auto-fit por bounding box) para caber no
// espaço do botão. Idempotente: pode rodar várias vezes sem duplicar.
//
// Para adicionar um modelo novo: baixe-o em Assets/Models/... e adicione uma
// entrada no array MODELOS abaixo (id do botão + caminho do asset).
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EletricoSeguro.Editor
{
    public static class PlaceMenuModels
    {
        // ── Configuração: qual modelo vai em qual botão ───────────────────────────
        struct ModeloInfo
        {
            public string botaoId;       // sufixo de "Botao_..."
            public string assetPath;     // caminho do FBX/GLTF
            public float  tamanhoAlvo;   // maior dimensão final, em metros
            public Vector3 rotacaoEuler; // rotação local (ajuste fino se precisar)
        }

        static readonly ModeloInfo[] MODELOS =
        {
            new ModeloInfo {
                botaoId      = "instalacao",
                assetPath    = "Assets/Models/FuseBox/source/fuseboxLO_EX_still.fbx",
                tamanhoAlvo  = 0.42f,
                rotacaoEuler = new Vector3(0f, 180f, 0f) },

            new ModeloInfo {
                botaoId      = "resistores",
                assetPath    = "Assets/Models/Resistor/scene.gltf",
                tamanhoAlvo  = 0.42f,
                rotacaoEuler = new Vector3(0f, 180f, 0f) },

            // NR-10 já tem o Capacete colocado manualmente. Descomente para
            // refazê-lo de forma uniforme (auto-fit) via script:
            // new ModeloInfo {
            //     botaoId      = "nr10",
            //     assetPath    = "Assets/Models/EPIs/source/Helmet.fbx",
            //     tamanhoAlvo  = 0.42f,
            //     rotacaoEuler = new Vector3(0f, 180f, 0f) },
        };

        const string MARCADOR = "Modelo3D"; // nome do objeto criado pelo script

        [MenuItem("EletricoSeguro/Colocar Modelos 3D nos Botões")]
        static void Colocar()
        {
            int ok = 0, falhas = 0;
            string relatorio = "";

            foreach (ModeloInfo m in MODELOS)
            {
                string nomeBotao = "Botao_" + m.botaoId;
                GameObject botao = GameObject.Find(nomeBotao);
                if (botao == null)
                {
                    falhas++;
                    relatorio += $"X  Botão '{nomeBotao}' não encontrado na cena aberta.\n";
                    continue;
                }

                GameObject modeloAsset = AssetDatabase.LoadAssetAtPath<GameObject>(m.assetPath);
                if (modeloAsset == null)
                {
                    falhas++;
                    relatorio += $"X  Modelo não encontrado: {m.assetPath}\n";
                    continue;
                }

                // Remove instância anterior criada pelo script (idempotência).
                Transform antigo = botao.transform.Find(MARCADOR);
                if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);

                // Desliga o ícone primitivo placeholder (não apaga — reversível).
                Transform icone = botao.transform.Find("Icone");
                Vector3 slotLocal = icone != null
                    ? icone.localPosition
                    : new Vector3(0f, 0.38f, -0.08f);
                if (icone != null) icone.gameObject.SetActive(false);

                // Instancia o modelo como filho do botão.
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modeloAsset, botao.transform);
                if (inst == null) inst = Object.Instantiate(modeloAsset, botao.transform);
                inst.name = MARCADOR;
                Undo.RegisterCreatedObjectUndo(inst, "Colocar Modelo 3D");

                inst.transform.localPosition = slotLocal;
                inst.transform.localRotation = Quaternion.Euler(m.rotacaoEuler);
                inst.transform.localScale    = Vector3.one;

                // Auto-fit: escala para a maior dimensão = tamanhoAlvo.
                if (TentarBounds(inst, out Bounds b))
                {
                    float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    if (maxDim > 1e-5f)
                    {
                        float fator = m.tamanhoAlvo / maxDim;
                        inst.transform.localScale = Vector3.one * fator;

                        // Recentra: alinha o centro do modelo ao ponto do slot.
                        if (TentarBounds(inst, out Bounds b2))
                        {
                            Vector3 alvoMundo = botao.transform.TransformPoint(slotLocal);
                            inst.transform.position += (alvoMundo - b2.center);
                        }
                    }
                    ok++;
                    relatorio += $"✔ {m.botaoId}: {System.IO.Path.GetFileName(m.assetPath)} colocado.\n";
                }
                else
                {
                    ok++;
                    relatorio += $"✔ {m.botaoId}: colocado (sem renderer p/ auto-fit — ajuste a escala manual).\n";
                }
            }

            if (MODELOS.Length > 0)
                EditorSceneManager.MarkSceneDirty(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            EditorUtility.DisplayDialog(
                "Modelos 3D nos botões",
                relatorio + $"\nSucesso: {ok} | Falhas: {falhas}\n\n" +
                "Agora salve a cena (Ctrl+S). Se algum modelo ficar torto ou rosa, " +
                "me avise que ajusto a rotação/material.",
                "Ok");

            Debug.Log("[PlaceMenuModels]\n" + relatorio);
        }

        /// <summary>Bounding box combinada de todos os Renderers do objeto (mundo).</summary>
        static bool TentarBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs == null || rs.Length == 0) { bounds = default; return false; }

            bounds = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                bounds.Encapsulate(rs[i].bounds);
            return true;
        }
    }
}
