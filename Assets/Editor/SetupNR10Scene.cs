// ─────────────────────────────────────────────────────────────────────────────
// SetupNR10Scene.cs  —  EletricoSeguro VR
// MenuItem: EletricoSeguro/Criar Cena NR10
//
// Cria toda a hierarquia da cena NR10_EPI no Editor sem precisar apertar Play.
// Sala 16×10×5 m. EPIs maiores e mais espaçados. Bancada de checklist lateral.
// CORREÇÃO: CriarLabel3D aplica rotação Y=180 para textos legíveis pelo player
// que olha em +Z.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

namespace EletricoSeguro.Editor
{
    [ExecuteAlways]
    public class NR10SceneRoot : MonoBehaviour
    {
        [HideInInspector] public string versaoCena = "1.1";

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.1f, 0.8f, 0.3f, 0.9f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 2.5f,
                                new Vector3(0.1f, 5.0f, 0.1f));

            Handles.color = new Color(0.1f, 0.9f, 0.3f);
            Handles.Label(transform.position + Vector3.up * 5.3f,
                          "◆ NR10_EPI — EletricoSeguro VR",
                          EditorStyles.boldLabel);
        }
    }

    public static class SetupNR10Scene
    {
        // ── Dimensões da sala ─────────────────────────────────────────────────
        const float LARGURA     = 16f;
        const float COMPRIMENTO = 10f;
        const float ALTURA      =  5f;

        // ── Dados dos EPIs ────────────────────────────────────────────────────
        struct EPIInfo
        {
            public string  id, nome;
            public Color   cor;
            public Vector3 posOffset;
        }

        static readonly EPIInfo[] EPIs =
        {
            new EPIInfo { id="luvas",
                nome="Luvas Isolantes",
                cor=new Color(0.20f,0.40f,0.90f),
                posOffset=new Vector3(-3.50f, 0, 0) },
            new EPIInfo { id="capacete",
                nome="Capacete",
                cor=new Color(0.95f,0.85f,0.10f),
                posOffset=new Vector3(-2.10f, 0, 0) },
            new EPIInfo { id="oculos",
                nome="Óculos de Proteção",
                cor=new Color(0.40f,0.85f,0.95f),
                posOffset=new Vector3(-0.70f, 0, 0) },
            new EPIInfo { id="calcado",
                nome="Calçado de Segurança",
                cor=new Color(0.50f,0.30f,0.10f),
                posOffset=new Vector3( 0.70f, 0, 0) },
            new EPIInfo { id="cinto",
                nome="Cinto de Segurança",
                cor=new Color(0.90f,0.55f,0.10f),
                posOffset=new Vector3( 2.10f, 0, 0) },
            new EPIInfo { id="protetor_auricular",
                nome="Protetor Auricular",
                cor=new Color(0.90f,0.20f,0.20f),
                posOffset=new Vector3( 3.50f, 0, 0) },
        };

        // ── Zonas de equipamento ──────────────────────────────────────────────
        static readonly (string nome, Vector3 offset, Vector3 tamanho)[] ZonasEquip =
        {
            ("Zona_Maos",    new Vector3( 0.35f, 0.85f, 0f),    new Vector3(0.28f, 0.28f, 0.28f)),
            ("Zona_Cabeca",  new Vector3( 0.00f, 2.10f, 0f),    new Vector3(0.35f, 0.35f, 0.35f)),
            ("Zona_Olhos",   new Vector3( 0.00f, 1.90f, 0.18f), new Vector3(0.25f, 0.15f, 0.20f)),
            ("Zona_Pes",     new Vector3( 0.15f, 0.12f, 0f),    new Vector3(0.30f, 0.20f, 0.28f)),
            ("Zona_Cintura", new Vector3( 0.00f, 1.10f, 0f),    new Vector3(0.45f, 0.20f, 0.25f)),
            ("Zona_Ouvidos", new Vector3( 0.22f, 1.90f, 0.10f), new Vector3(0.20f, 0.20f, 0.20f)),
        };

        // ─────────────────────────────────────────────────────────────────────
        [MenuItem("EletricoSeguro/Criar Cena NR10 _F9")]
        static void CriarCenaNR10()
        {
            NR10SceneRoot existente =
                Object.FindFirstObjectByType<NR10SceneRoot>(FindObjectsInactive.Include);

            if (existente != null)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "Cena NR10 já existe",
                    "Uma cena NR10 já foi criada nesta cena. Criar nova cena e sobrescrever?",
                    "Criar nova cena", "Cancelar");
                if (!ok) return;
            }

            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            GarantirPasta("Assets/Scenes/EletricoSeguro");
            var novaScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("NR10_EPI_Root");
            Undo.RegisterCreatedObjectUndo(root, "Criar Cena NR10");
            root.AddComponent<NR10SceneRoot>();

            CriarAmbiente(root);
            CriarAreaEPIs(root);
            CriarZonasEquipamento(root);
            CriarBancadaChecklist(root);
            CriarXROrigin(root);

            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            const string scenePath = "Assets/Scenes/EletricoSeguro/NR10_EPI.unity";
            EditorSceneManager.SaveScene(novaScene, scenePath);
            AssetDatabase.Refresh();
            AdicionarAoBuildSettings(scenePath);

            Debug.Log("[SetupNR10Scene] ✔ Cena NR10_EPI criada e salva em " + scenePath);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Ambiente
        // ─────────────────────────────────────────────────────────────────────
        static void CriarAmbiente(GameObject root)
        {
            GameObject amb = Filho(root, "Ambiente");

            Primitivo(amb, "Chao", PrimitiveType.Plane,
                Vector3.zero,
                new Vector3(LARGURA / 10f, 1f, COMPRIMENTO / 10f),
                new Color(0.42f, 0.42f, 0.42f));

            Primitivo(amb, "Teto", PrimitiveType.Plane,
                new Vector3(0, ALTURA, 0),
                new Vector3(LARGURA / 10f, 1f, COMPRIMENTO / 10f),
                new Color(0.82f, 0.82f, 0.82f),
                Quaternion.Euler(180f, 0f, 0f));

            Parede(amb, "Parede_Norte",
                new Vector3(0,            ALTURA / 2f,  COMPRIMENTO / 2f),
                new Vector3(LARGURA,      ALTURA,        0.12f),
                new Color(0.76f, 0.76f, 0.76f));
            Parede(amb, "Parede_Sul",
                new Vector3(0,            ALTURA / 2f, -COMPRIMENTO / 2f),
                new Vector3(LARGURA,      ALTURA,        0.12f),
                new Color(0.76f, 0.76f, 0.76f));
            Parede(amb, "Parede_Leste",
                new Vector3( LARGURA / 2f, ALTURA / 2f, 0),
                new Vector3(0.12f,         ALTURA,       COMPRIMENTO),
                new Color(0.73f, 0.73f, 0.73f));
            Parede(amb, "Parede_Oeste",
                new Vector3(-LARGURA / 2f, ALTURA / 2f, 0),
                new Vector3(0.12f,         ALTURA,       COMPRIMENTO),
                new Color(0.73f, 0.73f, 0.73f));

            CriarIluminacao(amb);
        }

        static void CriarIluminacao(GameObject pai)
        {
            GameObject ilum = Filho(pai, "Iluminacao");

            GameObject luzDir = new GameObject("Luz_Direcional");
            Undo.RegisterCreatedObjectUndo(luzDir, "Luz Direcional");
            luzDir.transform.SetParent(ilum.transform, false);
            luzDir.transform.SetPositionAndRotation(
                new Vector3(0, ALTURA + 2f, 0),
                Quaternion.Euler(52f, -28f, 0f));
            Light dl = luzDir.AddComponent<Light>();
            dl.type      = LightType.Directional;
            dl.color     = new Color(1.00f, 0.96f, 0.88f);
            dl.intensity = 1.1f;
            dl.shadows   = LightShadows.Soft;

            // 4 luminárias para sala maior
            float[] xPos = { -6f, -2f, 2f, 6f };
            for (int i = 0; i < 4; i++)
            {
                GameObject lum = Filho(ilum, $"Luminaria_{i + 1}");
                lum.transform.localPosition = new Vector3(xPos[i], ALTURA - 0.15f, 0f);
                Light pl = lum.AddComponent<Light>();
                pl.type      = LightType.Point;
                pl.range     = 10f;
                pl.intensity = 2.0f;
                pl.color     = new Color(1f, 0.97f, 0.90f);
                pl.shadows   = LightShadows.None;
                Primitivo(lum, "Modelo", PrimitiveType.Cylinder,
                    Vector3.zero,
                    new Vector3(0.35f, 0.05f, 0.35f),
                    new Color(0.92f, 0.92f, 0.88f));
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Área de EPIs — EPIs maiores e mais espaçados
        // ─────────────────────────────────────────────────────────────────────
        static void CriarAreaEPIs(GameObject root)
        {
            GameObject area = Filho(root, "Area_EPIs");
            area.transform.localPosition = new Vector3(0f, 0f, 3.8f);

            // Bancada alargada
            Primitivo(area, "Bancada_Tampo", PrimitiveType.Cube,
                new Vector3(0f, 0.88f, 0f),
                new Vector3(9.2f, 0.08f, 1.0f),
                new Color(0.55f, 0.36f, 0.18f));

            float[] xPernas = { -4.2f, -1.4f, 1.4f, 4.2f };
            foreach (float x in xPernas)
            {
                Primitivo(area, $"Perna_{x:F0}", PrimitiveType.Cube,
                    new Vector3(x, 0.44f, 0f),
                    new Vector3(0.08f, 0.88f, 0.08f),
                    new Color(0.42f, 0.27f, 0.12f));
            }

            Primitivo(area, "Prateleira_Inferior", PrimitiveType.Cube,
                new Vector3(0f, 0.22f, 0f),
                new Vector3(9.0f, 0.04f, 0.9f),
                new Color(0.50f, 0.32f, 0.14f));

            // EPIs maiores
            foreach (EPIInfo epi in EPIs)
            {
                Vector3 epiPos = epi.posOffset + new Vector3(0f, 1.10f, 0f);

                GameObject epiObj = Primitivo(area, $"EPI_{epi.id}",
                    PrimitiveType.Cube,
                    epiPos,
                    new Vector3(0.30f, 0.30f, 0.30f),   // era 0.20
                    epi.cor);

                CriarLabel3D(epiObj, epi.nome,
                    new Vector3(0f, 0.28f, 0f), 0.022f);  // era 0.013

                CriarLabel3D(epiObj, $"[{epi.id}]",
                    new Vector3(0f, -0.24f, 0f), 0.013f,
                    new Color(0.9f, 0.9f, 0.5f));           // era 0.008
            }

            CriarPlaca(area, "Placa_AreaEPI",
                "ÁREA DE EPIs\nEquipe-se antes de iniciar o trabalho",
                new Vector3(0f, 2.4f, 0.92f),
                new Color(0.08f, 0.45f, 0.10f),
                new Vector3(2.0f, 0.46f, 0.05f));

            CriarPlaca(area, "Placa_VestirEPIs",
                "VISTA OS EPIs\nCorretamente antes de prosseguir",
                new Vector3(0f, 1.65f, -0.30f),
                new Color(0.70f, 0.50f, 0.05f),
                new Vector3(2.0f, 0.46f, 0.05f));
        }

        // ─────────────────────────────────────────────────────────────────────
        // Zonas de equipamento
        // ─────────────────────────────────────────────────────────────────────
        static void CriarZonasEquipamento(GameObject root)
        {
            GameObject zonas = Filho(root, "Zonas_Equipamento");
            zonas.transform.localPosition = new Vector3(0f, 0f, 1.5f);

            Primitivo(zonas, "Silhueta_Trabalhador",
                PrimitiveType.Capsule,
                new Vector3(0f, 1.0f, 0f),
                new Vector3(0.55f, 1.05f, 0.32f),
                new Color(0.70f, 0.70f, 0.70f));

            foreach (var (nome, offset, tamanho) in ZonasEquip)
            {
                GameObject zona = Filho(zonas, nome);
                zona.transform.localPosition = offset;

                BoxCollider col = zona.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size      = tamanho;

                GameObject vis = Primitivo(zona, "Visual", PrimitiveType.Cube,
                    Vector3.zero, tamanho * 0.98f,
                    new Color(0.20f, 0.85f, 0.25f));

                Object.DestroyImmediate(vis.GetComponent<BoxCollider>());

                Renderer r = vis.GetComponent<Renderer>();
                if (r != null)
                {
                    Material mat = CriarMaterial(new Color(0.20f, 0.85f, 0.25f, 0.22f));
                    ConfigurarTransparencia(mat);
                    r.sharedMaterial = mat;
                }

                CriarLabel3D(zona, nome.Replace("Zona_", ""),
                    new Vector3(0f, tamanho.y * 0.6f, 0f), 0.018f,
                    Color.green);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Bancada de checklist (nordeste da sala)
        // ─────────────────────────────────────────────────────────────────────
        static void CriarBancadaChecklist(GameObject root)
        {
            GameObject bc = Filho(root, "Bancada_Checklist");
            bc.transform.localPosition = new Vector3(5.8f, 0f, 2.0f);

            Primitivo(bc, "Tampo", PrimitiveType.Cube,
                new Vector3(0f, 0.90f, 0f),
                new Vector3(2.4f, 0.08f, 0.85f),
                new Color(0.55f, 0.36f, 0.18f));

            float[] xP = { -1.1f, 1.1f };
            foreach (float x in xP)
            {
                Primitivo(bc, $"Perna_{x:F1}", PrimitiveType.Cube,
                    new Vector3(x, 0.44f, 0f),
                    new Vector3(0.07f, 0.88f, 0.07f),
                    new Color(0.42f, 0.27f, 0.12f));
            }

            Primitivo(bc, "Prateleira_Inf", PrimitiveType.Cube,
                new Vector3(0f, 0.24f, 0f),
                new Vector3(2.3f, 0.04f, 0.80f),
                new Color(0.50f, 0.32f, 0.14f));

            // Placa de checklist na parede ao fundo
            CriarPlaca(bc, "Placa_Checklist_Titulo",
                "CHECKLIST\nPRÉ-TRABALHO",
                new Vector3(0f, 2.10f, 0.40f),
                new Color(0.12f, 0.35f, 0.12f),
                new Vector3(1.60f, 0.50f, 0.05f));

            // Itens do checklist como cubos coloridos + labels
            string[] itens =
            {
                "EPIs vestidos",
                "Área sinalizada",
                "Tensão verificada",
                "Ferramentas aprovadas",
                "Permissão de trabalho",
            };
            Color[] coresItens =
            {
                new Color(0.20f, 0.60f, 0.25f),
                new Color(0.20f, 0.55f, 0.80f),
                new Color(0.80f, 0.55f, 0.10f),
                new Color(0.60f, 0.20f, 0.60f),
                new Color(0.75f, 0.25f, 0.15f),
            };

            for (int i = 0; i < itens.Length; i++)
            {
                float yItem = 0.98f + i * 0.22f;

                // Caixa de seleção visual
                Primitivo(bc, $"CheckBox_{i + 1}", PrimitiveType.Cube,
                    new Vector3(-0.85f, yItem, -0.20f),
                    new Vector3(0.12f, 0.12f, 0.05f),
                    coresItens[i]);

                CriarLabel3D(bc, itens[i],
                    new Vector3(-0.25f, yItem, -0.22f), 0.018f,
                    Color.white);
            }

            // Prancheta visual na bancada
            Primitivo(bc, "Prancheta", PrimitiveType.Cube,
                new Vector3(0.40f, 0.96f, -0.10f),
                new Vector3(0.24f, 0.34f, 0.015f),
                new Color(0.80f, 0.72f, 0.55f));

            Primitivo(bc, "Clip_Prancheta", PrimitiveType.Cube,
                new Vector3(0.40f, 1.16f, -0.12f),
                new Vector3(0.10f, 0.04f, 0.025f),
                new Color(0.55f, 0.55f, 0.58f));
        }

        // ─────────────────────────────────────────────────────────────────────
        // XR Origin
        // ─────────────────────────────────────────────────────────────────────
        static void CriarXROrigin(GameObject root)
        {
            Vector3 xrPos  = new Vector3(0f, 0f, -4.5f);
            Vector3 xrFace = Vector3.forward;

            GameObject xrExistente = GameObject.Find("XR Origin (XR Rig)")
                                  ?? GameObject.Find("XR Origin");

            if (xrExistente != null)
            {
                Undo.RecordObject(xrExistente.transform, "Reposicionar XR Origin");
                xrExistente.transform.SetPositionAndRotation(
                    xrPos, Quaternion.LookRotation(xrFace));
                Debug.Log("[SetupNR10Scene] XR Origin existente reposicionado.");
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

            Debug.Log("[SetupNR10Scene] XR Origin básico criado. " +
                      "Adicione o componente XROrigin e configure os interactors via XRI.");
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

        // CORREÇÃO: rotação Y=180 faz o TextMesh ficar legível para o player
        // que está em -Z olhando em +Z. Sem ela, o texto aparece espelhado.
        static void CriarLabel3D(
            GameObject pai, string texto, Vector3 offsetLocal,
            float escalaUniforme = 0.018f, Color? cor = null)
        {
            GameObject label = new GameObject(
                $"Label_{texto.Substring(0, Mathf.Min(texto.Length, 12))}");
            Undo.RegisterCreatedObjectUndo(label, "Criar Label");
            label.transform.SetParent(pai.transform, false);
            label.transform.localPosition = offsetLocal;
            label.transform.localScale    = Vector3.one * escalaUniforme;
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

        static Material CriarMaterial(Color cor)
        {
            Shader shader =
                Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("HDRP/Lit")                      ??
                Shader.Find("Standard");
            Material mat = new Material(shader) { color = cor };
            // Garante modo opaco no URP
            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 0f);
            return mat;
        }

        static void ConfigurarTransparencia(Material mat)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1);
                mat.SetFloat("_Blend", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", 3);
                mat.SetInt("_SrcBlend",  (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend",  (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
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
