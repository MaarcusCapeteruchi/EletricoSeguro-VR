using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using EletricoSeguro.NR10_EPI;

namespace EletricoSeguro.UI
{
    // ─── Linha do checklist ───────────────────────────────────────────────────────

    /// <summary>Dados de UI para uma linha do checklist de EPI.</summary>
    [System.Serializable]
    public class LinhaChecklistEPI
    {
        [Tooltip("ID do EPI — deve coincidir com EPIItem.id")]
        public string epiId;

        [Header("Textos")]
        public TMP_Text txtNome;
        public TMP_Text txtStatus;          // "Identificado / Verificado / Equipado"

        [Header("Ícones de Progresso (3 círculos: I, V, E)")]
        public Image iconeIdentificado;
        public Image iconeVerificado;
        public Image iconeEquipado;

        [Header("Linha de Fundo")]
        public Image imgFundo;              // cor muda conforme conclusão

        [Header("Badge Obrigatório")]
        public GameObject badgeObrigatorio;

        [Header("Animação")]
        public Animator animLinha;          // trigger "Marcar" ao concluir ação
    }

    // ─── NR10ChecklistUI ──────────────────────────────────────────────────────────

    /// <summary>
    /// UI do checklist final do cenário NR-10/EPI.
    ///
    /// Responsabilidades:
    ///   - Conectar aos UnityEvents do ScenarioManager_NR10 para atualização em tempo real
    ///   - Exibir uma linha por EPI com três indicadores: Identificado (I), Verificado (V), Equipado (E)
    ///   - Mostrar faixa de progresso da fase atual (barra + texto "3/7")
    ///   - Revelar o painel de resumo ao entrar na fase ChecklistFinal
    ///   - Confirmar o checklist manualmente (botão físico VR ou UI)
    ///   - Exibir painel de conclusão com pontuação, tempo e rating de estrelas
    ///   - Suportar scroll em lista longa (ScrollRect)
    /// </summary>
    public class NR10ChecklistUI : MonoBehaviour
    {
        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("ScenarioManager")]
        [SerializeField] private ScenarioManager_NR10 scenarioManager;

        // ─── Painel principal ─────────────────────────────────────────────────────

        [Header("Painel Principal")]
        [SerializeField] private GameObject painelRaiz;
        [SerializeField] private Animator   animPainel;
        [SerializeField] private Button     btnFechar;
        [SerializeField] private Button     btnConfirmar;
        [SerializeField] private Button     btnDica;

        // ─── Cabeçalho ────────────────────────────────────────────────────────────

        [Header("Cabeçalho")]
        [SerializeField] private TMP_Text   txtFaseAtual;       // "FASE: Verificação de EPIs"
        [SerializeField] private TMP_Text   txtProgresso;       // "4 / 7 EPIs"
        [SerializeField] private Slider     sliderProgresso;
        [SerializeField] private TMP_Text   txtPontuacao;       // "Pontuação: 120 pts"
        [SerializeField] private TMP_Text   txtTimer;           // "01:32"
        [SerializeField] private Image      imgTimerFundo;

        [SerializeField] private Color corTimerNormal   = Color.white;
        [SerializeField] private Color corTimerAlerta   = new Color(1f, 0.6f, 0f);  // laranja
        [SerializeField] private Color corTimerCritico  = Color.red;

        // ─── Legenda dos ícones ───────────────────────────────────────────────────

        [Header("Legenda (I / V / E)")]
        [SerializeField] private GameObject painelLegenda;
        [SerializeField] private TMP_Text   txtLegendaI;    // "I = Identificado"
        [SerializeField] private TMP_Text   txtLegendaV;    // "V = Verificado"
        [SerializeField] private TMP_Text   txtLegendaE;    // "E = Equipado"

        // ─── Lista de EPIs ────────────────────────────────────────────────────────

        [Header("Lista de EPIs")]
        [SerializeField] private ScrollRect scrollLista;
        [SerializeField] private Transform  conteudoLista;   // pai dos itens instanciados
        [SerializeField] private GameObject prefabLinhaEPI;  // prefab com LinhaChecklistEPI

        [Tooltip("Linhas pré-instanciadas no Inspector (alternativa ao prefab dinâmico)")]
        [SerializeField] private List<LinhaChecklistEPI> linhasFixas = new List<LinhaChecklistEPI>();

        // ─── Cores dos ícones ─────────────────────────────────────────────────────

        [Header("Cores dos Ícones")]
        [SerializeField] private Color corIconeFeito    = new Color(0.2f, 0.85f, 0.2f);   // verde
        [SerializeField] private Color corIconePendente = new Color(0.35f, 0.35f, 0.35f); // cinza
        [SerializeField] private Color corFundoCompleto = new Color(0.1f, 0.25f, 0.1f);   // verde escuro
        [SerializeField] private Color corFundoPendente = new Color(0.15f, 0.15f, 0.15f); // cinza escuro
        [SerializeField] private Color corFundoOpcional = new Color(0.12f, 0.12f, 0.2f);  // azul escuro

        // ─── Painel de resumo (ChecklistFinal) ───────────────────────────────────

        [Header("Painel de Resumo")]
        [SerializeField] private GameObject painelResumo;
        [SerializeField] private TMP_Text   txtResumoTitulo;
        [SerializeField] private TMP_Text   txtResumoEPIs;         // "7/7 EPIs equipados"
        [SerializeField] private TMP_Text   txtResumoErros;        // "2 erros cometidos"
        [SerializeField] private TMP_Text   txtResumoPontuacao;
        [SerializeField] private TMP_Text   txtResumoTempo;
        [SerializeField] private Image      imgResumoIcone;        // ✓ ou ✗
        [SerializeField] private Color      corResumoAprovado = new Color(0.2f, 0.85f, 0.2f);
        [SerializeField] private Color      corResumoReprovado = new Color(0.9f, 0.2f, 0.2f);

        // ─── Painel de conclusão ──────────────────────────────────────────────────

        [Header("Painel de Conclusão")]
        [SerializeField] private GameObject painelConclusao;
        [SerializeField] private TMP_Text   txtConclusaoTitulo;
        [SerializeField] private TMP_Text   txtConclusaoPontuacao;
        [SerializeField] private TMP_Text   txtConclusaoMensagem;
        [SerializeField] private Image[]    imgEstrelas;           // 3 estrelas
        [SerializeField] private Button     btnReiniciar;
        [SerializeField] private Button     btnSair;
        [SerializeField] private Sprite     spriteEstrelaCheia;
        [SerializeField] private Sprite     spriteEstrelaVazia;
        [SerializeField] private ParticleSystem particulasConclusao;

        // ─── Separador de fase ────────────────────────────────────────────────────

        [Header("Separadores de Fase")]
        [Tooltip("GameObjects separadores que aparecem entre as fases na lista")]
        [SerializeField] private GameObject separadorIdentificacao;
        [SerializeField] private GameObject separadorVerificacao;
        [SerializeField] private GameObject separadorEquipamento;

        // ─── Estado interno ───────────────────────────────────────────────────────

        private ScenarioManager_NR10 _manager;
        private NR10Phase _faseAtual = NR10Phase.Introducao;
        private int   _pontuacao    = 0;
        private float _tempoDecorrido = 0f;
        private bool  _cronometroAtivo = false;
        private int   _erros = 0;

        // Mapa epiId → linha de UI (populado em Start)
        private Dictionary<string, LinhaChecklistEPI> _mapaLinhas
            = new Dictionary<string, LinhaChecklistEPI>();

        private Coroutine _corTimer;
        private Coroutine _corFlashProgresso;
        private Coroutine _corScroll;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _manager = scenarioManager != null
                       ? scenarioManager
                       : FindFirstObjectByType<ScenarioManager_NR10>();

            if (_manager == null)
                Debug.LogWarning("[NR10ChecklistUI] ScenarioManager_NR10 não encontrado.");
        }

        private void Start()
        {
            RegistrarEventos();
            PopularLinhas();
            SetPainel(painelResumo,    false);
            SetPainel(painelConclusao, false);

            btnFechar?   .onClick.AddListener(FecharPainel);
            btnConfirmar?.onClick.AddListener(ConfirmarChecklist);
            btnDica?     .onClick.AddListener(ExibirDica);
            btnReiniciar?.onClick.AddListener(() => _manager?.IniciarCenario());
            btnSair?     .onClick.AddListener(SairParaMenu);

            AtualizarCabecalho();
            SetPainel(painelLegenda, true);
        }

        private void OnDestroy() => DesregistrarEventos();

        // ─── Registro de eventos ──────────────────────────────────────────────────

        private void RegistrarEventos()
        {
            if (_manager == null) return;
            _manager.OnCenarioIniciado      .AddListener(HandleCenarioIniciado);
            _manager.OnFaseMudou            .AddListener(HandleFaseMudou);
            _manager.OnEPIIdentificado      .AddListener(HandleEPIIdentificado);
            _manager.OnEPIVerificado        .AddListener(HandleEPIVerificado);
            _manager.OnEPIEquipado          .AddListener(HandleEPIEquipado);
            _manager.OnPontuacaoAtualizada  .AddListener(HandlePontuacaoAtualizada);
            _manager.OnFeedbackErro         .AddListener(HandleFeedbackErro);
            _manager.OnCenarioConcluido     .AddListener(HandleCenarioConcluido);
        }

        private void DesregistrarEventos()
        {
            if (_manager == null) return;
            _manager.OnCenarioIniciado      .RemoveListener(HandleCenarioIniciado);
            _manager.OnFaseMudou            .RemoveListener(HandleFaseMudou);
            _manager.OnEPIIdentificado      .RemoveListener(HandleEPIIdentificado);
            _manager.OnEPIVerificado        .RemoveListener(HandleEPIVerificado);
            _manager.OnEPIEquipado          .RemoveListener(HandleEPIEquipado);
            _manager.OnPontuacaoAtualizada  .RemoveListener(HandlePontuacaoAtualizada);
            _manager.OnFeedbackErro         .RemoveListener(HandleFeedbackErro);
            _manager.OnCenarioConcluido     .RemoveListener(HandleCenarioConcluido);
        }

        // ─── Handlers ─────────────────────────────────────────────────────────────

        private void HandleCenarioIniciado()
        {
            _pontuacao       = 0;
            _erros           = 0;
            _tempoDecorrido  = 0f;
            _cronometroAtivo = true;

            ResetarTodasAsLinhas();
            SetPainel(painelResumo,    false);
            SetPainel(painelConclusao, false);
            AtualizarCabecalho();

            if (_corTimer != null) StopCoroutine(_corTimer);
            _corTimer = StartCoroutine(LoopCronometro());

            Abrir();
        }

        private void HandleFaseMudou(NR10Phase fase)
        {
            _faseAtual = fase;
            AtualizarCabecalho();
            AtualizarSeparadoresFase(fase);

            if (fase == NR10Phase.ChecklistFinal)
                MostrarResumo();

            if (fase == NR10Phase.Concluido)
                _cronometroAtivo = false;
        }

        private void HandleEPIIdentificado(EPIItem epi)
        {
            AtualizarLinhaEPI(epi);
            FlashLinha(epi.id, corIconeFeito);
            AtualizarProgresso();
            RolarParaEPI(epi.id);
        }

        private void HandleEPIVerificado(EPIItem epi)
        {
            AtualizarLinhaEPI(epi);
            FlashLinha(epi.id, corIconeFeito);
            AtualizarProgresso();
        }

        private void HandleEPIEquipado(EPIItem epi)
        {
            AtualizarLinhaEPI(epi);
            FlashLinha(epi.id, corIconeFeito);
            AtualizarProgresso();
            MarcarLinhaCompleta(epi.id, epi.obrigatorio);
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

        // ─── População da lista ───────────────────────────────────────────────────

        private void PopularLinhas()
        {
            // Usa linhas fixas configuradas no Inspector
            foreach (LinhaChecklistEPI linha in linhasFixas)
            {
                if (!string.IsNullOrEmpty(linha.epiId))
                    _mapaLinhas[linha.epiId] = linha;

                SetPainel(linha.badgeObrigatorio, true);  // todos obrigatórios por padrão
            }

            // Se há prefab e container, instancia dinamicamente
            if (prefabLinhaEPI != null && conteudoLista != null
                && linhasFixas.Count == 0)
            {
                string[] idsOrdem = { "capacete", "luvas", "botina",
                                      "oculos",   "uniforme", "cinto", "protetor_audi" };
                string[] nomes    = { "Capacete de Segurança", "Luvas Isolantes",
                                      "Botina com Isolamento", "Óculos de Proteção",
                                      "Uniforme Antichama", "Cinto / Talabarte",
                                      "Protetor Auricular" };
                bool[]   obrig   = { true, true, true, true, true, true, false };

                for (int i = 0; i < idsOrdem.Length; i++)
                {
                    GameObject obj = Instantiate(prefabLinhaEPI, conteudoLista);
                    LinhaChecklistEPI linha = obj.GetComponent<LinhaChecklistEPI>();
                    if (linha == null) continue;

                    linha.epiId = idsOrdem[i];
                    if (linha.txtNome   != null) linha.txtNome.text = nomes[i];
                    if (linha.badgeObrigatorio != null)
                        linha.badgeObrigatorio.SetActive(obrig[i]);

                    _mapaLinhas[idsOrdem[i]] = linha;
                }
            }

            ResetarTodasAsLinhas();
        }

        // ─── Atualização de linhas ────────────────────────────────────────────────

        private void AtualizarLinhaEPI(EPIItem epi)
        {
            if (!_mapaLinhas.TryGetValue(epi.id, out LinhaChecklistEPI linha)) return;

            SetCorIcone(linha.iconeIdentificado, epi.foiIdentificado);
            SetCorIcone(linha.iconeVerificado,   epi.foiVerificado);
            SetCorIcone(linha.iconeEquipado,     epi.foiEquipado);

            if (linha.txtStatus != null)
                linha.txtStatus.text = GerarTextoStatus(epi);

            linha.animLinha?.SetTrigger("Marcar");
        }

        private void ResetarTodasAsLinhas()
        {
            foreach (KeyValuePair<string, LinhaChecklistEPI> par in _mapaLinhas)
            {
                LinhaChecklistEPI linha = par.Value;
                SetCorIcone(linha.iconeIdentificado, false);
                SetCorIcone(linha.iconeVerificado,   false);
                SetCorIcone(linha.iconeEquipado,     false);

                if (linha.txtStatus != null) linha.txtStatus.text = "Pendente";
                if (linha.imgFundo  != null) linha.imgFundo.color = corFundoPendente;
            }
        }

        private void MarcarLinhaCompleta(string epiId, bool obrigatorio)
        {
            if (!_mapaLinhas.TryGetValue(epiId, out LinhaChecklistEPI linha)) return;
            if (linha.imgFundo == null) return;

            linha.imgFundo.color = obrigatorio ? corFundoCompleto : corFundoOpcional;
        }

        private void SetCorIcone(Image icone, bool feito)
        {
            if (icone == null) return;
            icone.color = feito ? corIconeFeito : corIconePendente;
        }

        private string GerarTextoStatus(EPIItem epi)
        {
            if (epi.foiEquipado)     return "✓ Completo";
            if (epi.foiVerificado)   return "Aguardando equipamento";
            if (epi.foiIdentificado) return "Aguardando verificação";
            return "Pendente";
        }

        // ─── Flash de linha ───────────────────────────────────────────────────────

        private void FlashLinha(string epiId, Color cor)
        {
            if (!_mapaLinhas.TryGetValue(epiId, out LinhaChecklistEPI linha)) return;
            StartCoroutine(CorotinaFlashFundo(linha, cor));
        }

        private IEnumerator CorotinaFlashFundo(LinhaChecklistEPI linha, Color cor)
        {
            if (linha.imgFundo == null) yield break;

            Color original = linha.imgFundo.color;
            for (int i = 0; i < 2; i++)
            {
                linha.imgFundo.color = cor;
                yield return new WaitForSeconds(0.1f);
                linha.imgFundo.color = original;
                yield return new WaitForSeconds(0.1f);
            }
        }

        // ─── Progresso ────────────────────────────────────────────────────────────

        private void AtualizarProgresso()
        {
            if (_manager == null) return;

            float progresso = _manager.GetProgressoFase();

            if (_corFlashProgresso != null) StopCoroutine(_corFlashProgresso);
            _corFlashProgresso = StartCoroutine(AnimarSlider(progresso, 0.3f));

            int equipados = _manager.TotalEPIsEquipados();
            int total     = _manager.TotalEPIsObrigatorios();

            if (txtProgresso != null)
                txtProgresso.text = $"{equipados} / {total} EPIs";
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

            if (txtPontuacao != null)
                txtPontuacao.text = $"Pontuação: {_pontuacao} pts";
        }

        private void AtualizarSeparadoresFase(NR10Phase fase)
        {
            SetPainel(separadorIdentificacao, fase >= NR10Phase.IdentificacaoEPI);
            SetPainel(separadorVerificacao,   fase >= NR10Phase.VerificacaoEPI);
            SetPainel(separadorEquipamento,   fase >= NR10Phase.EquipamentoEPI);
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
                    : FormatarTempoDecorrido(_tempoDecorrido);
            }

            // Cor do timer conforme urgência
            if (imgTimerFundo != null && _manager.TempoRestante > 0f)
            {
                float pct = restante / Mathf.Max(1f, restante + _tempoDecorrido);
                imgTimerFundo.color = pct > 0.4f ? corTimerNormal
                                    : pct > 0.2f ? corTimerAlerta
                                    :              corTimerCritico;
            }
        }

        // ─── Resumo (ChecklistFinal) ──────────────────────────────────────────────

        private void MostrarResumo()
        {
            if (_manager == null) return;

            bool aprovado = _manager.TodosEPIsObrigatoriosEquipados() &&
                            _manager.TodosEPIsObrigatoriosVerificados();

            SetPainel(painelResumo, true);

            if (txtResumoTitulo != null)
                txtResumoTitulo.text = aprovado ? "Checklist Concluído!" : "Checklist Incompleto";

            int equipados = _manager.TotalEPIsEquipados();
            int total     = _manager.TotalEPIsObrigatorios();

            if (txtResumoEPIs != null)
                txtResumoEPIs.text = $"{equipados}/{total} EPIs equipados corretamente";

            if (txtResumoErros != null)
                txtResumoErros.text = _erros == 0 ? "Nenhum erro!" : $"{_erros} erros cometidos";

            if (txtResumoPontuacao != null)
                txtResumoPontuacao.text = $"Pontuação parcial: {_pontuacao} pts";

            if (txtResumoTempo != null)
                txtResumoTempo.text = $"Tempo: {FormatarTempoDecorrido(_tempoDecorrido)}";

            if (imgResumoIcone != null)
                imgResumoIcone.color = aprovado ? corResumoAprovado : corResumoReprovado;

            // Ativa o botão de confirmar apenas quando o checklist está completo
            if (btnConfirmar != null)
                btnConfirmar.interactable = aprovado;

            AudioManager.Instance?.TocarMedicao();
        }

        // ─── Confirmação manual do checklist ─────────────────────────────────────

        /// <summary>
        /// Confirmação explícita pelo jogador. Conectar ao botão físico VR ou ao btnConfirmar.
        /// Valida todos os EPIs obrigatórios antes de avançar para Concluido.
        /// </summary>
        public void ConfirmarChecklist()
        {
            if (_manager == null) return;
            if (_manager.FaseAtual != NR10Phase.ChecklistFinal) return;

            bool completo = _manager.TodosEPIsObrigatoriosEquipados();
            if (!completo)
            {
                HUDManager.Instance?.ExibirErro(
                    "Checklist incompleto. Equipe todos os EPIs obrigatórios antes de confirmar.");
                AudioManager.Instance?.TocarErro();
                DestaccarPendentes();
                return;
            }

            AudioManager.Instance?.TocarSucesso();
            HUDManager.Instance?.ExibirSucesso("Checklist confirmado! Todos os EPIs foram equipados.");

            // Força o manager a avançar para Concluido
            // (normalmente já avançou automaticamente, mas garante o fluxo manual)
            if (!_manager.CenarioConcluido)
                StartCoroutine(MostrarConclusaoApos(0.5f));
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
            bool aprovado = _manager != null &&
                            _manager.TodosEPIsObrigatoriosEquipados();
            int  pts      = _pontuacao;

            if (txtConclusaoTitulo != null)
                txtConclusaoTitulo.text = aprovado
                    ? "Treinamento Concluído!"
                    : "Treinamento Finalizado";

            if (txtConclusaoPontuacao != null)
                txtConclusaoPontuacao.text = $"{pts} pts";

            if (txtConclusaoMensagem != null)
                txtConclusaoMensagem.text = GerarMensagemFinal(aprovado, pts);

            int estrelas = CalcularEstrelas(aprovado, pts);
            AtualizarEstrelas(estrelas);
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
                return "Alguns EPIs obrigatórios não foram equipados.\n" +
                       "Revise a NR-10 e tente novamente.";

            if (pts >= 200)
                return "Excelente! Você equipou todos os EPIs corretamente\n" +
                       "e demonstrou pleno conhecimento da NR-10.";

            if (pts >= 120)
                return "Bom trabalho! Todos os EPIs foram equipados.\n" +
                       "Pratique para melhorar sua pontuação.";

            return "Treinamento concluído.\n" +
                   "Revise os procedimentos da NR-10 para melhorar.";
        }

        // ─── Destaque de pendentes ────────────────────────────────────────────────

        private void DestaccarPendentes()
        {
            foreach (KeyValuePair<string, LinhaChecklistEPI> par in _mapaLinhas)
            {
                LinhaChecklistEPI linha = par.Value;
                if (linha.iconeEquipado == null) continue;
                if (linha.iconeEquipado.color != corIconeFeito)
                    StartCoroutine(CorotinaFlashFundo(linha, Color.red));
            }

            RolarParaPrimeiroPendente();
        }

        private void RolarParaPrimeiroPendente()
        {
            foreach (KeyValuePair<string, LinhaChecklistEPI> par in _mapaLinhas)
            {
                if (par.Value.iconeEquipado != null &&
                    par.Value.iconeEquipado.color != corIconeFeito)
                {
                    RolarParaEPI(par.Key);
                    return;
                }
            }
        }

        private void RolarParaEPI(string epiId)
        {
            if (scrollLista == null || !_mapaLinhas.TryGetValue(epiId, out LinhaChecklistEPI linha))
                return;

            if (linha.imgFundo == null) return;

            // Calcula a posição normalizada do item no ScrollRect
            RectTransform rtItem      = linha.imgFundo.rectTransform;
            RectTransform rtConteudo  = scrollLista.content;

            float alturaConteudo = rtConteudo.rect.height;
            float posY           = -rtItem.anchoredPosition.y;
            float normalizada    = Mathf.Clamp01(posY / Mathf.Max(1f, alturaConteudo));

            if (_corScroll != null) StopCoroutine(_corScroll);
            _corScroll = StartCoroutine(CorotinaScroll(normalizada, 0.3f));
        }

        private IEnumerator CorotinaScroll(float destino, float duracao)
        {
            if (scrollLista == null) yield break;

            float inicio = scrollLista.verticalNormalizedPosition;
            float t = 0f;

            while (t < duracao)
            {
                t += Time.deltaTime;
                scrollLista.verticalNormalizedPosition = Mathf.Lerp(
                    inicio, destino, Mathf.SmoothStep(0f, 1f, t / duracao));
                yield return null;
            }
            scrollLista.verticalNormalizedPosition = destino;
        }

        // ─── Dica ─────────────────────────────────────────────────────────────────

        private void ExibirDica()
        {
            string dica = _faseAtual switch
            {
                NR10Phase.IdentificacaoEPI =>
                    "Identificação: toque cada EPI na bancada para reconhecê-lo. " +
                    "Os EPIs obrigatórios pela NR-10 estão marcados com ★.",
                NR10Phase.VerificacaoEPI =>
                    "Verificação: segure cada EPI e aguarde a inspeção automática. " +
                    "Verifique o CA (Certificado de Aprovação) e a validade.",
                NR10Phase.EquipamentoEPI =>
                    "Equipamento: leve cada EPI à zona de equipamento " +
                    "correspondente no seu corpo (capacete na cabeça, luvas nas mãos...).",
                NR10Phase.ChecklistFinal =>
                    "Checklist: confirme que todos os EPIs obrigatórios estão equipados " +
                    "antes de iniciar o trabalho em instalações elétricas.",
                _ => "Equipe todos os EPIs obrigatórios da NR-10 em ordem."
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

        private static string NomeFase(NR10Phase fase) => fase switch
        {
            NR10Phase.Introducao       => "Introdução",
            NR10Phase.IdentificacaoEPI => "FASE 1 — Identificação de EPIs",
            NR10Phase.VerificacaoEPI   => "FASE 2 — Verificação de EPIs",
            NR10Phase.EquipamentoEPI   => "FASE 3 — Equipamento",
            NR10Phase.ChecklistFinal   => "CHECKLIST FINAL",
            NR10Phase.Concluido        => "Concluído",
            _                          => ""
        };

        private static string FormatarTempoDecorrido(float segundos)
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
                Debug.LogWarning("[NR10ChecklistUI] scenarioManager não atribuído.", this);

            if (prefabLinhaEPI == null && linhasFixas.Count == 0)
                Debug.LogWarning("[NR10ChecklistUI] Nenhuma linha de EPI configurada. " +
                                 "Atribua linhasFixas ou prefabLinhaEPI.", this);

            // Avisa IDs duplicados nas linhas fixas
            HashSet<string> ids = new HashSet<string>();
            foreach (LinhaChecklistEPI l in linhasFixas)
            {
                if (string.IsNullOrEmpty(l.epiId)) continue;
                if (!ids.Add(l.epiId))
                    Debug.LogWarning($"[NR10ChecklistUI] epiId duplicado: '{l.epiId}'.", this);
            }
        }
#endif
    }
}
