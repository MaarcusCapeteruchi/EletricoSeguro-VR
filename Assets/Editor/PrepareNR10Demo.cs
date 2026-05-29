// ─────────────────────────────────────────────────────────────────────────────
// PrepareNR10Demo.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Preparar Demo NR10 (Play Mode)
//
// Adiciona o NR10DemoRunner à cena NR10_EPI aberta, para que você possa apertar
// Play e jogar o cenário com o mouse (sem óculos VR). Seguro de rodar várias
// vezes: não duplica o runner.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using EletricoSeguro.NR10_EPI;

namespace EletricoSeguro.Editor
{
    public static class PrepareNR10Demo
    {
        [MenuItem("EletricoSeguro/Preparar Demo NR10 (Play Mode)")]
        static void PrepararDemo()
        {
            NR10DemoRunner existente = Object.FindFirstObjectByType<NR10DemoRunner>();
            if (existente != null)
            {
                EditorUtility.DisplayDialog(
                    "Demo NR10",
                    "A demo já está preparada nesta cena.\n\nÉ só apertar ▶ Play e clicar nos EPIs.",
                    "Ok");
                Selection.activeGameObject = existente.gameObject;
                return;
            }

            GameObject go = new GameObject("NR10_DemoRunner");
            Undo.RegisterCreatedObjectUndo(go, "Preparar Demo NR10");
            go.AddComponent<NR10DemoRunner>();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);

            EditorUtility.DisplayDialog(
                "Demo NR10 pronta",
                "Adicionei o objeto 'NR10_DemoRunner' na cena.\n\n" +
                "1) Salve a cena (Ctrl+S)\n" +
                "2) Aperte ▶ Play\n" +
                "3) Clique nos EPIs (cubos) na ordem que o HUD pedir.",
                "Entendi");

            Debug.Log("[PrepareNR10Demo] NR10_DemoRunner adicionado à cena.");
        }
    }
}
