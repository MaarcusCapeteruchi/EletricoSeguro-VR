// ─────────────────────────────────────────────────────────────────────────────
// PrepareMainMenuDemo.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Preparar Menu Responsivo (Play Mode)
//
// Adiciona o MainMenuDemoRunner à cena MainMenu aberta: dá Play, anda/olha e mira
// num card para entrar no cenário. Idempotente.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using EletricoSeguro.UI;

namespace EletricoSeguro.Editor
{
    public static class PrepareMainMenuDemo
    {
        [MenuItem("EletricoSeguro/Preparar Menu Responsivo (Play Mode)")]
        static void Preparar()
        {
            MainMenuDemoRunner existente = Object.FindFirstObjectByType<MainMenuDemoRunner>();
            if (existente != null)
            {
                EditorUtility.DisplayDialog(
                    "Menu Responsivo",
                    "O menu já está preparado.\n\nÉ só apertar ▶ Play e mirar nos cards.",
                    "Ok");
                Selection.activeGameObject = existente.gameObject;
                return;
            }

            GameObject go = new GameObject("MainMenu_DemoRunner");
            Undo.RegisterCreatedObjectUndo(go, "Preparar Menu Responsivo");
            go.AddComponent<MainMenuDemoRunner>();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);

            EditorUtility.DisplayDialog(
                "Menu Responsivo pronto",
                "Adicionei 'MainMenu_DemoRunner' na cena.\n\n" +
                "1) Salve (Ctrl+S)\n2) Aba Game ▸ ▶ Play ▸ clique no Game\n" +
                "3) Mire num card (NR-10 / Instalação / Resistores) por ~1s para entrar.\n\n" +
                "Confira que as 4 cenas estão no Build Settings.",
                "Entendi");

            Debug.Log("[PrepareMainMenuDemo] MainMenu_DemoRunner adicionado à cena.");
        }
    }
}
