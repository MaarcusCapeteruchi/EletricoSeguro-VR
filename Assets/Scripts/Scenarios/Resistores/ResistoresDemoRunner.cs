// ─────────────────────────────────────────────────────────────────────────────
// ResistoresDemoRunner.cs  —  EletricoSeguro VR
//
// Demo AUTOMÁTICA do cenário de Resistores (apresentação em Play mode, sem óculos).
// Como o cenário é didático (código de cores, multímetro, cálculo de circuitos),
// a demo se executa sozinha submetendo as respostas CORRETAS e mostrando as fases,
// fórmulas e pontuação no HUD. Você só aperta ▶ Play e narra.
//
// Não exige interação nem input — é à prova de falhas para gravar/apresentar.
// Ajuste 'delayPorAcao' no Inspector para deixar mais lento/rápido.
// ─────────────────────────────────────────────────────────────────────────────
using System.Collections;
using UnityEngine;

namespace EletricoSeguro.Resistores
{
    [AddComponentMenu("EletricoSeguro/Resistores Demo Runner")]
    public class ResistoresDemoRunner : MonoBehaviour
    {
        [Tooltip("Segundos entre cada ação automática.")]
        [SerializeField] private float delayPorAcao = 1.4f;

        // Respostas corretas (batem com os dados do ScenarioManager_Resistores).
        private static readonly (string id, float ohms)[] RESISTORES =
        {
            ("R1", 1000f), ("R2", 22000f), ("R3", 33f), ("R4", 470f)
        };
        private static readonly (string id, float ohms)[] CIRCUITOS =
        {
            ("serie_R1_R3", 1033f), ("paralelo_R1_R4", 319.7f), ("misto_R1_R3_R4", 352.7f)
        };

        private ScenarioManager_Resistores _manager;
        private string _dica = "";
        private string _feedback = "";
        private float  _feedbackAte = 0f;
        private GUIStyle _sTitulo, _sTexto, _sDica, _sFeedback;

        private void Start()
        {
            // Garante um único controlador/HUD ativo na cena (mata duplicatas e conflitos).
            if (!DemoGuard.Manter(this)) { enabled = false; return; }

            _manager = FindFirstObjectByType<ScenarioManager_Resistores>();
            if (_manager == null)
                _manager = gameObject.AddComponent<ScenarioManager_Resistores>();

            // Eventos podem vir nulos quando o manager é criado em runtime.
            if (_manager.OnFeedbackSucesso != null) _manager.OnFeedbackSucesso.AddListener(MostrarFeedback);
            if (_manager.OnFeedbackErro    != null) _manager.OnFeedbackErro.AddListener(MostrarFeedback);
            if (_manager.OnDicaExibida     != null) _manager.OnDicaExibida.AddListener(MostrarDica);

            StartCoroutine(AutoPlay());
            Debug.Log("[ResistoresDemoRunner] Demo automática iniciada.");
        }

        private IEnumerator AutoPlay()
        {
            // 1) Leitura do código de cores
            yield return EsperarFase(ResistoresPhase.LeituraCodigo);
            foreach (var (id, ohms) in RESISTORES)
            {
                _manager.SubmeterLeituraCodigo(id, ohms);
                yield return new WaitForSeconds(delayPorAcao);
            }

            // 2) Medição com multímetro
            yield return EsperarFase(ResistoresPhase.MedicaoMultimetro);
            foreach (var (id, ohms) in RESISTORES)
            {
                _manager.SubmeterMedicaoMultimetro(id, ohms);
                yield return new WaitForSeconds(delayPorAcao);
            }

            // 3) Circuito em série
            yield return EsperarFase(ResistoresPhase.CircuitoSerie);
            _manager.SubmeterCircuito(CIRCUITOS[0].id, CIRCUITOS[0].ohms);
            yield return new WaitForSeconds(delayPorAcao);

            // 4) Circuito em paralelo
            yield return EsperarFase(ResistoresPhase.CircuitoParalelo);
            _manager.SubmeterCircuito(CIRCUITOS[1].id, CIRCUITOS[1].ohms);
            yield return new WaitForSeconds(delayPorAcao);

            // 5) Circuito misto
            yield return EsperarFase(ResistoresPhase.CircuitoMisto);
            _manager.SubmeterCircuito(CIRCUITOS[2].id, CIRCUITOS[2].ohms);
            yield return new WaitForSeconds(delayPorAcao);
        }

        private IEnumerator EsperarFase(ResistoresPhase alvo)
        {
            float t = 0f;
            while (_manager != null && _manager.FaseAtual != alvo
                   && !_manager.CenarioConcluido && t < 20f)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        private void MostrarFeedback(string msg)
        {
            _feedback    = msg;
            _feedbackAte = Time.unscaledTime + 4f;
        }

        private void MostrarDica(string dica) => _dica = dica;

        // ─── HUD ─────────────────────────────────────────────────────────────────
        private void OnGUI()
        {
            if (_manager == null) return;
            GarantirEstilos();

            GUILayout.BeginArea(new Rect(16, 16, 560, 250), GUI.skin.box);
            GUILayout.Label("RESISTORES — DEMO (automática)", _sTitulo);
            GUILayout.Label($"Fase: {NomeFase(_manager.FaseAtual)}", _sTexto);
            GUILayout.Label($"Pontuação: {_manager.GetPontuacaoLocal()} pts", _sTexto);
            GUILayout.Label($"Progresso: {Mathf.RoundToInt(_manager.GetProgressoGeral() * 100f)}%", _sTexto);

            if (!string.IsNullOrEmpty(_dica))
            {
                GUILayout.Space(4);
                GUILayout.Label("💡 " + _dica, _sDica);
            }
            if (Time.unscaledTime < _feedbackAte && !string.IsNullOrEmpty(_feedback))
            {
                GUILayout.Space(4);
                GUILayout.Label("► " + _feedback, _sFeedback);
            }
            GUILayout.EndArea();
        }

        private static string NomeFase(ResistoresPhase f) => f switch
        {
            ResistoresPhase.Introducao        => "Introdução",
            ResistoresPhase.LeituraCodigo     => "1. Leitura do código de cores",
            ResistoresPhase.MedicaoMultimetro => "2. Medição com multímetro",
            ResistoresPhase.CircuitoSerie     => "3. Circuito em série",
            ResistoresPhase.CircuitoParalelo  => "4. Circuito em paralelo",
            ResistoresPhase.CircuitoMisto     => "5. Circuito misto",
            ResistoresPhase.ChecklistFinal    => "Checklist final",
            ResistoresPhase.Concluido         => "Concluído!",
            _                                 => f.ToString()
        };

        private void GarantirEstilos()
        {
            if (_sTitulo != null) return;
            _sTitulo = new GUIStyle(GUI.skin.label)
            { fontSize = 19, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sTexto = new GUIStyle(GUI.skin.label)
            { fontSize = 15, normal = { textColor = Color.white } };
            _sDica = new GUIStyle(GUI.skin.label)
            { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.6f, 0.85f, 1f) } };
            _sFeedback = new GUIStyle(GUI.skin.label)
            { fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(0.5f, 1f, 0.6f) } };
        }
    }
}
