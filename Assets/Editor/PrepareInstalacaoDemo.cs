// ─────────────────────────────────────────────────────────────────────────────
// PrepareInstalacaoDemo.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Preparar Demo Instalacao (Play Mode)
//
// Adiciona o InstalacaoDemoRunner à cena InstalacaoEletrica aberta. Seguro de
// rodar várias vezes: não duplica o runner.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using EletricoSeguro.InstalacaoEletrica;

namespace EletricoSeguro.Editor
{
    public static class PrepareInstalacaoDemo
    {
        [MenuItem("EletricoSeguro/Preparar Demo Instalacao (Play Mode)")]
        static void PrepararDemo()
        {
            InstalacaoDemoRunner existente = Object.FindFirstObjectByType<InstalacaoDemoRunner>();
            if (existente != null)
            {
                EditorUtility.DisplayDialog(
                    "Demo Instalação",
                    "A demo já está preparada nesta cena.\n\nÉ só apertar ▶ Play.",
                    "Ok");
                Selection.activeGameObject = existente.gameObject;
                return;
            }

            GameObject go = new GameObject("Instalacao_DemoRunner");
            Undo.RegisterCreatedObjectUndo(go, "Preparar Demo Instalacao");
            go.AddComponent<InstalacaoDemoRunner>();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);

            EditorUtility.DisplayDialog(
                "Demo Instalação pronta",
                "Adicionei 'Instalacao_DemoRunner' na cena.\n\n" +
                "1) Salve a cena (Ctrl+S)\n" +
                "2) Aba Game ▸ ▶ Play\n" +
                "3) Clique no Game pra capturar o mouse e siga as etapas do HUD.",
                "Entendi");

            Debug.Log("[PrepareInstalacaoDemo] Instalacao_DemoRunner adicionado à cena.");
        }
    }
}
