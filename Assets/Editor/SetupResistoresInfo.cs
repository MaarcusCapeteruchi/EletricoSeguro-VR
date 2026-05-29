// ─────────────────────────────────────────────────────────────────────────────
// SetupResistoresInfo.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Adicionar Painéis Informativos (Resistores)
//
// Adiciona painéis INFORMATIVOS estáticos na cena Resistores (visíveis sem dar
// Play, ideais para o projeto no GitHub): tabela de código de cores + fórmulas e
// exemplos de circuito. Idempotente: pode rodar de novo sem duplicar.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EletricoSeguro.Editor
{
    public static class SetupResistoresInfo
    {
        const float WZ = 4.80f;  // perto da parede do fundo (Norte), de frente p/ a sala

        [MenuItem("EletricoSeguro/Adicionar Painéis Informativos (Resistores)")]
        static void Adicionar()
        {
            GameObject root = GameObject.Find("Resistores_Root");
            Transform pai = root != null ? root.transform : null;

            GameObject grupoAntigo = GameObject.Find("Paineis_Info");
            if (grupoAntigo != null) Undo.DestroyObjectImmediate(grupoAntigo);

            GameObject grupo = new GameObject("Paineis_Info");
            Undo.RegisterCreatedObjectUndo(grupo, "Painéis Info");
            if (pai != null) grupo.transform.SetParent(pai, false);

            // ── Painel 1: Código de cores (esquerda) ──────────────────────────────
            Painel(grupo, "Painel_CodigoCores",
                "CÓDIGO DE CORES",
                "Preto 0    Marrom 1    Vermelho 2\n" +
                "Laranja 3   Amarelo 4   Verde 5\n" +
                "Azul 6     Violeta 7    Cinza 8\n" +
                "Branco 9\n\n" +
                "1ª e 2ª faixa = dígitos\n" +
                "3ª faixa = multiplicador (x10^n)\n" +
                "4ª faixa = tolerância\n" +
                "(Ouro +-5%   Prata +-10%)",
                new Vector3(-4.8f, 2.2f, WZ),
                new Vector3(4.4f, 2.9f, 0.08f),
                new Color(0.08f, 0.10f, 0.20f));

            // ── Painel 2: Fórmulas + exemplos (direita) ───────────────────────────
            Painel(grupo, "Painel_Formulas",
                "FÓRMULAS E EXEMPLOS",
                "SÉRIE:  Rt = R1 + R2 + ...\n" +
                "PARALELO:  1/Rt = 1/R1 + 1/R2 + ...\n" +
                "  (2 resistores: Rt = R1xR2 / (R1+R2))\n" +
                "MISTO:  resolva o paralelo, some em série\n\n" +
                "R1 = 1.000 Ω     R2 = 22.000 Ω\n" +
                "R3 = 33 Ω        R4 = 470 Ω\n\n" +
                "R1 + R3  (série)    = 1.033 Ω\n" +
                "R1 // R4 (paralelo) = 319,7 Ω\n" +
                "R3 + (R1//R4) misto = 352,7 Ω",
                new Vector3(4.8f, 2.2f, WZ),
                new Vector3(4.4f, 2.9f, 0.08f),
                new Color(0.08f, 0.16f, 0.12f));

            EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            Selection.activeGameObject = grupo;
            EditorUtility.DisplayDialog(
                "Painéis Informativos",
                "Adicionei 2 painéis na parede do fundo:\n" +
                "• Código de Cores (esquerda)\n• Fórmulas e Exemplos (direita)\n\n" +
                "São estáticos (aparecem sem dar Play). Salve a cena (Ctrl+S).\n" +
                "Pode arrastar/ajustar a posição se quiser.",
                "Ok");
            Debug.Log("[SetupResistoresInfo] Painéis informativos adicionados.");
        }

        // ── Helpers ───────────────────────────────────────────────────────────────
        static void Painel(GameObject grupo, string nome, string titulo, string corpo,
                           Vector3 pos, Vector3 tamanho, Color corFundo)
        {
            // Fundo
            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(bg, "Painel BG");
            bg.name = nome;
            bg.transform.SetParent(grupo.transform, false);
            bg.transform.position   = pos;
            bg.transform.localScale = tamanho;
            Object.DestroyImmediate(bg.GetComponent<Collider>());
            Pintar(bg, corFundo);

            float frenteZ = pos.z - tamanho.z * 0.5f - 0.02f;

            // Título (topo)
            Texto(grupo, "Titulo_" + nome, titulo,
                new Vector3(pos.x, pos.y + tamanho.y * 0.5f - 0.34f, frenteZ),
                0.10f, new Color(0.5f, 0.9f, 1f), TextAnchor.MiddleCenter);

            // Corpo (abaixo do título)
            Texto(grupo, "Corpo_" + nome, corpo,
                new Vector3(pos.x, pos.y + tamanho.y * 0.5f - 0.72f, frenteZ),
                0.044f, Color.white, TextAnchor.UpperCenter);
        }

        static void Texto(GameObject grupo, string nome, string txt, Vector3 pos,
                          float escala, Color cor, TextAnchor anchor)
        {
            GameObject go = new GameObject(nome);
            Undo.RegisterCreatedObjectUndo(go, "Texto Painel");
            go.transform.SetParent(grupo.transform, false);
            go.transform.position      = pos;
            go.transform.localScale    = Vector3.one * escala;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // legível de frente p/ a sala
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text      = txt;
            tm.fontSize  = 90;
            tm.alignment = TextAlignment.Center;
            tm.anchor    = anchor;
            tm.color     = cor;
        }

        static void Pintar(GameObject go, Color cor)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(sh) { color = cor };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
            r.sharedMaterial = m;
        }
    }
}
