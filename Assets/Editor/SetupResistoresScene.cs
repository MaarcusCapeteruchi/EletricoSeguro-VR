// ─────────────────────────────────────────────────────────────────────────────
// SetupResistoresScene.cs  —  EletricoSeguro VR
// MenuItem: EletricoSeguro/Criar Cena Resistores
//
// Sala 14×10×4 m. Bancada maior. 2 protoboards (série + paralelo) com slots
// visuais. Resistores maiores e manipuláveis. Multímetro em suporte próprio.
// Painel explicativo série vs paralelo na parede.
// CORREÇÃO: CriarLabel3D aplica Y=180; CriarMaterial garante modo opaco.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

namespace EletricoSeguro.Editor
{
    [ExecuteAlways]
    public class ResistoresSceneRoot : MonoBehaviour
    {
        [HideInInspector] public string versaoCena = "1.1";

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.10f, 0.75f, 0.25f, 0.9f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 2.0f,
                                new Vector3(0.1f, 4.0f, 0.1f));
            Handles.color = new Color(0.15f, 0.85f, 0.30f);
            Handles.Label(transform.position + Vector3.up * 4.3f,
                          "◆ Resistores — EletricoSeguro VR",
                          EditorStyles.boldLabel);
        }
    }

    public static class SetupResistoresScene
    {
        const float LARGURA     = 14f;
        const float COMPRIMENTO = 10f;
        const float ALTURA      =  4f;

        // ── Cores do código de resistores ────────────────────────────────────
        static readonly Color C_PRETO    = new Color(0.08f, 0.08f, 0.08f);
        static readonly Color C_MARROM   = new Color(0.50f, 0.28f, 0.08f);
        static readonly Color C_VERMELHO = new Color(0.85f, 0.10f, 0.10f);
        static readonly Color C_LARANJA  = new Color(0.95f, 0.50f, 0.05f);
        static readonly Color C_OURO     = new Color(0.85f, 0.70f, 0.15f);

        struct ResistorInfo
        {
            public string  id, valor, formula;
            public Color   b1, b2, b3;
        }

        // Série: R1 (100 Ω) e R2 (220 Ω)
        static readonly ResistorInfo R1 = new ResistorInfo
            { id="R1", valor="100 Ω", formula="Marro-Preto-Marrom",
              b1=C_MARROM, b2=C_PRETO, b3=C_MARROM };
        static readonly ResistorInfo R2 = new ResistorInfo
            { id="R2", valor="220 Ω", formula="Verm-Verm-Marrom",
              b1=C_VERMELHO, b2=C_VERMELHO, b3=C_MARROM };

        // Paralelo: R3 (1 kΩ) e R4 (10 kΩ)
        static readonly ResistorInfo R3 = new ResistorInfo
            { id="R3", valor="1 kΩ", formula="Marro-Preto-Verm",
              b1=C_MARROM, b2=C_PRETO, b3=C_VERMELHO };
        static readonly ResistorInfo R4 = new ResistorInfo
            { id="R4", valor="10 kΩ", formula="Marro-Preto-Laran",
              b1=C_MARROM, b2=C_PRETO, b3=C_LARANJA };

        // ─────────────────────────────────────────────────────────────────────
        [MenuItem("EletricoSeguro/Criar Cena Resistores _F7")]
        static void CriarCenaResistores()
        {
            ResistoresSceneRoot existente =
                Object.FindFirstObjectByType<ResistoresSceneRoot>(FindObjectsInactive.Include);

            if (existente != null)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "Cena Resistores já existe",
                    "Uma cena Resistores já foi criada nesta cena. Criar nova cena e sobrescrever?",
                    "Criar nova cena", "Cancelar");
                if (!ok) return;
            }

            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            GarantirPasta("Assets/Scenes/EletricoSeguro");
            var novaScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("Resistores_Root");
            Undo.RegisterCreatedObjectUndo(root, "Criar Cena Resistores");
            root.AddComponent<ResistoresSceneRoot>();

            CriarAmbiente(root);
            CriarBancadaLab(root);
            CriarSuporteMultimetro(root);
            CriarPainelExplicativo(root);
            CriarXROrigin(root);

            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            const string scenePath = "Assets/Scenes/EletricoSeguro/Resistores.unity";
            EditorSceneManager.SaveScene(novaScene, scenePath);
            AssetDatabase.Refresh();
            AdicionarAoBuildSettings(scenePath);

            Debug.Log("[SetupResistoresScene] ✔ Cena Resistores criada e salva em " + scenePath);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Ambiente — laboratório, paredes brancas
        // ─────────────────────────────────────────────────────────────────────
        static void CriarAmbiente(GameObject root)
        {
            GameObject amb = Filho(root, "Ambiente");

            Primitivo(amb, "Chao", PrimitiveType.Plane,
                Vector3.zero,
                new Vector3(LARGURA / 10f, 1f, COMPRIMENTO / 10f),
                new Color(0.52f, 0.52f, 0.55f));

            Primitivo(amb, "Teto", PrimitiveType.Plane,
                new Vector3(0, ALTURA, 0),
                new Vector3(LARGURA / 10f, 1f, COMPRIMENTO / 10f),
                new Color(0.92f, 0.92f, 0.92f),
                Quaternion.Euler(180f, 0f, 0f));

            Parede(amb, "Parede_Norte",
                new Vector3(0,            ALTURA / 2f,  COMPRIMENTO / 2f),
                new Vector3(LARGURA,      ALTURA,        0.12f),
                new Color(0.90f, 0.90f, 0.90f));
            Parede(amb, "Parede_Sul",
                new Vector3(0,            ALTURA / 2f, -COMPRIMENTO / 2f),
                new Vector3(LARGURA,      ALTURA,        0.12f),
                new Color(0.88f, 0.88f, 0.88f));
            Parede(amb, "Parede_Leste",
                new Vector3( LARGURA / 2f, ALTURA / 2f, 0),
                new Vector3(0.12f,         ALTURA,       COMPRIMENTO),
                new Color(0.86f, 0.86f, 0.86f));
            Parede(amb, "Parede_Oeste",
                new Vector3(-LARGURA / 2f, ALTURA / 2f, 0),
                new Vector3(0.12f,         ALTURA,       COMPRIMENTO),
                new Color(0.86f, 0.86f, 0.86f));

            // Faixa decorativa azul no rodapé
            Parede(amb, "Faixa_Rodape",
                new Vector3(0, 0.08f, COMPRIMENTO / 2f - 0.07f),
                new Vector3(LARGURA, 0.16f, 0.02f),
                new Color(0.18f, 0.42f, 0.72f));

            CriarIluminacaoLab(amb);
        }

        static void CriarIluminacaoLab(GameObject pai)
        {
            GameObject ilum = Filho(pai, "Iluminacao");

            GameObject luzDir = new GameObject("Luz_Direcional");
            Undo.RegisterCreatedObjectUndo(luzDir, "Luz Direcional");
            luzDir.transform.SetParent(ilum.transform, false);
            luzDir.transform.SetPositionAndRotation(
                new Vector3(0, ALTURA + 2f, 0),
                Quaternion.Euler(50f, -25f, 0f));
            Light dl = luzDir.AddComponent<Light>();
            dl.type      = LightType.Directional;
            dl.color     = new Color(1.00f, 0.97f, 0.90f);
            dl.intensity = 1.0f;
            dl.shadows   = LightShadows.Soft;

            // 4 fluorescentes de teto
            float[] xPos = { -5f, -1.5f, 1.5f, 5f };
            for (int i = 0; i < 4; i++)
            {
                GameObject lum = Filho(ilum, $"Fluorescente_{i + 1}");
                lum.transform.localPosition = new Vector3(xPos[i], ALTURA - 0.12f, 0f);
                Light pl = lum.AddComponent<Light>();
                pl.type      = LightType.Point;
                pl.range     = 9f;
                pl.intensity = 2.2f;
                pl.color     = new Color(1.00f, 0.98f, 0.92f);
                pl.shadows   = LightShadows.None;
                Primitivo(lum, "Modelo", PrimitiveType.Cube,
                    Vector3.zero,
                    new Vector3(1.40f, 0.06f, 0.18f),
                    new Color(0.96f, 0.98f, 1.00f));
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Bancada de laboratório com 2 protoboards
        // ─────────────────────────────────────────────────────────────────────
        static void CriarBancadaLab(GameObject root)
        {
            GameObject bancada = Filho(root, "Bancada_Lab");
            bancada.transform.localPosition = new Vector3(0f, 0f, 2.0f);

            // ── Estrutura ────────────────────────────────────────────────────
            Primitivo(bancada, "Tampo", PrimitiveType.Cube,
                new Vector3(0f, 0.92f, 0f),
                new Vector3(5.5f, 0.07f, 0.90f),
                new Color(0.84f, 0.84f, 0.82f));   // CORREÇÃO: cor opaca explícita

            float[] xPernas = { -2.60f, -0.85f, 0.85f, 2.60f };
            foreach (float x in xPernas)
            {
                Primitivo(bancada, $"Perna_{x:F2}", PrimitiveType.Cube,
                    new Vector3(x, 0.46f, 0f),
                    new Vector3(0.07f, 0.92f, 0.07f),
                    new Color(0.68f, 0.68f, 0.68f));
            }
            Primitivo(bancada, "Prateleira_Inf", PrimitiveType.Cube,
                new Vector3(0f, 0.26f, 0f),
                new Vector3(5.3f, 0.05f, 0.85f),
                new Color(0.80f, 0.80f, 0.78f));

            // Tapete antiestático
            Primitivo(bancada, "Tapete_ESD", PrimitiveType.Cube,
                new Vector3(0f, 0.960f, 0f),
                new Vector3(5.3f, 0.008f, 0.88f),
                new Color(0.18f, 0.38f, 0.20f));

            // Régua de tomadas
            Primitivo(bancada, "Regua_Tomadas", PrimitiveType.Cube,
                new Vector3(-1.0f, 1.04f, 0.40f),
                new Vector3(1.50f, 0.09f, 0.06f),
                new Color(0.18f, 0.18f, 0.20f));

            // ── Protoboard Série ─────────────────────────────────────────────
            GameObject protoSerie = Filho(bancada, "Protoboard_Serie");
            protoSerie.transform.localPosition = new Vector3(-1.10f, 0.972f, 0.05f);
            CriarProtoboard(protoSerie, "SÉRIE", R1, R2);

            // ── Protoboard Paralelo ──────────────────────────────────────────
            GameObject protoParalelo = Filho(bancada, "Protoboard_Paralelo");
            protoParalelo.transform.localPosition = new Vector3(0.65f, 0.972f, 0.05f);
            CriarProtoboard(protoParalelo, "PARALELO", R3, R4);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Protoboard individual com slots, resistores e fios
        // ─────────────────────────────────────────────────────────────────────
        static void CriarProtoboard(
            GameObject pai, string titulo,
            ResistorInfo resA, ResistorInfo resB)
        {
            bool eSerie = titulo == "SÉRIE";

            // Base
            Primitivo(pai, "Base", PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(0.30f, 0.012f, 0.22f),
                new Color(0.93f, 0.93f, 0.88f));

            // Power rails
            Primitivo(pai, "Rail_Pos_1", PrimitiveType.Cube,
                new Vector3(0f, 0.008f,  0.092f),
                new Vector3(0.28f, 0.004f, 0.007f),
                new Color(0.85f, 0.10f, 0.10f));
            Primitivo(pai, "Rail_Neg_1", PrimitiveType.Cube,
                new Vector3(0f, 0.008f,  0.079f),
                new Vector3(0.28f, 0.004f, 0.007f),
                new Color(0.15f, 0.30f, 0.85f));
            Primitivo(pai, "Rail_Pos_2", PrimitiveType.Cube,
                new Vector3(0f, 0.008f, -0.079f),
                new Vector3(0.28f, 0.004f, 0.007f),
                new Color(0.85f, 0.10f, 0.10f));
            Primitivo(pai, "Rail_Neg_2", PrimitiveType.Cube,
                new Vector3(0f, 0.008f, -0.092f),
                new Vector3(0.28f, 0.004f, 0.007f),
                new Color(0.15f, 0.30f, 0.85f));

            // Divisor central
            Primitivo(pai, "Divisor", PrimitiveType.Cube,
                new Vector3(0f, 0.008f, 0f),
                new Vector3(0.28f, 0.005f, 0.009f),
                new Color(0.50f, 0.50f, 0.50f));

            // ── Slots visuais para os resistores ─────────────────────────────
            // resA fica à esquerda, resB à direita
            Vector3 slotA = new Vector3(-0.07f, 0.009f, 0f);
            Vector3 slotB = new Vector3( 0.07f, 0.009f, 0f);

            CriarSlotResistor(pai, "Slot_" + resA.id, slotA, resA.b1);
            CriarSlotResistor(pai, "Slot_" + resB.id, slotB, resB.b1);

            // ── Resistores ───────────────────────────────────────────────────
            CriarResistor(pai, resA, slotA + new Vector3(0f, 0.055f, 0f));
            CriarResistor(pai, resB, slotB + new Vector3(0f, 0.055f, 0f));

            // ── Fios de conexão ───────────────────────────────────────────────
            if (eSerie)
            {
                // Série: fio conectando resA ao resB (jumper horizontal)
                Primitivo(pai, "Fio_Serie", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.022f, 0f),
                    new Vector3(0.004f, 0.070f, 0.004f),
                    new Color(0.65f, 0.65f, 0.65f),
                    Quaternion.Euler(0f, 0f, 90f));

                // Fio do rail+ até resA
                Primitivo(pai, "Fio_Rail_Pos", PrimitiveType.Cylinder,
                    new Vector3(-0.07f, 0.014f, 0.050f),
                    new Vector3(0.003f, 0.043f, 0.003f),
                    new Color(0.85f, 0.20f, 0.20f));

                // Fio do resB até rail-
                Primitivo(pai, "Fio_Rail_Neg", PrimitiveType.Cylinder,
                    new Vector3( 0.07f, 0.014f, 0.050f),
                    new Vector3(0.003f, 0.043f, 0.003f),
                    new Color(0.20f, 0.30f, 0.85f));
            }
            else
            {
                // Paralelo: cada resistor conecta diretamente ao + e ao -
                Primitivo(pai, "Fio_A_Pos", PrimitiveType.Cylinder,
                    new Vector3(-0.07f, 0.014f, 0.047f),
                    new Vector3(0.003f, 0.040f, 0.003f),
                    new Color(0.85f, 0.20f, 0.20f));
                Primitivo(pai, "Fio_A_Neg", PrimitiveType.Cylinder,
                    new Vector3(-0.07f, 0.014f, -0.047f),
                    new Vector3(0.003f, 0.040f, 0.003f),
                    new Color(0.20f, 0.30f, 0.85f));
                Primitivo(pai, "Fio_B_Pos", PrimitiveType.Cylinder,
                    new Vector3( 0.07f, 0.014f, 0.047f),
                    new Vector3(0.003f, 0.040f, 0.003f),
                    new Color(0.85f, 0.20f, 0.20f));
                Primitivo(pai, "Fio_B_Neg", PrimitiveType.Cylinder,
                    new Vector3( 0.07f, 0.014f, -0.047f),
                    new Vector3(0.003f, 0.040f, 0.003f),
                    new Color(0.20f, 0.30f, 0.85f));
            }

            // Label do tipo de circuito
            CriarLabel3D(pai, titulo,
                new Vector3(0f, 0.10f, -0.13f), 0.022f,
                eSerie ? new Color(0.30f, 0.70f, 1.00f) : new Color(1.00f, 0.60f, 0.15f));

            string formula = eSerie
                ? "Req = R1 + R2 = 320 Ω"
                : "1/Req = 1/R3 + 1/R4";
            CriarLabel3D(pai, formula,
                new Vector3(0f, 0.10f, -0.16f), 0.014f,
                Color.white);
        }

        // ── Slot visual: marcador de onde inserir o resistor ─────────────────
        static void CriarSlotResistor(GameObject pai, string nome, Vector3 pos, Color cor)
        {
            // Anel marcador (cilindro oco simulado com dois cilindros)
            Primitivo(pai, $"{nome}_Anel", PrimitiveType.Cylinder,
                pos,
                new Vector3(0.026f, 0.004f, 0.026f),
                new Color(cor.r * 0.7f, cor.g * 0.7f, cor.b * 0.7f));

            Primitivo(pai, $"{nome}_Centro", PrimitiveType.Cylinder,
                pos + new Vector3(0f, 0.001f, 0f),
                new Vector3(0.010f, 0.005f, 0.010f),
                Color.black);
        }

        // ── Resistor maior e mais visível ─────────────────────────────────────
        static void CriarResistor(GameObject pai, ResistorInfo info, Vector3 pos)
        {
            GameObject res = Filho(pai, info.id);
            res.transform.localPosition = pos;

            // Corpo principal (beige, maior)
            Primitivo(res, "Corpo", PrimitiveType.Cylinder,
                Vector3.zero,
                new Vector3(0.030f, 0.052f, 0.030f),
                new Color(0.88f, 0.80f, 0.62f));

            // Bandas de cor (4 bandas)
            Primitivo(res, "Banda_1", PrimitiveType.Cylinder,
                new Vector3(0f,  0.025f, 0f),
                new Vector3(0.036f, 0.008f, 0.036f),
                info.b1);
            Primitivo(res, "Banda_2", PrimitiveType.Cylinder,
                new Vector3(0f,  0.008f, 0f),
                new Vector3(0.036f, 0.008f, 0.036f),
                info.b2);
            Primitivo(res, "Banda_3", PrimitiveType.Cylinder,
                new Vector3(0f, -0.009f, 0f),
                new Vector3(0.036f, 0.008f, 0.036f),
                info.b3);
            Primitivo(res, "Banda_Tol", PrimitiveType.Cylinder,
                new Vector3(0f, -0.028f, 0f),
                new Vector3(0.036f, 0.006f, 0.036f),
                C_OURO);

            // Terminal inferior
            Primitivo(res, "Terminal", PrimitiveType.Cylinder,
                new Vector3(0f, -0.065f, 0f),
                new Vector3(0.005f, 0.012f, 0.005f),
                new Color(0.80f, 0.80f, 0.80f));

            // Labels maiores
            CriarLabel3D(res, info.valor,
                new Vector3(0f, 0.080f, 0f), 0.022f,
                Color.white);
            CriarLabel3D(res, info.formula,
                new Vector3(0f, -0.090f, 0f), 0.012f,
                new Color(0.9f, 0.9f, 0.5f));
        }

        // ─────────────────────────────────────────────────────────────────────
        // Suporte do multímetro + multímetro
        // ─────────────────────────────────────────────────────────────────────
        static void CriarSuporteMultimetro(GameObject root)
        {
            // Suporte independente ao lado direito da bancada
            GameObject suporte = Filho(root, "Suporte_Multimetro");
            suporte.transform.localPosition = new Vector3(3.20f, 0f, 2.0f);

            // Base do suporte
            Primitivo(suporte, "Base", PrimitiveType.Cube,
                new Vector3(0f, 0.04f, 0f),
                new Vector3(0.32f, 0.08f, 0.28f),
                new Color(0.30f, 0.30f, 0.32f));

            // Coluna
            Primitivo(suporte, "Coluna", PrimitiveType.Cylinder,
                new Vector3(0f, 0.20f, 0f),
                new Vector3(0.04f, 0.12f, 0.04f),
                new Color(0.35f, 0.35f, 0.38f));

            // Berço (suporte inclinado para o multímetro)
            Primitivo(suporte, "Berco", PrimitiveType.Cube,
                new Vector3(0f, 0.45f, 0f),
                new Vector3(0.22f, 0.08f, 0.18f),
                new Color(0.25f, 0.25f, 0.28f),
                Quaternion.Euler(20f, 0f, 0f));

            CriarLabel3D(suporte, "MULTÍMETRO",
                new Vector3(0f, 0.70f, 0f), 0.020f,
                new Color(0.5f, 0.9f, 0.5f));

            // ── Multímetro ────────────────────────────────────────────────────
            GameObject mult = Filho(suporte, "Multimetro");
            mult.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            mult.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);

            Primitivo(mult, "Corpo", PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(0.12f, 0.24f, 0.055f),
                new Color(0.15f, 0.15f, 0.18f));

            Primitivo(mult, "Display", PrimitiveType.Cube,
                new Vector3(0f, 0.068f, -0.030f),
                new Vector3(0.090f, 0.080f, 0.014f),
                new Color(0.04f, 0.12f, 0.04f));

            Primitivo(mult, "Digito_1", PrimitiveType.Cube,
                new Vector3(-0.020f, 0.068f, -0.038f),
                new Vector3(0.018f, 0.038f, 0.005f),
                new Color(0.15f, 0.90f, 0.25f));

            Primitivo(mult, "Digito_2", PrimitiveType.Cube,
                new Vector3(0.005f, 0.068f, -0.038f),
                new Vector3(0.018f, 0.038f, 0.005f),
                new Color(0.15f, 0.90f, 0.25f));

            Primitivo(mult, "Seletor", PrimitiveType.Cylinder,
                new Vector3(0f, -0.040f, -0.030f),
                new Vector3(0.038f, 0.007f, 0.038f),
                new Color(0.90f, 0.45f, 0.05f));

            Primitivo(mult, "Jack_Vermelho", PrimitiveType.Cylinder,
                new Vector3( 0.022f, -0.100f, -0.030f),
                new Vector3(0.009f, 0.007f, 0.009f),
                new Color(0.85f, 0.10f, 0.10f));
            Primitivo(mult, "Jack_Preto", PrimitiveType.Cylinder,
                new Vector3(-0.022f, -0.100f, -0.030f),
                new Vector3(0.009f, 0.007f, 0.009f),
                new Color(0.08f, 0.08f, 0.08f));

            // Sondas
            GameObject sR = Filho(mult, "Sonda_Vermelha");
            sR.transform.localPosition = new Vector3(0.16f, -0.08f, 0f);
            Primitivo(sR, "Cabo", PrimitiveType.Cylinder,
                Vector3.zero,
                new Vector3(0.006f, 0.14f, 0.006f),
                new Color(0.85f, 0.10f, 0.10f),
                Quaternion.Euler(0f, 0f, 75f));
            Primitivo(sR, "Ponta", PrimitiveType.Cylinder,
                new Vector3(0.12f, 0.02f, 0f),
                new Vector3(0.004f, 0.024f, 0.004f),
                new Color(0.72f, 0.72f, 0.72f),
                Quaternion.Euler(0f, 0f, 90f));

            GameObject sP = Filho(mult, "Sonda_Preta");
            sP.transform.localPosition = new Vector3(0.16f, -0.16f, 0f);
            Primitivo(sP, "Cabo", PrimitiveType.Cylinder,
                Vector3.zero,
                new Vector3(0.006f, 0.14f, 0.006f),
                new Color(0.10f, 0.10f, 0.10f),
                Quaternion.Euler(0f, 0f, 75f));
            Primitivo(sP, "Ponta", PrimitiveType.Cylinder,
                new Vector3(0.12f, 0.02f, 0f),
                new Vector3(0.004f, 0.024f, 0.004f),
                new Color(0.62f, 0.62f, 0.62f),
                Quaternion.Euler(0f, 0f, 90f));
        }

        // ─────────────────────────────────────────────────────────────────────
        // Painel explicativo série vs paralelo na parede norte
        // ─────────────────────────────────────────────────────────────────────
        static void CriarPainelExplicativo(GameObject root)
        {
            GameObject painel = Filho(root, "Painel_Explicativo");
            painel.transform.localPosition =
                new Vector3(0f, 0f, COMPRIMENTO / 2f - 0.10f);

            // Fundo
            Primitivo(painel, "Fundo", PrimitiveType.Cube,
                new Vector3(0f, 2.20f, 0f),
                new Vector3(5.0f, 2.2f, 0.06f),
                new Color(0.08f, 0.15f, 0.35f));

            CriarPlaca(painel, "Titulo_Painel",
                "CIRCUITOS DE RESISTORES",
                new Vector3(0f, 3.18f, 0f),
                new Color(0.05f, 0.10f, 0.28f),
                new Vector3(4.8f, 0.42f, 0.04f));

            // ── Diagrama SÉRIE (esquerda) ──────────────────────────────────
            float xS = -1.35f;

            CriarPlaca(painel, "Titulo_Serie",
                "SÉRIE",
                new Vector3(xS, 2.90f, 0f),
                new Color(0.12f, 0.30f, 0.65f),
                new Vector3(1.5f, 0.30f, 0.04f));

            // Fio de entrada
            Primitivo(painel, "Fio_S_Entrada", PrimitiveType.Cube,
                new Vector3(xS - 0.50f, 2.45f, -0.04f),
                new Vector3(0.30f, 0.018f, 0.018f),
                new Color(0.85f, 0.20f, 0.20f));

            // Resistor 1 (cubo)
            Primitivo(painel, "Diag_S_R1", PrimitiveType.Cube,
                new Vector3(xS - 0.18f, 2.45f, -0.04f),
                new Vector3(0.20f, 0.12f, 0.04f),
                new Color(0.50f, 0.28f, 0.08f));
            CriarLabel3D(painel, "R1", new Vector3(xS - 0.18f, 2.62f, -0.06f), 0.016f,
                new Color(0.9f, 0.9f, 0.5f));

            // Fio de ligação
            Primitivo(painel, "Fio_S_Meio", PrimitiveType.Cube,
                new Vector3(xS + 0.02f, 2.45f, -0.04f),
                new Vector3(0.14f, 0.018f, 0.018f),
                new Color(0.65f, 0.65f, 0.65f));

            // Resistor 2 (cubo)
            Primitivo(painel, "Diag_S_R2", PrimitiveType.Cube,
                new Vector3(xS + 0.22f, 2.45f, -0.04f),
                new Vector3(0.20f, 0.12f, 0.04f),
                new Color(0.85f, 0.10f, 0.10f));
            CriarLabel3D(painel, "R2", new Vector3(xS + 0.22f, 2.62f, -0.06f), 0.016f,
                new Color(0.9f, 0.9f, 0.5f));

            // Fio de saída
            Primitivo(painel, "Fio_S_Saida", PrimitiveType.Cube,
                new Vector3(xS + 0.50f, 2.45f, -0.04f),
                new Vector3(0.30f, 0.018f, 0.018f),
                new Color(0.20f, 0.30f, 0.85f));

            CriarPlaca(painel, "Formula_Serie",
                "Req = R1 + R2\nReq = 100 + 220 = 320 Ω",
                new Vector3(xS, 2.10f, 0f),
                new Color(0.06f, 0.12f, 0.30f),
                new Vector3(1.5f, 0.36f, 0.04f));

            // ── Diagrama PARALELO (direita) ────────────────────────────────
            float xP = 1.35f;

            CriarPlaca(painel, "Titulo_Paralelo",
                "PARALELO",
                new Vector3(xP, 2.90f, 0f),
                new Color(0.55f, 0.28f, 0.05f),
                new Vector3(1.5f, 0.30f, 0.04f));

            // Rail + e - (horizontais)
            Primitivo(painel, "Rail_P_Pos", PrimitiveType.Cube,
                new Vector3(xP, 2.62f, -0.04f),
                new Vector3(1.20f, 0.018f, 0.018f),
                new Color(0.85f, 0.20f, 0.20f));
            Primitivo(painel, "Rail_P_Neg", PrimitiveType.Cube,
                new Vector3(xP, 2.28f, -0.04f),
                new Vector3(1.20f, 0.018f, 0.018f),
                new Color(0.20f, 0.30f, 0.85f));

            // R3 vertical
            Primitivo(painel, "Diag_P_R3", PrimitiveType.Cube,
                new Vector3(xP - 0.20f, 2.45f, -0.04f),
                new Vector3(0.12f, 0.22f, 0.04f),
                new Color(0.50f, 0.28f, 0.08f));
            CriarLabel3D(painel, "R3",
                new Vector3(xP - 0.20f, 2.45f, -0.07f), 0.015f,
                Color.white);

            // R4 vertical
            Primitivo(painel, "Diag_P_R4", PrimitiveType.Cube,
                new Vector3(xP + 0.20f, 2.45f, -0.04f),
                new Vector3(0.12f, 0.22f, 0.04f),
                new Color(0.85f, 0.10f, 0.10f));
            CriarLabel3D(painel, "R4",
                new Vector3(xP + 0.20f, 2.45f, -0.07f), 0.015f,
                Color.white);

            CriarPlaca(painel, "Formula_Paralelo",
                "1/Req = 1/R3 + 1/R4\nReq ≈ 909 Ω",
                new Vector3(xP, 2.10f, 0f),
                new Color(0.35f, 0.18f, 0.04f),
                new Vector3(1.5f, 0.36f, 0.04f));
        }

        // ─────────────────────────────────────────────────────────────────────
        // XR Origin
        // ─────────────────────────────────────────────────────────────────────
        static void CriarXROrigin(GameObject root)
        {
            Vector3 xrPos  = new Vector3(0f, 0f, -3.5f);
            Vector3 xrFace = Vector3.forward;

            GameObject xrExistente = GameObject.Find("XR Origin (XR Rig)")
                                  ?? GameObject.Find("XR Origin");

            if (xrExistente != null)
            {
                Undo.RecordObject(xrExistente.transform, "Reposicionar XR Origin");
                xrExistente.transform.SetPositionAndRotation(
                    xrPos, Quaternion.LookRotation(xrFace));
                Debug.Log("[SetupResistoresScene] XR Origin existente reposicionado.");
                return;
            }

            GameObject xrRoot = Filho(root, "XR Origin (XR Rig)");
            xrRoot.transform.SetLocalPositionAndRotation(
                xrPos, Quaternion.LookRotation(xrFace));

            GameObject camOffset = Filho(xrRoot, "Camera Offset");
            camOffset.transform.localPosition = Vector3.zero;

            GameObject camGO = Filho(camOffset, "Main Camera");
            camGO.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            camGO.tag = "MainCamera";
            Camera cam = camGO.AddComponent<Camera>();
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane  = 150f;
            cam.fieldOfView   = 60f;
            camGO.AddComponent<AudioListener>();

            CriarControllerPlaceholder(camOffset, "LeftHand Controller",
                new Vector3(-0.22f, 1.40f, 0.35f));
            CriarControllerPlaceholder(camOffset, "RightHand Controller",
                new Vector3( 0.22f, 1.40f, 0.35f));

            CriarMarcadorJogador(xrRoot);

            Debug.Log("[SetupResistoresScene] XR Origin básico criado.");
        }

        static void CriarControllerPlaceholder(GameObject pai, string nome, Vector3 pos)
        {
            GameObject ctrl = Filho(pai, nome);
            ctrl.transform.localPosition = pos;
            Primitivo(ctrl, "Corpo", PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(0.055f, 0.11f, 0.035f),
                new Color(0.15f, 0.15f, 0.15f));
            Primitivo(ctrl, "Ray_Visual", PrimitiveType.Cylinder,
                new Vector3(0f, 0f, 0.25f),
                new Vector3(0.005f, 0.25f, 0.005f),
                new Color(0.2f, 0.8f, 1.0f),
                Quaternion.Euler(90f, 0f, 0f));
        }

        static void CriarMarcadorJogador(GameObject pai)
        {
            GameObject m = Filho(pai, "Marcador_Posicao_Jogador");
            m.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            Primitivo(m, "Circulo_Chao", PrimitiveType.Cylinder,
                Vector3.zero,
                new Vector3(0.50f, 0.005f, 0.50f),
                new Color(0.20f, 0.60f, 1.00f));
            CriarLabel3D(m, "JOGADOR", new Vector3(0f, 0.12f, 0f), 0.028f,
                new Color(0.3f, 0.7f, 1.0f));
        }

        // ─────────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────────
        static GameObject Filho(GameObject pai, string nome)
        {
            GameObject go = new GameObject(nome);
            Undo.RegisterCreatedObjectUndo(go, $"Criar {nome}");
            go.transform.SetParent(pai.transform, false);
            return go;
        }

        static GameObject Primitivo(
            GameObject pai, string nome, PrimitiveType tipo,
            Vector3 pos, Vector3 escala, Color cor,
            Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(tipo);
            Undo.RegisterCreatedObjectUndo(go, $"Criar {nome}");
            go.name = nome;
            go.transform.SetParent(pai.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale    = escala;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = CriarMaterial(cor);
            return go;
        }

        static void Parede(GameObject pai, string nome, Vector3 pos, Vector3 escala, Color cor)
            => Primitivo(pai, nome, PrimitiveType.Cube, pos, escala, cor);

        // CORREÇÃO: rotação Y=180 corrige textos espelhados no Editor/VR
        static void CriarLabel3D(
            GameObject pai, string texto, Vector3 offsetLocal,
            float escala = 0.018f, Color? cor = null)
        {
            GameObject label = new GameObject(
                $"Label_{texto.Substring(0, Mathf.Min(texto.Length, 12))}");
            Undo.RegisterCreatedObjectUndo(label, "Criar Label");
            label.transform.SetParent(pai.transform, false);
            label.transform.localPosition = offsetLocal;
            label.transform.localScale    = Vector3.one * escala;
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // FIX espelho
            TextMesh tm = label.AddComponent<TextMesh>();
            tm.text      = texto;
            tm.fontSize  = 90;
            tm.alignment = TextAlignment.Center;
            tm.anchor    = TextAnchor.MiddleCenter;
            tm.color     = cor ?? Color.white;
        }

        static void CriarPlaca(
            GameObject pai, string nome, string texto,
            Vector3 pos, Color corFundo, Vector3 escala)
        {
            Primitivo(pai, nome, PrimitiveType.Cube, pos, escala, corFundo);
            CriarLabel3D(pai, texto,
                pos + new Vector3(0f, 0f, -(escala.z * 0.5f + 0.04f)),
                0.014f, Color.white);
        }

        // CORREÇÃO: garante modo opaco no URP para evitar render transparente
        static Material CriarMaterial(Color cor)
        {
            Shader shader =
                Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("HDRP/Lit")                      ??
                Shader.Find("Standard");
            Material mat = new Material(shader) { color = cor };
            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 0f); // 0 = Opaque
            return mat;
        }

        // ─── Helpers de cena ─────────────────────────────────────────────────

        static void GarantirPasta(string pasta)
        {
            string[] partes = pasta.Split('/');
            string acum = partes[0];
            for (int i = 1; i < partes.Length; i++)
            {
                string prox = acum + "/" + partes[i];
                if (!AssetDatabase.IsValidFolder(prox))
                    AssetDatabase.CreateFolder(acum, partes[i]);
                acum = prox;
            }
        }

        static void AdicionarAoBuildSettings(string caminho)
        {
            var cenas = new System.Collections.Generic.List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes);
            cenas.RemoveAll(s => s.path == caminho);
            cenas.Insert(0, new EditorBuildSettingsScene(caminho, true));
            EditorBuildSettings.scenes = cenas.ToArray();
        }
    }
}
