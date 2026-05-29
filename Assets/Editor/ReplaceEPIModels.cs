// ─────────────────────────────────────────────────────────────────────────────
// ReplaceEPIModels.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Trocar Cubos dos EPIs por Modelos (NR10)
//
// Substitui o cubo de cada EPI (EPI_<id>) na cena NR10 pelo modelo 3D real,
// MANTENDO o nome do objeto e o collider — então o simulador (mira/gaze)
// continua funcionando. O cubo fica invisível (MeshRenderer desligado) e o
// modelo entra como filho "Modelo3D", com escala automática (auto-fit).
//
// Para mapear um EPI novo: baixe o modelo em Assets/Models/... e adicione uma
// entrada no array MAPA abaixo (id do EPI + caminho do asset).
// IDs disponíveis na cena: luvas, capacete, oculos, calcado, cinto, protetor_auricular
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EletricoSeguro.Editor
{
    public static class ReplaceEPIModels
    {
        struct EPIModelo
        {
            public string  epiId;        // sufixo de "EPI_..."
            public string  assetPath;    // caminho do FBX/GLTF
            public float   tamanhoAlvo;  // maior dimensão final, em metros
            public Vector3 rotacaoEuler; // ajuste fino se vier torto
            public bool    espelharPar;  // true = duplica e espelha p/ formar um PAR (use só com modelo de 1 unidade)
        }

        // ── Mapeamento atual (adicione linhas conforme colocar modelos) ───────────
        static readonly EPIModelo[] MAPA =
        {
            // Já existe (FBX). Para trocar pelo seu .glb, basta mudar o assetPath.
            new EPIModelo {
                epiId        = "capacete",
                assetPath    = "Assets/Models/EPIs/source/Helmet.fbx",
                tamanhoAlvo  = 0.45f,
                rotacaoEuler = new Vector3(0f, 180f, 0f) },

            // Coloque os .glb em Assets/Models/EPIs/ com EXATAMENTE estes nomes.
            // Enquanto o arquivo não existir, o script apenas avisa e segue.
            // luvas: assume UMA luva -> o script espelha e forma o par automaticamente.
            new EPIModelo { epiId="luvas",              assetPath="Assets/Models/EPIs/luvas.glb",              tamanhoAlvo=0.40f, rotacaoEuler=new Vector3(0f,180f,0f), espelharPar=true },
            new EPIModelo { epiId="oculos",             assetPath="Assets/Models/EPIs/oculos.glb",             tamanhoAlvo=0.30f, rotacaoEuler=new Vector3(0f,180f,0f) },
            // calcado: assume UMA bota -> o script espelha e forma o par automaticamente.
            new EPIModelo { epiId="calcado",            assetPath="Assets/Models/EPIs/calcado.glb",            tamanhoAlvo=0.45f, rotacaoEuler=new Vector3(0f,180f,0f), espelharPar=true },
            new EPIModelo { epiId="cinto",              assetPath="Assets/Models/EPIs/cinto.glb",              tamanhoAlvo=0.45f, rotacaoEuler=new Vector3(0f,180f,0f) },
            new EPIModelo { epiId="protetor_auricular", assetPath="Assets/Models/EPIs/protetor_auricular.glb", tamanhoAlvo=0.25f, rotacaoEuler=new Vector3(0f,180f,0f) },
        };

        const string MARCADOR = "Modelo3D";

        [MenuItem("EletricoSeguro/Trocar Cubos dos EPIs por Modelos (NR10)")]
        static void Trocar()
        {
            string relatorio = "";
            int ok = 0, falhas = 0;

            foreach (EPIModelo e in MAPA)
            {
                GameObject epi = GameObject.Find("EPI_" + e.epiId);
                if (epi == null)
                {
                    falhas++;
                    relatorio += $"X  EPI_{e.epiId} não encontrado na cena aberta.\n";
                    continue;
                }

                GameObject modeloAsset = AssetDatabase.LoadAssetAtPath<GameObject>(e.assetPath);
                if (modeloAsset == null)
                {
                    falhas++;
                    relatorio += $"X  Modelo não encontrado: {e.assetPath}\n";
                    continue;
                }

                // Remove instância anterior (idempotência).
                Transform antigo = epi.transform.Find(MARCADOR);
                if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);

                // Cria a instância: modelo único OU par espelhado.
                GameObject inst;
                if (e.espelharPar)
                {
                    GameObject grupo = new GameObject(MARCADOR);
                    grupo.transform.SetParent(epi.transform, false);
                    Undo.RegisterCreatedObjectUndo(grupo, "Trocar EPI por modelo (par)");
                    grupo.transform.localPosition = Vector3.zero;
                    grupo.transform.localRotation = Quaternion.Euler(e.rotacaoEuler);
                    grupo.transform.localScale    = Vector3.one;

                    GameObject pe1 = InstanciarModelo(modeloAsset, grupo.transform);
                    pe1.name = "Pe_Esq";

                    // Mede a largura de uma unidade para separar os dois pés.
                    float wLocal = 0.2f;
                    if (TentarBounds(pe1, out Bounds bw))
                    {
                        float ls = Mathf.Abs(grupo.transform.lossyScale.x);
                        wLocal = ls > 1e-5f ? bw.size.x / ls : bw.size.x;
                    }

                    GameObject pe2 = InstanciarModelo(modeloAsset, grupo.transform);
                    pe2.name = "Pe_Dir";
                    pe1.transform.localPosition = new Vector3(-wLocal * 0.6f, 0f, 0f);
                    pe2.transform.localPosition = new Vector3( wLocal * 0.6f, 0f, 0f);
                    pe2.transform.localScale    = new Vector3(-1f, 1f, 1f); // espelha no X
                    inst = grupo;
                }
                else
                {
                    inst = InstanciarModelo(modeloAsset, epi.transform);
                    inst.name = MARCADOR;
                    Undo.RegisterCreatedObjectUndo(inst, "Trocar EPI por modelo");
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.Euler(e.rotacaoEuler);
                    inst.transform.localScale    = Vector3.one;
                }

                // Auto-fit por bounding box (mundo), corrige escala do pai.
                if (TentarBounds(inst, out Bounds b))
                {
                    float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    if (maxDim > 1e-5f)
                    {
                        inst.transform.localScale *= (e.tamanhoAlvo / maxDim);
                        if (TentarBounds(inst, out Bounds b2))
                            inst.transform.position += (epi.transform.position - b2.center);
                    }
                }

                // Esconde o cubo (mantém o collider para a mira).
                MeshRenderer mr = epi.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;

                ok++;
                relatorio += $"✔ {e.epiId}: {System.IO.Path.GetFileName(e.assetPath)} colocado.\n";
            }

            EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            EditorUtility.DisplayDialog(
                "Trocar EPIs por modelos",
                relatorio + $"\nSucesso: {ok} | Falhas: {falhas}\n\n" +
                "Salve a cena (Ctrl+S). O collider e o nome foram mantidos, " +
                "então a mira do simulador continua funcionando.",
                "Ok");

            Debug.Log("[ReplaceEPIModels]\n" + relatorio);
        }

        // Instancia o modelo como filho, zera transform e remove colliders (só visual).
        static GameObject InstanciarModelo(GameObject asset, Transform pai)
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(asset, pai);
            if (g == null) g = Object.Instantiate(asset, pai);
            g.transform.localPosition = Vector3.zero;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale    = Vector3.one;
            foreach (Collider c in g.GetComponentsInChildren<Collider>())
                Undo.DestroyObjectImmediate(c);
            return g;
        }

        static bool TentarBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs == null || rs.Length == 0) { bounds = default; return false; }
            bounds = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) bounds.Encapsulate(rs[i].bounds);
            return true;
        }
    }
}
