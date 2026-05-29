// ─────────────────────────────────────────────────────────────────────────────
// SetupInstalacaoExtras.cs  —  EletricoSeguro VR (Editor)
// MenuItem: EletricoSeguro/Adicionar Tomada + Lâmpada (Instalacao)
//
// Cria os objetos extras do cenário de Instalação:
//   • "Tomada"      — a tomada a ser instalada (com "LED_Tomada" indicador)
//   • "Lampada"     — lâmpada com Light real (começa APAGADA; acende no fim)
//
// Posiciona relativo à "Bancada_Trabalho" (ajuste fino arrastando, se quiser).
// Idempotente: pode rodar de novo sem duplicar.
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace EletricoSeguro.Editor
{
    public static class SetupInstalacaoExtras
    {
        [MenuItem("EletricoSeguro/Adicionar Tomada + Lâmpada (Instalacao)")]
        static void Adicionar()
        {
            GameObject bancada = GameObject.Find("Bancada_Trabalho");
            Vector3 baseB = bancada != null ? bancada.transform.position : new Vector3(0f, 0f, 2f);

            RemoverSeExiste("Tomada");
            RemoverSeExiste("Lampada");

            // ── TOMADA ──────────────────────────────────────────────────────────
            GameObject tomada = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(tomada, "Criar Tomada");
            tomada.name = "Tomada";
            tomada.transform.position   = baseB + new Vector3(0.9f, 1.15f, 0f);
            tomada.transform.localScale = new Vector3(0.16f, 0.16f, 0.05f);
            Pintar(tomada, new Color(0.93f, 0.93f, 0.90f));

            // LED indicador (vermelho = sem energia). Vira verde ao energizar.
            GameObject led = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(led, "Criar LED Tomada");
            led.name = "LED_Tomada";
            led.transform.SetParent(tomada.transform, false);
            led.transform.localPosition = new Vector3(0f, -0.32f, -0.55f);
            led.transform.localScale    = new Vector3(0.30f, 0.16f, 0.4f);
            Object.DestroyImmediate(led.GetComponent<Collider>());
            Pintar(led, new Color(0.55f, 0.12f, 0.12f));

            CriarLabel(tomada, "Tomada", new Vector3(0f, 1.1f, -0.6f));

            // ── LÂMPADA ─────────────────────────────────────────────────────────
            GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Undo.RegisterCreatedObjectUndo(lamp, "Criar Lampada");
            lamp.name = "Lampada";
            lamp.transform.position   = baseB + new Vector3(0f, 2.6f, 0f);
            lamp.transform.localScale = Vector3.one * 0.3f;
            Pintar(lamp, new Color(0.85f, 0.85f, 0.7f));
            Object.DestroyImmediate(lamp.GetComponent<Collider>());

            Light l = lamp.AddComponent<Light>();
            l.type      = LightType.Point;
            l.range     = 9f;
            l.intensity = 0f;       // apagada
            l.color     = new Color(1f, 0.95f, 0.75f);
            l.enabled   = false;    // acende no fim do cenário

            EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            Selection.activeGameObject = tomada;
            EditorUtility.DisplayDialog(
                "Tomada + Lâmpada",
                "Criei 'Tomada' (com LED) e 'Lampada' na cena.\n\n" +
                "Posicione-as onde quiser (arrastando). Salve (Ctrl+S).\n" +
                "No Play: instale a tomada mirando nela, e no fim o circuito acende.",
                "Ok");
            Debug.Log("[SetupInstalacaoExtras] Tomada e Lampada criadas.");
        }

        static void RemoverSeExiste(string nome)
        {
            GameObject g = GameObject.Find(nome);
            if (g != null) Undo.DestroyObjectImmediate(g);
        }

        static void CriarLabel(GameObject pai, string texto, Vector3 offsetLocal)
        {
            GameObject label = new GameObject("Label_" + texto);
            label.transform.SetParent(pai.transform, false);
            label.transform.localPosition = offsetLocal;
            label.transform.localScale    = Vector3.one * 0.12f;
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMesh tm = label.AddComponent<TextMesh>();
            tm.text = texto; tm.fontSize = 90; tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter; tm.color = Color.white;
        }

        static void Pintar(GameObject go, Color cor)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(sh) { color = cor };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
            r.sharedMaterial = m;
        }
    }
}
