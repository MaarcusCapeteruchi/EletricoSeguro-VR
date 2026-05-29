// ─────────────────────────────────────────────────────────────────────────────
// InstalacaoDemoRunner.cs  —  EletricoSeguro VR
//
// SIMULADOR de VR no desktop para o cenário de Instalação Elétrica (apresentação
// em Play mode, sem óculos). Igual ao NR-10: teclado + mouse + mira (gaze).
//
//   • ANDAR  : W A S D
//   • OLHAR  : mover o MOUSE
//   • INTERAGIR : MIRAR (gaze) ~1s no objeto certo da fase atual
//
// Segue a sequência de segurança do ScenarioManager_Instalacao:
//   1) Desligar disjuntor (mire no DISJUNTOR do quadro)
//   2) Verificar ausência de tensão (mire no TESTADOR_TENSAO)
//   3) Instalar condutores (mire em cada CABO: fase/neutro/terra)
//   4) Conectar terminais (mire de novo em cada CABO — conecta ao terminal certo)
//   5) Religar/testar (mire no DISJUNTOR)
//
// Simplificação de demo: na fase de terminais, o cabo é conectado já ao terminal
// CORRETO. O manager continua penalizando ações fora de ordem (ex.: religar sem
// verificar tensão), então a lição de segurança permanece.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EletricoSeguro.InstalacaoEletrica
{
    [AddComponentMenu("EletricoSeguro/Instalacao Demo Runner")]
    public class InstalacaoDemoRunner : MonoBehaviour
    {
        [Header("Movimento (andar)")]
        [SerializeField] private float velocidade = 2.5f;
        [Header("Olhar (mouse)")]
        [SerializeField] private float sensibilidade = 0.08f;
        [Header("Interação por mira (gaze)")]
        [SerializeField] private float tempoMira = 1.0f;
        [SerializeField] private float alcance   = 8f;
        [Tooltip("Lado mínimo (m) da caixa de mira invisível em cada objeto. Aumente se estiver difícil de acertar.")]
        [SerializeField] private float tamanhoMira = 0.18f;
        [Tooltip("Tamanho dos labels das ferramentas. Diminua se ficarem grandes.")]
        [SerializeField] private float tamanhoLabel = 0.011f;
        [Tooltip("Ao mirar DE NOVO no mesmo alvo, quanto mais devagar carrega (1.6 = 60% mais lento).")]
        [SerializeField] private float fatorReverso = 1.6f;

        private ScenarioManager_Instalacao _manager;
        private Camera _cam;
        private float  _yaw, _pitch;

        private readonly HashSet<string> _feitosNaFase = new HashSet<string>();
        private InstalacaoPhase _ultimaFase = InstalacaoPhase.Introducao;

        // Cabos finos/juntos: cada mira no eletroduto/cabo trata o próximo da ordem.
        private static readonly string[] ORDEM_CABOS = { "fase", "neutro", "terra" };
        private readonly HashSet<string> _cabosInstalados = new HashSet<string>();
        private readonly HashSet<string> _cabosConectados = new HashSet<string>();

        private GameObject _alvo;
        private float      _mira;
        private GameObject _alvoLocked;            // alvo travado em 100% (não recarrega enquanto olha)
        private float      _tempoAlvoAtual = 1f;   // tempo de carga do alvo atual (1ª vez normal, depois mais devagar)
        private readonly Dictionary<GameObject, int> _vezes = new Dictionary<GameObject, int>();

        // Extras: tomada + lâmpada (payoff de energização ao concluir)
        private bool     _tomadaInstalada = false;
        private bool     _energizado = false;
        private Renderer _ledTomada, _alavancaRend;
        private GameObject _lampGO;
        private Light    _lampLight;

        private string  _feedback = "";
        private float   _feedbackAte = 0f;
        private GUIStyle _sTitulo, _sTexto, _sFeedback, _sCentro;

        private void Start()
        {
            // Garante um único controlador/HUD ativo na cena (mata duplicatas e conflitos).
            if (!DemoGuard.Manter(this)) { enabled = false; return; }

            _manager = FindFirstObjectByType<ScenarioManager_Instalacao>();
            if (_manager == null)
                _manager = gameObject.AddComponent<ScenarioManager_Instalacao>();

            // Eventos podem vir nulos quando o manager é criado em runtime.
            if (_manager.OnFeedbackErro    != null) _manager.OnFeedbackErro.AddListener(MostrarFeedback);
            if (_manager.OnFeedbackSucesso != null) _manager.OnFeedbackSucesso.AddListener(MostrarFeedback);

            _cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (_cam != null)
            {
                Vector3 e = _cam.transform.eulerAngles;
                _yaw = e.y; _pitch = e.x;
            }

            // Garante collider nos objetos-alvo (para a mira).
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null || !EhAlvo(t.name)) continue;
                if (t.name.StartsWith("Cabo_"))
                    GarantirColliderNoLabel(t.gameObject, tamanhoMira); // mira no LABEL do cabo
                else
                    GarantirColliderGrande(t.gameObject, tamanhoMira);  // mira no MODELO (sem label)
            }

            // Extras (tomada/lâmpada/disjuntor) para o payoff de energização.
            GameObject tom = GameObject.Find("Tomada");
            if (tom != null)
            {
                GarantirCollider(tom);
                Transform ledT = tom.transform.Find("LED_Tomada");
                if (ledT != null) _ledTomada = ledT.GetComponent<Renderer>();
            }
            GameObject lamp = GameObject.Find("Lampada");
            if (lamp != null) { _lampLight = lamp.GetComponent<Light>(); _lampGO = lamp; }
            GameObject disj = GameObject.Find("Disj_Geral");
            if (disj != null)
            {
                Transform alav = disj.transform.Find("Alavanca");
                if (alav != null) _alavancaRend = alav.GetComponent<Renderer>();
            }

            AjustarLabels();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;

            Debug.Log("[InstalacaoDemoRunner] Simulador pronto. WASD anda, mouse olha, mire nos objetos.");
        }

        private void Update()
        {
            if (_manager == null || _cam == null) return;

            if (_manager.FaseAtual != _ultimaFase)
            {
                _ultimaFase = _manager.FaseAtual;
                _feitosNaFase.Clear();
            }

            Olhar();
            Andar();
            Mirar();

            if (!_energizado &&
                (_manager.CenarioConcluido || _manager.FaseAtual == InstalacaoPhase.Concluido))
                Energizar();
        }

        // ─── Olhar / Andar (idêntico ao NR-10) ───────────────────────────────────
        private void Olhar()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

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

        private void Andar()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            if (Mathf.Approximately(h, 0f) && Mathf.Approximately(v, 0f)) return;

            Vector3 f = _cam.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = _cam.transform.right;   r.y = 0f; r.Normalize();
            _cam.transform.position += (f * v + r * h).normalized * velocidade * Time.deltaTime;
        }

        // ─── Mira (gaze) ─────────────────────────────────────────────────────────
        private void Mirar()
        {
            GameObject go = null;
            if (Physics.Raycast(_cam.transform.position, _cam.transform.forward,
                    out RaycastHit hit, alcance, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform alvo = AcharAlvo(hit.collider.transform);
                // Só vale como alvo se for relevante para a fase atual (evita disparo aleatório).
                if (alvo != null && AlvoRelevante(alvo.name)) go = alvo.gameObject;
            }

            // Saiu do alvo travado → re-arma (a próxima mira recarrega, mais devagar).
            if (_alvoLocked != null && go != _alvoLocked) _alvoLocked = null;

            if (go == null) { _alvo = null; _mira = 0f; return; }

            // Alvo concluído: TRAVA em 100% e NÃO recarrega enquanto continuar olhando.
            if (go == _alvoLocked) { _alvo = go; _mira = _tempoAlvoAtual; return; }

            // Trocou de alvo: define o tempo de carga (1ª vez normal; repetições mais devagar).
            if (go != _alvo)
            {
                _alvo = go;
                _mira = 0f;
                int vezes = _vezes.TryGetValue(go, out int v) ? v : 0;
                _tempoAlvoAtual = Mathf.Max(0.05f, vezes == 0 ? tempoMira : tempoMira * fatorReverso);
                return;
            }

            // Carregando…
            _mira += Time.deltaTime;
            if (_mira >= _tempoAlvoAtual)
            {
                Interagir(go);
                _vezes[go] = (_vezes.TryGetValue(go, out int vv) ? vv : 0) + 1;
                _alvoLocked = go;          // trava em 100%
                _mira = _tempoAlvoAtual;
            }
        }

        private Transform AcharAlvo(Transform t)
        {
            while (t != null)
            {
                if (EhAlvo(t.name)) return t;
                t = t.parent;
            }
            return null;
        }

        // O alvo serve para a fase atual? (assim a % só enche no objeto certo)
        private bool AlvoRelevante(string nome)
        {
            InstalacaoPhase f = _manager.FaseAtual;
            if (nome.StartsWith("Disj_"))
                return f == InstalacaoPhase.DesligamentoDisjuntor || f == InstalacaoPhase.TesteCircuito;
            if (nome == "Testador_Tensao")
                return f == InstalacaoPhase.VerificacaoAusenciaTensao;
            if (nome.StartsWith("Cabo_") || nome.StartsWith("Eletroduto"))
                return f == InstalacaoPhase.InstalacaoCondutores || f == InstalacaoPhase.ConexaoTerminais;
            if (nome == "Tomada")
                return f == InstalacaoPhase.InstalacaoCondutores || f == InstalacaoPhase.ConexaoTerminais;
            return false;
        }

        private static string NomeAlvo(GameObject go)
        {
            string n = go.name;
            if (n.StartsWith("Disj_"))                                return "Disjuntor (quadro)";
            if (n == "Testador_Tensao")                               return "Testador de Tensão";
            if (n == "Tomada")                                        return "Tomada";
            if (n.StartsWith("Eletroduto") || n.StartsWith("Cabo_"))  return "Cabos (Fase/Neutro/Terra)";
            return n;
        }

        private static bool EhAlvo(string nome) =>
            nome.StartsWith("Disj_") || nome == "Testador_Tensao" || nome == "Tomada" ||
            nome.StartsWith("Eletroduto") ||
            (nome.StartsWith("Cabo_") && MapCabo(nome) != null);

        private void Interagir(GameObject go)
        {
            string nome = go.name;

            // Cabos/eletroduto: são finos e colados, então cada mira instala/conecta
            // o PRÓXIMO cabo pendente (fase → neutro → terra), sem exigir mirar num fio específico.
            if (nome.StartsWith("Cabo_") || nome.StartsWith("Eletroduto"))
            {
                if (_manager.FaseAtual == InstalacaoPhase.InstalacaoCondutores)
                {
                    string prox = ProximoCabo(_cabosInstalados);
                    if (prox != null) { _manager.InstalarCondutor(prox); _cabosInstalados.Add(prox); }
                }
                else if (_manager.FaseAtual == InstalacaoPhase.ConexaoTerminais)
                {
                    string prox = ProximoCabo(_cabosConectados);
                    if (prox != null) { _manager.ConectarTerminal(prox, prox); _cabosConectados.Add(prox); }
                }
                else
                {
                    MostrarFeedback("Os cabos são instalados após verificar a ausência de tensão.");
                }
                return;
            }

            // Demais alvos: trava por fase pra não repetir.
            // Disjuntores: todos contam como UM (evita disparar AcionarDisjuntor várias vezes).
            string chave = nome.StartsWith("Disj_") ? "DISJUNTOR" : nome;
            if (_feitosNaFase.Contains(chave)) return;
            _feitosNaFase.Add(chave);

            if (nome.StartsWith("Disj_"))
            {
                _manager.AcionarDisjuntor(); // desliga (fase 1) e religa (fase 5)
            }
            else if (nome == "Testador_Tensao")
            {
                _manager.VerificarTensao();
            }
            else if (nome == "Tomada")
            {
                if (_manager.FaseAtual == InstalacaoPhase.InstalacaoCondutores ||
                    _manager.FaseAtual == InstalacaoPhase.ConexaoTerminais)
                {
                    _tomadaInstalada = true;
                    MostrarFeedback("Tomada instalada e conectada ao circuito.");
                }
                else
                {
                    MostrarFeedback("Instale a tomada na fase de instalação dos condutores.");
                }
            }
        }

        private string ProximoCabo(HashSet<string> feitos)
        {
            foreach (string id in ORDEM_CABOS)
                if (!feitos.Contains(id)) return id;
            return null;
        }

        // Deixa os labels das ferramentas VISÍVEIS: amarelo, negrito, acima do modelo.
        private static readonly string[] FERRAMENTAS =
            { "Alicate", "Chave_Fenda", "Chave_Philips", "Testador_Tensao", "Multimetro" };

        private void AjustarLabels()
        {
            foreach (string nome in FERRAMENTAS)
            {
                GameObject obj = GameObject.Find(nome);
                if (obj == null) continue;

                foreach (TextMesh tm in obj.GetComponentsInChildren<TextMesh>(true))
                {
                    if (tm == null) continue;
                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    if (mr != null) mr.enabled = true;             // garante visível
                    tm.color     = new Color(1f, 0.85f, 0.1f);     // amarelo (contraste)
                    tm.fontStyle = FontStyle.Bold;

                    // Sobe um pouco o texto pra cima do modelo (não ficar coberto).
                    Vector3 lp = tm.transform.localPosition;
                    tm.transform.localPosition = new Vector3(lp.x, Mathf.Abs(lp.y) + 0.10f, lp.z);
                    tm.transform.localScale    = Vector3.one * tamanhoLabel;
                }
            }
        }

        // ─── Payoff: energiza o circuito ao concluir ─────────────────────────────
        private void Energizar()
        {
            _energizado = true;

            if (_lampLight != null) { _lampLight.enabled = true; _lampLight.intensity = 3.5f; }
            if (_lampGO != null)
                foreach (Renderer r in _lampGO.GetComponentsInChildren<Renderer>(true))
                    SetEmissivo(r, new Color(1f, 0.95f, 0.7f));
            if (_ledTomada != null) SetCor(_ledTomada, new Color(0.2f, 0.95f, 0.25f));
            if (_alavancaRend != null) SetCor(_alavancaRend, new Color(0.2f, 0.9f, 0.3f));

            MostrarFeedback("⚡ Circuito energizado com segurança!");
        }

        private static void SetCor(Renderer r, Color c)
        {
            Material m = r.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color"))     m.SetColor("_Color", c);
        }

        private static void SetEmissivo(Renderer r, Color c)
        {
            Material m = r.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color"))     m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2f);
            }
        }

        private static string MapCabo(string nome)
        {
            string s = nome.ToLowerInvariant();
            if (s.Contains("fase"))   return "fase";
            if (s.Contains("neutro")) return "neutro";
            if (s.Contains("terra"))  return "terra";
            return null;
        }

        private void MostrarFeedback(string msg)
        {
            _feedback    = msg;
            _feedbackAte = Time.unscaledTime + 3f;
        }

        // ─── Collider helper ─────────────────────────────────────────────────────
        private static void GarantirCollider(GameObject go)
        {
            if (go.GetComponentInChildren<Collider>() != null) return;

            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            BoxCollider bc = go.AddComponent<BoxCollider>();
            if (rs.Length == 0) return;

            Bounds wb = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) wb.Encapsulate(rs[i].bounds);

            Vector3 lossy = go.transform.lossyScale;
            bc.center = go.transform.InverseTransformPoint(wb.center);
            bc.size   = new Vector3(
                Mathf.Abs(lossy.x) > 1e-5f ? wb.size.x / Mathf.Abs(lossy.x) : wb.size.x,
                Mathf.Abs(lossy.y) > 1e-5f ? wb.size.y / Mathf.Abs(lossy.y) : wb.size.y,
                Mathf.Abs(lossy.z) > 1e-5f ? wb.size.z / Mathf.Abs(lossy.z) : wb.size.z);
        }

        private static bool EhLabel(Renderer r) =>
            r.GetComponent<TextMesh>() != null ||
            r.gameObject.name.StartsWith("Lbl") || r.gameObject.name.StartsWith("Label");

        // Caixa de mira ajustada ao MODELO (ignora labels), com lado mínimo opcional.
        private static void GarantirColliderGrande(GameObject go, float ladoMin)
        {
            BoxCollider bc = go.AddComponent<BoxCollider>();

            Bounds wb = default; bool achou = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (r == null || EhLabel(r)) continue;   // ignora textos/labels na medida
                if (!achou) { wb = r.bounds; achou = true; }
                else wb.Encapsulate(r.bounds);
            }
            if (!achou) { bc.size = Vector3.one * ladoMin; return; }

            Vector3 lossy = go.transform.lossyScale;
            float ax = Mathf.Abs(lossy.x) > 1e-5f ? Mathf.Abs(lossy.x) : 1f;
            float ay = Mathf.Abs(lossy.y) > 1e-5f ? Mathf.Abs(lossy.y) : 1f;
            float az = Mathf.Abs(lossy.z) > 1e-5f ? Mathf.Abs(lossy.z) : 1f;

            bc.center = go.transform.InverseTransformPoint(wb.center);
            bc.size   = new Vector3(
                Mathf.Max(wb.size.x, ladoMin) / ax,
                Mathf.Max(wb.size.y, ladoMin) / ay,
                Mathf.Max(wb.size.z, ladoMin) / az);
        }

        // Caixa de mira NA POSIÇÃO DO LABEL (texto) — usada nos cabos (o texto é o
        // ponto visível e fácil de mirar). Cubo de lado 'ladoMin'.
        private static void GarantirColliderNoLabel(GameObject go, float ladoMin)
        {
            BoxCollider bc = go.AddComponent<BoxCollider>();
            TextMesh lbl = go.GetComponentInChildren<TextMesh>(true);

            Vector3 alvoMundo = lbl != null ? lbl.transform.position : go.transform.position;
            Vector3 lossy = go.transform.lossyScale;
            float ax = Mathf.Abs(lossy.x) > 1e-5f ? Mathf.Abs(lossy.x) : 1f;
            float ay = Mathf.Abs(lossy.y) > 1e-5f ? Mathf.Abs(lossy.y) : 1f;
            float az = Mathf.Abs(lossy.z) > 1e-5f ? Mathf.Abs(lossy.z) : 1f;

            bc.center = go.transform.InverseTransformPoint(alvoMundo);
            bc.size   = new Vector3(ladoMin / ax, ladoMin / ay, ladoMin / az);
        }

        // ─── HUD ─────────────────────────────────────────────────────────────────
        private void OnGUI()
        {
            if (_manager == null) return;
            GarantirEstilos();

            GUILayout.BeginArea(new Rect(16, 16, 520, 250), GUI.skin.box);
            GUILayout.Label("INSTALAÇÃO ELÉTRICA — SIMULADOR VR", _sTitulo);
            GUILayout.Label($"Etapa: {NomeFase(_manager.FaseAtual)}", _sTexto);
            GUILayout.Label($"Pontuação: {_manager.GetPontuacaoLocal()} pts", _sTexto);
            GUILayout.Label($"Progresso: {Mathf.RoundToInt(_manager.GetProgressoGeral() * 100f)}%", _sTexto);
            GUILayout.Label($"Tomada: {(_tomadaInstalada ? "instalada ✓" : "pendente")}", _sTexto);
            GUILayout.Space(4);
            GUILayout.Label(InstrucaoFase(_manager.FaseAtual), _sTexto);
            if (Time.unscaledTime < _feedbackAte && !string.IsNullOrEmpty(_feedback))
                GUILayout.Label("► " + _feedback, _sFeedback);
            if (_energizado)
                GUILayout.Label("⚡ Circuito energizado com segurança ✓", _sFeedback);
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(16, Screen.height - 56, 760, 48), GUI.skin.box);
            GUILayout.Label("WASD: andar  •  Mouse: olhar  •  Mire ~1s no objeto da etapa  •  ESC: liberar mouse", _sTexto);
            GUILayout.EndArea();

            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            bool emAlvo = _alvo != null;
            // Retículo: cinza quando não há alvo válido, verde quando há.
            _sCentro.normal.textColor = emAlvo ? new Color(0.3f, 1f, 0.4f) : new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(cx - 12, cy - 16, 24, 32), "+", _sCentro);
            if (emAlvo)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(_mira / Mathf.Max(0.0001f, _tempoAlvoAtual)) * 100f);
                string sufixo = (_alvo == _alvoLocked) ? "  ✓" : $"   {pct}%";
                GUI.Label(new Rect(cx - 170, cy + 18, 340, 26), $"{NomeAlvo(_alvo)}{sufixo}", _sCentro);
            }
        }

        private static string NomeFase(InstalacaoPhase f) => f switch
        {
            InstalacaoPhase.Introducao                => "Introdução",
            InstalacaoPhase.DesligamentoDisjuntor     => "1. Desligar o disjuntor",
            InstalacaoPhase.VerificacaoAusenciaTensao => "2. Verificar ausência de tensão",
            InstalacaoPhase.InstalacaoCondutores      => "3. Instalar condutores",
            InstalacaoPhase.ConexaoTerminais          => "4. Conectar terminais",
            InstalacaoPhase.TesteCircuito             => "5. Religar e testar",
            InstalacaoPhase.ChecklistFinal            => "Checklist final",
            InstalacaoPhase.Concluido                 => "Concluído!",
            _                                         => f.ToString()
        };

        private static string InstrucaoFase(InstalacaoPhase f) => f switch
        {
            InstalacaoPhase.Introducao                => "Preparando o cenário...",
            InstalacaoPhase.DesligamentoDisjuntor     => "Mire no DISJUNTOR (quadro elétrico) para desligá-lo.",
            InstalacaoPhase.VerificacaoAusenciaTensao => "Mire no TESTADOR DE TENSÃO para confirmar ausência de energia.",
            InstalacaoPhase.InstalacaoCondutores      => "Mire no ELETRODUTO/CABOS (abaixo do quadro) e na TOMADA. Cada mira instala um cabo.",
            InstalacaoPhase.ConexaoTerminais          => "Mire de novo no ELETRODUTO/CABOS — cada mira conecta um cabo ao terminal.",
            InstalacaoPhase.TesteCircuito             => "Mire no DISJUNTOR para religar e testar o circuito.",
            InstalacaoPhase.ChecklistFinal            => "Conferindo o procedimento...",
            InstalacaoPhase.Concluido                 => "Instalação concluída com segurança!",
            _                                         => ""
        };

        private void GarantirEstilos()
        {
            if (_sTitulo != null) return;
            _sTitulo = new GUIStyle(GUI.skin.label)
            { fontSize = 19, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sTexto = new GUIStyle(GUI.skin.label)
            { fontSize = 15, normal = { textColor = Color.white } };
            _sFeedback = new GUIStyle(GUI.skin.label)
            { fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(1f, 0.85f, 0.3f) } };
            _sCentro = new GUIStyle(GUI.skin.label)
            { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
              normal = { textColor = new Color(0.3f, 1f, 0.4f) } };
        }
    }
}
