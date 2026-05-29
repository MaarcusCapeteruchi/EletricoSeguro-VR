// ─────────────────────────────────────────────────────────────────────────────
// NR10DemoRunner.cs  —  EletricoSeguro VR
//
// SIMULADOR de VR no desktop para o cenário NR-10 (apresentação em Play mode,
// sem óculos). Reproduz a experiência de VR usando teclado + mouse:
//
//   • ANDAR  : W A S D (move o jogador pelo chão)
//   • OLHAR  : mover o MOUSE (olhar ao redor, como a cabeça no VR)
//   • INTERAGIR : MIRAR (gaze) num EPI por ~1s -> ação automática + pontos no HUD
//
// O fluxo segue o ScenarioManager_NR10: primeiro IDENTIFICAR todos os EPIs,
// depois VERIFICAR, depois EQUIPAR. O HUD mostra a fase, a pontuação e instrução.
//
// Usa o Input System novo (Keyboard.current / Mouse.current), que é o backend
// ativo no projeto. Sem cliques e sem depender do input antigo.
// Pressione ESC para liberar o mouse do Game view.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EletricoSeguro.NR10_EPI
{
    [AddComponentMenu("EletricoSeguro/NR10 Demo Runner")]
    public class NR10DemoRunner : MonoBehaviour
    {
        [Header("Cena")]
        [Tooltip("Prefixo dos objetos de EPI (criados por SetupNR10Scene).")]
        [SerializeField] private string prefixoEPI = "EPI_";

        [Header("Movimento (andar)")]
        [SerializeField] private float velocidade = 2.5f;

        [Header("Olhar (mouse)")]
        [SerializeField] private float sensibilidade = 0.08f;

        [Header("Interação por mira (gaze)")]
        [Tooltip("Segundos mirando num EPI para acionar a ação.")]
        [SerializeField] private float tempoMira = 1.0f;
        [Tooltip("Distância máxima da mira, em metros.")]
        [SerializeField] private float alcance = 6f;

        private ScenarioManager_NR10 _manager;
        private Camera _cam;
        private float  _yaw, _pitch;

        private readonly Dictionary<string, GameObject> _epiObj = new Dictionary<string, GameObject>();
        private readonly HashSet<string> _feitosNaFase = new HashSet<string>();
        private NR10Phase _ultimaFase = NR10Phase.Introducao;

        // Checklist Pré-Trabalho (Bancada_Checklist)
        private readonly List<Transform> _checkboxes = new List<Transform>();
        private bool _episVestidosOk = false;
        private bool _checklistFeito = false;

        // Zonas de equipamento (silhueta) — acendem ao equipar o EPI correspondente.
        private readonly Dictionary<string, Renderer> _zonaVisual = new Dictionary<string, Renderer>();
        private static readonly Dictionary<string, string> EPI_PARA_ZONA = new Dictionary<string, string>
        {
            { "capacete",           "Zona_Cabeca"  },
            { "oculos",             "Zona_Olhos"   },
            { "protetor_auricular", "Zona_Ouvidos" },
            { "luvas",              "Zona_Maos"    },
            { "cinto",              "Zona_Cintura" },
            { "calcado",            "Zona_Pes"     },
        };

        private GameObject _alvo;
        private float      _mira;

        private string  _feedback = "";
        private float   _feedbackAte = 0f;
        private GUIStyle _sTitulo, _sTexto, _sFeedback, _sCentro;

        private void Start()
        {
            // Garante um único controlador/HUD ativo na cena (mata duplicatas e conflitos).
            if (!DemoGuard.Manter(this)) { enabled = false; return; }

            _manager = FindFirstObjectByType<ScenarioManager_NR10>();
            if (_manager == null)
                _manager = gameObject.AddComponent<ScenarioManager_NR10>();

            // Proteção: evento pode vir nulo quando o manager é criado em runtime.
            if (_manager.OnFeedbackErro != null)
                _manager.OnFeedbackErro.AddListener(MostrarFeedback);

            _cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (_cam != null)
            {
                Vector3 e = _cam.transform.eulerAngles;
                _yaw = e.y; _pitch = e.x;
            }
            else
            {
                Debug.LogWarning("[NR10DemoRunner] Nenhuma câmera encontrada na cena.");
            }

            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null) continue;
                if (t.name.StartsWith("CheckBox_")) _checkboxes.Add(t);
                if (t.name.StartsWith("Zona_")) RegistrarZona(t);
                if (!t.name.StartsWith(prefixoEPI)) continue;
                string id = t.name.Substring(prefixoEPI.Length);
                if (!_epiObj.ContainsKey(id))
                    _epiObj[id] = t.gameObject;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;

            Debug.Log($"[NR10DemoRunner] Simulador VR pronto. {_epiObj.Count} EPIs. " +
                      "WASD anda, mouse olha, mire num EPI para interagir.");
        }

        private void Update()
        {
            if (_manager == null || _cam == null) return;

            // Reseta os itens feitos quando a fase muda.
            if (_manager.FaseAtual != _ultimaFase)
            {
                _ultimaFase = _manager.FaseAtual;
                _feitosNaFase.Clear();
            }

            Olhar();
            Andar();
            Mirar();
            AtualizarChecklist();
        }

        // ─── Olhar (mouse) ───────────────────────────────────────────────────────
        private void Olhar()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            // ESC libera o mouse; clicar de volta no Game view re-trava (editor).
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible   = true;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 d = mouse.delta.ReadValue();
            _yaw  += d.x * sensibilidade;
            _pitch = Mathf.Clamp(_pitch - d.y * sensibilidade, -80f, 80f);
            _cam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        // ─── Andar (WASD) ──────────────────────────────────────────────────────────
        private void Andar()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            if (Mathf.Approximately(h, 0f) && Mathf.Approximately(v, 0f)) return;

            Vector3 f = _cam.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = _cam.transform.right;   r.y = 0f; r.Normalize();
            Vector3 mov = (f * v + r * h).normalized * velocidade * Time.deltaTime;
            _cam.transform.position += mov;
        }

        // ─── Mirar (gaze) ──────────────────────────────────────────────────────────
        private void Mirar()
        {
            GameObject go = null;
            if (Physics.Raycast(_cam.transform.position, _cam.transform.forward,
                    out RaycastHit hit, alcance, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform epi = AcharEPI(hit.collider.transform);
                if (epi != null) go = epi.gameObject;
            }

            if (go != null)
            {
                if (go == _alvo) _mira += Time.deltaTime;
                else { _alvo = go; _mira = 0f; }

                if (_mira >= tempoMira)
                {
                    Interagir(go);
                    _mira = 0f;
                    _alvo = null; // exige re-mirar para repetir
                }
            }
            else
            {
                _alvo = null;
                _mira = 0f;
            }
        }

        // Sobe na hierarquia até achar o objeto EPI_<id> (caso a mira atinja o modelo filho).
        private Transform AcharEPI(Transform t)
        {
            while (t != null)
            {
                if (t.name.StartsWith(prefixoEPI)) return t;
                t = t.parent;
            }
            return null;
        }

        private void Interagir(GameObject go)
        {
            string id = go.name.Substring(prefixoEPI.Length);
            if (_feitosNaFase.Contains(id)) return;

            switch (_manager.FaseAtual)
            {
                case NR10Phase.IdentificacaoEPI:
                    _manager.IdentificarEPI(id);
                    Pintar(id, new Color(0.25f, 0.6f, 1f));
                    MostrarFeedback($"EPI identificado: {id}");
                    break;
                case NR10Phase.VerificacaoEPI:
                    _manager.VerificarEPI(id);
                    Pintar(id, new Color(1f, 0.75f, 0.1f));
                    MostrarFeedback($"EPI verificado: {id}");
                    break;
                case NR10Phase.EquipamentoEPI:
                    _manager.EquiparEPI(id);
                    Pintar(id, new Color(0.2f, 0.85f, 0.25f));
                    AcenderZona(id);
                    MostrarFeedback($"EPI equipado: {id}");
                    break;
                default:
                    return;
            }
            _feitosNaFase.Add(id);
        }

        private void Pintar(string id, Color cor)
        {
            if (!_epiObj.TryGetValue(id, out GameObject go) || go == null) return;
            // Tinge o cubo OU o modelo 3D (filhos), conforme o que estiver visível.
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material m = r.material;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
                if (m.HasProperty("_Color"))     m.SetColor("_Color", cor);
            }
        }

        private void MostrarFeedback(string msg)
        {
            _feedback    = msg;
            _feedbackAte = Time.unscaledTime + 2.5f;
        }

        // ─── Zonas de equipamento (silhueta) ─────────────────────────────────────
        private void RegistrarZona(Transform zona)
        {
            Transform vis = zona.Find("Visual");
            Renderer vr = vis != null ? vis.GetComponent<Renderer>() : zona.GetComponent<Renderer>();
            if (vr == null) return;
            _zonaVisual[zona.name] = vr;
            // Começa discreta (some o aspecto "debug").
            SetZonaCor(vr, new Color(0.45f, 0.8f, 0.5f, 0.10f));
        }

        private void AcenderZona(string epiId)
        {
            if (EPI_PARA_ZONA.TryGetValue(epiId, out string zona) &&
                _zonaVisual.TryGetValue(zona, out Renderer r) && r != null)
                SetZonaCor(r, new Color(0.15f, 0.95f, 0.25f, 0.65f)); // verde sólido = equipado
        }

        private static void SetZonaCor(Renderer r, Color c)
        {
            Material m = r.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color"))     m.SetColor("_Color", c);
        }

        // ─── Checklist Pré-Trabalho ──────────────────────────────────────────────
        private void AtualizarChecklist()
        {
            if (_checkboxes.Count == 0) return;

            // (2) "EPIs vestidos" marca ao equipar todos os EPIs.
            if (!_episVestidosOk && _manager.TodosEPIsObrigatoriosEquipados())
            {
                _episVestidosOk = true;
                MarcarCheckbox(AcharCheckbox("CheckBox_1")); // CheckBox_1 = "EPIs vestidos"
                MostrarFeedback("Checklist: EPIs vestidos ✓");
            }

            // (3) Conclusão: completa o checklist inteiro como "pronto para o trabalho".
            if (!_checklistFeito &&
                (_manager.CenarioConcluido || _manager.FaseAtual == NR10Phase.Concluido))
            {
                _checklistFeito = true;
                StartCoroutine(CompletarChecklist());
            }
        }

        private Transform AcharCheckbox(string nome)
        {
            foreach (Transform c in _checkboxes)
                if (c != null && c.name == nome) return c;
            return null;
        }

        private IEnumerator CompletarChecklist()
        {
            _checkboxes.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
            foreach (Transform box in _checkboxes)
            {
                MarcarCheckbox(box);
                yield return new WaitForSeconds(0.4f);
            }
            MostrarFeedback("Checklist completo — pronto para o trabalho!");
        }

        private void MarcarCheckbox(Transform box)
        {
            if (box == null) return;

            // Pinta o quadradinho de verde vivo.
            Renderer r = box.GetComponent<Renderer>();
            if (r != null)
            {
                Material m = r.material;
                Color v = new Color(0.15f, 0.9f, 0.25f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", v);
                if (m.HasProperty("_Color"))     m.SetColor("_Color", v);
            }

            // Adiciona um "✓" uma única vez (como filho do mesmo pai, p/ não herdar escala).
            Transform bc = box.parent;
            if (bc != null && bc.Find("Check_" + box.name) == null)
            {
                GameObject chk = new GameObject("Check_" + box.name);
                chk.transform.SetParent(bc, false);
                chk.transform.localPosition = box.localPosition + new Vector3(0f, 0f, -0.06f);
                chk.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                chk.transform.localScale    = Vector3.one * 0.03f;
                TextMesh tm = chk.AddComponent<TextMesh>();
                tm.text      = "✓"; // ✓
                tm.fontSize  = 90;
                tm.alignment = TextAlignment.Center;
                tm.anchor    = TextAnchor.MiddleCenter;
                tm.color     = Color.white;
            }
        }

        // ─── HUD + reticulo (OnGUI) ──────────────────────────────────────────────
        private void OnGUI()
        {
            if (_manager == null) return;
            GarantirEstilos();

            // Painel de status
            GUILayout.BeginArea(new Rect(16, 16, 470, 230), GUI.skin.box);
            GUILayout.Label("NR-10 / EPI — SIMULADOR VR", _sTitulo);
            GUILayout.Label($"Fase: {NomeFase(_manager.FaseAtual)}", _sTexto);
            GUILayout.Label($"Pontuação: {_manager.GetPontuacaoLocal()} pts", _sTexto);

            int total  = _manager.TotalEPIsObrigatorios();
            float prog = _manager.GetProgressoFase();
            GUILayout.Label($"Progresso da fase: {Mathf.RoundToInt(prog * total)}/{total}", _sTexto);

            GUILayout.Space(4);
            GUILayout.Label(InstrucaoFase(_manager.FaseAtual), _sTexto);

            if (Time.unscaledTime < _feedbackAte && !string.IsNullOrEmpty(_feedback))
                GUILayout.Label("► " + _feedback, _sFeedback);
            GUILayout.EndArea();

            // Controles
            GUILayout.BeginArea(new Rect(16, Screen.height - 56, 700, 48), GUI.skin.box);
            GUILayout.Label("WASD: andar   •   Mouse: olhar   •   Mire num EPI por ~1s para interagir   •   ESC: liberar mouse", _sTexto);
            GUILayout.EndArea();

            // Retículo central
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Label(new Rect(cx - 10, cy - 14, 20, 28), "+", _sCentro);

            // Indicador de progresso da mira
            if (_alvo != null && _mira > 0f)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(_mira / tempoMira) * 100f);
                GUI.Label(new Rect(cx - 60, cy + 16, 120, 24), $"Interagindo... {pct}%", _sCentro);
            }
        }

        private static string NomeFase(NR10Phase f) => f switch
        {
            NR10Phase.Introducao       => "Introdução",
            NR10Phase.IdentificacaoEPI => "Identificação dos EPIs",
            NR10Phase.VerificacaoEPI   => "Verificação dos EPIs",
            NR10Phase.EquipamentoEPI   => "Equipar os EPIs",
            NR10Phase.ChecklistFinal   => "Checklist Final",
            NR10Phase.Concluido        => "Concluído!",
            _                          => f.ToString()
        };

        private static string InstrucaoFase(NR10Phase f) => f switch
        {
            NR10Phase.Introducao       => "Preparando o cenário...",
            NR10Phase.IdentificacaoEPI => "Mire em cada EPI da bancada para IDENTIFICÁ-LO.",
            NR10Phase.VerificacaoEPI   => "Mire em cada EPI novamente para VERIFICAR seu estado.",
            NR10Phase.EquipamentoEPI   => "Mire em cada EPI para EQUIPÁ-LO.",
            NR10Phase.ChecklistFinal   => "Conferindo o checklist final...",
            NR10Phase.Concluido        => "Treinamento concluído com sucesso!",
            _                          => ""
        };

        private void GarantirEstilos()
        {
            if (_sTitulo != null) return;
            _sTitulo = new GUIStyle(GUI.skin.label)
            { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sTexto = new GUIStyle(GUI.skin.label)
            { fontSize = 15, normal = { textColor = Color.white } };
            _sFeedback = new GUIStyle(GUI.skin.label)
            { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.3f) } };
            _sCentro = new GUIStyle(GUI.skin.label)
            { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
              normal = { textColor = new Color(0.3f, 1f, 0.4f) } };
        }
    }
}
