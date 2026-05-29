// ─────────────────────────────────────────────────────────────────────────────
// PrepareWalk.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Preparar Caminhada Livre (cena atual)
//
// Adiciona o FreeWalkController à cena ABERTA, para você dar Play e andar pela
// sala (WASD + mouse), sem interação. Útil na cena informativa de Resistores.
// Idempotente. Não use em cenas que já têm um DemoRunner (eles já andam).
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using EletricoSeguro;

namespace EletricoSeguro.Editor
{
    public static class PrepareWalk
    {
        [MenuItem("EletricoSeguro/Preparar Caminhada Livre (cena atual)")]
        static void Preparar()
        {
            FreeWalkController existente = Object.FindFirstObjectByType<FreeWalkController>();
            if (existente != null)
            {
                EditorUtility.DisplayDialog(
                    "Caminhada Livre",
                    "Esta cena já tem o controlador de caminhada.\n\nÉ só apertar ▶ Play e andar (WASD + mouse).",
                    "Ok");
                Selection.activeGameObject = existente.gameObject;
                return;
            }

            GameObject go = new GameObject("WalkController");
            Undo.RegisterCreatedObjectUndo(go, "Preparar Caminhada");
            go.AddComponent<FreeWalkController>();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);

            EditorUtility.DisplayDialog(
                "Caminhada Livre pronta",
                "Adicionei 'WalkController' na cena.\n\n" +
                "1) Salve (Ctrl+S)\n2) Aba Game ▸ ▶ Play ▸ clique no Game\n" +
                "3) Ande com WASD, olhe com o mouse, ESC libera.",
                "Entendi");

            Debug.Log("[PrepareWalk] WalkController adicionado à cena.");
        }
    }
}
