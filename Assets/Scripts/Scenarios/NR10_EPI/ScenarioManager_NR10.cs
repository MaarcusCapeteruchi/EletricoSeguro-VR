using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace EletricoSeguro.NR10_EPI
{
    // ─── Tipos de dados ───────────────────────────────────────────────────────────

    /// <summary>Fases sequenciais do cenário NR-10/EPI.</summary>
    public enum NR10Phase
    {
        Introducao,         // briefing inicial e objetivos
        IdentificacaoEPI,   // reconhecer EPIs obrigatórios na NR-10
        VerificacaoEPI,     // inspecionar estado/validade dos EPIs
        EquipamentoEPI,     // vestir/equipar os EPIs corretamente
        ChecklistFinal,     // confirmar todos os itens de segurança
        Concluido
    }

    /// <summary>Representa um EPI individual dentro do cenário.</summary>
    [System.Serializable]
    public class EPIItem
    {
        public string   id;
        public string   nome;
        public string   descricao;
        public bool     obrigatorio  = true;
        public bool     foiIdentificado;
        public bool     foiVerificado;
        public bool     foiEquipado;
        public int      pontosPorAcao = 10;

        [Tooltip("Transform do objeto 3D correspondente na cena")]
        public Transform objeto3D;
    }

    // ─── ScenarioManager_NR10 ─────────────────────────────────────────────────────

    /// <summary>
    /// Gerencia o fluxo completo do cenário NR-10 / EPI.
    ///
    /// Responsabilidades:
    ///   - Controlar as fases (NR10Phase) em sequência
    ///   - Registrar identificação, verificação e uso dos EPIs
    ///   - Comunicar pontuação e conclusão ao GameManager
    ///   - Expor UnityEvents para integração com UI e animações VR
    /// </summary>
    public class ScenarioManager_NR10 : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("EPIs do Cenário")]
        // IMPORTANTE: os 'id' aqui DEVEM bater com os objetos da cena criados por
        // SetupNR10Scene.cs (EPI_<id>). Caso contrário o cenário não avança de fase.
        [SerializeField] private List<EPIItem> epis = new List<EPIItem>
        {
            new EPIItem { id = "luvas",              nome = "Luvas Isolantes",                pontosPorAcao = 15 },
            new EPIItem { id = "capacete",           nome = "Capacete de Segurança",          pontosPorAcao = 10 },
            new EPIItem { id = "oculos",             nome = "Óculos de Proteção",             pontosPorAcao = 10 },
            new EPIItem { id = "calcado",            nome = "Calçado de Segurança",           pontosPorAcao = 10 },
            new EPIItem { id = "cinto",              nome = "Cinto de Segurança / Talabarte", pontosPorAcao = 15 },
            new EPIItem { id = "protetor_auricular", nome = "Protetor Auricular",             pontosPorAcao = 5  },
        };

        [Header("Configuração de Pontuação")]
        [SerializeField] private int bonusChecklistCompleto = 50;
        [SerializeField] private int penalizacaoEPIErrado   = -5;

        [Header("Tempo por Fase (segundos, 0 = sem limite)")]
        [SerializeField] private float tempoFaseIdentificacao = 120f;
        [SerializeField] private float tempoFaseVerificacao   = 90f;
        [SerializeField] private float tempoFaseEquipamento   = 90f;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public NR10Phase FaseAtual       { get; private set; } = NR10Phase.Introducao;
        public bool      CenarioConcluido { get; private set; } = false;
        public float     TempoRestante   { get; private set; } = 0f;

        private int   _pontuacaoLocal   = 0;
        private float _timerFase        = 0f;
        private bool  _timerAtivo       = false;
        private Coroutine _corotinaFase;

        // ─── UnityEvents (conectáveis pelo Inspector) ─────────────────────────────

        [Header("Eventos")]
        public UnityEvent                     OnCenarioIniciado;
        public UnityEvent<NR10Phase>          OnFaseMudou;
        public UnityEvent<EPIItem>            OnEPIIdentificado;
        public UnityEvent<EPIItem>            OnEPIVerificado;
        public UnityEvent<EPIItem>            OnEPIEquipado;
        public UnityEvent<int>                OnPontuacaoAtualizada;
        public UnityEvent<string>             OnFeedbackErro;
        public UnityEvent                     OnCenarioConcluido;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Start()
        {
            IniciarCenario();
        }

        private void Update()
        {
            if (_timerAtivo && _timerFase > 0f)
            {
                _timerFase   -= Time.deltaTime;
                TempoRestante = Mathf.Max(0f, _timerFase);

                if (_timerFase <= 0f)
                    HandleTimeoutFase();
            }
        }

        // ─── Fluxo principal ──────────────────────────────────────────────────────

        public void IniciarCenario()
        {
            _pontuacaoLocal = 0;
            CenarioConcluido = false;
            FaseAtual = NR10Phase.Introducao;

            ResetarEPIs();
            OnCenarioIniciado?.Invoke();
            Debug.Log("[NR10] Cenário iniciado.");

            _corotinaFase = StartCoroutine(IniciarFase(NR10Phase.IdentificacaoEPI));
        }

        private IEnumerator IniciarFase(NR10Phase proximaFase)
        {
            yield return new WaitForSeconds(1f); // pequena pausa de transição
            MudarFase(proximaFase);
        }

        private void MudarFase(NR10Phase novaFase)
        {
            FaseAtual = novaFase;
            Debug.Log($"[NR10] Fase: {novaFase}");
            OnFaseMudou?.Invoke(novaFase);

            _timerAtivo = false;

            switch (novaFase)
            {
                case NR10Phase.IdentificacaoEPI:
                    IniciarTimer(tempoFaseIdentificacao);
                    break;
                case NR10Phase.VerificacaoEPI:
                    IniciarTimer(tempoFaseVerificacao);
                    break;
                case NR10Phase.EquipamentoEPI:
                    IniciarTimer(tempoFaseEquipamento);
                    break;
                case NR10Phase.ChecklistFinal:
                    ExecutarChecklistFinal();
                    break;
                case NR10Phase.Concluido:
                    FinalizarCenario();
                    break;
            }
        }

        // ─── Ações do jogador ─────────────────────────────────────────────────────

        /// <summary>
        /// Chamado quando o jogador interage com um objeto EPI para identificá-lo.
        /// Conectar ao evento de interação XR (SelectEntered ou similar).
        /// </summary>
        public void IdentificarEPI(string epiId)
        {
            if (FaseAtual != NR10Phase.IdentificacaoEPI) return;

            EPIItem epi = BuscarEPI(epiId);
            if (epi == null)
            {
                Debug.LogWarning($"[NR10] EPI não encontrado: {epiId}");
                return;
            }

            if (epi.foiIdentificado)
            {
                OnFeedbackErro?.Invoke($"{epi.nome} já foi identificado.");
                return;
            }

            epi.foiIdentificado = true;
            AdicionarPontos(epi.pontosPorAcao);
            OnEPIIdentificado?.Invoke(epi);
            Debug.Log($"[NR10] EPI identificado: {epi.nome}");

            if (TodosEPIsObrigatoriosIdentificados())
            {
                _corotinaFase = StartCoroutine(IniciarFase(NR10Phase.VerificacaoEPI));
            }
        }

        /// <summary>
        /// Chamado quando o jogador inspeciona/verifica o EPI (ex.: checar CA, validade).
        /// </summary>
        public void VerificarEPI(string epiId)
        {
            if (FaseAtual != NR10Phase.VerificacaoEPI) return;

            EPIItem epi = BuscarEPI(epiId);
            if (epi == null || !epi.foiIdentificado) return;

            if (epi.foiVerificado)
            {
                OnFeedbackErro?.Invoke($"{epi.nome} já foi verificado.");
                return;
            }

            epi.foiVerificado = true;
            AdicionarPontos(epi.pontosPorAcao);
            OnEPIVerificado?.Invoke(epi);
            Debug.Log($"[NR10] EPI verificado: {epi.nome}");

            if (TodosEPIsObrigatoriosVerificados())
            {
                _corotinaFase = StartCoroutine(IniciarFase(NR10Phase.EquipamentoEPI));
            }
        }

        /// <summary>
        /// Chamado quando o jogador equipa o EPI (ex.: "vestir" o objeto via grab XR).
        /// </summary>
        public void EquiparEPI(string epiId)
        {
            if (FaseAtual != NR10Phase.EquipamentoEPI) return;

            EPIItem epi = BuscarEPI(epiId);
            if (epi == null || !epi.foiVerificado) return;

            if (epi.foiEquipado)
            {
                OnFeedbackErro?.Invoke($"{epi.nome} já está equipado.");
                return;
            }

            epi.foiEquipado = true;
            AdicionarPontos(epi.pontosPorAcao);
            OnEPIEquipado?.Invoke(epi);
            Debug.Log($"[NR10] EPI equipado: {epi.nome}");

            if (TodosEPIsObrigatoriosEquipados())
            {
                _corotinaFase = StartCoroutine(IniciarFase(NR10Phase.ChecklistFinal));
            }
        }

        /// <summary>
        /// Registra um erro cometido pelo jogador (ex.: tentar trabalhar sem EPI).
        /// </summary>
        public void RegistrarErro(string descricaoErro)
        {
            AdicionarPontos(penalizacaoEPIErrado);
            OnFeedbackErro?.Invoke(descricaoErro);
            Debug.LogWarning($"[NR10] Erro: {descricaoErro} | Penalização: {penalizacaoEPIErrado} pts");
        }

        // ─── Checklist e conclusão ────────────────────────────────────────────────

        private void ExecutarChecklistFinal()
        {
            bool todosCorretos =
                TodosEPIsObrigatoriosIdentificados() &&
                TodosEPIsObrigatoriosVerificados()   &&
                TodosEPIsObrigatoriosEquipados();

            if (todosCorretos)
            {
                AdicionarPontos(bonusChecklistCompleto);
                Debug.Log($"[NR10] Checklist completo! Bônus: +{bonusChecklistCompleto} pts");
            }
            else
            {
                Debug.LogWarning("[NR10] Checklist incompleto. Verifique os EPIs.");
            }

            _corotinaFase = StartCoroutine(IniciarFase(NR10Phase.Concluido));
        }

        private void FinalizarCenario()
        {
            CenarioConcluido = true;
            _timerAtivo = false;

            Debug.Log($"[NR10] Cenário concluído. Pontuação local: {_pontuacaoLocal} pts");

            GameManager.Instance?.CompleteCurrentScenario();
            OnCenarioConcluido?.Invoke();
        }

        // ─── Timer ────────────────────────────────────────────────────────────────

        private void IniciarTimer(float segundos)
        {
            if (segundos <= 0f) return;
            _timerFase  = segundos;
            TempoRestante = segundos;
            _timerAtivo = true;
        }

        private void HandleTimeoutFase()
        {
            _timerAtivo = false;
            Debug.LogWarning($"[NR10] Tempo esgotado na fase: {FaseAtual}");
            OnFeedbackErro?.Invoke("Tempo esgotado! Avançando para próxima fase.");

            // Avança mesmo sem completar (penaliza implicitamente pela falta de pontos)
            NR10Phase proxima = FaseAtual switch
            {
                NR10Phase.IdentificacaoEPI => NR10Phase.VerificacaoEPI,
                NR10Phase.VerificacaoEPI   => NR10Phase.EquipamentoEPI,
                NR10Phase.EquipamentoEPI   => NR10Phase.ChecklistFinal,
                _                          => NR10Phase.Concluido
            };

            _corotinaFase = StartCoroutine(IniciarFase(proxima));
        }

        // ─── Pontuação ────────────────────────────────────────────────────────────

        private void AdicionarPontos(int pontos)
        {
            _pontuacaoLocal = Mathf.Max(0, _pontuacaoLocal + pontos);
            GameManager.Instance?.AddScore(pontos > 0 ? pontos : 0);
            OnPontuacaoAtualizada?.Invoke(_pontuacaoLocal);
        }

        public int GetPontuacaoLocal() => _pontuacaoLocal;

        // ─── Consultas de estado ──────────────────────────────────────────────────

        public bool TodosEPIsObrigatoriosIdentificados() =>
            epis.TrueForAll(e => !e.obrigatorio || e.foiIdentificado);

        public bool TodosEPIsObrigatoriosVerificados() =>
            epis.TrueForAll(e => !e.obrigatorio || e.foiVerificado);

        public bool TodosEPIsObrigatoriosEquipados() =>
            epis.TrueForAll(e => !e.obrigatorio || e.foiEquipado);

        public int TotalEPIsObrigatorios() =>
            epis.FindAll(e => e.obrigatorio).Count;

        public int TotalEPIsEquipados() =>
            epis.FindAll(e => e.foiEquipado).Count;

        /// <summary>Retorna o progresso da fase atual (0..1).</summary>
        public float GetProgressoFase()
        {
            return FaseAtual switch
            {
                NR10Phase.IdentificacaoEPI =>
                    (float)epis.FindAll(e => e.foiIdentificado).Count / Mathf.Max(1, TotalEPIsObrigatorios()),
                NR10Phase.VerificacaoEPI =>
                    (float)epis.FindAll(e => e.foiVerificado).Count   / Mathf.Max(1, TotalEPIsObrigatorios()),
                NR10Phase.EquipamentoEPI =>
                    (float)epis.FindAll(e => e.foiEquipado).Count     / Mathf.Max(1, TotalEPIsObrigatorios()),
                NR10Phase.Concluido => 1f,
                _                   => 0f
            };
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private EPIItem BuscarEPI(string epiId) =>
            epis.Find(e => e.id == epiId);

        private void ResetarEPIs()
        {
            foreach (EPIItem epi in epis)
            {
                epi.foiIdentificado = false;
                epi.foiVerificado   = false;
                epi.foiEquipado     = false;
            }
        }

        // ─── Debug (Editor) ───────────────────────────────────────────────────────

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void PrintStatus()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"[NR10] Fase: {FaseAtual} | Pts: {_pontuacaoLocal} | Timer: {TempoRestante:F1}s");
            foreach (EPIItem epi in epis)
            {
                char id  = epi.foiIdentificado ? 'I' : '_';
                char ver = epi.foiVerificado   ? 'V' : '_';
                char eq  = epi.foiEquipado     ? 'E' : '_';
                sb.AppendLine($"  [{id}{ver}{eq}] {epi.nome}{(epi.obrigatorio ? "" : " (opcional)")}");
            }
            Debug.Log(sb.ToString());
        }
    }
}
