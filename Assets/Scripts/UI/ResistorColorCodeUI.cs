using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using EletricoSeguro.Resistores;

namespace EletricoSeguro.UI
{
    // ─── Estado do minigame ───────────────────────────────────────────────────────

    /// <summary>Qual faixa o jogador está selecionando no momento.</summary>
    public enum FaixaSelecionada { Faixa1, Faixa2, Multiplicador, Tolerancia }

    // ─── ResistorColorCodeUI ──────────────────────────────────────────────────────

    /// <summary>
    /// Minigame de leitura do código de cores de resistores.
    ///
    /// Fluxo:
    ///   1. ScenarioManager exibe um resistor → chama AbrirParaResistor(id, f1, f2, mult, tol)
    ///   2. Jogador seleciona uma faixa ativa (Faixa1..Tolerancia) via botões de seta
    ///   3. Ao confirmar, o painel calcula o valor e chama ScenarioManager.SubmeterLeituraCodigo()
    ///   4. HUD exibe feedback de acerto/erro; painel fecha após resposta
    ///
    /// Componentes esperados no Canvas World Space (preso à mesa/bancada VR):
    ///   - Visualizador 3D do resistor (imagem com 4 faixas coloridas)
    ///   - Seletores de cor por faixa (botão ◄ ►)
    ///   - Tabela de referência de cores (toggle mostrar/ocultar)
    ///   - Cálculo em tempo real do valor estimado
    ///   - Botão Confirmar e Dica
    /// </summary>
    public class ResistorColorCodeUI : MonoBehaviour
    {
        // ─── Painel principal ─────────────────────────────────────────────────────

        [Header("Painel")]
        [SerializeField] private GameObject painelRaiz;
        [SerializeField] private Button     btnFechar;
        [SerializeField] private Button     btnConfirmar;
        [SerializeField] private Button     btnDica;
        [SerializeField] private Button     btnToggleTabelaCores;
        [SerializeField] private GameObject painelTabelaCores;
        [SerializeField] private Animator   animPainel;

        // ─── Visualizador do resistor ─────────────────────────────────────────────

        [Header("Visualizador do Resistor")]
        [SerializeField] private TMP_Text   txtNomeResistor;
        [SerializeField] private Image      imgCorpoResistor;
        [SerializeField] private Image      imgFaixa1;
        [SerializeField] private Image      imgFaixa2;
        [SerializeField] private Image      imgFaixaMultiplicador;
        [SerializeField] private Image      imgFaixaTolerancia;
        [SerializeField] private Image      imgDestaqueFaixaAtiva;  // borda animada

        // ─── Seletores de faixa ───────────────────────────────────────────────────

        [Header("Seletor — Faixa 1 (1º dígito)")]
        [SerializeField] private Button     btnF1Anterior;
        [SerializeField] private Button     btnF1Proximo;
        [SerializeField] private Image      imgF1CorAtual;
        [SerializeField] private TMP_Text   txtF1NomeCor;
        [SerializeField] private TMP_Text   txtF1Valor;           // "1"

        [Header("Seletor — Faixa 2 (2º dígito)")]
        [SerializeField] private Button     btnF2Anterior;
        [SerializeField] private Button     btnF2Proximo;
        [SerializeField] private Image      imgF2CorAtual;
        [SerializeField] private TMP_Text   txtF2NomeCor;
        [SerializeField] private TMP_Text   txtF2Valor;           // "0"

        [Header("Seletor — Multiplicador (3ª faixa)")]
        [SerializeField] private Button     btnMultAnterior;
        [SerializeField] private Button     btnMultProximo;
        [SerializeField] private Image      imgMultCorAtual;
        [SerializeField] private TMP_Text   txtMultNomeCor;
        [SerializeField] private TMP_Text   txtMultValor;         // "×100"

        [Header("Seletor — Tolerância (4ª faixa)")]
        [SerializeField] private Button     btnTolAnterior;
        [SerializeField] private Button     btnTolProximo;
        [SerializeField] private Image      imgTolCorAtual;
        [SerializeField] private TMP_Text   txtTolNomeCor;
        [SerializeField] private TMP_Text   txtTolValor;          // "±5%"

        // ─── Resultado em tempo real ──────────────────────────────────────────────

        [Header("Resultado")]
        [SerializeField] private TMP_Text   txtValorCalculado;    // "1.000 Ω"
        [SerializeField] private TMP_Text   txtFaixaTolerancia;   // "950 Ω – 1.050 Ω"
        [SerializeField] private TMP_Text   txtFormula;           // "(1×10) × 10² = 1000 Ω"
        [SerializeField] private Image      imgIndicadorResultado; // verde/vermelho após confirmar
        [SerializeField] private TMP_Text   txtFeedbackResultado;  // "Correto!" / "Tente novamente"

        // ─── Tabela de referência ─────────────────────────────────────────────────

        [Header("Tabela de Cores (referência)")]
        [SerializeField] private Transform  containerLinhasCores;
        [SerializeField] private GameObject prefabLinhaCor;       // TxtCor | ImgAmostra | TxtDigito | TxtMult

        // ─── Paleta de cores das faixas ───────────────────────────────────────────

        [Header("Paleta de Cores")]
        [SerializeField] private Color corPreto     = new Color(0.05f, 0.05f, 0.05f);
        [SerializeField] private Color corMarrom    = new Color(0.40f, 0.20f, 0.05f);
        [SerializeField] private Color corVermelho  = new Color(0.85f, 0.10f, 0.10f);
        [SerializeField] private Color corLaranja   = new Color(1.00f, 0.50f, 0.00f);
        [SerializeField] private Color corAmarelo   = new Color(1.00f, 0.90f, 0.00f);
        [SerializeField] private Color corVerde     = new Color(0.10f, 0.70f, 0.20f);
        [SerializeField] private Color corAzul      = new Color(0.10f, 0.35f, 0.90f);
        [SerializeField] private Color corVioleta   = new Color(0.60f, 0.15f, 0.80f);
        [SerializeField] private Color corCinza     = new Color(0.50f, 0.50f, 0.50f);
        [SerializeField] private Color corBranco    = new Color(0.95f, 0.95f, 0.95f);
        [SerializeField] private Color corOuro      = new Color(0.83f, 0.68f, 0.21f);
        [SerializeField] private Color corPrata     = new Color(0.75f, 0.75f, 0.75f);

        [Header("Destaque de faixa ativa")]
        [SerializeField] private Color corDestaqueFaixa = new Color(1f, 0.92f, 0.02f, 0.9f);

        // ─── Estado interno ───────────────────────────────────────────────────────

        private string            _resistorIdAtual = "";
        private FaixaCor          _f1              = FaixaCor.Marrom;
        private FaixaCor          _f2              = FaixaCor.Preto;
        private FaixaCor          _mult            = FaixaCor.Vermelho;
        private Tolerancia        _tol             = Tolerancia.Ouro;
        private FaixaSelecionada  _faixaAtiva      = FaixaSelecionada.Faixa1;
        private bool              _aguardandoResposta = true;
        private bool              _tabelaVisivel   = false;
        private Coroutine         _corAnimDestaque;

        private ScenarioManager_Resistores _manager;

        // ─── Tabela de multiplicadores por faixa ──────────────────────────────────

        private static readonly FaixaCor[] CorsFaixa = (FaixaCor[])System.Enum.GetValues(typeof(FaixaCor));
        private static readonly Tolerancia[] CorsTolerancia = { Tolerancia.Ouro, Tolerancia.Prata, Tolerancia.Nenhum };

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            painelRaiz?.SetActive(false);
            _manager = FindFirstObjectByType<ScenarioManager_Resistores>();
        }

        private void Start()
        {
            RegistrarBotoes();
            GerarTabelaCores();
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Abre o painel para o resistor especificado.
        /// Chamado pelo ScenarioManager quando o jogador interage com um resistor.
        /// </summary>
        public void AbrirParaResistor(string resistorId,
                                      FaixaCor f1, FaixaCor f2,
                                      FaixaCor mult, Tolerancia tol,
                                      string nomeResistor = "")
        {
            _resistorIdAtual    = resistorId;
            _f1                 = f1;
            _f2                 = f2;
            _mult               = mult;
            _tol                = tol;
            _aguardandoResposta = true;
            _faixaAtiva         = FaixaSelecionada.Faixa1;

            if (txtNomeResistor) txtNomeResistor.text = string.IsNullOrEmpty(nomeResistor)
                                                        ? $"Resistor {resistorId}"
                                                        : nomeResistor;

            if (imgIndicadorResultado) imgIndicadorResultado.gameObject.SetActive(false);
            if (txtFeedbackResultado)  txtFeedbackResultado.gameObject.SetActive(false);
            if (btnConfirmar)          btnConfirmar.interactable = true;

            SetPainel(painelTabelaCores, false);
            _tabelaVisivel = false;

            painelRaiz?.SetActive(true);
            if (animPainel) animPainel.SetTrigger("Abrir");

            AtualizarTudo();
            AnimarDestaqueFaixa();
            AudioManager.Instance?.TocarPainelAbrir();
        }

        public void FecharPainel()
        {
            if (_corAnimDestaque != null) StopCoroutine(_corAnimDestaque);
            AudioManager.Instance?.TocarPainelFechar();

            if (animPainel != null)
                StartCoroutine(FecharComAnimacao());
            else
                painelRaiz?.SetActive(false);
        }

        // ─── Registro de botões ───────────────────────────────────────────────────

        private void RegistrarBotoes()
        {
            // Faixa 1
            btnF1Anterior?.onClick.AddListener(() => CiclarFaixaCor(ref _f1, -1, imgFaixa1, txtF1NomeCor, txtF1Valor, imgF1CorAtual));
            btnF1Proximo? .onClick.AddListener(() => CiclarFaixaCor(ref _f1, +1, imgFaixa1, txtF1NomeCor, txtF1Valor, imgF1CorAtual));

            // Faixa 2
            btnF2Anterior?.onClick.AddListener(() => CiclarFaixaCor(ref _f2, -1, imgFaixa2, txtF2NomeCor, txtF2Valor, imgF2CorAtual));
            btnF2Proximo? .onClick.AddListener(() => CiclarFaixaCor(ref _f2, +1, imgFaixa2, txtF2NomeCor, txtF2Valor, imgF2CorAtual));

            // Multiplicador
            btnMultAnterior?.onClick.AddListener(() => CiclarFaixaCor(ref _mult, -1, imgFaixaMultiplicador, txtMultNomeCor, txtMultValor, imgMultCorAtual));
            btnMultProximo? .onClick.AddListener(() => CiclarFaixaCor(ref _mult, +1, imgFaixaMultiplicador, txtMultNomeCor, txtMultValor, imgMultCorAtual));

            // Tolerância
            btnTolAnterior?.onClick.AddListener(() => CiclarTolerancia(-1));
            btnTolProximo? .onClick.AddListener(() => CiclarTolerancia(+1));

            // Ações
            btnConfirmar?         .onClick.AddListener(Confirmar);
            btnDica?              .onClick.AddListener(ExibirDica);
            btnFechar?            .onClick.AddListener(FecharPainel);
            btnToggleTabelaCores? .onClick.AddListener(ToggleTabelaCores);
        }

        // ─── Ciclar seletores ─────────────────────────────────────────────────────

        private void CiclarFaixaCor(ref FaixaCor faixa, int direcao,
                                    Image imgFaixaResistor, TMP_Text txtNome,
                                    TMP_Text txtValor, Image imgSeletor)
        {
            int idx    = System.Array.IndexOf(CorsFaixa, faixa);
            idx        = (int)Mathf.Repeat(idx + direcao, CorsFaixa.Length);
            faixa      = CorsFaixa[idx];

            AtualizarSeletor(faixa, imgFaixaResistor, txtNome, txtValor, imgSeletor);
            AtualizarResultado();
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void CiclarTolerancia(int direcao)
        {
            int idx  = System.Array.IndexOf(CorsTolerancia, _tol);
            idx      = (int)Mathf.Repeat(idx + direcao, CorsTolerancia.Length);
            _tol     = CorsTolerancia[idx];

            AtualizarSeletorTolerancia();
            AtualizarResultado();
            AudioManager.Instance?.TocarBotaoClick();
        }

        // ─── Confirmar resposta ───────────────────────────────────────────────────

        private void Confirmar()
        {
            if (!_aguardandoResposta || string.IsNullOrEmpty(_resistorIdAtual)) return;

            float valorInformado = CalcularValor(_f1, _f2, _mult);

            _aguardandoResposta = false;
            if (btnConfirmar) btnConfirmar.interactable = false;

            _manager?.SubmeterLeituraCodigo(_resistorIdAtual, valorInformado);

            // Feedback visual imediato (o resultado real vem pelo evento do ScenarioManager)
            StartCoroutine(ExibirFeedbackVisual(valorInformado));
        }

        private IEnumerator ExibirFeedbackVisual(float valorInformado)
        {
            // Aguarda 1 frame para o ScenarioManager processar
            yield return null;

            // Verifica se acertou comparando com tolerância (sem acessar campos privados do manager)
            // A confirmação visual definitiva virá pelo UnityEvent OnResistorLido
            if (imgIndicadorResultado) imgIndicadorResultado.gameObject.SetActive(true);
            if (txtFeedbackResultado)  txtFeedbackResultado.gameObject.SetActive(true);

            yield return new WaitForSeconds(1.8f);
            FecharPainel();
        }

        /// <summary>
        /// Chamado pelo UnityEvent OnResistorLido do ScenarioManager (resistor, correto).
        /// Exibe verde ou vermelho no indicador.
        /// </summary>
        public void OnResistorLidoCallback(bool correto)
        {
            if (imgIndicadorResultado)
            {
                imgIndicadorResultado.gameObject.SetActive(true);
                imgIndicadorResultado.color = correto
                    ? new Color(0.2f, 0.85f, 0.2f)
                    : new Color(0.9f, 0.2f, 0.2f);
            }

            if (txtFeedbackResultado)
            {
                txtFeedbackResultado.gameObject.SetActive(true);
                txtFeedbackResultado.text  = correto ? "Correto!" : "Valor incorreto. Tente novamente.";
                txtFeedbackResultado.color = correto
                    ? new Color(0.2f, 0.85f, 0.2f)
                    : new Color(0.9f, 0.2f, 0.2f);
            }
        }

        // ─── Dica ─────────────────────────────────────────────────────────────────

        private void ExibirDica()
        {
            string dica =
                "Leia da esquerda para a direita:\n" +
                "  Faixa 1 → 1º dígito\n" +
                "  Faixa 2 → 2º dígito\n" +
                "  Faixa 3 → Multiplicador (×10ⁿ)\n" +
                "  Faixa 4 → Tolerância (Ouro=±5%, Prata=±10%)\n\n" +
                $"Valor atual: {FormatarOhms(CalcularValor(_f1, _f2, _mult))}";

            HUDManager.Instance?.ExibirDica(dica);
            AudioManager.Instance?.TocarDica();
        }

        // ─── Tabela de referência ─────────────────────────────────────────────────

        private void ToggleTabelaCores()
        {
            _tabelaVisivel = !_tabelaVisivel;
            SetPainel(painelTabelaCores, _tabelaVisivel);
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void GerarTabelaCores()
        {
            if (prefabLinhaCor == null || containerLinhasCores == null) return;

            foreach (FaixaCor cor in CorsFaixa)
            {
                GameObject linha = Instantiate(prefabLinhaCor, containerLinhasCores);
                TMP_Text[] textos = linha.GetComponentsInChildren<TMP_Text>();
                Image[]    imagens = linha.GetComponentsInChildren<Image>();

                // Estrutura esperada no prefab: [ImgAmostra | TxtNomeCor | TxtDigito | TxtMultiplicador]
                if (imagens.Length > 0)  imagens[0].color  = CorDaFaixa(cor);
                if (textos.Length > 0)   textos[0].text    = NomeDaCor(cor);
                if (textos.Length > 1)   textos[1].text    = ((int)cor).ToString();
                if (textos.Length > 2)   textos[2].text    = $"×{FormatarMultiplicador(cor)}";
            }

            // Linha extra: tolerâncias
            foreach (Tolerancia tol in CorsTolerancia)
            {
                GameObject linha = Instantiate(prefabLinhaCor, containerLinhasCores);
                TMP_Text[] textos  = linha.GetComponentsInChildren<TMP_Text>();
                Image[]    imagens = linha.GetComponentsInChildren<Image>();

                Color corTol = tol == Tolerancia.Ouro ? corOuro : corPrata;
                if (imagens.Length > 0) imagens[0].color = corTol;
                if (textos.Length > 0)  textos[0].text   = tol == Tolerancia.Ouro ? "Ouro" : tol == Tolerancia.Prata ? "Prata" : "Nenhuma";
                if (textos.Length > 1)  textos[1].text   = "—";
                if (textos.Length > 2)  textos[2].text   = $"±{(int)tol}%";
            }
        }

        // ─── Atualização de UI ────────────────────────────────────────────────────

        private void AtualizarTudo()
        {
            AtualizarSeletor(_f1,   imgFaixa1,               txtF1NomeCor,   txtF1Valor,   imgF1CorAtual);
            AtualizarSeletor(_f2,   imgFaixa2,               txtF2NomeCor,   txtF2Valor,   imgF2CorAtual);
            AtualizarSeletor(_mult, imgFaixaMultiplicador,   txtMultNomeCor, txtMultValor, imgMultCorAtual);
            AtualizarSeletorTolerancia();
            AtualizarResultado();
        }

        private void AtualizarSeletor(FaixaCor cor, Image imgFaixaResistor,
                                      TMP_Text txtNome, TMP_Text txtValor, Image imgSeletor)
        {
            Color c = CorDaFaixa(cor);
            if (imgFaixaResistor) imgFaixaResistor.color = c;
            if (imgSeletor)       imgSeletor.color       = c;
            if (txtNome)          txtNome.text           = NomeDaCor(cor);
            if (txtValor)         txtValor.text          = ((int)cor).ToString();
        }

        private void AtualizarSeletorTolerancia()
        {
            Color c = _tol == Tolerancia.Ouro ? corOuro : _tol == Tolerancia.Prata ? corPrata : corBranco;
            if (imgFaixaTolerancia) imgFaixaTolerancia.color = c;
            if (imgTolCorAtual)     imgTolCorAtual.color     = c;
            if (txtTolNomeCor)      txtTolNomeCor.text       = _tol == Tolerancia.Ouro ? "Ouro" : _tol == Tolerancia.Prata ? "Prata" : "Nenhuma";
            if (txtTolValor)        txtTolValor.text         = $"±{(int)_tol}%";
        }

        private void AtualizarResultado()
        {
            float valor  = CalcularValor(_f1, _f2, _mult);
            float minTol = valor * (1f - (int)_tol / 100f);
            float maxTol = valor * (1f + (int)_tol / 100f);

            if (txtValorCalculado)
                txtValorCalculado.text = FormatarOhms(valor);

            if (txtFaixaTolerancia)
                txtFaixaTolerancia.text = $"{FormatarOhms(minTol)} – {FormatarOhms(maxTol)}";

            if (txtFormula)
                txtFormula.text = GerarFormula(_f1, _f2, _mult, valor);
        }

        // ─── Animação de destaque da faixa ativa ──────────────────────────────────

        private void AnimarDestaqueFaixa()
        {
            if (_corAnimDestaque != null) StopCoroutine(_corAnimDestaque);
            if (imgDestaqueFaixaAtiva == null) return;
            _corAnimDestaque = StartCoroutine(PulsarDestaque());
        }

        private IEnumerator PulsarDestaque()
        {
            while (true)
            {
                float t = Mathf.PingPong(Time.unscaledTime * 2f, 1f);
                Color c = corDestaqueFaixa;
                c.a = Mathf.Lerp(0.3f, 0.9f, t);
                if (imgDestaqueFaixaAtiva) imgDestaqueFaixaAtiva.color = c;
                yield return null;
            }
        }

        // ─── Fechar com animação ──────────────────────────────────────────────────

        private IEnumerator FecharComAnimacao()
        {
            if (animPainel) animPainel.SetTrigger("Fechar");
            yield return new WaitForSeconds(0.3f);
            painelRaiz?.SetActive(false);
        }

        // ─── Cálculos ─────────────────────────────────────────────────────────────

        private static float CalcularValor(FaixaCor f1, FaixaCor f2, FaixaCor mult) =>
            ((int)f1 * 10 + (int)f2) * Mathf.Pow(10, (int)mult);

        private static string GerarFormula(FaixaCor f1, FaixaCor f2, FaixaCor mult, float valor)
        {
            int digitos = (int)f1 * 10 + (int)f2;
            string potencia = (int)mult == 0 ? "×1" : $"×10{Sobrescrito((int)mult)}";
            return $"({(int)f1}×10 + {(int)f2}) {potencia} = {FormatarOhms(valor)}";
        }

        // ─── Formatação ───────────────────────────────────────────────────────────

        private static string FormatarOhms(float ohms)
        {
            if (ohms >= 1_000_000f) return $"{ohms / 1_000_000f:0.##} MΩ";
            if (ohms >= 1_000f)     return $"{ohms / 1_000f:0.##} kΩ";
            return $"{ohms:0.##} Ω";
        }

        private static string FormatarMultiplicador(FaixaCor cor)
        {
            float v = Mathf.Pow(10, (int)cor);
            if (v >= 1_000_000f) return $"{v / 1_000_000f:0}M";
            if (v >= 1_000f)     return $"{v / 1_000f:0}k";
            return v.ToString("0");
        }

        private static string Sobrescrito(int n) => n switch
        {
            0 => "⁰", 1 => "¹", 2 => "²", 3 => "³", 4 => "⁴",
            5 => "⁵", 6 => "⁶", 7 => "⁷", 8 => "⁸", 9 => "⁹",
            _ => n.ToString()
        };

        // ─── Mapeamento cor → Color e nome ────────────────────────────────────────

        private Color CorDaFaixa(FaixaCor cor) => cor switch
        {
            FaixaCor.Preto    => corPreto,
            FaixaCor.Marrom   => corMarrom,
            FaixaCor.Vermelho => corVermelho,
            FaixaCor.Laranja  => corLaranja,
            FaixaCor.Amarelo  => corAmarelo,
            FaixaCor.Verde    => corVerde,
            FaixaCor.Azul     => corAzul,
            FaixaCor.Violeta  => corVioleta,
            FaixaCor.Cinza    => corCinza,
            FaixaCor.Branco   => corBranco,
            _                  => Color.white
        };

        private static string NomeDaCor(FaixaCor cor) => cor switch
        {
            FaixaCor.Preto    => "Preto",
            FaixaCor.Marrom   => "Marrom",
            FaixaCor.Vermelho => "Vermelho",
            FaixaCor.Laranja  => "Laranja",
            FaixaCor.Amarelo  => "Amarelo",
            FaixaCor.Verde    => "Verde",
            FaixaCor.Azul     => "Azul",
            FaixaCor.Violeta  => "Violeta",
            FaixaCor.Cinza    => "Cinza",
            FaixaCor.Branco   => "Branco",
            _                  => "?"
        };

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
