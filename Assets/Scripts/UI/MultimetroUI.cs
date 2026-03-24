using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using EletricoSeguro.Resistores;

namespace EletricoSeguro.UI
{
    // ─── Tipos ────────────────────────────────────────────────────────────────────

    /// <summary>Grandeza que o multímetro está configurado para medir.</summary>
    public enum ModoMultimetro
    {
        Desligado,
        OhmsX1,       //    1 Ω  – 200 Ω
        OhmsX10,      //   10 Ω  – 2 kΩ
        OhmsX100,     //  100 Ω  – 20 kΩ
        OhmsX1K,      //  1 kΩ  – 200 kΩ
        OhmsX10K,     // 10 kΩ  – 2 MΩ
        TensaoCC,     // fora de contexto — gera erro de escala
        TensaoCA,
        Corrente
    }

    /// <summary>Estado das ponteiras em relação ao resistor.</summary>
    public enum EstadoPonteiras
    {
        Desconectadas,
        UmaConectada,
        AmbassConectadas
    }

    // ─── MultimetroUI ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Minigame de medição de resistência com multímetro virtual.
    ///
    /// Fluxo:
    ///   1. ScenarioManager chama AbrirParaResistor(id, valorNominal, tolerancia%)
    ///   2. Jogador gira o seletor de escala até a faixa correta de Ohms
    ///   3. Conecta as ponteiras ao resistor (botões ou interação XR)
    ///   4. Display LCD simula leitura com ruído ±2%
    ///   5. Botão Confirmar → SubmeterMedicaoMultimetro(id, valorLido)
    ///   6. Feedback visual + sonoro + fecha o painel
    ///
    /// Erros pedagógicos detectados:
    ///   - Escala errada (OL / sobrecarga, ou valor irrealisticamente pequeno)
    ///   - Modo errado (tensão/corrente em vez de Ohms)
    ///   - Ponteiras invertidas (sem efeito em Ohms, mas mostrar aviso)
    ///   - Confirmar sem ponteiras conectadas
    /// </summary>
    public class MultimetroUI : MonoBehaviour
    {
        // ─── Painel principal ─────────────────────────────────────────────────────

        [Header("Painel")]
        [SerializeField] private GameObject painelRaiz;
        [SerializeField] private Button     btnFechar;
        [SerializeField] private Button     btnConfirmar;
        [SerializeField] private Button     btnDica;
        [SerializeField] private Button     btnLigarDesligar;
        [SerializeField] private Animator   animPainel;

        // ─── Display LCD ──────────────────────────────────────────────────────────

        [Header("Display LCD")]
        [SerializeField] private TMP_Text   txtDisplay;           // "1.002"
        [SerializeField] private TMP_Text   txtUnidade;           // "kΩ"
        [SerializeField] private TMP_Text   txtModo;              // "Ω × 1k"
        [SerializeField] private GameObject indicadorOL;          // "OL" sobrecarga
        [SerializeField] private GameObject indicadorNegativo;    // sinal de —
        [SerializeField] private Image      imgDisplayFundo;
        [SerializeField] private Color      corDisplayLigado  = new Color(0.13f, 0.20f, 0.13f);
        [SerializeField] private Color      corDisplayDesligado = new Color(0.08f, 0.08f, 0.08f);
        [SerializeField] private Color      corDisplayErro    = new Color(0.20f, 0.05f, 0.05f);

        // ─── Seletor de escala (dial rotativo) ───────────────────────────────────

        [Header("Seletor de Escala")]
        [SerializeField] private Button     btnDialAnterior;
        [SerializeField] private Button     btnDialProximo;
        [SerializeField] private TMP_Text   txtEscalaAtual;       // "× 1kΩ"
        [SerializeField] private Image      imgDialIcone;
        [SerializeField] private Transform  trfDialAgulha;        // rotação visual do dial
        [SerializeField] private Sprite[]   spritesEscalas;       // ícones por modo

        // ─── Ponteiras ────────────────────────────────────────────────────────────

        [Header("Ponteiras")]
        [SerializeField] private Button     btnConectarVermelha;
        [SerializeField] private Button     btnConectarPreta;
        [SerializeField] private Image      imgPonteiraVermelha;
        [SerializeField] private Image      imgPonteiraPreta;
        [SerializeField] private Color      corPonteiraConectada    = new Color(0.2f, 0.9f, 0.2f);
        [SerializeField] private Color      corPonteiraDesconectada = new Color(0.6f, 0.6f, 0.6f);
        [SerializeField] private TMP_Text   txtStatusPonteiras;    // "Conecte ambas as ponteiras"

        // ─── Resistor em medição ──────────────────────────────────────────────────

        [Header("Resistor em Medição")]
        [SerializeField] private TMP_Text   txtNomeResistor;
        [SerializeField] private Image      imgResistorDestaque;
        [SerializeField] private TMP_Text   txtDicaEscala;         // "Faixa sugerida: ×1kΩ"

        // ─── Resultado ────────────────────────────────────────────────────────────

        [Header("Resultado")]
        [SerializeField] private GameObject painelResultado;
        [SerializeField] private Image      imgResultadoIcone;
        [SerializeField] private TMP_Text   txtResultadoMensagem;
        [SerializeField] private TMP_Text   txtResultadoValor;
        [SerializeField] private Color      corSucesso = new Color(0.2f, 0.85f, 0.2f);
        [SerializeField] private Color      corErro    = new Color(0.9f, 0.2f, 0.2f);

        // ─── Estado interno ───────────────────────────────────────────────────────

        private string           _resistorIdAtual  = "";
        private float            _valorNominalOhms = 0f;
        private float            _toleranciaPct    = 5f;
        private ModoMultimetro   _modoAtual        = ModoMultimetro.OhmsX1K;
        private EstadoPonteiras  _ponteiras        = EstadoPonteiras.Desconectadas;
        private bool             _ponteiraVermelha = false;
        private bool             _ponteiraPreta    = false;
        private bool             _ligado           = true;
        private bool             _aguardandoResposta = true;
        private float            _valorMedidoAtual = 0f;

        private Coroutine        _corDisplay;
        private Coroutine        _corRuido;

        private ScenarioManager_Resistores _manager;

        // ─── Modos disponíveis (ordem do dial) ───────────────────────────────────

        private static readonly ModoMultimetro[] OrdemDial =
        {
            ModoMultimetro.Desligado,
            ModoMultimetro.TensaoCA,
            ModoMultimetro.TensaoCC,
            ModoMultimetro.Corrente,
            ModoMultimetro.OhmsX10K,
            ModoMultimetro.OhmsX1K,
            ModoMultimetro.OhmsX100,
            ModoMultimetro.OhmsX10,
            ModoMultimetro.OhmsX1,
        };

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            painelRaiz?.SetActive(false);
            _manager = FindFirstObjectByType<ScenarioManager_Resistores>();
        }

        private void Start() => RegistrarBotoes();

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Abre o multímetro para medir um resistor específico.
        /// Chamado pelo ScenarioManager quando o jogador inicia a fase de medição.
        /// </summary>
        public void AbrirParaResistor(string resistorId, float valorNominalOhms,
                                      float toleranciaPct = 5f, string nomeResistor = "")
        {
            _resistorIdAtual    = resistorId;
            _valorNominalOhms   = valorNominalOhms;
            _toleranciaPct      = toleranciaPct;
            _aguardandoResposta = true;
            _ponteiraVermelha   = false;
            _ponteiraPreta      = false;
            _ponteiras          = EstadoPonteiras.Desconectadas;
            _ligado             = true;
            _modoAtual          = ModoMultimetro.OhmsX1K;   // escala inicial padrão

            if (txtNomeResistor) txtNomeResistor.text = string.IsNullOrEmpty(nomeResistor)
                                                        ? $"Resistor {resistorId}"
                                                        : nomeResistor;

            if (txtDicaEscala)   txtDicaEscala.text   = $"Valor esperado ≈ {MedidaUtils.FormatarOhms(valorNominalOhms)}";
            SetPainel(painelResultado, false);
            if (btnConfirmar) btnConfirmar.interactable = true;

            painelRaiz?.SetActive(true);
            if (animPainel) animPainel.SetTrigger("Abrir");

            AtualizarDial();
            AtualizarPonteiras();
            IniciarDisplay();
            AudioManager.Instance?.TocarPainelAbrir();
        }

        public void FecharPainel()
        {
            PararDisplay();
            AudioManager.Instance?.TocarPainelFechar();

            if (animPainel != null)
                StartCoroutine(FecharComAnimacao());
            else
                painelRaiz?.SetActive(false);
        }

        // ─── Registro de botões ───────────────────────────────────────────────────

        private void RegistrarBotoes()
        {
            btnDialAnterior?  .onClick.AddListener(() => CiclarDial(-1));
            btnDialProximo?   .onClick.AddListener(() => CiclarDial(+1));
            btnConectarVermelha?.onClick.AddListener(AlternarPonteiraVermelha);
            btnConectarPreta?   .onClick.AddListener(AlternarPonteiraPreta);
            btnLigarDesligar? .onClick.AddListener(AlternarLigado);
            btnConfirmar?     .onClick.AddListener(Confirmar);
            btnDica?          .onClick.AddListener(ExibirDica);
            btnFechar?        .onClick.AddListener(FecharPainel);
        }

        // ─── Seletor de escala ────────────────────────────────────────────────────

        private void CiclarDial(int direcao)
        {
            int idx    = System.Array.IndexOf(OrdemDial, _modoAtual);
            idx        = (int)Mathf.Repeat(idx + direcao, OrdemDial.Length);
            _modoAtual = OrdemDial[idx];

            AtualizarDial();
            AtualizarDisplay();
            AudioManager.Instance?.TocarBotaoClick();

            if (_modoAtual == ModoMultimetro.Desligado)
            {
                _ligado = false;
                AtualizarDisplayDesligado();
            }
            else
            {
                _ligado = true;
            }
        }

        private void AtualizarDial()
        {
            if (txtEscalaAtual) txtEscalaAtual.text = MedidaUtils.NomeModo(_modoAtual);

            // Gira a agulha do dial (36° por posição)
            if (trfDialAgulha)
            {
                int idx = System.Array.IndexOf(OrdemDial, _modoAtual);
                float angulo = idx * (360f / OrdemDial.Length);
                trfDialAgulha.localRotation = Quaternion.Euler(0f, 0f, -angulo);
            }

            if (imgDialIcone && spritesEscalas != null)
            {
                int idx = System.Array.IndexOf(OrdemDial, _modoAtual);
                if (idx >= 0 && idx < spritesEscalas.Length)
                    imgDialIcone.sprite = spritesEscalas[idx];
            }
        }

        // ─── Ponteiras ────────────────────────────────────────────────────────────

        private void AlternarPonteiraVermelha()
        {
            _ponteiraVermelha = !_ponteiraVermelha;
            AtualizarPonteiras();
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void AlternarPonteiraPreta()
        {
            _ponteiraPreta = !_ponteiraPreta;
            AtualizarPonteiras();
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void AtualizarPonteiras()
        {
            if (imgPonteiraVermelha)
                imgPonteiraVermelha.color = _ponteiraVermelha ? corPonteiraConectada : corPonteiraDesconectada;

            if (imgPonteiraPreta)
                imgPonteiraPreta.color = _ponteiraPreta ? corPonteiraConectada : corPonteiraDesconectada;

            _ponteiras = (_ponteiraVermelha && _ponteiraPreta) ? EstadoPonteiras.AmbassConectadas
                       : (_ponteiraVermelha || _ponteiraPreta) ? EstadoPonteiras.UmaConectada
                       : EstadoPonteiras.Desconectadas;

            if (txtStatusPonteiras)
            {
                txtStatusPonteiras.text = _ponteiras switch
                {
                    EstadoPonteiras.AmbassConectadas => "Ponteiras conectadas",
                    EstadoPonteiras.UmaConectada     => "Conecte a outra ponteira",
                    _                                => "Conecte ambas as ponteiras"
                };
            }

            // Atualiza o display quando as duas são conectadas
            if (_ponteiras == EstadoPonteiras.AmbassConectadas)
                IniciarRuidoDisplay();
            else
                PararRuido();
        }

        // ─── Ligar / Desligar ─────────────────────────────────────────────────────

        private void AlternarLigado()
        {
            _ligado = !_ligado;
            if (_ligado)
            {
                _modoAtual = ModoMultimetro.OhmsX1K;
                AtualizarDial();
                IniciarDisplay();
            }
            else
            {
                AtualizarDisplayDesligado();
            }
            AudioManager.Instance?.TocarBotaoClick();
        }

        // ─── Display LCD ──────────────────────────────────────────────────────────

        private void IniciarDisplay()
        {
            PararDisplay();
            _corDisplay = StartCoroutine(AnimacaoLigando());
        }

        private void PararDisplay()
        {
            if (_corDisplay  != null) { StopCoroutine(_corDisplay);  _corDisplay  = null; }
            PararRuido();
        }

        private void PararRuido()
        {
            if (_corRuido != null) { StopCoroutine(_corRuido); _corRuido = null; }
        }

        private IEnumerator AnimacaoLigando()
        {
            // Pisca o display ao ligar (efeito LCD)
            if (imgDisplayFundo) imgDisplayFundo.color = corDisplayLigado;
            if (txtDisplay)      txtDisplay.text       = "8888";
            if (txtUnidade)      txtUnidade.text       = "";

            yield return new WaitForSeconds(0.4f);
            if (txtDisplay) txtDisplay.text = "----";
            yield return new WaitForSeconds(0.3f);

            AtualizarDisplay();
        }

        private void AtualizarDisplay()
        {
            if (!_ligado) { AtualizarDisplayDesligado(); return; }
            if (imgDisplayFundo) imgDisplayFundo.color = corDisplayLigado;

            bool modoOhms = MedidaUtils.EhModoOhms(_modoAtual);

            // Modo errado (tensão/corrente)
            if (!modoOhms && _modoAtual != ModoMultimetro.Desligado)
            {
                if (imgDisplayFundo) imgDisplayFundo.color = corDisplayErro;
                SetTextoDisplay("Err", "");
                if (txtModo) txtModo.text = MedidaUtils.NomeModo(_modoAtual);
                SetPainel(indicadorOL, false);
                return;
            }

            if (_ponteiras != EstadoPonteiras.AmbassConectadas)
            {
                SetTextoDisplay("----", "");
                if (txtModo) txtModo.text = MedidaUtils.NomeModo(_modoAtual);
                SetPainel(indicadorOL, false);
                return;
            }

            // Verifica sobrecarga (escala muito baixa)
            float fatorEscala = MedidaUtils.FatorDaEscala(_modoAtual);
            bool  sobrecarga  = _valorNominalOhms > fatorEscala * 200f;

            if (sobrecarga)
            {
                SetTextoDisplay("", "");
                SetPainel(indicadorOL, true);
                if (txtModo) txtModo.text = MedidaUtils.NomeModo(_modoAtual);
                return;
            }

            SetPainel(indicadorOL, false);

            // Leitura com ruído ±2%
            float ruido        = _valorNominalOhms * Random.Range(-0.02f, 0.02f);
            _valorMedidoAtual  = _valorNominalOhms + ruido;

            (string display, string unidade) = MedidaUtils.FormatarDisplay(_valorMedidoAtual, _modoAtual);
            SetTextoDisplay(display, unidade);
            if (txtModo) txtModo.text = MedidaUtils.NomeModo(_modoAtual);
        }

        private void IniciarRuidoDisplay()
        {
            PararRuido();
            if (_ligado && MedidaUtils.EhModoOhms(_modoAtual))
                _corRuido = StartCoroutine(CorotinaRuido());
        }

        private IEnumerator CorotinaRuido()
        {
            // Simula a estabilização do display: flutua e converge
            float t = 0f;
            while (t < 1.5f)
            {
                t += Time.deltaTime;
                float fatorRuido = Mathf.Lerp(0.08f, 0.005f, t / 1.5f); // ruído diminui
                float ruido      = _valorNominalOhms * Random.Range(-fatorRuido, fatorRuido);
                _valorMedidoAtual = _valorNominalOhms + ruido;

                float fatorEscala = MedidaUtils.FatorDaEscala(_modoAtual);
                bool  sobrecarga  = _valorNominalOhms > fatorEscala * 200f;

                if (!sobrecarga)
                {
                    (string display, string unidade) = MedidaUtils.FormatarDisplay(_valorMedidoAtual, _modoAtual);
                    SetTextoDisplay(display, unidade);
                }
                yield return new WaitForSeconds(0.08f);
            }

            // Valor estabilizado — pequenas flutuações residuais
            while (true)
            {
                float ruido       = _valorNominalOhms * Random.Range(-0.005f, 0.005f);
                _valorMedidoAtual = _valorNominalOhms + ruido;

                float fatorEscala = MedidaUtils.FatorDaEscala(_modoAtual);
                if (_valorNominalOhms <= fatorEscala * 200f)
                {
                    (string display, string unidade) = MedidaUtils.FormatarDisplay(_valorMedidoAtual, _modoAtual);
                    SetTextoDisplay(display, unidade);
                }
                yield return new WaitForSeconds(0.25f);
            }
        }

        private void AtualizarDisplayDesligado()
        {
            PararDisplay();
            if (imgDisplayFundo) imgDisplayFundo.color = corDisplayDesligado;
            SetTextoDisplay("", "");
            SetPainel(indicadorOL, false);
            if (txtModo) txtModo.text = "";
        }

        private void SetTextoDisplay(string valor, string unidade)
        {
            if (txtDisplay) txtDisplay.text = valor;
            if (txtUnidade) txtUnidade.text = unidade;
        }

        // ─── Confirmar ────────────────────────────────────────────────────────────

        private void Confirmar()
        {
            if (!_aguardandoResposta) return;

            // Validações pedagógicas
            if (!_ligado)
            {
                HUDManager.Instance?.ExibirErro("Ligue o multímetro antes de medir.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (!MedidaUtils.EhModoOhms(_modoAtual))
            {
                HUDManager.Instance?.ExibirErro(
                    $"Modo incorreto: {MedidaUtils.NomeModo(_modoAtual)}. " +
                    "Selecione a escala de Ohms (Ω) para medir resistência.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (_ponteiras != EstadoPonteiras.AmbassConectadas)
            {
                HUDManager.Instance?.ExibirErro("Conecte ambas as ponteiras ao resistor antes de confirmar.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            float fatorEscala = MedidaUtils.FatorDaEscala(_modoAtual);
            if (_valorNominalOhms > fatorEscala * 200f)
            {
                HUDManager.Instance?.ExibirErro(
                    "Sobrecarga (OL)! Aumente a escala de medição.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (fatorEscala > 0f && _valorNominalOhms < fatorEscala * 0.05f)
            {
                HUDManager.Instance?.ExibirErro(
                    "Escala muito alta para este resistor. Reduza a escala para uma leitura precisa.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            _aguardandoResposta = false;
            if (btnConfirmar) btnConfirmar.interactable = false;
            AudioManager.Instance?.TocarMedicao();

            _manager?.SubmeterMedicaoMultimetro(_resistorIdAtual, _valorMedidoAtual);
        }

        /// <summary>
        /// Callback conectado ao UnityEvent OnResistorMedido(Resistor, float, bool).
        /// Exibe o painel de resultado com verde ou vermelho.
        /// </summary>
        public void OnResistorMedidoCallback(float valorMedido, bool correto)
        {
            SetPainel(painelResultado, true);
            PararRuido();

            if (imgResultadoIcone)   imgResultadoIcone.color   = correto ? corSucesso : corErro;
            if (txtResultadoValor)   txtResultadoValor.text    = MedidaUtils.FormatarOhms(valorMedido);

            if (txtResultadoMensagem)
            {
                txtResultadoMensagem.text  = correto
                    ? $"Medição correta!\n{MedidaUtils.FormatarOhms(valorMedido)} dentro da tolerância."
                    : $"Leitura fora da tolerância (±{_toleranciaPct}%).\n" +
                      $"Verifique a escala e repita.";
                txtResultadoMensagem.color = correto ? corSucesso : corErro;
            }

            StartCoroutine(FecharAposResultado(correto));
        }

        private IEnumerator FecharAposResultado(bool correto)
        {
            yield return new WaitForSeconds(correto ? 2f : 2.8f);
            FecharPainel();
        }

        // ─── Dica ─────────────────────────────────────────────────────────────────

        private void ExibirDica()
        {
            ModoMultimetro modoIdeal = MedidaUtils.ModoIdealParaValor(_valorNominalOhms);
            string dica =
                "Como usar o multímetro:\n" +
                "  1. Ligue o aparelho\n" +
                "  2. Gire o dial para a escala de Ω adequada\n" +
                "  3. Conecte ponta vermelha ao + e preta ao –\n" +
                "  4. Aguarde o display estabilizar\n" +
                "  5. Confirme a leitura\n\n" +
                $"Dica: para {MedidaUtils.FormatarOhms(_valorNominalOhms)}, use a escala {MedidaUtils.NomeModo(modoIdeal)}.";

            HUDManager.Instance?.ExibirDica(dica);
            AudioManager.Instance?.TocarDica();
        }

        // ─── Fechar com animação ──────────────────────────────────────────────────

        private IEnumerator FecharComAnimacao()
        {
            if (animPainel) animPainel.SetTrigger("Fechar");
            yield return new WaitForSeconds(0.3f);
            painelRaiz?.SetActive(false);
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
