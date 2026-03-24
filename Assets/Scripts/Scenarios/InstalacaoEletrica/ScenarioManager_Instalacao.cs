using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace EletricoSeguro.InstalacaoEletrica
{
    // ─── Tipos de dados ───────────────────────────────────────────────────────────

    /// <summary>Fases sequenciais do cenário de Instalação Elétrica.</summary>
    public enum InstalacaoPhase
    {
        Introducao,             // briefing e objetivos
        DesligamentoDisjuntor,  // desligar o disjuntor antes de qualquer intervenção
        VerificacaoAusenciaTensao, // testar ausência de tensão com multímetro/detector
        InstalacaoCondutores,   // passar e conectar os cabos corretamente
        ConexaoTerminais,       // apertar os terminais respeitando cores e normas
        TesteCircuito,          // religar e verificar funcionamento
        ChecklistFinal,         // revisão geral de segurança
        Concluido
    }

    /// <summary>Resultado de uma etapa de instalação.</summary>
    public enum ResultadoEtapa
    {
        NaoRealizada,
        Correta,
        Incorreta
    }

    /// <summary>Representa uma etapa individual do processo de instalação.</summary>
    [System.Serializable]
    public class EtapaInstalacao
    {
        public string        id;
        public string        nome;
        public string        instrucao;
        public bool          obrigatoria    = true;
        public int           pontosCertos   = 20;
        public int           pontosErrado   = -10;
        public ResultadoEtapa resultado     = ResultadoEtapa.NaoRealizada;

        [Tooltip("Transform do objeto 3D associado a esta etapa")]
        public Transform objeto3D;
    }

    /// <summary>Representa um condutor/cabo com suas propriedades.</summary>
    [System.Serializable]
    public class Condutor
    {
        public string id;
        public string nome;
        public string corEsperada;      // ex: "amarelo-verde", "azul", "preto"
        public string terminalDestino;  // ex: "fase", "neutro", "terra"
        public bool   foiConectado;
        public bool   conexaoCorreta;
        public int    pontosPorConexao  = 15;

        [Tooltip("Transform do objeto cabo na cena")]
        public Transform objeto3D;
    }

    // ─── ScenarioManager_Instalacao ───────────────────────────────────────────────

    /// <summary>
    /// Gerencia o fluxo completo do cenário de Instalação Elétrica.
    ///
    /// Responsabilidades:
    ///   - Controlar as fases em sequência obrigatória (segurança em primeiro lugar)
    ///   - Validar procedimentos: desligamento, ausência de tensão, conexão de condutores
    ///   - Penalizar pulos de etapa ou conexões erradas
    ///   - Comunicar pontuação e conclusão ao GameManager
    ///   - Expor UnityEvents para UI e animações VR
    /// </summary>
    public class ScenarioManager_Instalacao : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Etapas da Instalação")]
        [SerializeField] private List<EtapaInstalacao> etapas = new List<EtapaInstalacao>
        {
            new EtapaInstalacao { id = "desligar_disjuntor",    nome = "Desligar o Disjuntor",           instrucao = "Localize e desligue o disjuntor correspondente ao circuito.", pontosCertos = 20 },
            new EtapaInstalacao { id = "verificar_tensao",      nome = "Verificar Ausência de Tensão",   instrucao = "Use o detector de tensão para confirmar que não há energia no circuito.", pontosCertos = 25 },
            new EtapaInstalacao { id = "instalar_condutores",   nome = "Instalar Condutores",            instrucao = "Passe os cabos pelo eletroduto respeitando a bitola correta.", pontosCertos = 20 },
            new EtapaInstalacao { id = "conectar_terminais",    nome = "Conectar Terminais",             instrucao = "Conecte os terminais respeitando as cores: fase/neutro/terra.", pontosCertos = 20 },
            new EtapaInstalacao { id = "teste_circuito",        nome = "Testar o Circuito",              instrucao = "Religue o disjuntor e verifique o funcionamento correto.", pontosCertos = 15 },
        };

        [Header("Condutores do Circuito")]
        [SerializeField] private List<Condutor> condutores = new List<Condutor>
        {
            new Condutor { id = "fase",   nome = "Condutor de Fase",   corEsperada = "preto",          terminalDestino = "fase",   pontosPorConexao = 15 },
            new Condutor { id = "neutro", nome = "Condutor Neutro",    corEsperada = "azul",           terminalDestino = "neutro", pontosPorConexao = 15 },
            new Condutor { id = "terra",  nome = "Condutor de Terra",  corEsperada = "amarelo-verde",  terminalDestino = "terra",  pontosPorConexao = 20 },
        };

        [Header("Configuração de Pontuação")]
        [SerializeField] private int bonusOrdemCorreta        = 30;
        [SerializeField] private int penalizacaoOrdemErrada   = -20;
        [SerializeField] private int penalizacaoSemDesligar   = -30;
        [SerializeField] private int bonusChecklistCompleto   = 50;

        [Header("Tempo por Fase (segundos, 0 = sem limite)")]
        [SerializeField] private float tempoDesligamento      = 60f;
        [SerializeField] private float tempoVerificacaoTensao = 90f;
        [SerializeField] private float tempoInstalacao        = 180f;
        [SerializeField] private float tempoConexao           = 150f;
        [SerializeField] private float tempoTeste             = 60f;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public InstalacaoPhase FaseAtual       { get; private set; } = InstalacaoPhase.Introducao;
        public bool            CenarioConcluido { get; private set; } = false;
        public float           TempoRestante   { get; private set; } = 0f;

        private bool  _disjuntorDesligado      = false;
        private bool  _ausenciaTensaoConfirmada = false;
        private bool  _disjuntorReligado       = false;
        private int   _pontuacaoLocal           = 0;
        private float _timerFase                = 0f;
        private bool  _timerAtivo               = false;
        private Coroutine _corotinaFase;

        // ─── UnityEvents (conectáveis pelo Inspector) ─────────────────────────────

        [Header("Eventos")]
        public UnityEvent                          OnCenarioIniciado;
        public UnityEvent<InstalacaoPhase>         OnFaseMudou;
        public UnityEvent<EtapaInstalacao, bool>   OnEtapaConcluida;    // etapa, sucesso
        public UnityEvent<Condutor, bool>          OnCondutorConectado; // condutor, correto
        public UnityEvent<int>                     OnPontuacaoAtualizada;
        public UnityEvent<string>                  OnFeedbackErro;
        public UnityEvent<string>                  OnFeedbackSucesso;
        public UnityEvent                          OnCenarioConcluido;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Start()
        {
            IniciarCenario();
        }

        private void Update()
        {
            if (_timerAtivo && _timerFase > 0f)
            {
                _timerFase    -= Time.deltaTime;
                TempoRestante  = Mathf.Max(0f, _timerFase);

                if (_timerFase <= 0f)
                    HandleTimeoutFase();
            }
        }

        // ─── Fluxo principal ──────────────────────────────────────────────────────

        public void IniciarCenario()
        {
            _pontuacaoLocal          = 0;
            CenarioConcluido         = false;
            _disjuntorDesligado      = false;
            _ausenciaTensaoConfirmada = false;
            _disjuntorReligado       = false;
            FaseAtual                = InstalacaoPhase.Introducao;

            ResetarEtapas();
            ResetarCondutores();
            OnCenarioIniciado?.Invoke();
            Debug.Log("[Instalacao] Cenário iniciado.");

            _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.DesligamentoDisjuntor));
        }

        private IEnumerator TransicaoFase(InstalacaoPhase proxima)
        {
            yield return new WaitForSeconds(1f);
            MudarFase(proxima);
        }

        private void MudarFase(InstalacaoPhase novaFase)
        {
            FaseAtual   = novaFase;
            _timerAtivo = false;
            Debug.Log($"[Instalacao] Fase: {novaFase}");
            OnFaseMudou?.Invoke(novaFase);

            switch (novaFase)
            {
                case InstalacaoPhase.DesligamentoDisjuntor:
                    IniciarTimer(tempoDesligamento);
                    break;
                case InstalacaoPhase.VerificacaoAusenciaTensao:
                    IniciarTimer(tempoVerificacaoTensao);
                    break;
                case InstalacaoPhase.InstalacaoCondutores:
                    IniciarTimer(tempoInstalacao);
                    break;
                case InstalacaoPhase.ConexaoTerminais:
                    IniciarTimer(tempoConexao);
                    break;
                case InstalacaoPhase.TesteCircuito:
                    IniciarTimer(tempoTeste);
                    break;
                case InstalacaoPhase.ChecklistFinal:
                    ExecutarChecklistFinal();
                    break;
                case InstalacaoPhase.Concluido:
                    FinalizarCenario();
                    break;
            }
        }

        // ─── Ações do jogador ─────────────────────────────────────────────────────

        /// <summary>
        /// Jogador aciona o disjuntor.
        /// Conectar ao SelectEntered do interator XR no objeto disjuntor.
        /// </summary>
        public void AcionarDisjuntor()
        {
            if (FaseAtual == InstalacaoPhase.DesligamentoDisjuntor)
            {
                _disjuntorDesligado = true;
                ConcluirEtapa("desligar_disjuntor", sucesso: true);
                OnFeedbackSucesso?.Invoke("Disjuntor desligado corretamente.");
                _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.VerificacaoAusenciaTensao));
            }
            else if (FaseAtual == InstalacaoPhase.TesteCircuito)
            {
                if (!_ausenciaTensaoConfirmada)
                {
                    // tentou religar sem ter verificado ausência de tensão antes
                    AdicionarPontos(penalizacaoSemDesligar);
                    OnFeedbackErro?.Invoke("PERIGO! Nunca religue sem antes verificar a ausência de tensão.");
                    return;
                }

                _disjuntorReligado = true;
                ConcluirEtapa("teste_circuito", sucesso: true);
                OnFeedbackSucesso?.Invoke("Disjuntor religado. Verifique o funcionamento do circuito.");
                _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.ChecklistFinal));
            }
            else
            {
                // tentou acionar o disjuntor fora de ordem
                AdicionarPontos(penalizacaoOrdemErrada);
                OnFeedbackErro?.Invoke("Ação fora de ordem! Siga o procedimento correto.");
            }
        }

        /// <summary>
        /// Jogador usa o detector/multímetro para verificar ausência de tensão.
        /// Conectar ao SelectEntered no objeto detector de tensão.
        /// </summary>
        public void VerificarTensao()
        {
            if (FaseAtual != InstalacaoPhase.VerificacaoAusenciaTensao)
            {
                if (!_disjuntorDesligado)
                {
                    AdicionarPontos(penalizacaoSemDesligar);
                    OnFeedbackErro?.Invoke("PERIGO! Desligue o disjuntor antes de verificar a tensão.");
                }
                return;
            }

            _ausenciaTensaoConfirmada = true;
            ConcluirEtapa("verificar_tensao", sucesso: true);
            OnFeedbackSucesso?.Invoke("Ausência de tensão confirmada. Seguro para prosseguir.");
            _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.InstalacaoCondutores));
        }

        /// <summary>
        /// Jogador passa um condutor pelo eletroduto.
        /// Conectar ao SelectEntered no objeto cabo correspondente.
        /// </summary>
        public void InstalarCondutor(string condutorId)
        {
            if (FaseAtual != InstalacaoPhase.InstalacaoCondutores)
            {
                OnFeedbackErro?.Invoke("Instale os condutores apenas após verificar a ausência de tensão.");
                return;
            }

            Condutor condutor = BuscarCondutor(condutorId);
            if (condutor == null)
            {
                Debug.LogWarning($"[Instalacao] Condutor não encontrado: {condutorId}");
                return;
            }

            if (condutor.foiConectado)
            {
                OnFeedbackErro?.Invoke($"{condutor.nome} já foi instalado.");
                return;
            }

            // Instalar cabo (sem verificar terminal ainda, isso é feito na próxima fase)
            condutor.foiConectado = true;
            AdicionarPontos(condutor.pontosPorConexao / 2); // metade dos pontos na instalação
            OnFeedbackSucesso?.Invoke($"{condutor.nome} instalado no eletroduto.");
            Debug.Log($"[Instalacao] Condutor instalado: {condutor.nome}");

            if (TodosCondutoresInstalados())
            {
                ConcluirEtapa("instalar_condutores", sucesso: true);
                _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.ConexaoTerminais));
            }
        }

        /// <summary>
        /// Jogador conecta um condutor a um terminal específico.
        /// Parâmetros: id do condutor e id do terminal onde foi conectado.
        /// Conectar ao evento de snap/encaixe no objeto terminal XR.
        /// </summary>
        public void ConectarTerminal(string condutorId, string terminalConectado)
        {
            if (FaseAtual != InstalacaoPhase.ConexaoTerminais)
            {
                OnFeedbackErro?.Invoke("Conecte os terminais apenas após instalar os condutores.");
                return;
            }

            Condutor condutor = BuscarCondutor(condutorId);
            if (condutor == null) return;

            bool conexaoCorreta = terminalConectado == condutor.terminalDestino;
            condutor.conexaoCorreta = conexaoCorreta;

            if (conexaoCorreta)
            {
                AdicionarPontos(condutor.pontosPorConexao);
                OnFeedbackSucesso?.Invoke($"{condutor.nome} conectado corretamente ao terminal {terminalConectado}.");
                Debug.Log($"[Instalacao] Terminal correto: {condutor.nome} → {terminalConectado}");
            }
            else
            {
                AdicionarPontos(condutor.pontosPorConexao / -2);
                OnFeedbackErro?.Invoke(
                    $"Conexão incorreta! {condutor.nome} (cor: {condutor.corEsperada}) " +
                    $"deve ir ao terminal '{condutor.terminalDestino}', não '{terminalConectado}'."
                );
                Debug.LogWarning($"[Instalacao] Terminal errado: {condutor.nome} → esperado {condutor.terminalDestino}, recebeu {terminalConectado}");
            }

            OnCondutorConectado?.Invoke(condutor, conexaoCorreta);

            if (TodosTerminaisConectados())
            {
                ConcluirEtapa("conectar_terminais", sucesso: TodosTerminaisCorretos());
                _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.TesteCircuito));
            }
        }

        /// <summary>
        /// Registra um erro genérico (ex.: toque em componente energizado, EPI ausente).
        /// </summary>
        public void RegistrarErro(string descricao, int penalizacao = -10)
        {
            AdicionarPontos(penalizacao);
            OnFeedbackErro?.Invoke(descricao);
            Debug.LogWarning($"[Instalacao] Erro: {descricao}");
        }

        // ─── Checklist e conclusão ────────────────────────────────────────────────

        private void ExecutarChecklistFinal()
        {
            bool ordemSeguida       = _disjuntorDesligado && _ausenciaTensaoConfirmada && _disjuntorReligado;
            bool condutoresCorretos = TodosTerminaisCorretos();

            if (ordemSeguida && condutoresCorretos)
            {
                AdicionarPontos(bonusChecklistCompleto);
                OnFeedbackSucesso?.Invoke($"Instalação perfeita! Bônus: +{bonusChecklistCompleto} pts");
            }
            else
            {
                if (!ordemSeguida)
                    OnFeedbackErro?.Invoke("Procedimento de segurança não foi seguido corretamente.");
                if (!condutoresCorretos)
                    OnFeedbackErro?.Invoke("Há condutores conectados de forma incorreta.");
            }

            _corotinaFase = StartCoroutine(TransicaoFase(InstalacaoPhase.Concluido));
        }

        private void FinalizarCenario()
        {
            CenarioConcluido = true;
            _timerAtivo      = false;

            Debug.Log($"[Instalacao] Cenário concluído. Pontuação local: {_pontuacaoLocal} pts");

            GameManager.Instance?.CompleteCurrentScenario();
            OnCenarioConcluido?.Invoke();
        }

        // ─── Timer ────────────────────────────────────────────────────────────────

        private void IniciarTimer(float segundos)
        {
            if (segundos <= 0f) return;
            _timerFase    = segundos;
            TempoRestante = segundos;
            _timerAtivo   = true;
        }

        private void HandleTimeoutFase()
        {
            _timerAtivo = false;
            Debug.LogWarning($"[Instalacao] Tempo esgotado na fase: {FaseAtual}");
            OnFeedbackErro?.Invoke("Tempo esgotado! Avançando para a próxima etapa.");

            InstalacaoPhase proxima = FaseAtual switch
            {
                InstalacaoPhase.DesligamentoDisjuntor      => InstalacaoPhase.VerificacaoAusenciaTensao,
                InstalacaoPhase.VerificacaoAusenciaTensao  => InstalacaoPhase.InstalacaoCondutores,
                InstalacaoPhase.InstalacaoCondutores       => InstalacaoPhase.ConexaoTerminais,
                InstalacaoPhase.ConexaoTerminais           => InstalacaoPhase.TesteCircuito,
                InstalacaoPhase.TesteCircuito              => InstalacaoPhase.ChecklistFinal,
                _                                          => InstalacaoPhase.Concluido
            };

            _corotinaFase = StartCoroutine(TransicaoFase(proxima));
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

        private void ConcluirEtapa(string etapaId, bool sucesso)
        {
            EtapaInstalacao etapa = etapas.Find(e => e.id == etapaId);
            if (etapa == null) return;

            etapa.resultado = sucesso ? ResultadoEtapa.Correta : ResultadoEtapa.Incorreta;
            int pts = sucesso ? etapa.pontosCertos : etapa.pontosErrado;
            AdicionarPontos(pts);

            if (sucesso)
                AdicionarPontos(bonusOrdemCorreta);

            OnEtapaConcluida?.Invoke(etapa, sucesso);
        }

        public bool TodosCondutoresInstalados() =>
            condutores.TrueForAll(c => c.foiConectado);

        public bool TodosTerminaisConectados() =>
            condutores.TrueForAll(c => c.foiConectado);

        public bool TodosTerminaisCorretos() =>
            condutores.TrueForAll(c => c.conexaoCorreta);

        public int TotalCondutoresCorretos() =>
            condutores.FindAll(c => c.conexaoCorreta).Count;

        /// <summary>Progresso geral do cenário (0..1) baseado em etapas concluídas.</summary>
        public float GetProgressoGeral()
        {
            int concluidas = etapas.FindAll(e => e.resultado != ResultadoEtapa.NaoRealizada).Count;
            return (float)concluidas / Mathf.Max(1, etapas.Count);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private Condutor BuscarCondutor(string condutorId) =>
            condutores.Find(c => c.id == condutorId);

        private void ResetarEtapas()
        {
            foreach (EtapaInstalacao etapa in etapas)
                etapa.resultado = ResultadoEtapa.NaoRealizada;
        }

        private void ResetarCondutores()
        {
            foreach (Condutor c in condutores)
            {
                c.foiConectado  = false;
                c.conexaoCorreta = false;
            }
        }

        // ─── Debug (Editor) ───────────────────────────────────────────────────────

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void PrintStatus()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Instalacao] Fase: {FaseAtual} | Pts: {_pontuacaoLocal} | Timer: {TempoRestante:F1}s");
            sb.AppendLine($"  Disjuntor desligado     : {_disjuntorDesligado}");
            sb.AppendLine($"  Ausência tensão confirm.: {_ausenciaTensaoConfirmada}");
            sb.AppendLine($"  Disjuntor religado      : {_disjuntorReligado}");
            sb.AppendLine("  Etapas:");
            foreach (EtapaInstalacao e in etapas)
                sb.AppendLine($"    [{e.resultado}] {e.nome}");
            sb.AppendLine("  Condutores:");
            foreach (Condutor c in condutores)
            {
                string status = !c.foiConectado ? "não instalado" :
                                c.conexaoCorreta ? "correto" : "ERRADO";
                sb.AppendLine($"    {c.nome} ({c.corEsperada}) → {status}");
            }
            Debug.Log(sb.ToString());
        }
    }
}
