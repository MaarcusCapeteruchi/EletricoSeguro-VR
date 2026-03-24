using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using EletricoSeguro.InstalacaoEletrica;

namespace EletricoSeguro.UI
{
    // ─── Linha de etapa ───────────────────────────────────────────────────────────

    /// <summary>Dados de UI para uma linha de etapa do checklist de instalação.</summary>
    [System.Serializable]
    public class LinhaEtapaInstalacao
    {
        [Tooltip("ID da etapa — deve coincidir com EtapaInstalacao.id")]
        public string etapaId;

        [Header("Textos")]
        public TMP_Text txtNumero;   // "1", "2", ...
        public TMP_Text txtNome;
        public TMP_Text txtStatus;   // "Pendente / Correto / Incorreto"

        [Header("Ícone de Resultado")]
        public Image iconeStatus;    // sprite muda conforme ResultadoEtapa

        [Header("Linha de Fundo")]
        public Image imgFundo;

        [Header("Animação")]
        public Animator animLinha;   // trigger "Marcar" ao concluir
    }

    // ─── Linha de condutor ────────────────────────────────────────────────────────

    /// <summary>Dados de UI para uma linha de condutor (fase/neutro/terra).</summary>
    [System.Serializable]
    public class LinhaCondutorUI
    {
        [Tooltip("ID do condutor — deve coincidir com Condutor.id")]
        public string condutorId;

        [Header("Textos")]
        public TMP_Text txtNome;
        public TMP_Text txtTerminal;   // terminal esperado
        public TMP_Text txtStatus;     // "Não instalado / Instalado / Correto / ERRADO"

        [Header("Visual do Cabo")]
        [Tooltip("Image que recebe a cor do isolamento do condutor")]
        public Image    imgCorCabo;

        [Header("Ícone de Resultado")]
        public Image    iconeResultado;

        [Header("Linha de Fundo")]
        public Image    imgFundo;
    }

    // ─── InstalacaoEletricaChecklistUI ────────────────────────────────────────────

    /// <summary>
    /// UI de acompanhamento e conclusão do cenário de Instalação Elétrica.
    ///
    /// Responsabilidades:
    ///   - Conectar aos UnityEvents do ScenarioManager_Instalacao
    ///   - Exibir uma linha por etapa com status (pendente / correto / incorreto)
    ///   - Exibir seção de condutores com cor do isolamento e terminal esperado
    ///   - Indicar visualmente se a ordem de procedimento foi respeitada
    ///   - Mostrar log de erros cometidos (alertas de segurança)
    ///   - Revelar painel de resumo na fase ChecklistFinal
    ///   - Exibir painel de conclusão com pontuação, tempo e estrelas
    /// </summary>
    public class InstalacaoEletricaChecklistUI : MonoBehaviour
    {
        // ─── ScenarioManager ──────────────────────────────────────────────────────

        [Header("ScenarioManager")]
        [SerializeField] private ScenarioManager_Instalacao scenarioManager;

        // ─── Painel principal ─────────────────────────────────────────────────────

        [Header("Painel Principal")]
        [SerializeField] private GameObject painelRaiz;
        [SerializeField] private Animator   animPainel;
        [SerializeField] private Button     btnFechar;
        [SerializeField] private Button     btnDica;

        // ─── Cabeçalho ────────────────────────────────────────────────────────────

        [Header("Cabeçalho")]
        [SerializeField] private TMP_Text txtFaseAtual;       // "FASE: Verificação de Tensão"
        [SerializeField] private TMP_Text txtInstrucao;       // instrução da etapa corrente
        [SerializeField] private TMP_Text txtProgresso;       // "2 / 5 etapas"
        [SerializeField] private Slider   sliderProgresso;
        [SerializeField] private TMP_Text txtPontuacao;
        [SerializeField] private TMP_Text txtTimer;
        [SerializeField] private Image    imgTimerFundo;

        [SerializeField] private Color corTimerNormal  = Color.white;
        [SerializeField] private Color corTimerAlerta  = new Color(1f, 0.6f, 0f);
        [SerializeField] private Color corTimerCritico = Color.red;

        // ─── Indicador de ordem de procedimento ──────────────────────────────────

        [Header("Indicador de Ordem")]
        [Tooltip("Painel que indica se a ordem de segurança está sendo respeitada")]
        [SerializeField] private GameObject painelOrdemCorreta;
        [SerializeField] private GameObject painelOrdemErrada;
        [SerializeField] private TMP_Text   txtAlertaOrdem;

        // ─── Lista de etapas ──────────────────────────────────────────────────────

        [Header("Lista de Etapas")]
        [SerializeField] private ScrollRect scrollEtapas;
        [SerializeField] private Transform  conteudoEtapas;
        [SerializeField] private GameObject prefabLinhaEtapa;

        [Tooltip("Linhas pré-instanciadas no Inspector")]
        [SerializeField] private List<LinhaEtapaInstalacao> linhasEtapasFixas
            = new List<LinhaEtapaInstalacao>();

        // ─── Sprites de resultado ─────────────────────────────────────────────────

        [Header("Sprites de Resultado")]
        [SerializeField] private Sprite spritePendente;
        [SerializeField] private Sprite spriteCorreto;
        [SerializeField] private Sprite spriteIncorreto;

        // ─── Cores das etapas ─────────────────────────────────────────────────────

        [Header("Cores das Etapas")]
        [SerializeField] private Color corFundoPendente   = new Color(0.15f, 0.15f, 0.15f);
        [SerializeField] private Color corFundoCorreto    = new Color(0.1f, 0.25f, 0.1f);
        [SerializeField] private Color corFundoIncorreto  = new Color(0.25f, 0.1f, 0.1f);
        [SerializeField] private Color corFundoAtiva      = new Color(0.12f, 0.18f, 0.28f);

        // ─── Seção de condutores ──────────────────────────────────────────────────

        [Header("Seção de Condutores")]
        [SerializeField] private GameObject painelCondutores;
        [SerializeField] private List<LinhaCondutorUI> linhasCondutores
            = new List<LinhaCondutorUI>();

        // Mapeamento fixo de cor de isolamento por condutorId
        [System.Serializable]
        public struct CorCondutor { public string condutorId; public Color cor; }
        [SerializeField] private List<CorCondutor> coresCondutores = new List<CorCondutor>
        {
            new CorCondutor { condutorId = "fase",   cor = new Color(0.1f,  0.1f,  0.1f)  }, // preto
            new CorCondutor { condutorId = "neutro", cor = new Color(0.15f, 0.35f, 0.75f) }, // azul
            new CorCondutor { condutorId = "terra",  cor = new Color(0.25f, 0.65f, 0.15f) }, // amarelo-verde
        };

        // ─── Log de erros ─────────────────────────────────────────────────────────

        [Header("Log de Erros de Segurança")]
        [SerializeField] private GameObject painelLogErros;
        [SerializeField] private ScrollRect scrollLogErros;
        [SerializeField] private Transform  conteudoLogErros;
        [SerializeField] private GameObject prefabLinhaErro;   // prefab com TMP_Text
        [SerializeField] private int        maxLinhasLog = 8;

        // ─── Painel de resumo (ChecklistFinal) ───────────────────────────────────

        [Header("Painel de Resumo")]
        [SerializeField] private GameObject painelResumo;
        [SerializeField] private TMP_Text   txtResumoTitulo;
        [SerializeField] private TMP_Text   txtResumoEtapas;         // "5/5 etapas concluídas"
        [SerializeField] private TMP_Text   txtResumoCondutores;     // "3/3 condutores corretos"
        [SerializeField] private TMP_Text   txtResumoOrdem;          // "Ordem respeitada: Sim/Não"
        [SerializeField] private TMP_Text   txtResumoPontuacao;
        [SerializeField] private TMP_Text   txtResumoTempo;
        [SerializeField] private TMP_Text   txtResumoErros;
        [SerializeField] private Image      imgResumoIcone;
        [SerializeField] private Color      corResumoAprovado  = new Color(0.2f, 0.85f, 0.2f);
        [SerializeField] private Color      corResumoReprovado = new Color(0.9f, 0.2f, 0.2f);

        // ─── Painel de conclusão ──────────────────────────────────────────────────

        [Header("Painel de Conclusão")]
        [SerializeField] private GameObject painelConclusao;
        [SerializeField] private TMP_Text   txtConclusaoTitulo;
        [SerializeField] private TMP_Text   txtConclusaoPontuacao;
        [SerializeField] private TMP_Text   txtConclusaoMensagem;
        [SerializeField] private Image[]    imgEstrelas;
        [SerializeField] private Button     btnReiniciar;
        [SerializeField] private Button     btnSair;
        [SerializeField] private Sprite     spriteEstrelaCheia;
        [SerializeField] private Sprite     spriteEstrelaVazia;
        [SerializeField] private ParticleSystem particulasConclusao;

        // ─── Estado interno ───────────────────────────────────────────────────────

        private ScenarioManager_Instalacao _manager;
        private InstalacaoPhase _faseAtual     = InstalacaoPhase.Introducao;
        private int             _pontuacao     = 0;
        private float           _tempoDecorrido = 0f;
        private bool            _cronometroAtivo = false;
        private int             _erros           = 0;
        private bool            _ordemViolada    = false;

        private Dictionary<string, LinhaEtapaInstalacao> _mapaEtapas
            = new Dictionary<string, LinhaEtapaInstalacao>();
        private Dictionary<string, LinhaCondutorUI> _mapaCondutores
            = new Dictionary<string, LinhaCondutorUI>();

        private Coroutine _corTimer;
        private Coroutine _corSlider;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _manager = scenarioManager != null
                       ? scenarioManager
                       : FindFirstObjectByType<ScenarioManager_Instalacao>();

            if (_manager == null)
                Debug.LogWarning("[InstalacaoChecklistUI] ScenarioManager_Instalacao não encontrado.");
        }

        private void Start()
        {
            RegistrarEventos();
            PopularEtapas();
            PopularCondutores();

            SetPainel(painelResumo,    false);
            SetPainel(painelConclusao, false);
            SetPainel(painelOrdemCorreta, true);
            SetPainel(painelOrdemErrada,  false);
            SetPainel(painelLogErros, true);

            btnFechar?   .onClick.AddListener(FecharPainel);
            btnDica?     .onClick.AddListener(ExibirDica);
            btnReiniciar?.onClick.AddListener(() => _manager?.IniciarCenario());
            btnSair?     .onClick.AddListener(SairParaMenu);

            AtualizarCabecalho();
        }

        private void OnDestroy() => DesregistrarEventos();

        // ─── Registro de eventos ──────────────────────────────────────────────────

        private void RegistrarEventos()
        {
            if (_manager == null) return;
            _manager.OnCenarioIniciado      .AddListener(HandleCenarioIniciado);
            _manager.OnFaseMudou            .AddListener(HandleFaseMudou);
            _manager.OnEtapaConcluida       .AddListener(HandleEtapaConcluida);
            _manager.OnCondutorConectado    .AddListener(HandleCondutorConectado);
            _manager.OnPontuacaoAtualizada  .AddListener(HandlePontuacaoAtualizada);
            _manager.OnFeedbackErro         .AddListener(HandleFeedbackErro);
            _manager.OnFeedbackSucesso      .AddListener(HandleFeedbackSucesso);
            _manager.OnCenarioConcluido     .AddListener(HandleCenarioConcluido);
        }

        private void DesregistrarEventos()
        {
            if (_manager == null) return;
            _manager.OnCenarioIniciado      .RemoveListener(HandleCenarioIniciado);
            _manager.OnFaseMudou            .RemoveListener(HandleFaseMudou);
            _manager.OnEtapaConcluida       .RemoveListener(HandleEtapaConcluida);
            _manager.OnCondutorConectado    .RemoveListener(HandleCondutorConectado);
            _manager.OnPontuacaoAtualizada  .RemoveListener(HandlePontuacaoAtualizada);
            _manager.OnFeedbackErro         .RemoveListener(HandleFeedbackErro);
            _manager.OnFeedbackSucesso      .RemoveListener(HandleFeedbackSucesso);
            _manager.OnCenarioConcluido     .RemoveListener(HandleCenarioConcluido);
        }

        // ─── Handlers ─────────────────────────────────────────────────────────────

        private void HandleCenarioIniciado()
        {
            _pontuacao       = 0;
            _erros           = 0;
            _tempoDecorrido  = 0f;
            _ordemViolada    = false;
            _cronometroAtivo = true;

            ResetarTodasAsEtapas();
            ResetarCondutores();
            LimparLogErros();

            SetPainel(painelResumo,    false);
            SetPainel(painelConclusao, false);
            SetPainel(painelOrdemCorreta, true);
            SetPainel(painelOrdemErrada,  false);

            AtualizarCabecalho();
            Abrir();

            if (_corTimer != null) StopCoroutine(_corTimer);
            _corTimer = StartCoroutine(LoopCronometro());
        }

        private void HandleFaseMudou(InstalacaoPhase fase)
        {
            _faseAtual = fase;
            AtualizarCabecalho();
            DestaccarEtapaAtiva(fase);

            if (fase == InstalacaoPhase.ChecklistFinal)
                MostrarResumo();

            if (fase == InstalacaoPhase.Concluido)
                _cronometroAtivo = false;
        }

        private void HandleEtapaConcluida(EtapaInstalacao etapa, bool sucesso)
        {
            AtualizarLinhaEtapa(etapa.id,
                sucesso ? ResultadoEtapa.Correta : ResultadoEtapa.Incorreta);

            AtualizarProgresso();
        }

        private void HandleCondutorConectado(Condutor condutor, bool correto)
        {
            AtualizarLinhaCondutor(condutor, correto);
        }

        private void HandlePontuacaoAtualizada(int pts)
        {
            _pontuacao = pts;
            if (txtPontuacao != null)
                txtPontuacao.text = $"Pontuação: {pts} pts";
        }

        private void HandleFeedbackErro(string msg)
        {
            _erros++;
            AdicionarLinhaLog(msg, isErro: true);

            // Detecta violação de ordem pelas mensagens pedagógicas do manager
            if (msg.Contains("fora de ordem") || msg.Contains("Desligue o disjuntor") ||
                msg.Contains("PERIGO"))
            {
                _ordemViolada = true;
                SetPainel(painelOrdemCorreta, false);
                SetPainel(painelOrdemErrada,  true);
                if (txtAlertaOrdem != null)
                    txtAlertaOrdem.text = msg;
            }
        }

        private void HandleFeedbackSucesso(string msg)
        {
            AdicionarLinhaLog(msg, isErro: false);
        }

        private void HandleCenarioConcluido()
        {
            _cronometroAtivo = false;
            StartCoroutine(MostrarConclusaoApos(1.5f));
        }

        // ─── Abertura / fechamento ────────────────────────────────────────────────

        public void Abrir()
        {
            SetPainel(painelRaiz, true);
            animPainel?.SetTrigger("Abrir");
            AudioManager.Instance?.TocarPainelAbrir();
        }

        public void FecharPainel()
        {
            animPainel?.SetTrigger("Fechar");
            StartCoroutine(FecharApos(0.3f));
            AudioManager.Instance?.TocarPainelFechar();
        }

        private IEnumerator FecharApos(float t)
        {
            yield return new WaitForSeconds(t);
            SetPainel(painelRaiz, false);
        }

        // ─── População das listas ─────────────────────────────────────────────────

        private void PopularEtapas()
        {
            int numero = 1;

            foreach (LinhaEtapaInstalacao linha in linhasEtapasFixas)
            {
                if (!string.IsNullOrEmpty(linha.etapaId))
                    _mapaEtapas[linha.etapaId] = linha;

                if (linha.txtNumero != null)
                    linha.txtNumero.text = numero.ToString();

                numero++;
            }

            if (prefabLinhaEtapa != null && conteudoEtapas != null
                && linhasEtapasFixas.Count == 0)
            {
                string[] ids    = { "desligar_disjuntor", "verificar_tensao",
                                    "instalar_condutores", "conectar_terminais", "teste_circuito" };
                string[] nomes  = { "Desligar o Disjuntor", "Verificar Ausência de Tensão",
                                    "Instalar Condutores", "Conectar Terminais", "Testar o Circuito" };

                for (int i = 0; i < ids.Length; i++)
                {
                    GameObject obj = Instantiate(prefabLinhaEtapa, conteudoEtapas);
                    LinhaEtapaInstalacao linha = obj.GetComponent<LinhaEtapaInstalacao>();
                    if (linha == null) continue;

                    linha.etapaId = ids[i];
                    if (linha.txtNome   != null) linha.txtNome.text   = nomes[i];
                    if (linha.txtNumero != null) linha.txtNumero.text = (i + 1).ToString();
                    _mapaEtapas[ids[i]] = linha;
                }
            }

            ResetarTodasAsEtapas();
        }

        private void PopularCondutores()
        {
            foreach (LinhaCondutorUI linha in linhasCondutores)
            {
                if (!string.IsNullOrEmpty(linha.condutorId))
                    _mapaCondutores[linha.condutorId] = linha;

                // Aplica cor de isolamento pré-configurada
                Color corIsolamento = ObterCorCondutor(linha.condutorId);
                if (linha.imgCorCabo != null)
                    linha.imgCorCabo.color = corIsolamento;
            }

            ResetarCondutores();
        }

        // ─── Atualização de etapas ────────────────────────────────────────────────

        private void AtualizarLinhaEtapa(string etapaId, ResultadoEtapa resultado)
        {
            if (!_mapaEtapas.TryGetValue(etapaId, out LinhaEtapaInstalacao linha)) return;

            // Ícone
            if (linha.iconeStatus != null)
            {
                linha.iconeStatus.sprite = resultado switch
                {
                    ResultadoEtapa.Correta    => spriteCorreto,
                    ResultadoEtapa.Incorreta  => spriteIncorreto,
                    _                         => spritePendente
                };
            }

            // Texto de status
            if (linha.txtStatus != null)
            {
                linha.txtStatus.text = resultado switch
                {
                    ResultadoEtapa.Correta   => "✓ Correto",
                    ResultadoEtapa.Incorreta => "✗ Incorreto",
                    _                        => "Pendente"
                };
            }

            // Cor de fundo
            if (linha.imgFundo != null)
            {
                linha.imgFundo.color = resultado switch
                {
                    ResultadoEtapa.Correta   => corFundoCorreto,
                    ResultadoEtapa.Incorreta => corFundoIncorreto,
                    _                        => corFundoPendente
                };
            }

            linha.animLinha?.SetTrigger("Marcar");
        }

        private void ResetarTodasAsEtapas()
        {
            foreach (KeyValuePair<string, LinhaEtapaInstalacao> par in _mapaEtapas)
            {
                LinhaEtapaInstalacao linha = par.Value;
                if (linha.iconeStatus != null) linha.iconeStatus.sprite = spritePendente;
                if (linha.txtStatus   != null) linha.txtStatus.text     = "Pendente";
                if (linha.imgFundo    != null) linha.imgFundo.color     = corFundoPendente;
            }
        }

        private void DestaccarEtapaAtiva(InstalacaoPhase fase)
        {
            string etapaAtiva = fase switch
            {
                InstalacaoPhase.DesligamentoDisjuntor     => "desligar_disjuntor",
                InstalacaoPhase.VerificacaoAusenciaTensao => "verificar_tensao",
                InstalacaoPhase.InstalacaoCondutores      => "instalar_condutores",
                InstalacaoPhase.ConexaoTerminais           => "conectar_terminais",
                InstalacaoPhase.TesteCircuito             => "teste_circuito",
                _                                         => ""
            };

            foreach (KeyValuePair<string, LinhaEtapaInstalacao> par in _mapaEtapas)
            {
                LinhaEtapaInstalacao linha = par.Value;
                if (linha.imgFundo == null) continue;

                // Destaca a etapa ativa apenas se ela ainda está pendente
                bool eAtiva    = par.Key == etapaAtiva;
                bool isPendente = linha.txtStatus?.text == "Pendente";

                if (eAtiva && isPendente)
                    linha.imgFundo.color = corFundoAtiva;
            }
        }

        // ─── Atualização de condutores ────────────────────────────────────────────

        private void AtualizarLinhaCondutor(Condutor condutor, bool correto)
        {
            if (!_mapaCondutores.TryGetValue(condutor.id, out LinhaCondutorUI linha)) return;

            if (linha.txtTerminal != null)
                linha.txtTerminal.text = condutor.terminalDestino.ToUpper();

            if (linha.txtStatus != null)
            {
                linha.txtStatus.text = condutor.foiConectado
                    ? (correto ? "✓ Correto" : "✗ Terminal errado")
                    : "Não instalado";
            }

            if (linha.iconeResultado != null)
            {
                linha.iconeResultado.sprite = condutor.foiConectado
                    ? (correto ? spriteCorreto : spriteIncorreto)
                    : spritePendente;
            }

            if (linha.imgFundo != null)
            {
                linha.imgFundo.color = condutor.foiConectado
                    ? (correto ? corFundoCorreto : corFundoIncorreto)
                    : corFundoPendente;
            }
        }

        private void ResetarCondutores()
        {
            foreach (KeyValuePair<string, LinhaCondutorUI> par in _mapaCondutores)
            {
                LinhaCondutorUI linha = par.Value;
                if (linha.txtStatus      != null) linha.txtStatus.text         = "Não instalado";
                if (linha.iconeResultado != null) linha.iconeResultado.sprite  = spritePendente;
                if (linha.imgFundo       != null) linha.imgFundo.color         = corFundoPendente;
            }
        }

        // ─── Progresso ────────────────────────────────────────────────────────────

        private void AtualizarProgresso()
        {
            if (_manager == null) return;

            float progresso = _manager.GetProgressoGeral();

            if (_corSlider != null) StopCoroutine(_corSlider);
            _corSlider = StartCoroutine(AnimarSlider(progresso, 0.3f));

            int concluidas = Mathf.RoundToInt(progresso * 5);
            if (txtProgresso != null)
                txtProgresso.text = $"{concluidas} / 5 etapas";
        }

        private IEnumerator AnimarSlider(float destino, float duracao)
        {
            if (sliderProgresso == null) yield break;

            float inicio = sliderProgresso.value;
            float t = 0f;

            while (t < duracao)
            {
                t += Time.deltaTime;
                sliderProgresso.value = Mathf.Lerp(inicio, destino,
                    Mathf.SmoothStep(0f, 1f, t / duracao));
                yield return null;
            }
            sliderProgresso.value = destino;
        }

        // ─── Cabeçalho ────────────────────────────────────────────────────────────

        private void AtualizarCabecalho()
        {
            if (txtFaseAtual != null)
                txtFaseAtual.text = NomeFase(_faseAtual);

            if (txtInstrucao != null)
                txtInstrucao.text = InstrucaoFase(_faseAtual);

            if (txtPontuacao != null)
                txtPontuacao.text = $"Pontuação: {_pontuacao} pts";
        }

        // ─── Cronômetro ───────────────────────────────────────────────────────────

        private IEnumerator LoopCronometro()
        {
            WaitForSeconds espera = new WaitForSeconds(1f);
            while (_cronometroAtivo)
            {
                yield return espera;
                _tempoDecorrido += 1f;
                AtualizarExibicaoTimer();
            }
        }

        private void AtualizarExibicaoTimer()
        {
            if (_manager == null) return;

            float restante = _manager.TempoRestante;

            if (txtTimer != null)
            {
                int min = Mathf.FloorToInt(restante / 60f);
                int seg = Mathf.FloorToInt(restante % 60f);
                txtTimer.text = restante > 0f
                    ? $"{min:00}:{seg:00}"
                    : FormatarTempo(_tempoDecorrido);
            }

            if (imgTimerFundo != null && restante > 0f)
            {
                float pct = restante / Mathf.Max(1f, restante + _tempoDecorrido);
                imgTimerFundo.color = pct > 0.4f ? corTimerNormal
                                    : pct > 0.2f ? corTimerAlerta
                                    :              corTimerCritico;
            }
        }

        // ─── Log de erros ─────────────────────────────────────────────────────────

        private void AdicionarLinhaLog(string mensagem, bool isErro)
        {
            if (prefabLinhaErro == null || conteudoLogErros == null) return;

            // Remove a mais antiga se ultrapassou o limite
            if (conteudoLogErros.childCount >= maxLinhasLog)
                Destroy(conteudoLogErros.GetChild(0).gameObject);

            GameObject obj = Instantiate(prefabLinhaErro, conteudoLogErros);
            TMP_Text txt = obj.GetComponentInChildren<TMP_Text>();
            if (txt != null)
            {
                txt.text  = mensagem;
                txt.color = isErro ? new Color(1f, 0.35f, 0.35f) : new Color(0.4f, 1f, 0.5f);
            }

            // Rola para o final do log
            if (scrollLogErros != null)
                StartCoroutine(RolarLogParaBaixo());
        }

        private IEnumerator RolarLogParaBaixo()
        {
            yield return null;  // aguarda um frame para o layout atualizar
            if (scrollLogErros != null)
                scrollLogErros.verticalNormalizedPosition = 0f;
        }

        private void LimparLogErros()
        {
            if (conteudoLogErros == null) return;
            foreach (Transform filho in conteudoLogErros)
                Destroy(filho.gameObject);
        }

        // ─── Resumo (ChecklistFinal) ──────────────────────────────────────────────

        private void MostrarResumo()
        {
            if (_manager == null) return;

            bool ordemOk      = !_ordemViolada;
            bool condutoresOk = _manager.TodosTerminaisCorretos();
            bool aprovado     = ordemOk && condutoresOk;

            SetPainel(painelResumo, true);

            if (txtResumoTitulo != null)
                txtResumoTitulo.text = aprovado
                    ? "Instalação Concluída com Êxito!"
                    : "Instalação com Irregularidades";

            int etapasCertas = Mathf.RoundToInt(_manager.GetProgressoGeral() * 5);
            if (txtResumoEtapas != null)
                txtResumoEtapas.text = $"{etapasCertas}/5 etapas concluídas";

            if (txtResumoCondutores != null)
                txtResumoCondutores.text =
                    $"{_manager.TotalCondutoresCorretos()}/3 condutores corretos";

            if (txtResumoOrdem != null)
                txtResumoOrdem.text = ordemOk
                    ? "✓ Ordem de segurança respeitada"
                    : "✗ Ordem de segurança violada";

            if (txtResumoErros != null)
                txtResumoErros.text = _erros == 0 ? "Nenhum erro!" : $"{_erros} erros cometidos";

            if (txtResumoPontuacao != null)
                txtResumoPontuacao.text = $"Pontuação: {_pontuacao} pts";

            if (txtResumoTempo != null)
                txtResumoTempo.text = $"Tempo: {FormatarTempo(_tempoDecorrido)}";

            if (imgResumoIcone != null)
                imgResumoIcone.color = aprovado ? corResumoAprovado : corResumoReprovado;

            AudioManager.Instance?.TocarMedicao();
        }

        // ─── Conclusão ────────────────────────────────────────────────────────────

        private IEnumerator MostrarConclusaoApos(float apos)
        {
            yield return new WaitForSeconds(apos);

            SetPainel(painelResumo,    false);
            SetPainel(painelConclusao, true);
            PreencherConclusao();

            particulasConclusao?.Play();
            animPainel?.SetTrigger("Conclusao");
        }

        private void PreencherConclusao()
        {
            bool aprovado = _manager != null
                            && _manager.TodosTerminaisCorretos()
                            && !_ordemViolada;
            int  pts      = _pontuacao;

            if (txtConclusaoTitulo != null)
                txtConclusaoTitulo.text = aprovado
                    ? "Instalação Concluída!"
                    : "Instalação Finalizada";

            if (txtConclusaoPontuacao != null)
                txtConclusaoPontuacao.text = $"{pts} pts";

            if (txtConclusaoMensagem != null)
                txtConclusaoMensagem.text = GerarMensagemFinal(aprovado, pts);

            AtualizarEstrelas(CalcularEstrelas(aprovado, pts));
        }

        private void AtualizarEstrelas(int quantidade)
        {
            if (imgEstrelas == null) return;
            for (int i = 0; i < imgEstrelas.Length; i++)
            {
                if (imgEstrelas[i] == null) continue;
                bool ativa = i < quantidade;
                imgEstrelas[i].sprite = ativa ? spriteEstrelaCheia : spriteEstrelaVazia;
                imgEstrelas[i].color  = ativa ? Color.yellow : new Color(0.4f, 0.4f, 0.4f);
            }
        }

        private int CalcularEstrelas(bool aprovado, int pts)
        {
            if (!aprovado)   return 0;
            if (pts >= 200)  return 3;
            if (pts >= 120)  return 2;
            return 1;
        }

        private string GerarMensagemFinal(bool aprovado, int pts)
        {
            if (!aprovado)
                return "A instalação apresentou irregularidades.\n" +
                       "Revise os procedimentos da NR-10 e tente novamente.";

            if (pts >= 200)
                return "Excelente! Instalação perfeita, com todos os\n" +
                       "procedimentos de segurança seguidos corretamente.";

            if (pts >= 120)
                return "Bom trabalho! A instalação foi concluída com êxito.\n" +
                       "Pratique para aprimorar sua técnica.";

            return "Instalação concluída.\n" +
                   "Revise os procedimentos para melhorar sua pontuação.";
        }

        // ─── Dica contextual ──────────────────────────────────────────────────────

        private void ExibirDica()
        {
            string dica = _faseAtual switch
            {
                InstalacaoPhase.DesligamentoDisjuntor =>
                    "Localize o disjuntor do circuito e acione a alavanca " +
                    "para a posição DESLIGADO antes de qualquer intervenção.",

                InstalacaoPhase.VerificacaoAusenciaTensao =>
                    "Use o detector de tensão em todos os terminais do circuito. " +
                    "O LED verde confirma ausência de tensão — seguro para prosseguir.",

                InstalacaoPhase.InstalacaoCondutores =>
                    "Passe cada condutor pelo eletroduto. " +
                    "Respeite a bitola e evite cruzamentos.",

                InstalacaoPhase.ConexaoTerminais =>
                    "Conecte os condutores respeitando as cores: " +
                    "PRETO = fase | AZUL = neutro | AMARELO-VERDE = terra.",

                InstalacaoPhase.TesteCircuito =>
                    "Com todos os condutores conectados corretamente, " +
                    "religue o disjuntor e verifique o funcionamento do circuito.",

                InstalacaoPhase.ChecklistFinal =>
                    "Revise todas as etapas e confirme que a instalação " +
                    "está em conformidade com a NR-10.",

                _ => "Siga os procedimentos de segurança da NR-10 em ordem."
            };

            HUDManager.Instance?.ExibirDica(dica);
            AudioManager.Instance?.TocarDica();
        }

        // ─── Navegação ────────────────────────────────────────────────────────────

        private void SairParaMenu()
        {
            SceneLoader.Instance?.CarregarMainMenu();
        }

        // ─── Utilitários ──────────────────────────────────────────────────────────

        private Color ObterCorCondutor(string id)
        {
            foreach (CorCondutor cc in coresCondutores)
                if (cc.condutorId == id) return cc.cor;
            return Color.white;
        }

        private static string NomeFase(InstalacaoPhase fase) => fase switch
        {
            InstalacaoPhase.Introducao                => "Introdução",
            InstalacaoPhase.DesligamentoDisjuntor      => "ETAPA 1 — Desligamento do Disjuntor",
            InstalacaoPhase.VerificacaoAusenciaTensao  => "ETAPA 2 — Verificação de Ausência de Tensão",
            InstalacaoPhase.InstalacaoCondutores       => "ETAPA 3 — Instalação de Condutores",
            InstalacaoPhase.ConexaoTerminais           => "ETAPA 4 — Conexão de Terminais",
            InstalacaoPhase.TesteCircuito              => "ETAPA 5 — Teste do Circuito",
            InstalacaoPhase.ChecklistFinal             => "CHECKLIST FINAL",
            InstalacaoPhase.Concluido                  => "Concluído",
            _                                          => ""
        };

        private static string InstrucaoFase(InstalacaoPhase fase) => fase switch
        {
            InstalacaoPhase.DesligamentoDisjuntor     => "Localize e desligue o disjuntor do circuito.",
            InstalacaoPhase.VerificacaoAusenciaTensao => "Confirme a ausência de tensão com o detector.",
            InstalacaoPhase.InstalacaoCondutores      => "Passe os condutores pelo eletroduto.",
            InstalacaoPhase.ConexaoTerminais          => "Conecte os condutores nos terminais corretos.",
            InstalacaoPhase.TesteCircuito             => "Religue o disjuntor e verifique o circuito.",
            InstalacaoPhase.ChecklistFinal            => "Revise e confirme a instalação.",
            _                                         => ""
        };

        private static string FormatarTempo(float segundos)
        {
            int min = Mathf.FloorToInt(segundos / 60f);
            int seg = Mathf.FloorToInt(segundos % 60f);
            return $"{min:00}:{seg:00}";
        }

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (scenarioManager == null)
                Debug.LogWarning("[InstalacaoChecklistUI] scenarioManager não atribuído.", this);

            if (prefabLinhaEtapa == null && linhasEtapasFixas.Count == 0)
                Debug.LogWarning("[InstalacaoChecklistUI] Nenhuma linha de etapa configurada. " +
                                 "Atribua linhasEtapasFixas ou prefabLinhaEtapa.", this);

            // Avisa IDs duplicados nas linhas de etapa fixas
            System.Collections.Generic.HashSet<string> ids
                = new System.Collections.Generic.HashSet<string>();
            foreach (LinhaEtapaInstalacao l in linhasEtapasFixas)
            {
                if (string.IsNullOrEmpty(l.etapaId)) continue;
                if (!ids.Add(l.etapaId))
                    Debug.LogWarning($"[InstalacaoChecklistUI] etapaId duplicado: '{l.etapaId}'.", this);
            }
        }
#endif
    }
}
