// ─────────────────────────────────────────────────────────────────────────────
// SetupMainMenuScene.cs  —  EletricoSeguro VR
// MenuItem: EletricoSeguro/Criar Cena MainMenu
//
// Cria a hierarquia do menu principal: título em Canvas WorldSpace, 3 botões
// VR para cada cenário e XR Origin posicionado na entrada.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

namespace EletricoSeguro.Editor
{
    [ExecuteAlways]
    public class MainMenuSceneRoot : MonoBehaviour
    {
        [HideInInspector] public string versaoCena = "1.0";

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.20f, 0.50f, 1.00f, 0.9f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 2.0f,
                                new Vector3(0.1f, 4.0f, 0.1f));

            Handles.color = new Color(0.30f, 0.60f, 1.00f);
            Handles.Label(transform.position + Vector3.up * 4.3f,
                          "◆ MainMenu — EletricoSeguro VR",
                          EditorStyles.boldLabel);
        }
    }

    public static class SetupMainMenuScene
    {
        const float LARGURA     = 14f;
        const float COMPRIMENTO =  8f;
        const float ALTURA      =  4f;

        struct BotaoInfo
        {
            public string  id, nome, descricao;
            public Color   cor;
            public Vector3 pos;
        }

        static readonly BotaoInfo[] Botoes =
        {
            new BotaoInfo { id="nr10",
                nome="NR-10 / EPI",
                descricao="Normas e Equipamentos\nde Proteção Individual",
                cor=new Color(0.15f, 0.40f, 0.88f),
                pos=new Vector3(-3.2f, 1.3f, 0f) },

            new BotaoInfo { id="instalacao",
                nome="Instalação Elétrica",
                descricao="Montagem e Segurança\nem Instalações",
                cor=new Color(0.85f, 0.45f, 0.10f),
                pos=new Vector3(0f, 1.3f, 0f) },

            new BotaoInfo { id="resistores",
                nome="Resistores",
                descricao="Teoria e Prática\ncom Componentes",
                cor=new Color(0.12f, 0.65f, 0.28f),
                pos=new Vector3(3.2f, 1.3f, 0f) },
        };

        // ─────────────────────────────────────────────────────────────────────
        [MenuItem("EletricoSeguro/Criar Cena MainMenu _F6")]
        static void CriarCenaMainMenu()
        {
            MainMenuSceneRoot existente =
                Object.FindFirstObjectByType<MainMenuSceneRoot>(FindObjectsInactive.Include);

            if (existente != null)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "Cena MainMenu já existe",
                    "Uma cena MainMenu já foi criada nesta cena. Criar nova cena e sobrescrever?",
                    "Criar nova cena", "Cancelar");
                if (!ok) return;
            }

            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            GarantirPasta("Assets/Scenes/EletricoSeguro");
            var novaScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("MainMenu_Root");
            Undo.RegisterCreatedObjectUndo(root, "Criar Cena MainMenu");
            root.AddComponent<MainMenuSceneRoot>();

            CriarAmbiente(root);
            CriarPainelTitulo(root);
            CriarBotoesVR(root);
            CriarXROrigin(root);

            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            const string scenePath = "Assets/Scenes/EletricoSeguro/MainMenu.unity";
            EditorSceneManager.SaveScene(novaScene, scenePath);
            AssetDatabase.Refresh();
            AdicionarAoBuildSettings(scenePath);

            Debug.Log("[SetupMainMenuScene] ✔ Cena MainMenu criada e salva em " + scenePath);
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
                new Color(0.18f, 0.20f, 0.28f));

            Primitivo(amb, "Teto", PrimitiveType.Plane,
                new Vector3(0, ALTURA, 0),
                new Vector3(LARGURA / 10f, 1f, COMPRIMENTO / 10f),
                new Color(0.10f, 0.12f, 0.18f),
                Quaternion.Euler(180f, 0f, 0f));

            Parede(amb, "Parede_Norte",
                new Vector3(0,            ALTURA / 2f,  COMPRIMENTO / 2f),
                new Vector3(LARGURA,      ALTURA,        0.12f),
                new Color(0.10f, 0.18f, 0.40f));

            Parede(amb, "Parede_Sul",
                new Vector3(0,            ALTURA / 2f, -COMPRIMENTO / 2f),
                new Vector3(LARGURA,      ALTURA,        0.12f),
                new Color(0.10f, 0.16f, 0.35f));

            Parede(amb, "Parede_Leste",
                new Vector3( LARGURA / 2f, ALTURA / 2f, 0),
                new Vector3(0.12f,         ALTURA,       COMPRIMENTO),
                new Color(0.08f, 0.14f, 0.32f));

            Parede(amb, "Parede_Oeste",
                new Vector3(-LARGURA / 2f, ALTURA / 2f, 0),
                new Vector3(0.12f,         ALTURA,       COMPRIMENTO),
                new Color(0.08f, 0.14f, 0.32f));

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
                Quaternion.Euler(45f, -30f, 0f));
            Light dl = luzDir.AddComponent<Light>();
            dl.type      = LightType.Directional;
            dl.color     = new Color(0.85f, 0.90f, 1.00f);
            dl.intensity = 0.8f;
            dl.shadows   = LightShadows.Soft;

            // 4 luminárias de teto
            float[] xPos = { -5f, -1.8f, 1.8f, 5f };
            for (int i = 0; i < 4; i++)
            {
                GameObject lum = Filho(ilum, $"Luminaria_{i + 1}");
                lum.transform.localPosition = new Vector3(xPos[i], ALTURA - 0.15f, 0f);
                Light pl = lum.AddComponent<Light>();
                pl.type      = LightType.Point;
                pl.range     = 10f;
                pl.intensity = 2.2f;
                pl.color     = new Color(0.85f, 0.90f, 1.00f);
                pl.shadows   = LightShadows.None;
                Primitivo(lum, "Modelo", PrimitiveType.Cylinder,
                    Vector3.zero,
                    new Vector3(0.40f, 0.04f, 0.40f),
                    new Color(0.95f, 0.95f, 1.00f));
            }

            // Spot de destaque no painel
            GameObject spotGO = new GameObject("Spot_Painel");
            Undo.RegisterCreatedObjectUndo(spotGO, "Spot Painel");
            spotGO.transform.SetParent(ilum.transform, false);
            spotGO.transform.SetPositionAndRotation(
                new Vector3(0f, 3.5f, -1.5f),
                Quaternion.Euler(40f, 0f, 0f));
            Light spot = spotGO.AddComponent<Light>();
            spot.type      = LightType.Spot;
            spot.range     = 9f;
            spot.spotAngle = 65f;
            spot.intensity = 1.8f;
            spot.color     = new Color(0.90f, 0.95f, 1.00f);
            spot.shadows   = LightShadows.Soft;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Painel do título — painel físico + Canvas WorldSpace
        // ─────────────────────────────────────────────────────────────────────
        static void CriarPainelTitulo(GameObject root)
        {
            GameObject painel = Filho(root, "Painel_Titulo");
            painel.transform.localPosition = new Vector3(0f, 0f, 3.5f);

            // Fundo físico
            Primitivo(painel, "Fundo_Principal", PrimitiveType.Cube,
                new Vector3(0f, 2.7f, 0f),
                new Vector3(6.2f, 1.4f, 0.07f),
                new Color(0.05f, 0.10f, 0.35f));

            // Barras decorativas
            Primitivo(painel, "Barra_Inferior", PrimitiveType.Cube,
                new Vector3(0f, 1.98f, 0f),
                new Vector3(6.2f, 0.06f, 0.10f),
                new Color(0.20f, 0.55f, 1.00f));

            Primitivo(painel, "Barra_Superior", PrimitiveType.Cube,
                new Vector3(0f, 3.42f, 0f),
                new Vector3(6.2f, 0.06f, 0.10f),
                new Color(0.20f, 0.55f, 1.00f));

            // Losango decorativo
            Primitivo(painel, "Icone_Logo", PrimitiveType.Cube,
                new Vector3(-2.75f, 2.70f, -0.05f),
                new Vector3(0.38f, 0.38f, 0.06f),
                new Color(0.20f, 0.55f, 1.00f),
                Quaternion.Euler(0f, 0f, 45f));

            // Canvas WorldSpace
            GameObject canvasGO = Filho(painel, "Canvas_Titulo");
            canvasGO.transform.localPosition = new Vector3(0f, 2.70f, -0.06f);
            canvasGO.transform.localScale    = new Vector3(0.006f, 0.006f, 0.006f);

            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            RectTransform rt = canvasGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(950f, 210f);

            canvasGO.AddComponent<CanvasScaler>();
            canvasGO.AddComponent<GraphicRaycaster>();

            Font fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                      ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            AdicionarTextoUI(canvasGO, "Txt_Titulo",
                "Eletricista Seguro VR",
                fonte, 72, FontStyle.Bold,
                new Vector2(0f, 38f), new Vector2(950f, 120f),
                Color.white);

            AdicionarTextoUI(canvasGO, "Txt_Subtitulo",
                "Treinamento Imersivo em Segurança Elétrica",
                fonte, 30, FontStyle.Normal,
                new Vector2(0f, -52f), new Vector2(950f, 60f),
                new Color(0.65f, 0.82f, 1.0f));
        }

        static void AdicionarTextoUI(
            GameObject canvas, string nome, string texto,
            Font fonte, int fontSize, FontStyle estilo,
            Vector2 anchoredPos, Vector2 sizeDelta, Color cor)
        {
            GameObject go = Filho(canvas, nome);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta        = sizeDelta;

            Text t = go.AddComponent<Text>();
            t.text      = texto;
            t.font      = fonte;
            t.fontSize  = fontSize;
            t.fontStyle = estilo;
            t.alignment = TextAnchor.MiddleCenter;
            t.color     = cor;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Botões VR
        // ─────────────────────────────────────────────────────────────────────
        static void CriarBotoesVR(GameObject root)
        {
            GameObject bRoot = Filho(root, "Botoes_Cenarios");
            bRoot.transform.localPosition = new Vector3(0f, 0f, 2.0f);

            foreach (BotaoInfo b in Botoes)
                CriarBotaoVR(bRoot, b);
        }

        static void CriarBotaoVR(GameObject pai, BotaoInfo info)
        {
            GameObject botao = Filho(pai, $"Botao_{info.id}");
            botao.transform.localPosition = info.pos;

            // Moldura (fundo escuro)
            Primitivo(botao, "Moldura", PrimitiveType.Cube,
                Vector3.zero,
                new Vector3(1.10f, 1.50f, 0.07f),
                new Color(0.05f, 0.08f, 0.16f));

            // Face colorida
            Primitivo(botao, "Face", PrimitiveType.Cube,
                new Vector3(0f, 0f, -0.042f),
                new Vector3(1.00f, 1.40f, 0.04f),
                info.cor);

            // Ícone diferenciado por cenário
            PrimitiveType iconeTipo = info.id == "nr10"       ? PrimitiveType.Capsule
                                    : info.id == "instalacao"  ? PrimitiveType.Cube
                                                                : PrimitiveType.Cylinder;
            Primitivo(botao, "Icone", iconeTipo,
                new Vector3(0f, 0.38f, -0.08f),
                new Vector3(0.22f, 0.22f, 0.22f),
                Color.white);

            // Borda superior iluminada
            Primitivo(botao, "Borda_Topo", PrimitiveType.Cube,
                new Vector3(0f, 0.70f, -0.05f),
                new Vector3(1.00f, 0.04f, 0.03f),
                info.cor);

            // Indicador LED
            Primitivo(botao, "LED", PrimitiveType.Cylinder,
                new Vector3(0.40f, 0.58f, -0.06f),
                new Vector3(0.06f, 0.014f, 0.06f),
                new Color(Mathf.Min(info.cor.r * 1.4f, 1f),
                          Mathf.Min(info.cor.g * 1.4f, 1f),
                          Mathf.Min(info.cor.b * 1.4f, 1f)));

            // Labels
            CriarLabel3D(botao, info.nome,
                new Vector3(0f, 0.05f, -0.10f), 0.022f, Color.white);
            CriarLabel3D(botao, info.descricao,
                new Vector3(0f, -0.42f, -0.10f), 0.012f,
                new Color(0.85f, 0.90f, 1.0f));

            // Collider para XR Interaction
            BoxCollider col = botao.AddComponent<BoxCollider>();
            col.size   = new Vector3(1.00f, 1.40f, 0.09f);
            col.center = Vector3.zero;
        }

        // ─────────────────────────────────────────────────────────────────────
        // XR Origin
        // ─────────────────────────────────────────────────────────────────────
        static void CriarXROrigin(GameObject root)
        {
            Vector3 xrPos  = new Vector3(0f, 0f, -3.0f);
            Vector3 xrFace = Vector3.forward;

            GameObject xrExistente = GameObject.Find("XR Origin (XR Rig)")
                                  ?? GameObject.Find("XR Origin");

            if (xrExistente != null)
            {
                Undo.RecordObject(xrExistente.transform, "Reposicionar XR Origin");
                xrExistente.transform.SetPositionAndRotation(
                    xrPos, Quaternion.LookRotation(xrFace));
                Debug.Log("[SetupMainMenuScene] XR Origin existente reposicionado.");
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

            Debug.Log("[SetupMainMenuScene] XR Origin básico criado. " +
                      "Adicione o componente XROrigin via XRI.");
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
            CriarLabel3D(m, "JOGADOR", new Vector3(0f, 0.12f, 0f), 0.025f,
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
            label.transform.localRotation = Quaternion.identity;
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
                0.011f, Color.white);
        }

        static Material CriarMaterial(Color cor)
        {
            Shader shader =
                Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("HDRP/Lit")                      ??
                Shader.Find("Standard");
            Material mat = new Material(shader) { color = cor };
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
