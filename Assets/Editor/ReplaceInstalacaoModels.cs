// ─────────────────────────────────────────────────────────────────────────────
// ReplaceInstalacaoModels.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Trocar Modelos (Instalacao)
//
// Substitui o visual primitivo de objetos da cena Instalação pelo modelo 3D real,
// MANTENDO o nome do objeto e o collider (a mira/gaze continua funcionando) e
// PRESERVANDO filhos importantes (LED da tomada, Light da lâmpada). O primitivo
// fica invisível (MeshRenderer desligado) e o modelo entra como filho "Modelo3D",
// com escala automática (auto-fit).
//
// Coloque os .glb em Assets/Models/Instalacao/ com os nomes abaixo. Enquanto o
// arquivo não existir, o script apenas avisa e segue. Idempotente.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EletricoSeguro.Editor
{
    public static class ReplaceInstalacaoModels
    {
        struct Mapeamento
        {
            public string  objetoNome;     // nome do GameObject na cena
            public string  assetPath;      // caminho do .glb
            public float   tamanhoAlvo;    // maior dimensão final (m)
            public Vector3 rotacaoEuler;
            public bool    esconderFilhos; // true = esconde TODO o visual antigo (ex.: quadro com disjuntores)
        }

        static readonly Mapeamento[] MAPA =
        {
            new Mapeamento { objetoNome="Testador_Tensao", assetPath="Assets/Models/Instalacao/testador_tensao.glb", tamanhoAlvo=0.24f, rotacaoEuler=new Vector3(0f,180f,0f) },
            new Mapeamento { objetoNome="Tomada",          assetPath="Assets/Models/Instalacao/tomada.glb",          tamanhoAlvo=0.16f, rotacaoEuler=new Vector3(0f,180f,0f) },
            new Mapeamento { objetoNome="Lampada",         assetPath="Assets/Models/Instalacao/lampada.glb",         tamanhoAlvo=0.30f, rotacaoEuler=new Vector3(0f,  0f,0f) },
            new Mapeamento { objetoNome="Multimetro",      assetPath="Assets/Models/Instalacao/multimetro.glb",      tamanhoAlvo=0.24f, rotacaoEuler=new Vector3(0f,180f,0f) },

            // Opcionais (cenário) — só agem quando o .glb existir.
            new Mapeamento { objetoNome="Alicate",       assetPath="Assets/Models/Instalacao/alicate.glb",       tamanhoAlvo=0.22f, rotacaoEuler=new Vector3(0f,180f,0f) },
            new Mapeamento { objetoNome="Chave_Fenda",   assetPath="Assets/Models/Instalacao/chave_fenda.glb",   tamanhoAlvo=0.22f, rotacaoEuler=new Vector3(0f,180f,0f) },
            new Mapeamento { objetoNome="Chave_Philips", assetPath="Assets/Models/Instalacao/chave_philips.glb", tamanhoAlvo=0.22f, rotacaoEuler=new Vector3(0f,180f,0f) },
            new Mapeamento { objetoNome="Caixa_Juncao",  assetPath="Assets/Models/Instalacao/caixa_juncao.glb",  tamanhoAlvo=0.18f, rotacaoEuler=new Vector3(0f,180f,0f) },

            // Quadro de disjuntores (tudo-em-um): esconde os disjuntores primitivos antigos.
            new Mapeamento { objetoNome="Quadro_Eletrico", assetPath="Assets/Models/Instalacao/quadro.glb", tamanhoAlvo=0.70f, rotacaoEuler=new Vector3(0f,180f,0f), esconderFilhos=true },

            // Disjuntor individual — NÃO usado (vamos com o quadro tudo-em-um). ATENÇÃO: trocar o disjuntor esconde a "Alavanca",
            // então o payoff "alavanca fica verde" deixa de aparecer. Descomente só
            // se quiser o modelo no lugar:
            // new Mapeamento { objetoNome="Disj_Geral",  assetPath="Assets/Models/Instalacao/disjuntor.glb",       tamanhoAlvo=0.14f, rotacaoEuler=new Vector3(0f,180f,0f) },
        };

        const string MARCADOR = "Modelo3D";

        [MenuItem("EletricoSeguro/Trocar Modelos (Instalacao)")]
        static void Trocar()
        {
            string relatorio = "";
            int ok = 0, falhas = 0;

            foreach (Mapeamento m in MAPA)
            {
                GameObject alvo = GameObject.Find(m.objetoNome);
                if (alvo == null)
                {
                    falhas++;
                    relatorio += $"X  '{m.objetoNome}' não encontrado na cena.\n";
                    continue;
                }

                GameObject modeloAsset = AssetDatabase.LoadAssetAtPath<GameObject>(m.assetPath);
                if (modeloAsset == null)
                {
                    falhas++;
                    relatorio += $"X  Modelo não encontrado: {m.assetPath}\n";
                    continue;
                }

                Transform antigo = alvo.transform.Find(MARCADOR);
                if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);

                // Centro do visual ANTIGO (onde o cubo realmente está), IGNORANDO os
                // labels de texto — pra o modelo centralizar na peça, não no rótulo.
                Vector3 centroAlvo = TentarBoundsVisual(alvo, out Bounds oldB)
                    ? oldB.center
                    : alvo.transform.position;

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modeloAsset, alvo.transform);
                if (inst == null) inst = Object.Instantiate(modeloAsset, alvo.transform);
                inst.name = MARCADOR;
                Undo.RegisterCreatedObjectUndo(inst, "Trocar modelo Instalacao");

                foreach (Collider c in inst.GetComponentsInChildren<Collider>())
                    Undo.DestroyObjectImmediate(c);

                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(m.rotacaoEuler);
                inst.transform.localScale    = Vector3.one;

                // Auto-fit (escala) + centraliza no lugar do cubo antigo.
                if (TentarBounds(inst, out Bounds b))
                {
                    float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    if (maxDim > 1e-5f)
                    {
                        inst.transform.localScale *= (m.tamanhoAlvo / maxDim);
                        if (TentarBounds(inst, out Bounds b2))
                            inst.transform.position += (centroAlvo - b2.center);
                    }
                }

                // Esconde o visual ANTIGO (o cubo), esteja ele no objeto ou nos filhos.
                // MANTÉM visíveis: o modelo (Modelo3D), os LABELS (texto) e o LED da tomada.
                foreach (Renderer r in alvo.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (r.transform.IsChildOf(inst.transform)) continue;  // é o modelo

                    bool ehLabel = r.GetComponent<TextMesh>() != null || r.gameObject.name.StartsWith("Label");
                    if (ehLabel || r.gameObject.name == "LED_Tomada")
                    {
                        r.enabled = true;   // mantém/restaura labels e LED visíveis
                        continue;
                    }
                    r.enabled = false;
                }

                ok++;
                relatorio += $"✔ {m.objetoNome}: {System.IO.Path.GetFileName(m.assetPath)} colocado.\n";
            }

            EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            EditorUtility.DisplayDialog(
                "Trocar Modelos (Instalacao)",
                relatorio + $"\nSucesso: {ok} | Falhas: {falhas}\n\n" +
                "Salve a cena (Ctrl+S). Nome e collider mantidos: a mira continua funcionando.",
                "Ok");
            Debug.Log("[ReplaceInstalacaoModels]\n" + relatorio);
        }

        static bool TentarBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs == null || rs.Length == 0) { bounds = default; return false; }
            bounds = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) bounds.Encapsulate(rs[i].bounds);
            return true;
        }

        // Bounds do visual IGNORANDO labels de texto (TextMesh / objetos "Label...").
        static bool TentarBoundsVisual(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool achou = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (r == null) continue;
                if (r.GetComponent<TextMesh>() != null) continue;
                if (r.gameObject.name.StartsWith("Label")) continue;
                if (!achou) { bounds = r.bounds; achou = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return achou;
        }
    }
}
