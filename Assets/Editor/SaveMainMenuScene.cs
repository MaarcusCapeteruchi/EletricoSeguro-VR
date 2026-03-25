// ─────────────────────────────────────────────────────────────────────────────
// SaveMainMenuScene.cs  —  EletricoSeguro VR
// MenuItem: EletricoSeguro → Salvar MainMenu como Cena
//
// Extrai o GameObject "MainMenu_Root" da SampleScene (ou da cena ativa) para
// um arquivo .unity dedicado em Assets/Scenes/EletricoSeguro/MainMenu.unity,
// adiciona câmera e luz quando ausentes e registra a cena no Build Settings
// na posição 0.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EletricoSeguro.Editor
{
    public static class SaveMainMenuScene
    {
        // ─── Caminhos ─────────────────────────────────────────────────────────────

        const string SCENE_PATH        = "Assets/Scenes/EletricoSeguro/MainMenu.unity";
        const string SCENES_FOLDER     = "Assets/Scenes/EletricoSeguro";
        const string SAMPLE_SCENE_PATH = "Assets/Scenes/SampleScene.unity";
        const string ROOT_NAME         = "MainMenu_Root";

        // ─── Menu Entry ───────────────────────────────────────────────────────────

        [MenuItem("EletricoSeguro/Salvar MainMenu como Cena")]
        static void SalvarMainMenuComoCena()
        {
            // ── 1. Verificar se já existe ────────────────────────────────────────
            if (File.Exists(Path.GetFullPath(SCENE_PATH)))
            {
                bool sobrescrever = EditorUtility.DisplayDialog(
                    "Cena já existe",
                    $"{SCENE_PATH} já existe.\nDeseja sobrescrever?",
                    "Sobrescrever", "Cancelar");
                if (!sobrescrever) return;
            }

            // ── 2. Garantir que a pasta de destino existe ────────────────────────
            GarantirPasta(SCENES_FOLDER);

            // ── 3. Verificar/abrir a cena que contém MainMenu_Root ───────────────
            Scene cenaOrigem = EditorSceneManager.GetActiveScene();

            // Tenta encontrar na cena ativa primeiro
            GameObject raiz = EncontrarRaizNaCena(cenaOrigem, ROOT_NAME);

            // Se não encontrou, abre a SampleScene
            if (raiz == null)
            {
                if (!File.Exists(Path.GetFullPath(SAMPLE_SCENE_PATH)))
                {
                    EditorUtility.DisplayDialog("Erro",
                        $"'{ROOT_NAME}' não encontrado na cena ativa e\n" +
                        $"{SAMPLE_SCENE_PATH} não existe.\n\n" +
                        "Execute 'EletricoSeguro → Criar Cena MainMenu' primeiro.",
                        "OK");
                    return;
                }

                if (cenaOrigem.isDirty)
                {
                    int op = EditorUtility.DisplayDialogComplex(
                        "Cena com alterações não salvas",
                        $"'{cenaOrigem.name}' tem alterações não salvas.",
                        "Salvar e continuar", "Descartar e continuar", "Cancelar");
                    if (op == 2) return;
                    if (op == 0) EditorSceneManager.SaveScene(cenaOrigem);
                }

                EditorSceneManager.OpenScene(SAMPLE_SCENE_PATH, OpenSceneMode.Single);
                cenaOrigem = EditorSceneManager.GetActiveScene();
                raiz = EncontrarRaizNaCena(cenaOrigem, ROOT_NAME);
            }

            if (raiz == null)
            {
                EditorUtility.DisplayDialog("Erro",
                    $"'{ROOT_NAME}' não encontrado em {cenaOrigem.name}.\n\n" +
                    "Execute 'EletricoSeguro → Criar Cena MainMenu' primeiro " +
                    "para gerar os objetos.",
                    "OK");
                return;
            }

            // ── 4. Criar nova cena limpa (additive para poder mover objetos) ──────
            Scene novaCena = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            // ── 5. Mover MainMenu_Root e seus filhos para a nova cena ─────────────
            SceneManager.MoveGameObjectToScene(raiz, novaCena);

            // ── 6. Câmera: apenas se não há nenhuma no MainMenu_Root ──────────────
            bool temCamera = raiz.GetComponentsInChildren<Camera>(includeInactive: true).Length > 0;

            if (!temCamera)
            {
                GameObject camGO = new GameObject("Main Camera");
                SceneManager.MoveGameObjectToScene(camGO, novaCena);
                camGO.tag = "MainCamera";
                camGO.transform.SetPositionAndRotation(
                    new Vector3(0f, 1.75f, -3f),
                    Quaternion.identity);
                Camera cam = camGO.AddComponent<Camera>();
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane  = 150f;
                cam.fieldOfView   = 60f;
                camGO.AddComponent<AudioListener>();
                Debug.Log("[SaveMainMenuScene] Main Camera criada.");
            }
            else
            {
                // Garante tag "MainCamera" na primeira câmera encontrada
                Camera camExistente = raiz.GetComponentInChildren<Camera>(includeInactive: true);
                if (camExistente != null && !camExistente.CompareTag("MainCamera"))
                {
                    camExistente.gameObject.tag = "MainCamera";
                    Debug.Log("[SaveMainMenuScene] Tag 'MainCamera' aplicada à câmera existente.");
                }
            }

            // ── 7. Luz direcional: apenas se não há nenhuma luz na nova cena ──────
            bool temLuz = novaCena.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<Light>(includeInactive: true))
                .Any();

            if (!temLuz)
            {
                GameObject luzGO = new GameObject("Directional Light");
                SceneManager.MoveGameObjectToScene(luzGO, novaCena);
                luzGO.transform.SetPositionAndRotation(
                    new Vector3(0f, 6f, 0f),
                    Quaternion.Euler(50f, -30f, 0f));
                Light luz = luzGO.AddComponent<Light>();
                luz.type      = LightType.Directional;
                luz.intensity = 1f;
                luz.color     = new Color(0.85f, 0.90f, 1f);
                luz.shadows   = LightShadows.Soft;
                Debug.Log("[SaveMainMenuScene] Directional Light criada.");
            }

            // ── 8. Salvar a nova cena ────────────────────────────────────────────
            EditorSceneManager.SetActiveScene(novaCena);
            bool salvou = EditorSceneManager.SaveScene(novaCena, SCENE_PATH);

            if (!salvou)
            {
                EditorUtility.DisplayDialog("Erro",
                    $"Falha ao salvar a cena em:\n{SCENE_PATH}\n\n" +
                    "Verifique permissões de escrita na pasta Assets/Scenes/EletricoSeguro/.",
                    "OK");
                // Reverte: move o root de volta para a cena original
                SceneManager.MoveGameObjectToScene(raiz, cenaOrigem);
                EditorSceneManager.CloseScene(novaCena, true);
                return;
            }

            AssetDatabase.Refresh();

            // ── 9. Adicionar ao Build Settings na posição 0 ──────────────────────
            AdicionarAoBuildSettingsPos0(SCENE_PATH);

            // ── 10. Fechar a nova cena (ela já está salva) e ativar a cena origem ─
            EditorSceneManager.SetActiveScene(cenaOrigem);
            EditorSceneManager.CloseScene(novaCena, removeScene: false);

            string msgSucesso =
                $"Cena salva em:\n{SCENE_PATH}\n\n" +
                $"Adicionada ao Build Settings na posição 0.\n\n" +
                $"Nota: '{ROOT_NAME}' foi movido para a nova cena.\n" +
                $"Salve a SampleScene se quiser refletir essa mudança.";

            Debug.Log($"[SaveMainMenuScene] ✔ {msgSucesso.Replace('\n', ' ')}");
            EditorUtility.DisplayDialog("Cena MainMenu salva!", msgSucesso, "OK");
        }

        // ─── Validação de menu ────────────────────────────────────────────────────

        [MenuItem("EletricoSeguro/Salvar MainMenu como Cena", validate = true)]
        static bool ValidarSalvarMainMenu()
        {
            // Desabilita durante Play Mode
            return !Application.isPlaying;
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Cria a hierarquia de pastas em Assets/ se não existir.
        /// Ex.: "Assets/Scenes/EletricoSeguro" cria "Scenes" e depois "EletricoSeguro".
        /// </summary>
        static void GarantirPasta(string pastaAlvo)
        {
            if (AssetDatabase.IsValidFolder(pastaAlvo)) return;

            // Divide e cria camada a camada
            string[] partes = pastaAlvo.Split('/');
            string acumulado = partes[0]; // "Assets"

            for (int i = 1; i < partes.Length; i++)
            {
                string proximo = acumulado + "/" + partes[i];
                if (!AssetDatabase.IsValidFolder(proximo))
                {
                    AssetDatabase.CreateFolder(acumulado, partes[i]);
                    Debug.Log($"[SaveMainMenuScene] Pasta criada: {proximo}");
                }
                acumulado = proximo;
            }
        }

        /// <summary>
        /// Procura um GameObject pelo nome na cena especificada, incluindo inativos.
        /// </summary>
        static GameObject EncontrarRaizNaCena(Scene cena, string nome)
        {
            foreach (GameObject go in cena.GetRootGameObjects())
            {
                if (go.name == nome) return go;
            }

            // Busca também entre GameObjects inativos (não retornados por GetRootGameObjects)
            foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go.scene == cena && go.name == nome && go.transform.parent == null)
                    return go;
            }

            return null;
        }

        /// <summary>
        /// Insere (ou reposiciona) a cena no Build Settings na posição 0.
        /// </summary>
        static void AdicionarAoBuildSettingsPos0(string scenePath)
        {
            EditorBuildSettingsScene[] atual = EditorBuildSettings.scenes;

            // Remove entradas existentes com o mesmo path
            List<EditorBuildSettingsScene> lista = atual
                .Where(s => s.path != scenePath)
                .ToList();

            // Insere na posição 0
            lista.Insert(0, new EditorBuildSettingsScene(scenePath, enabled: true));

            EditorBuildSettings.scenes = lista.ToArray();
            Debug.Log($"[SaveMainMenuScene] Build Settings atualizado. " +
                      $"MainMenu está na posição 0 ({lista.Count} cenas no total).");
        }
    }
}
