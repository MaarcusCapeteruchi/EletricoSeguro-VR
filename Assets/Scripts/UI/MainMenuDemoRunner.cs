// ─────────────────────────────────────────────────────────────────────────────
// MainMenuDemoRunner.cs  —  EletricoSeguro VR
//
// Torna o MENU responsivo em Play mode (desktop, sem óculos): ande, olhe e MIRE
// num card de cenário ~1s para CARREGAR a cena correspondente.
//
//   • ANDAR : W A S D   (Shift = correr)
//   • OLHAR : mover o MOUSE
//   • MIRAR : centralize o "+" num card por ~1s → carrega a cena
//   • ESC   : liberar o mouse  |  clicar no Game: recapturar
//
// As cenas devem estar no Build Settings (MainMenu, NR10_EPI, InstalacaoEletrica,
// Resistores). Usa o Input System novo. Sem necessidade de EventSystem.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EletricoSeguro.UI
{
    [AddComponentMenu("EletricoSeguro/MainMenu Demo Runner")]
    public class MainMenuDemoRunner : MonoBehaviour
    {
        [Header("Movimento / Olhar")]
        [SerializeField] private float velocidade   = 3f;
        [SerializeField] private float fatorCorrida = 2f;
        [SerializeField] private float sensibilidade = 0.08f;
        [Header("Mira")]
        [SerializeField] private float tempoMira = 1.2f;
        [SerializeField] private float alcance   = 14f;

        private static readonly Dictionary<string, string> BOTAO_CENA = new Dictionary<string, string>
        {
            { "Botao_nr10",        "NR10_EPI" },
            { "Botao_instalacao",  "InstalacaoEletrica" },
            { "Botao_resistores",  "Resistores" },
        };
        private static readonly Dictionary<string, string> BOTAO_NOME = new Dictionary<string, string>
        {
            { "Botao_nr10",        "NR-10 / EPI" },
            { "Botao_instalacao",  "Instalação Elétrica" },
            { "Botao_resistores",  "Resistores" },
        };

        private Camera _cam;
        private float  _yaw, _pitch;
        private GameObject _alvo;
        private float      _mira;
        private Transform  _destacado;
        private Vector3    _escalaOrig;
        private bool       _carregando;
        private GUIStyle   _sTexto, _sCentro;

        private void Start()
        {
            // Garante um único controlador/HUD ativo na cena (mata duplicatas e conflitos).
            if (!DemoGuard.Manter(this)) { enabled = false; return; }

            // Só vale na cena do MENU: se não houver cards de cenário, desativa-se
            // (evita o HUD do menu aparecer em outra cena por engano).
            bool temCards = false;
            foreach (var kv in BOTAO_CENA)
                if (GameObject.Find(kv.Key) != null) { temCards = true; break; }
            if (!temCards)
            {
                Debug.Log("[MainMenuDemoRunner] Sem cards de cenário nesta cena — desativando.");
                enabled = false;
                return;
            }

            _cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (_cam != null)
            {
                Vector3 e = _cam.transform.eulerAngles;
                _yaw = e.y; _pitch = e.x;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        private void Update()
        {
            if (_cam == null || _carregando) return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            if (mouse != null && Cursor.lockState != CursorLockMode.Locked
                && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }

            Olhar(mouse);
            Andar(kb);
            Mirar();
        }

        private void Olhar(Mouse mouse)
        {
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 d = mouse.delta.ReadValue();
            _yaw  += d.x * sensibilidade;
            _pitch = Mathf.Clamp(_pitch - d.y * sensibilidade, -85f, 85f);
            _cam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        private void Andar(Keyboard kb)
        {
            if (kb == null) return;
            float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            if (Mathf.Approximately(h, 0f) && Mathf.Approximately(v, 0f)) return;

            Vector3 f = _cam.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = _cam.transform.right;   r.y = 0f; r.Normalize();
            float vel = velocidade * (kb.leftShiftKey.isPressed ? fatorCorrida : 1f);
            _cam.transform.position += (f * v + r * h).normalized * vel * Time.deltaTime;
        }

        private void Mirar()
        {
            GameObject go = null;
            if (Physics.Raycast(_cam.transform.position, _cam.transform.forward,
                    out RaycastHit hit, alcance, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform b = AcharBotao(hit.collider.transform);
                if (b != null) go = b.gameObject;
            }

            if (go != _alvo)
            {
                Desdestacar();
                _alvo = go;
                _mira = 0f;
                if (go != null) Destacar(go.transform);
            }
            else if (go != null)
            {
                _mira += Time.deltaTime;
                if (_mira >= tempoMira) Carregar(go.name);
            }
        }

        private static Transform AcharBotao(Transform t)
        {
            while (t != null)
            {
                if (t.name.StartsWith("Botao_") && BOTAO_CENA.ContainsKey(t.name)) return t;
                t = t.parent;
            }
            return null;
        }

        private void Destacar(Transform alvo)
        {
            _destacado  = alvo;
            _escalaOrig = alvo.localScale;
            alvo.localScale = _escalaOrig * 1.08f;
        }

        private void Desdestacar()
        {
            if (_destacado != null) _destacado.localScale = _escalaOrig;
            _destacado = null;
        }

        private void Carregar(string nomeBotao)
        {
            if (_carregando || !BOTAO_CENA.TryGetValue(nomeBotao, out string cena)) return;
            _carregando = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
            Debug.Log($"[MainMenuDemoRunner] Carregando cena: {cena}");
            SceneManager.LoadScene(cena);
        }

        private void OnGUI()
        {
            GarantirEstilos();

            GUILayout.BeginArea(new Rect(16, 16, 520, 70), GUI.skin.box);
            GUILayout.Label("MENU — mire num cenário para entrar", _sTexto);
            GUILayout.Label("WASD: andar  •  Mouse: olhar  •  ESC: liberar mouse", _sTexto);
            GUILayout.EndArea();

            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            bool emAlvo = _alvo != null;
            _sCentro.normal.textColor = emAlvo ? new Color(0.3f, 1f, 0.4f) : new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(cx - 12, cy - 16, 24, 32), "+", _sCentro);

            if (emAlvo)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(_mira / Mathf.Max(0.0001f, tempoMira)) * 100f);
                string nome = BOTAO_NOME.TryGetValue(_alvo.name, out string n) ? n : _alvo.name;
                GUI.Label(new Rect(cx - 170, cy + 18, 340, 26), $"Entrar: {nome}   {pct}%", _sCentro);
            }

            if (_carregando)
                GUI.Label(new Rect(cx - 120, cy + 50, 240, 26), "Carregando...", _sCentro);
        }

        private void GarantirEstilos()
        {
            if (_sTexto != null) return;
            _sTexto = new GUIStyle(GUI.skin.label)
            { fontSize = 15, normal = { textColor = Color.white } };
            _sCentro = new GUIStyle(GUI.skin.label)
            { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
              normal = { textColor = new Color(0.3f, 1f, 0.4f) } };
        }
    }
}
