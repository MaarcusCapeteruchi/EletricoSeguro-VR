// ─────────────────────────────────────────────────────────────────────────────
// PrepareResistoresDemo.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Preparar Demo Resistores (Play Mode)
//
// Adiciona o ResistoresDemoRunner à cena Resistores aberta. Seguro de rodar
// várias vezes: não duplica o runner.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using EletricoSeguro.Resistores;

namespace EletricoSeguro.Editor
{
    public static class PrepareResistoresDemo
    {
        [MenuItem("EletricoSeguro/Preparar Demo Resistores (Play Mode)")]
        static void PrepararDemo()
        {
            ResistoresDemoRunner existente = Object.FindFirstObjectByType<ResistoresDemoRunner>();
            if (existente != null)
            {
                EditorUtility.DisplayDialog(
                    "Demo Resistores",
                    "A demo já está preparada nesta cena.\n\nÉ só apertar ▶ Play (ela roda sozinha).",
                    "Ok");
                Selection.activeGameObject = existente.gameObject;
                return;
            }

            GameObject go = new GameObject("Resistores_DemoRunner");
            Undo.RegisterCreatedObjectUndo(go, "Preparar Demo Resistores");
            go.AddComponent<ResistoresDemoRunner>();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);

            EditorUtility.DisplayDialog(
                "Demo Resistores pronta",
                "Adicionei 'Resistores_DemoRunner' na cena.\n\n" +
                "1) Salve a cena (Ctrl+S)\n" +
                "2) Aba Game ▸ ▶ Play\n" +
                "A demo roda sozinha pelas fases (código de cores → multímetro → circuitos).",
                "Entendi");

            Debug.Log("[PrepareResistoresDemo] Resistores_DemoRunner adicionado à cena.");
        }
    }
}
