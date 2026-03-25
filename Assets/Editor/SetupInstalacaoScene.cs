// ─────────────────────────────────────────────────────────────────────────────
// SetupInstalacaoScene.cs  —  EletricoSeguro VR  v3.0
// MenuItem: EletricoSeguro/Criar Cena Instalacao  (F8)
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EletricoSeguro.Editor
{
    [ExecuteAlways]
    public class InstalacaoSceneRoot : MonoBehaviour
    {
        [HideInInspector] public string versaoCena = "3.0";

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.90f, 0.55f, 0.10f, 0.9f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 1.75f,
                                new Vector3(0.1f, 3.5f, 0.1f));
#if UNITY_EDITOR
            Handles.color = new Color(0.95f, 0.65f, 0.15f);
            Handles.Label(transform.position + Vector3.up * 3.9f,
                          "◆ Instalacao — EletricoSeguro VR v3.0",
                          EditorStyles.boldLabel);
#endif
        }
    }

    public static class SetupInstalacaoScene
    {
        // ── Sala ─────────────────────────────────────────────────────────────
        const float W = 12f;    // largura
        const float D = 10f;    // comprimento
        const float H =  3.5f;  // altura

        // ── Quadro elétrico ───────────────────────────────────────────────────
        const float QX = -2.8f;     // centro X do quadro
        const float QY =  1.60f;    // centro Y do quadro
        const float QW =  0.90f;    // largura da caixa
        const float QH =  1.20f;    // altura da caixa
        const float QD =  0.18f;    // profundidade da caixa

        // ── Cores cabos ABNT NBR 5410 ─────────────────────────────────────────
        static readonly Color FASE   = new Color(0.45f, 0.25f, 0.10f);  // marrom
        static readonly Color NEUTRO = new Color(0.12f, 0.32f, 0.85f);  // azul
        static readonly Color TERRA  = new Color(0.15f, 0.62f, 0.18f);  // verde

        // ── Escalas de texto ──────────────────────────────────────────────────
        const float TS_SMALL  = 0.020f;  // labels junto a objetos
        const float TS_MEDIUM = 0.030f;  // painéis de instrução
        const float TS_LARGE  = 0.050f;  // avisos na parede

        // ─────────────────────────────────────────────────────────────────────
        [MenuItem("EletricoSeguro/Criar Cena Instalacao _F8")]
        static void CriarCena()
        {
            var existente = Object.FindFirstObjectByType<InstalacaoSceneRoot>(
                FindObjectsInactive.Include);

            if (existente != null)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "Cena Instalação já existe",
                    "Criar nova cena e sobrescrever?", "Criar nova cena", "Cancelar");
                if (!ok) return;
            }

            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            GarantirPasta("Assets/Scenes/EletricoSeguro");
            var novaScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("Instalacao_Root");
            Undo.RegisterCreatedObjectUndo(root, "Criar Cena Instalacao");
            root.AddComponent<InstalacaoSceneRoot>();

            CriarAmbiente(root);
            CriarQuadroEletrico(root);
            CriarPaineisAviso(root);
            CriarCabosEletricos(root);
            CriarBancada(root);
            CriarXROrigin(root);

            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            const string scenePath = "Assets/Scenes/EletricoSeguro/InstalacaoEletrica.unity";
            EditorSceneManager.SaveScene(novaScene, scenePath);
            AssetDatabase.Refresh();
            AdicionarAoBuildSettings(scenePath);

            Debug.Log("[SetupInstalacaoScene] ✔ Cena criada v3.0 — salva em " + scenePath);
        }

        // ═════════════════════════════════════════════════════════════════════
        // AMBIENTE
        // ═════════════════════════════════════════════════════════════════════
        static void CriarAmbiente(GameObject root)
        {
            var amb = Filho(root, "Ambiente");

            // Chão
            Cubo(amb, "Chao",
                new Vector3(0f, -0.05f, 0f),
                new Vector3(W, 0.10f, D),
                new Color(0.38f, 0.38f, 0.40f));

            // Teto
            Cubo(amb, "Teto",
                new Vector3(0f, H + 0.05f, 0f),
                new Vector3(W, 0.10f, D),
                new Color(0.85f, 0.85f, 0.85f));

            // Paredes
            Cubo(amb, "Parede_Norte",
                new Vector3(0f, H / 2f, D / 2f),
                new Vector3(W, H, 0.15f),
                new Color(0.82f, 0.82f, 0.82f));
            Cubo(amb, "Parede_Sul",
                new Vector3(0f, H / 2f, -D / 2f),
                new Vector3(W, H, 0.15f),
                new Color(0.80f, 0.80f, 0.80f));
            Cubo(amb, "Parede_Leste",
                new Vector3(W / 2f, H / 2f, 0f),
                new Vector3(0.15f, H, D),
                new Color(0.78f, 0.78f, 0.78f));
            Cubo(amb, "Parede_Oeste",
                new Vector3(-W / 2f, H / 2f, 0f),
                new Vector3(0.15f, H, D),
                new Color(0.78f, 0.78f, 0.78f));

            // Rodapé norte
            Cubo(amb, "Rodape_Norte",
                new Vector3(0f, 0.08f, D / 2f - 0.08f),
                new Vector3(W, 0.16f, 0.02f),
                new Color(0.28f, 0.28f, 0.30f));

            CriarIluminacao(amb);
        }

        static void CriarIluminacao(GameObject pai)
        {
            var ilum = Filho(pai, "Iluminacao");

            // Luz direcional
            var luzDir = new GameObject("Luz_Direcional");
            Undo.RegisterCreatedObjectUndo(luzDir, "Luz Direcional");
            luzDir.transform.SetParent(ilum.transform, false);
            luzDir.transform.SetPositionAndRotation(
                new Vector3(0f, H + 2f, 0f), Quaternion.Euler(52f, -28f, 0f));
            var dl = luzDir.AddComponent<Light>();
            dl.type      = LightType.Directional;
            dl.color     = new Color(1.00f, 0.96f, 0.88f);
            dl.intensity = 0.9f;
            dl.shadows   = LightShadows.Soft;

            // 4 luminárias de teto
            float[] lx = { -4.5f, -1.5f, 1.5f, 4.5f };
            for (int i = 0; i < 4; i++)
            {
                var lum = Filho(ilum, $"Luminaria_{i + 1}");
                lum.transform.localPosition = new Vector3(lx[i], H - 0.12f, 0f);

                var pl = lum.AddComponent<Light>();
                pl.type      = LightType.Point;
                pl.range     = 8f;
                pl.intensity = 1.6f;
                pl.color     = new Color(1f, 0.97f, 0.92f);
                pl.shadows   = LightShadows.None;

                Cilindro(lum, "Corpo",
                    Vector3.zero,
                    new Vector3(0.30f, 0.04f, 0.30f),
                    new Color(0.90f, 0.90f, 0.86f));
            }
        }

        // ═════════════════════════════════════════════════════════════════════
        // QUADRO ELÉTRICO
        // ═════════════════════════════════════════════════════════════════════
        static void CriarQuadroEletrico(GameObject root)
        {
            float wz = D / 2f - 0.08f;  // face interna parede norte

            var q = Filho(root, "Quadro_Eletrico");
            q.transform.localPosition = new Vector3(QX, QY, wz);

            // Caixa metálica
            Cubo(q, "Caixa",
                Vector3.zero,
                new Vector3(QW, QH, QD),
                new Color(0.70f, 0.72f, 0.74f));

            // Interior escuro
            Cubo(q, "Interior",
                new Vector3(0f, 0f, 0.04f),
                new Vector3(QW - 0.04f, QH - 0.04f, 0.02f),
                new Color(0.26f, 0.26f, 0.28f));

            // Porta (moldura)
            Cubo(q, "Porta_Moldura",
                new Vector3(0f, 0f, -QD * 0.5f + 0.008f),
                new Vector3(QW - 0.02f, QH - 0.02f, 0.016f),
                new Color(0.56f, 0.58f, 0.60f));

            // Trilho DIN
            Cubo(q, "Trilho_DIN",
                new Vector3(0f, 0.04f, -0.05f),
                new Vector3(QW - 0.10f, 0.012f, 0.014f),
                new Color(0.70f, 0.70f, 0.72f));

            // Barramentos
            Cubo(q, "Barramento_Fase",
                new Vector3(0.30f, -0.42f, -0.05f),
                new Vector3(0.012f, 0.28f, 0.012f),
                new Color(0.80f, 0.60f, 0.10f));
            Cubo(q, "Barramento_Neutro",
                new Vector3(0.36f, -0.42f, -0.05f),
                new Vector3(0.012f, 0.28f, 0.012f),
                NEUTRO);
            Cubo(q, "Barramento_Terra",
                new Vector3(0.42f, -0.42f, -0.05f),
                new Vector3(0.012f, 0.28f, 0.012f),
                TERRA);

            // 5 disjuntores
            CriarDisjuntor(q, "Disj_Geral",      "GERAL",      "63A", 0.160f, new Vector3( 0.00f,  0.38f, 0f));
            CriarDisjuntor(q, "Disj_Tomadas",    "TOMADAS",    "20A", 0.110f, new Vector3(-0.18f,  0.14f, 0f));
            CriarDisjuntor(q, "Disj_Iluminacao", "ILUMINAÇÃO", "10A", 0.110f, new Vector3( 0.18f,  0.14f, 0f));
            CriarDisjuntor(q, "Disj_Ar",         "AR CONDIC.", "25A", 0.130f, new Vector3( 0.00f, -0.10f, 0f));
            CriarDisjuntor(q, "Disj_Reserva",    "RESERVA",    "---", 0.110f, new Vector3( 0.00f, -0.38f, 0f));
        }

        static void CriarDisjuntor(GameObject quadro,
            string nome, string circuito, string amp,
            float largura, Vector3 posLocal)
        {
            var d = Filho(quadro, nome);
            d.transform.localPosition = posLocal + new Vector3(0f, 0f, -0.075f);

            // Corpo
            Cubo(d, "Corpo",
                Vector3.zero,
                new Vector3(largura, 0.130f, 0.050f),
                new Color(0.90f, 0.90f, 0.90f));

            // Alavanca ON
            Cubo(d, "Alavanca",
                new Vector3(0f, 0.025f, -0.030f),
                new Vector3(largura * 0.55f, 0.058f, 0.020f),
                new Color(0.16f, 0.16f, 0.20f));

            // LED estado
            Cilindro(d, "LED",
                new Vector3(0f, -0.038f, -0.028f),
                new Vector3(0.014f, 0.005f, 0.014f),
                new Color(0.15f, 0.85f, 0.20f));

            // Nome do circuito — metade superior, escala TS_SMALL
            Label(d, circuito,
                new Vector3(0f, 0.036f, -0.028f),
                TS_SMALL, new Color(0.10f, 0.10f, 0.42f));

            // Amperagem — metade inferior, escala TS_SMALL
            Label(d, amp,
                new Vector3(0f, -0.036f, -0.028f),
                TS_SMALL, new Color(0.12f, 0.12f, 0.14f));
        }

        // ═════════════════════════════════════════════════════════════════════
        // PAINÉIS DE AVISO — objetos separados na parede, sem sobreposição
        // ═════════════════════════════════════════════════════════════════════
        static void CriarPaineisAviso(GameObject root)
        {
            float wz     = D / 2f - 0.08f;
            float placaZ = wz - 0.02f;   // superfície da parede

            var paineis = Filho(root, "Paineis_Parede");

            // Placa de risco — ACIMA do quadro
            float yRisco = QY + QH / 2f + 0.06f + 0.14f;  // ≈ 2.40 m
            Placa(paineis, "Placa_Risco_Choque",
                "RISCO DE CHOQUE ELETRICO\nSomente Pessoal Autorizado",
                new Vector3(QX, yRisco, placaZ),
                new Color(0.85f, 0.10f, 0.08f),
                new Vector3(1.10f, 0.28f, 0.04f),
                TS_LARGE);

            // Legenda de cores — ABAIXO do quadro
            float yLeg = QY - QH / 2f - 0.05f - 0.09f;    // ≈ 0.86 m
            Placa(paineis, "Placa_Legenda_Cores",
                "FASE = Marrom  |  NEUTRO = Azul  |  TERRA = Verde/Amarelo",
                new Vector3(QX, yLeg, placaZ),
                new Color(0.08f, 0.14f, 0.40f),
                new Vector3(1.30f, 0.18f, 0.04f),
                TS_MEDIUM);
        }

        // ═════════════════════════════════════════════════════════════════════
        // CABOS ELÉTRICOS
        // eletroduto vertical na parede + caixa de junção no piso + conduit no piso
        // ═════════════════════════════════════════════════════════════════════
        static void CriarCabosEletricos(GameObject root)
        {
            var cabos = Filho(root, "Cabos_Eletricos");

            float wz    = D / 2f - 0.08f;
            float xP    = QX;
            float yBase = QY - QH / 2f;   // base do quadro ≈ 1.00 m
            float yPiso = 0.18f;
            float yMid  = (yBase + yPiso) / 2f;
            float ySpan = yBase - yPiso;

            // ── Eletroduto vertical na parede ─────────────────────────────────
            Cubo(cabos, "Eletroduto_Vertical",
                new Vector3(xP, yMid, wz - 0.012f),
                new Vector3(0.16f, ySpan, 0.036f),
                new Color(0.46f, 0.48f, 0.50f));

            // ── Cabos dentro do eletroduto (fase / neutro / terra) ────────────
            (string n, Color c, float xOff)[] cabosInfo =
            {
                ("Cabo_Fase",   FASE,   -0.035f),
                ("Cabo_Neutro", NEUTRO,  0.000f),
                ("Cabo_Terra",  TERRA,   0.035f),
            };

            foreach (var (n, c, xOff) in cabosInfo)
            {
                var seg = Filho(cabos, n);

                // Segmento vertical
                Cilindro(seg, "Seg",
                    new Vector3(xP + xOff, yMid, wz - 0.022f),
                    new Vector3(0.007f, ySpan / 2f, 0.007f),
                    c);

                // Label de identificação acima do eletroduto
                Label(seg, n.Replace("Cabo_", ""),
                    new Vector3(xP + xOff, yBase + 0.12f, wz - 0.10f),
                    TS_SMALL, c);
            }

            // ── Caixa de junção no piso — objeto próprio ──────────────────────
            var cxJuncao = Filho(cabos, "Caixa_Juncao");
            Cubo(cxJuncao, "Caixa",
                new Vector3(xP, yPiso + 0.055f, wz - 0.022f),
                new Vector3(0.16f, 0.11f, 0.08f),
                new Color(0.56f, 0.58f, 0.60f));
            // Label próprio acima da caixa
            Label(cxJuncao, "CX.JUNCAO",
                new Vector3(xP, yPiso + 0.19f, wz - 0.13f),
                TS_SMALL, new Color(0.88f, 0.88f, 0.88f));

            // ── Conduit no piso da caixa até a bancada ────────────────────────
            float zBancada = -1.8f;
            float zDe      = wz - 0.04f;
            float zMid     = (zDe + zBancada) / 2f;
            float zLen     = Mathf.Abs(zDe - zBancada);

            Cubo(cabos, "Conduit_Piso",
                new Vector3(xP, 0.016f, zMid),
                new Vector3(0.10f, 0.032f, zLen),
                new Color(0.44f, 0.45f, 0.47f));

            // Saída vertical junto à bancada
            Cubo(cabos, "Saida_Bancada",
                new Vector3(xP, 0.42f, zBancada + 0.04f),
                new Vector3(0.10f, 0.64f, 0.036f),
                new Color(0.46f, 0.48f, 0.50f));
        }

        // ═════════════════════════════════════════════════════════════════════
        // BANCADA DE TRABALHO — 4.8 m
        // ═════════════════════════════════════════════════════════════════════
        static void CriarBancada(GameObject root)
        {
            var b = Filho(root, "Bancada_Trabalho");
            b.transform.localPosition = new Vector3(0.8f, 0f, -1.8f);

            // Estrutura
            Cubo(b, "Tampo",
                new Vector3(0f, 0.90f, 0f),
                new Vector3(4.8f, 0.07f, 0.92f),
                new Color(0.52f, 0.34f, 0.16f));

            float[] xP = { -2.20f, -0.70f, 0.70f, 2.20f };
            foreach (float x in xP)
                Cubo(b, $"Perna_{x:F1}",
                    new Vector3(x, 0.44f, 0f),
                    new Vector3(0.07f, 0.88f, 0.07f),
                    new Color(0.40f, 0.26f, 0.12f));

            Cubo(b, "Prateleira_Inf",
                new Vector3(0f, 0.24f, 0f),
                new Vector3(4.6f, 0.05f, 0.88f),
                new Color(0.48f, 0.30f, 0.13f));

            Cubo(b, "Tapete_ESD",
                new Vector3(0f, 0.938f, 0f),
                new Vector3(4.6f, 0.010f, 0.90f),
                new Color(0.16f, 0.36f, 0.18f));

            // ── Ferramentas ───────────────────────────────────────────────────

            // Alicate de bico — comprimento total ~0.25 m
            var alicate = Filho(b, "Alicate");
            alicate.transform.localPosition = new Vector3(-1.50f, 0.95f, 0.08f);
            Cubo(alicate, "Cabo_1", new Vector3( 0.008f, -0.015f, 0f),
                new Vector3(0.020f, 0.180f, 0.018f), new Color(0.85f, 0.20f, 0.20f),
                Quaternion.Euler(0f, 0f, 16f));
            Cubo(alicate, "Cabo_2", new Vector3(-0.008f, -0.015f, 0f),
                new Vector3(0.020f, 0.180f, 0.018f), new Color(0.85f, 0.20f, 0.20f),
                Quaternion.Euler(0f, 0f, -16f));
            Cubo(alicate, "Cabeca",
                new Vector3(0f, 0.100f, 0f),
                new Vector3(0.034f, 0.050f, 0.024f),
                new Color(0.60f, 0.60f, 0.62f));
            Label(alicate, "Alicate",
                new Vector3(0f, -0.13f, 0f), TS_SMALL, Color.white);

            // Chave de fenda — ~0.22 m
            var chF = Filho(b, "Chave_Fenda");
            chF.transform.localPosition = new Vector3(-0.70f, 0.95f, 0.05f);
            Cilindro(chF, "Cabo",   Vector3.zero,
                new Vector3(0.022f, 0.090f, 0.022f), new Color(0.85f, 0.40f, 0.10f));
            Cilindro(chF, "Haste",  new Vector3(0f, 0.110f, 0f),
                new Vector3(0.008f, 0.052f, 0.008f), new Color(0.66f, 0.66f, 0.68f));
            Cubo(chF, "Ponta",
                new Vector3(0f, 0.170f, 0f),
                new Vector3(0.014f, 0.009f, 0.004f), new Color(0.56f, 0.56f, 0.58f));
            Label(chF, "Ch.Fenda",
                new Vector3(0f, -0.12f, 0f), TS_SMALL, Color.white);

            // Chave Philips — ~0.22 m
            var chP = Filho(b, "Chave_Philips");
            chP.transform.localPosition = new Vector3(-0.42f, 0.95f, -0.05f);
            Cilindro(chP, "Cabo",   Vector3.zero,
                new Vector3(0.022f, 0.090f, 0.022f), new Color(0.20f, 0.45f, 0.85f));
            Cilindro(chP, "Haste",  new Vector3(0f, 0.110f, 0f),
                new Vector3(0.008f, 0.052f, 0.008f), new Color(0.66f, 0.66f, 0.68f));
            Cubo(chP, "Ponta_H",
                new Vector3(0f, 0.170f, 0f),
                new Vector3(0.013f, 0.009f, 0.003f), new Color(0.56f, 0.56f, 0.58f));
            Cubo(chP, "Ponta_V",
                new Vector3(0f, 0.170f, 0f),
                new Vector3(0.003f, 0.009f, 0.013f), new Color(0.56f, 0.56f, 0.58f));
            Label(chP, "Ch.Phillips",
                new Vector3(0f, -0.12f, 0f), TS_SMALL, Color.white);

            // Testador de tensão — ~0.22 m
            var test = Filho(b, "Testador_Tensao");
            test.transform.localPosition = new Vector3(0.28f, 0.95f, 0.05f);
            Cilindro(test, "Corpo",  Vector3.zero,
                new Vector3(0.024f, 0.080f, 0.024f), new Color(0.90f, 0.55f, 0.05f));
            Cilindro(test, "Ponta",  new Vector3(0f, 0.090f, 0f),
                new Vector3(0.008f, 0.022f, 0.008f), new Color(0.62f, 0.62f, 0.62f));
            Esfera(test, "LED",
                new Vector3(0f, 0.014f, -0.026f),
                new Vector3(0.012f, 0.012f, 0.012f), new Color(0.90f, 0.10f, 0.10f));
            Label(test, "Testador",
                new Vector3(0f, -0.115f, 0f), TS_SMALL, Color.white);

            // Multímetro
            var mult = Filho(b, "Multimetro");
            mult.transform.localPosition = new Vector3(0.88f, 0.95f, 0f);
            Cubo(mult, "Corpo",
                Vector3.zero,
                new Vector3(0.110f, 0.210f, 0.048f), new Color(0.14f, 0.14f, 0.17f));
            Cubo(mult, "Display",
                new Vector3(0f, 0.060f, -0.026f),
                new Vector3(0.080f, 0.068f, 0.012f), new Color(0.04f, 0.12f, 0.04f));
            Cilindro(mult, "Seletor",
                new Vector3(0f, -0.036f, -0.026f),
                new Vector3(0.034f, 0.007f, 0.034f), new Color(0.88f, 0.44f, 0.05f));
            Label(mult, "MULTIMETRO",
                new Vector3(0f, 0.130f, -0.028f), TS_SMALL,
                new Color(0.5f, 0.9f, 0.5f));

            // Fita isolante
            Cilindro(b, "Fita_Isolante",
                new Vector3(-0.12f, 0.963f, 0.06f),
                new Vector3(0.032f, 0.015f, 0.032f), new Color(0.06f, 0.06f, 0.06f));

            // Régua de tomadas
            Cubo(b, "Regua_Tomadas",
                new Vector3(1.58f, 0.978f, 0.36f),
                new Vector3(0.78f, 0.088f, 0.058f), new Color(0.16f, 0.16f, 0.18f));

            // Diagrama em papel
            Cubo(b, "Diagrama_Papel",
                new Vector3(-1.88f, 0.943f, -0.10f),
                new Vector3(0.30f, 0.005f, 0.21f),
                new Color(0.95f, 0.95f, 0.90f),
                Quaternion.Euler(0f, 12f, 0f));

            // Placa da bancada — objeto separado, escala TS_MEDIUM
            Placa(b, "Placa_Bancada",
                "BANCADA DE INSTALACAO\nUse os EPIs antes de iniciar",
                new Vector3(0f, 1.88f, 0.43f),
                new Color(0.08f, 0.34f, 0.10f),
                new Vector3(1.80f, 0.44f, 0.05f),
                TS_MEDIUM);
        }

        // ═════════════════════════════════════════════════════════════════════
        // XR ORIGIN
        // ═════════════════════════════════════════════════════════════════════
        static void CriarXROrigin(GameObject root)
        {
            Vector3 pos  = new Vector3(0f, 0f, -3.8f);
            Vector3 fwd  = Vector3.forward;

            var existente = GameObject.Find("XR Origin (XR Rig)")
                         ?? GameObject.Find("XR Origin");
            if (existente != null)
            {
                Undo.RecordObject(existente.transform, "Reposicionar XR Origin");
                existente.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
                Debug.Log("[SetupInstalacaoScene] XR Origin existente reposicionado.");
                return;
            }

            var xrRoot = Filho(root, "XR Origin (XR Rig)");
            xrRoot.transform.SetLocalPositionAndRotation(pos, Quaternion.LookRotation(fwd));

            var camOffset = Filho(xrRoot, "Camera Offset");
            camOffset.transform.localPosition = Vector3.zero;

            var camGO = Filho(camOffset, "Main Camera");
            camGO.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane  = 150f;
            cam.fieldOfView   = 60f;
            camGO.AddComponent<AudioListener>();

            Controller(camOffset, "LeftHand Controller",  new Vector3(-0.22f, 1.40f, 0.35f));
            Controller(camOffset, "RightHand Controller", new Vector3( 0.22f, 1.40f, 0.35f));

            // Marcador de posição do jogador
            var marcador = Filho(xrRoot, "Marcador_Jogador");
            marcador.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            Cilindro(marcador, "Circulo",
                Vector3.zero, new Vector3(0.48f, 0.005f, 0.48f),
                new Color(0.20f, 0.60f, 1.00f));
            Label(marcador, "JOGADOR",
                new Vector3(0f, 0.10f, 0f), 0.028f, new Color(0.3f, 0.7f, 1.0f));

            Debug.Log("[SetupInstalacaoScene] XR Origin criado.");
        }

        static void Controller(GameObject pai, string nome, Vector3 pos)
        {
            var c = Filho(pai, nome);
            c.transform.localPosition = pos;
            Cubo(c, "Corpo",
                Vector3.zero, new Vector3(0.054f, 0.108f, 0.034f),
                new Color(0.14f, 0.14f, 0.14f));
            Cilindro(c, "Ray",
                new Vector3(0f, 0f, 0.24f),
                new Vector3(0.005f, 0.24f, 0.005f),
                new Color(0.2f, 0.8f, 1.0f),
                Quaternion.Euler(90f, 0f, 0f));
        }

        // ═════════════════════════════════════════════════════════════════════
        // HELPERS
        // ═════════════════════════════════════════════════════════════════════
        static GameObject Filho(GameObject pai, string nome)
        {
            var go = new GameObject(nome);
            Undo.RegisterCreatedObjectUndo(go, $"Criar {nome}");
            go.transform.SetParent(pai.transform, false);
            return go;
        }

        static GameObject Primitivo(GameObject pai, string nome,
            PrimitiveType tipo, Vector3 pos, Vector3 escala, Color cor,
            Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(tipo);
            Undo.RegisterCreatedObjectUndo(go, $"Criar {nome}");
            go.name = nome;
            go.transform.SetParent(pai.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale    = escala;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = Mat(cor);
            return go;
        }

        static GameObject Cubo(GameObject pai, string nome,
            Vector3 pos, Vector3 escala, Color cor, Quaternion? rot = null)
            => Primitivo(pai, nome, PrimitiveType.Cube, pos, escala, cor, rot);

        static GameObject Cilindro(GameObject pai, string nome,
            Vector3 pos, Vector3 escala, Color cor, Quaternion? rot = null)
            => Primitivo(pai, nome, PrimitiveType.Cylinder, pos, escala, cor, rot);

        static GameObject Esfera(GameObject pai, string nome,
            Vector3 pos, Vector3 escala, Color cor)
            => Primitivo(pai, nome, PrimitiveType.Sphere, pos, escala, cor);

        // Label 3D — localRotation Y=180 para texto legível pelo player (olhando +Z)
        static void Label(GameObject pai, string texto,
            Vector3 offset, float escala = 0.020f, Color? cor = null)
        {
            var go = new GameObject(
                $"Lbl_{texto.Substring(0, Mathf.Min(texto.Length, 10))}");
            Undo.RegisterCreatedObjectUndo(go, "Criar Label");
            go.transform.SetParent(pai.transform, false);
            go.transform.localPosition = offset;
            go.transform.localScale    = Vector3.one * escala;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text      = texto;
            tm.fontSize  = 90;
            tm.alignment = TextAlignment.Center;
            tm.anchor    = TextAnchor.MiddleCenter;
            tm.color     = cor ?? Color.white;
        }

        // Placa — cubo fundo + label próprio em objeto separado
        static void Placa(GameObject pai, string nome, string texto,
            Vector3 pos, Color corFundo, Vector3 escala, float escalaTexto = 0.020f)
        {
            Cubo(pai, nome, pos, escala, corFundo);
            // Label levemente à frente da face da placa (em direção ao jogador, -Z)
            Label(pai, texto,
                pos + new Vector3(0f, 0f, -(escala.z * 0.5f + 0.035f)),
                escalaTexto, Color.white);
        }

        static Material Mat(Color cor)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("HDRP/Lit")
                      ?? Shader.Find("Standard");
            var mat = new Material(shader) { color = cor };
            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 0f); // Opaque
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
