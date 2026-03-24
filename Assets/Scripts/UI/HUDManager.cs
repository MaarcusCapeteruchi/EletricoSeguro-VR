using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// HUD exibido durante os cenários de treinamento.
    /// Deve ser colocado num Canvas de modo World Space (fixo à câmera VR)
    /// ou num Canvas Screen Space — Camera, dependendo do setup XR.
    ///
    /// Funciona com qualquer cenário: recebe dados via métodos públicos
    /// chamados pelos ScenarioManagers individuais.
    /// </summary>
    public class HUDManager : MonoBehaviour
    {
        // ─── Singleton ────────────────────────────────────────────────────────────

        public static HUDManager Instance { get; private set; }

        // ─── Pontuação ────────────────────────────────────────────────────────────

        [Header("Pontuação")]
        [SerializeField] private TMP_Text txtPontuacao;
        [SerializeField] private TMP_Text txtPontuacaoDelta;   // "+10" flutuante
        [SerializeField] private Animator animPontuacao;

        // ─── Timer ────────────────────────────────────────────────────────────────

        [Header("Timer")]
        [SerializeField] private TMP_Text txtTimer;
        [SerializeField] private Image    imgTimerFill;        // radial/linear fill
        [SerializeField] private Color    corTimerNormal  = Color.white;
        [SerializeField] private Color    corTimerAtencao = new Color(1f, 0.65f, 0f);  // laranja
        [SerializeField] private Color    corTimerPerigo  = Color.red;
        [Tooltip("% do tempo restante abaixo da qual exibe cor de atenção")]
        [SerializeField] private float    limiarAtencao   = 0.4f;
        [Tooltip("% do tempo restante abaixo da qual exibe cor de perigo")]
        [SerializeField] private float    limiarPerigo    = 0.2f;

        // ─── Fase / Progresso ─────────────────────────────────────────────────────

        [Header("Fase e Progresso")]
        [SerializeField] private TMP_Text txtFaseAtual;
        [SerializeField] private TMP_Text txtInstrucao;
        [SerializeField] private Slider   barraProgresso;
        [SerializeField] private TMP_Text txtProgresso;       // "3/7 EPIs"

        // ─── Feedback ─────────────────────────────────────────────────────────────

        [Header("Feedback")]
        [SerializeField] private GameObject painelFeedback;
        [SerializeField] private TMP_Text   txtFeedback;
        [SerializeField] private Image      imgFeedbackIcone;
        [SerializeField] private Sprite     spriteErro;
        [SerializeField] private Sprite     spriteSucesso;
        [SerializeField] private Sprite     spriteDica;
        [SerializeField] private Color      corFeedbackErro    = new Color(0.9f, 0.2f, 0.2f);
        [SerializeField] private Color      corFeedbackSucesso = new Color(0.2f, 0.8f, 0.2f);
        [SerializeField] private Color      corFeedbackDica    = new Color(0.2f, 0.6f, 1f);
        [SerializeField] private float      duracaoFeedback    = 3f;

        // ─── Painel de pausa ──────────────────────────────────────────────────────

        [Header("Pausa")]
        [SerializeField] private GameObject painelPausa;
        [SerializeField] private Button     btnRetomarJogo;
        [SerializeField] private Button     btnVoltarMenu;
        [SerializeField] private Button     btnReiniciarCenario;

        // ─── Painel de conclusão ──────────────────────────────────────────────────

        [Header("Conclusão do Cenário")]
        [SerializeField] private GameObject painelConclusao;
        [SerializeField] private TMP_Text   txtConclusaoTitulo;
        [SerializeField] private TMP_Text   txtConclusaoPontuacao;
        [SerializeField] private TMP_Text   txtConclusaoMensagem;
        [SerializeField] private Button     btnProximoCenario;
        [SerializeField] private Button     btnVoltarMenuConclusao;

        // ─── Notificação de conquista ─────────────────────────────────────────────

        [Header("Conquista")]
        [SerializeField] private GameObject painelConquista;
        [SerializeField] private TMP_Text   txtConquistaNome;
        [SerializeField] private TMP_Text   txtConquistaDescricao;
        [SerializeField] private float      duracaoConquista = 4f;

        // ─── Estado interno ───────────────────────────────────────────────────────

        private float  _tempoTotal    = 0f;
        private float  _tempoRestante = 0f;
        private bool   _timerAtivo    = false;
        private int    _pontuacaoAtual = 0;
        private bool   _pausado       = false;

        private Coroutine _corFeedback;
        private Coroutine _corDelta;
        private Coroutine _corConquista;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            btnRetomarJogo?       .onClick.AddListener(RetomarJogo);
            btnVoltarMenu?        .onClick.AddListener(VoltarMenuPrincipal);
            btnReiniciarCenario?  .onClick.AddListener(ReiniciarCenario);
            btnVoltarMenuConclusao?.onClick.AddListener(VoltarMenuPrincipal);
            btnProximoCenario?    .onClick.AddListener(IrProximoCenario);

            OcultarTudo();
        }

        private void Update()
        {
            if (_timerAtivo)
                AtualizarTimer();

            if (Input.GetButtonDown("Cancel"))   // Menu button no controle VR
                AlternarPausa();
        }

        // ─── API pública — chamada pelos ScenarioManagers ─────────────────────────

        /// <summary>Inicializa o HUD ao entrar num cenário.</summary>
        public void IniciarHUD(string nomeCenario, float tempoTotal = 0f)
        {
            _pontuacaoAtual = 0;
            _tempoTotal     = tempoTotal;
            _tempoRestante  = tempoTotal;
            _timerAtivo     = tempoTotal > 0f;
            _pausado        = false;

            AtualizarTextoPontuacao();
            SetPainel(painelPausa,     false);
            SetPainel(painelConclusao, false);
            SetPainel(painelFeedback,  false);
            SetPainel(painelConquista, false);

            if (txtFaseAtual)    txtFaseAtual.text = nomeCenario;
            if (txtTimer)        txtTimer.gameObject.SetActive(tempoTotal > 0f);
            if (imgTimerFill)    imgTimerFill.gameObject.SetActive(tempoTotal > 0f);

            AtualizarTimer();
        }

        /// <summary>Atualiza a pontuação exibida e exibe delta flutuante.</summary>
        public void AtualizarPontuacao(int novaPontuacao)
        {
            int delta = novaPontuacao - _pontuacaoAtual;
            _pontuacaoAtual = novaPontuacao;

            AtualizarTextoPontuacao();
            animPontuacao?.SetTrigger("Pulsar");

            if (delta != 0)
            {
                if (_corDelta != null) StopCoroutine(_corDelta);
                _corDelta = StartCoroutine(ExibirDelta(delta));
            }
        }

        /// <summary>Atualiza o nome e instrução da fase atual.</summary>
        public void AtualizarFase(string nomeFase, string instrucao = "")
        {
            if (txtFaseAtual) txtFaseAtual.text = nomeFase;
            if (txtInstrucao) txtInstrucao.text = instrucao;
        }

        /// <summary>Atualiza a barra e texto de progresso.</summary>
        /// <param name="progresso">Valor entre 0 e 1.</param>
        /// <param name="textoProgresso">Ex: "3/7 EPIs identificados"</param>
        public void AtualizarProgresso(float progresso, string textoProgresso = "")
        {
            if (barraProgresso) barraProgresso.value = Mathf.Clamp01(progresso);
            if (txtProgresso)   txtProgresso.text    = textoProgresso;
        }

        /// <summary>Sincroniza o timer externamente (quando o ScenarioManager controla o tempo).</summary>
        public void SincronizarTimer(float tempoRestante, float tempoTotal)
        {
            _tempoRestante = tempoRestante;
            _tempoTotal    = tempoTotal;
            _timerAtivo    = tempoTotal > 0f;
            AtualizarTimer();
        }

        // ─── Feedback ─────────────────────────────────────────────────────────────

        public void ExibirErro(string mensagem)    => ExibirFeedback(mensagem, TipoFeedback.Erro);
        public void ExibirSucesso(string mensagem) => ExibirFeedback(mensagem, TipoFeedback.Sucesso);
        public void ExibirDica(string mensagem)    => ExibirFeedback(mensagem, TipoFeedback.Dica);

        private enum TipoFeedback { Erro, Sucesso, Dica }

        private void ExibirFeedback(string mensagem, TipoFeedback tipo)
        {
            if (_corFeedback != null) StopCoroutine(_corFeedback);
            _corFeedback = StartCoroutine(CorotinaFeedback(mensagem, tipo));
        }

        private IEnumerator CorotinaFeedback(string mensagem, TipoFeedback tipo)
        {
            if (painelFeedback == null) yield break;

            if (txtFeedback)    txtFeedback.text = mensagem;

            if (imgFeedbackIcone)
            {
                imgFeedbackIcone.sprite = tipo switch
                {
                    TipoFeedback.Erro    => spriteErro,
                    TipoFeedback.Sucesso => spriteSucesso,
                    _                    => spriteDica
                };
            }

            if (txtFeedback)
            {
                txtFeedback.color = tipo switch
                {
                    TipoFeedback.Erro    => corFeedbackErro,
                    TipoFeedback.Sucesso => corFeedbackSucesso,
                    _                    => corFeedbackDica
                };
            }

            SetPainel(painelFeedback, true);
            yield return new WaitForSeconds(duracaoFeedback);
            SetPainel(painelFeedback, false);
        }

        // ─── Painel de conquista ──────────────────────────────────────────────────

        public void ExibirConquista(string nome, string descricao)
        {
            if (_corConquista != null) StopCoroutine(_corConquista);
            _corConquista = StartCoroutine(CorotinaConquista(nome, descricao));
        }

        private IEnumerator CorotinaConquista(string nome, string descricao)
        {
            if (txtConquistaNome)       txtConquistaNome.text       = nome;
            if (txtConquistaDescricao)  txtConquistaDescricao.text  = descricao;

            SetPainel(painelConquista, true);
            yield return new WaitForSeconds(duracaoConquista);
            SetPainel(painelConquista, false);
        }

        // ─── Painel de conclusão ──────────────────────────────────────────────────

        public void ExibirConclusao(int pontuacaoFinal, bool perfeito = false)
        {
            _timerAtivo = false;

            if (txtConclusaoTitulo)
                txtConclusaoTitulo.text = perfeito ? "Perfeito!" : "Cenário Concluído!";

            if (txtConclusaoPontuacao)
                txtConclusaoPontuacao.text = $"{pontuacaoFinal} pts";

            if (txtConclusaoMensagem)
                txtConclusaoMensagem.text = perfeito
                    ? "Excelente desempenho! Todos os procedimentos foram seguidos corretamente."
                    : "Cenário finalizado. Revise os procedimentos para melhorar sua pontuação.";

            // Habilita botão de próximo apenas se houver próximo cenário disponível
            if (btnProximoCenario)
                btnProximoCenario.gameObject.SetActive(TemProximoCenario());

            SetPainel(painelConclusao, true);
        }

        // ─── Pausa ────────────────────────────────────────────────────────────────

        public void AlternarPausa()
        {
            _pausado = !_pausado;
            Time.timeScale = _pausado ? 0f : 1f;
            SetPainel(painelPausa, _pausado);
        }

        public void RetomarJogo()
        {
            _pausado       = false;
            Time.timeScale = 1f;
            SetPainel(painelPausa, false);
        }

        public void VoltarMenuPrincipal()
        {
            Time.timeScale = 1f;
            GameManager.Instance?.LoadMainMenu();
        }

        public void ReiniciarCenario()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null)
                GameManager.Instance.LoadScenario(GameManager.Instance.CurrentScenario);
        }

        public void IrProximoCenario()
        {
            if (GameManager.Instance == null) return;

            Scenario proxima = GameManager.Instance.CurrentScenario switch
            {
                Scenario.NR10_EPI          => Scenario.InstalacaoEletrica,
                Scenario.InstalacaoEletrica => Scenario.Resistores,
                _                           => Scenario.MainMenu
            };

            GameManager.Instance.LoadScenario(proxima);
        }

        // ─── Timer interno ────────────────────────────────────────────────────────

        private void AtualizarTimer()
        {
            if (_tempoTotal <= 0f) return;

            float fracao = _tempoRestante / _tempoTotal;

            // Texto mm:ss
            if (txtTimer)
            {
                int min = Mathf.FloorToInt(_tempoRestante / 60f);
                int seg = Mathf.FloorToInt(_tempoRestante % 60f);
                txtTimer.text  = $"{min:00}:{seg:00}";
                txtTimer.color = CorDoTimer(fracao);
            }

            // Fill radial/linear
            if (imgTimerFill)
            {
                imgTimerFill.fillAmount = fracao;
                imgTimerFill.color      = CorDoTimer(fracao);
            }
        }

        private Color CorDoTimer(float fracao)
        {
            if (fracao <= limiarPerigo)   return corTimerPerigo;
            if (fracao <= limiarAtencao)  return corTimerAtencao;
            return corTimerNormal;
        }

        // ─── Delta de pontuação flutuante ─────────────────────────────────────────

        private IEnumerator ExibirDelta(int delta)
        {
            if (txtPontuacaoDelta == null) yield break;

            txtPontuacaoDelta.text  = delta > 0 ? $"+{delta}" : $"{delta}";
            txtPontuacaoDelta.color = delta > 0 ? corFeedbackSucesso : corFeedbackErro;
            txtPontuacaoDelta.gameObject.SetActive(true);

            // Sobe e some em 1 segundo
            RectTransform rt       = txtPontuacaoDelta.rectTransform;
            Vector3 posInicial     = rt.localPosition;
            Vector3 posAlvo        = posInicial + Vector3.up * 60f;
            float   duracao        = 1f;
            float   t              = 0f;

            while (t < duracao)
            {
                t                 += Time.deltaTime;
                float p            = t / duracao;
                rt.localPosition   = Vector3.Lerp(posInicial, posAlvo, p);
                Color c            = txtPontuacaoDelta.color;
                c.a                = 1f - p;
                txtPontuacaoDelta.color = c;
                yield return null;
            }

            rt.localPosition = posInicial;
            txtPontuacaoDelta.gameObject.SetActive(false);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private void AtualizarTextoPontuacao()
        {
            if (txtPontuacao) txtPontuacao.text = $"{_pontuacaoAtual} pts";
        }

        private bool TemProximoCenario()
        {
            if (GameManager.Instance == null) return false;
            return GameManager.Instance.CurrentScenario != Scenario.Resistores &&
                   GameManager.Instance.CurrentScenario != Scenario.MainMenu;
        }

        private void OcultarTudo()
        {
            SetPainel(painelPausa,     false);
            SetPainel(painelConclusao, false);
            SetPainel(painelFeedback,  false);
            SetPainel(painelConquista, false);
        }

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
