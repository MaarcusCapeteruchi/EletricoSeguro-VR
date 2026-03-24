using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using EletricoSeguro.Resistores;

namespace EletricoSeguro.UI
{
    // ─── Tipos de dados ───────────────────────────────────────────────────────────

    /// <summary>Representa um slot da protoboard onde um resistor pode ser encaixado.</summary>
    [System.Serializable]
    public class SlotProtoboard
    {
        public string      id;
        public string      resistorId;          // ID do resistor atualmente no slot ("" = vazio)
        public TipoLigacao grupo;               // a qual grupo série/paralelo pertence
        public int         indiceGrupo;         // posição dentro do grupo
        public bool        ocupado      => !string.IsNullOrEmpty(resistorId);

        // Referências de UI
        public Image       imgFundo;
        public Image       imgResistor;         // sprite do resistor quando inserido
        public TMP_Text    txtLabel;            // "R1" ou "vazio"
        public Button      btnSlot;
    }

    /// <summary>Ficha de um resistor disponível no banco lateral.</summary>
    [System.Serializable]
    public class FichaResistor
    {
        public string  id;
        public string  nome;
        public float   valorOhms;
        public bool    emUso        = false;    // true quando inserido em algum slot
        public Color   corFaixa1;
        public Color   corFaixa2;
        public Color   corFaixaMult;

        // Referências de UI
        public GameObject painelFicha;
        public Button      btnFicha;
        public TMP_Text    txtNome;
        public TMP_Text    txtValor;
        public Image       imgFaixa1;
        public Image       imgFaixa2;
        public Image       imgFaixaMult;
    }

    // ─── CircuitoBoardUI ──────────────────────────────────────────────────────────

    /// <summary>
    /// Minigame de montagem de circuitos na protoboard virtual.
    ///
    /// Fluxo:
    ///   1. ScenarioManager chama AbrirDesafio(desafioId, tipo, idsResistores, rtEsperado)
    ///   2. Painel exibe o diagrama do circuito alvo e os resistores disponíveis
    ///   3. Jogador arrasta/seleciona resistores para os slots da protoboard
    ///   4. Rt é recalculado em tempo real a cada inserção/remoção
    ///   5. Jogador digita ou ajusta o valor calculado e confirma
    ///   6. Resultado é enviado ao ScenarioManager via SubmeterCircuito()
    ///
    /// Erros pedagógicos detectados:
    ///   - Slots insuficientes preenchidos
    ///   - Resistor errado no slot (não pertence ao desafio)
    ///   - Valor digitado muito diferente do calculado pela montagem
    ///   - Circuito misto com grupos errados
    /// </summary>
    public class CircuitoBoardUI : MonoBehaviour
    {
        // ─── Painel principal ─────────────────────────────────────────────────────

        [Header("Painel")]
        [SerializeField] private GameObject painelRaiz;
        [SerializeField] private Button     btnFechar;
        [SerializeField] private Button     btnConfirmar;
        [SerializeField] private Button     btnLimpar;
        [SerializeField] private Button     btnDica;
        [SerializeField] private Animator   animPainel;

        // ─── Cabeçalho do desafio ─────────────────────────────────────────────────

        [Header("Cabeçalho")]
        [SerializeField] private TMP_Text   txtTituloDesafio;     // "Circuito em Série"
        [SerializeField] private TMP_Text   txtDescricaoDesafio;  // instrução completa
        [SerializeField] private TMP_Text   txtTipoLigacao;       // badge "SÉRIE" / "PARALELO" / "MISTO"
        [SerializeField] private Image      imgBadgeTipo;
        [SerializeField] private Color      corBadgeSerie    = new Color(0.20f, 0.55f, 1.00f);
        [SerializeField] private Color      corBadgeParalelo = new Color(0.20f, 0.75f, 0.35f);
        [SerializeField] private Color      corBadgeMisto    = new Color(0.85f, 0.50f, 0.10f);

        // ─── Diagrama esquemático ─────────────────────────────────────────────────

        [Header("Diagrama")]
        [SerializeField] private GameObject painelDiagramaSerie;
        [SerializeField] private GameObject painelDiagramaParalelo;
        [SerializeField] private GameObject painelDiagramaMisto;

        // ─── Protoboard — slots ───────────────────────────────────────────────────

        [Header("Slots da Protoboard")]
        [SerializeField] private List<SlotProtoboard> slots = new List<SlotProtoboard>();
        [SerializeField] private Color corSlotVazio      = new Color(0.20f, 0.20f, 0.20f);
        [SerializeField] private Color corSlotOcupado    = new Color(0.15f, 0.50f, 0.15f);
        [SerializeField] private Color corSlotSelecionado = new Color(0.85f, 0.75f, 0.10f);
        [SerializeField] private Color corSlotErro       = new Color(0.75f, 0.10f, 0.10f);

        // ─── Banco de resistores disponíveis ─────────────────────────────────────

        [Header("Banco de Resistores")]
        [SerializeField] private Transform  containerFichas;
        [SerializeField] private GameObject prefabFichaResistor;

        // ─── Calculadora de Rt ────────────────────────────────────────────────────

        [Header("Calculadora")]
        [SerializeField] private TMP_Text   txtRtCalculado;      // "Rt = 1.033 kΩ"
        [SerializeField] private TMP_Text   txtFormula;          // "1000 + 33 = 1033 Ω"
        [SerializeField] private TMP_Text   txtRtEsperado;       // "Esperado: ≈ 1.033 kΩ"
        [SerializeField] private Image      imgIndicadorRt;      // muda de cor conforme proximidade
        [SerializeField] private Slider     barraProximidade;    // 0..1 quão próximo do alvo
        [SerializeField] private TMP_Text   txtProximidade;      // "98% correto"

        // ─── Input manual do valor ────────────────────────────────────────────────

        [Header("Input do Valor Calculado")]
        [SerializeField] private TMP_InputField inputValorOhms;  // jogador digita o Rt
        [SerializeField] private Button         btnUsarRtBoard;  // preenche com o valor da board
        [SerializeField] private TMP_Text       txtUnidadeInput; // "Ω"

        // ─── Painel de resultado ──────────────────────────────────────────────────

        [Header("Resultado")]
        [SerializeField] private GameObject painelResultado;
        [SerializeField] private TMP_Text   txtResultadoTitulo;
        [SerializeField] private TMP_Text   txtResultadoDetalhes;
        [SerializeField] private TMP_Text   txtResultadoPontos;
        [SerializeField] private Image      imgResultadoFundo;
        [SerializeField] private Color      corResultadoCorreto = new Color(0.10f, 0.55f, 0.10f);
        [SerializeField] private Color      corResultadoErrado  = new Color(0.55f, 0.10f, 0.10f);

        // ─── Estado interno ───────────────────────────────────────────────────────

        private string          _desafioIdAtual   = "";
        private TipoLigacao     _tipoAtual        = TipoLigacao.Serie;
        private List<string>    _idsDesafio       = new List<string>();
        private float           _rtEsperado       = 0f;
        private float           _toleranciaPct    = 5f;
        private bool            _aguardandoResposta = true;
        private string          _slotSelecionado  = "";
        private string          _fichaSelecionada = "";

        // Mapa id→valor dos resistores disponíveis na cena
        private Dictionary<string, float>  _valoresResistores = new Dictionary<string, float>();
        // Mapa slot→resistorId dos encaixes atuais
        private Dictionary<string, string> _encaixes          = new Dictionary<string, string>();

        private float  _rtAtual = 0f;
        private List<GameObject> _fichasInstanciadas = new List<GameObject>();

        private ScenarioManager_Resistores _manager;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            painelRaiz?.SetActive(false);
            _manager = FindFirstObjectByType<ScenarioManager_Resistores>();
        }

        private void Start() => RegistrarBotoes();

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Abre a protoboard para um desafio específico.
        /// Chamado pelo ScenarioManager ao mudar para CircuitoSerie/Paralelo/Misto.
        /// </summary>
        public void AbrirDesafio(string desafioId, TipoLigacao tipo,
                                 List<string> idsResistores,
                                 Dictionary<string, float> valoresResistores,
                                 float rtEsperado, float toleranciaPct = 5f,
                                 string descricao = "")
        {
            _desafioIdAtual     = desafioId;
            _tipoAtual          = tipo;
            _idsDesafio         = new List<string>(idsResistores);
            _valoresResistores  = new Dictionary<string, float>(valoresResistores);
            _rtEsperado         = rtEsperado;
            _toleranciaPct      = toleranciaPct;
            _aguardandoResposta = true;
            _slotSelecionado    = "";
            _fichaSelecionada   = "";
            _encaixes.Clear();

            SetPainel(painelResultado, false);
            if (btnConfirmar) btnConfirmar.interactable = true;

            ConfigurarCabecalho(tipo, descricao);
            ConfigurarDiagrama(tipo);
            ConfigurarSlots(tipo, idsResistores.Count);
            GerarFichasResistores(idsResistores, valoresResistores);
            AtualizarCalculadora();

            if (inputValorOhms) { inputValorOhms.text = ""; inputValorOhms.interactable = true; }
            if (txtUnidadeInput) txtUnidadeInput.text = "Ω";

            painelRaiz?.SetActive(true);
            if (animPainel) animPainel.SetTrigger("Abrir");
            AudioManager.Instance?.TocarPainelAbrir();
        }

        public void FecharPainel()
        {
            AudioManager.Instance?.TocarPainelFechar();
            if (animPainel != null)
                StartCoroutine(FecharComAnimacao());
            else
                painelRaiz?.SetActive(false);
        }

        // ─── Registro de botões ───────────────────────────────────────────────────

        private void RegistrarBotoes()
        {
            btnConfirmar?   .onClick.AddListener(Confirmar);
            btnLimpar?      .onClick.AddListener(LimparBoard);
            btnDica?        .onClick.AddListener(ExibirDica);
            btnFechar?      .onClick.AddListener(FecharPainel);
            btnUsarRtBoard? .onClick.AddListener(PreencherInputComRtBoard);
        }

        // ─── Interação com slots ──────────────────────────────────────────────────

        /// <summary>
        /// Jogador toca um slot da protoboard.
        /// Se há ficha selecionada no banco → insere no slot.
        /// Se o slot está ocupado → remove o resistor de volta ao banco.
        /// </summary>
        public void SelecionarSlot(string slotId)
        {
            SlotProtoboard slot = BuscarSlot(slotId);
            if (slot == null) return;

            // Tentativa de inserção
            if (!string.IsNullOrEmpty(_fichaSelecionada))
            {
                InserirResistorNoSlot(slotId, _fichaSelecionada);
                _fichaSelecionada = "";
                DesmarcarTodasFichas();
                return;
            }

            // Remoção do slot ocupado
            if (slot.ocupado)
            {
                RemoverResistorDoSlot(slotId);
                return;
            }

            // Seleção do slot vazio para posterior inserção
            _slotSelecionado = slotId;
            DestacarSlot(slotId);
        }

        /// <summary>
        /// Jogador toca uma ficha no banco de resistores.
        /// Se há slot selecionado → insere imediatamente.
        /// Senão → marca a ficha como selecionada aguardando slot.
        /// </summary>
        public void SelecionarFicha(string resistorId)
        {
            if (!_valoresResistores.ContainsKey(resistorId)) return;

            // Resistor já em uso
            if (_encaixes.ContainsValue(resistorId))
            {
                HUDManager.Instance?.ExibirErro($"{resistorId} já está inserido na protoboard.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            // Inserção imediata se slot já está selecionado
            if (!string.IsNullOrEmpty(_slotSelecionado))
            {
                InserirResistorNoSlot(_slotSelecionado, resistorId);
                _slotSelecionado = "";
                return;
            }

            _fichaSelecionada = resistorId;
            DestacarFicha(resistorId);
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void InserirResistorNoSlot(string slotId, string resistorId)
        {
            // Valida se o resistor pertence ao desafio
            if (!_idsDesafio.Contains(resistorId))
            {
                FlashSlotErro(slotId);
                HUDManager.Instance?.ExibirErro($"{resistorId} não faz parte deste circuito.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            // Remove de slot anterior se já estava encaixado em outro lugar
            string slotAnterior = BuscarSlotDeResistor(resistorId);
            if (!string.IsNullOrEmpty(slotAnterior))
                _encaixes.Remove(slotAnterior);

            _encaixes[slotId] = resistorId;
            AtualizarVisualSlot(slotId, resistorId);
            AtualizarVisualFicha(resistorId, emUso: true);
            AtualizarCalculadora();
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void RemoverResistorDoSlot(string slotId)
        {
            if (!_encaixes.TryGetValue(slotId, out string resistorId)) return;

            _encaixes.Remove(slotId);
            AtualizarVisualSlot(slotId, "");
            AtualizarVisualFicha(resistorId, emUso: false);
            AtualizarCalculadora();
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void LimparBoard()
        {
            List<string> slotIds = new List<string>(_encaixes.Keys);
            foreach (string slotId in slotIds)
                RemoverResistorDoSlot(slotId);

            _slotSelecionado  = "";
            _fichaSelecionada = "";
            DesmarcarTodosSlots();
            DesmarcarTodasFichas();
        }

        // ─── Confirmação ─────────────────────────────────────────────────────────

        private void Confirmar()
        {
            if (!_aguardandoResposta) return;

            // Validação: todos os resistores do desafio precisam estar na board
            foreach (string id in _idsDesafio)
            {
                if (!_encaixes.ContainsValue(id))
                {
                    HUDManager.Instance?.ExibirErro(
                        $"Falta inserir {id} na protoboard antes de confirmar.");
                    AudioManager.Instance?.TocarErro();
                    DestaccarResistorFaltando(id);
                    return;
                }
            }

            // Determina o valor a submeter: input manual > Rt calculado pela board
            float valorSubmeter = _rtAtual;
            if (inputValorOhms != null && float.TryParse(inputValorOhms.text, out float digitado) && digitado > 0f)
                valorSubmeter = digitado;

            if (valorSubmeter <= 0f)
            {
                HUDManager.Instance?.ExibirErro("Informe o valor de Rt calculado antes de confirmar.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            _aguardandoResposta = false;
            if (btnConfirmar) btnConfirmar.interactable = false;
            if (inputValorOhms) inputValorOhms.interactable = false;

            _manager?.SubmeterCircuito(_desafioIdAtual, valorSubmeter);
        }

        /// <summary>
        /// Callback conectado ao UnityEvent OnCircuitoAvaliado(DesafioCircuito, bool).
        /// </summary>
        public void OnCircuitoAvaliadoCallback(bool correto)
        {
            SetPainel(painelResultado, true);

            float margem      = _rtEsperado * (_toleranciaPct / 100f);
            float valorUsado  = _rtAtual;
            if (inputValorOhms != null && float.TryParse(inputValorOhms.text, out float dig) && dig > 0f)
                valorUsado = dig;

            if (imgResultadoFundo)
                imgResultadoFundo.color = correto ? corResultadoCorreto : corResultadoErrado;

            if (txtResultadoTitulo)
                txtResultadoTitulo.text = correto ? "Circuito Correto!" : "Valor Incorreto";

            if (txtResultadoDetalhes)
                txtResultadoDetalhes.text = correto
                    ? $"Rt = {FormatarOhms(valorUsado)} ✓\nEsperado: {FormatarOhms(_rtEsperado)}"
                    : $"Seu valor: {FormatarOhms(valorUsado)}\n" +
                      $"Esperado: {FormatarOhms(_rtEsperado)} ±{_toleranciaPct}%\n" +
                      $"(margem: {FormatarOhms(margem)})";

            if (txtResultadoPontos)
                txtResultadoPontos.text = correto ? "+ pontos!" : "";

            StartCoroutine(FecharAposResultado(correto));
        }

        private IEnumerator FecharAposResultado(bool correto)
        {
            yield return new WaitForSeconds(correto ? 2.5f : 3.5f);
            FecharPainel();
        }

        // ─── Calculadora de Rt em tempo real ─────────────────────────────────────

        private void AtualizarCalculadora()
        {
            List<float> valoresEncaixados = new List<float>();
            foreach (KeyValuePair<string, string> par in _encaixes)
            {
                if (_valoresResistores.TryGetValue(par.Value, out float v))
                    valoresEncaixados.Add(v);
            }

            _rtAtual = CalcularRt(valoresEncaixados, _tipoAtual);

            AtualizarTextoRt();
            AtualizarFormula(valoresEncaixados);
            AtualizarBarraProximidade();
        }

        private float CalcularRt(List<float> valores, TipoLigacao tipo)
        {
            if (valores.Count == 0) return 0f;

            switch (tipo)
            {
                case TipoLigacao.Serie:
                    return ScenarioManager_Resistores.CalcularSerie(valores);

                case TipoLigacao.Paralelo:
                    return ScenarioManager_Resistores.CalcularParalelo(valores);

                case TipoLigacao.Misto:
                    // Misto: primeiro grupo em paralelo, depois em série com os demais
                    // Identificados pelos indiceGrupo dos slots encaixados
                    return CalcularRtMisto();

                default:
                    return 0f;
            }
        }

        private float CalcularRtMisto()
        {
            // Agrupa encaixes por grupo (indiceGrupo 0 = série, 1+ = paralelo interno)
            Dictionary<int, List<float>> grupos = new Dictionary<int, List<float>>();

            foreach (KeyValuePair<string, string> par in _encaixes)
            {
                SlotProtoboard slot = BuscarSlot(par.Key);
                if (slot == null) continue;
                if (!_valoresResistores.TryGetValue(par.Value, out float v)) continue;

                if (!grupos.ContainsKey(slot.indiceGrupo))
                    grupos[slot.indiceGrupo] = new List<float>();
                grupos[slot.indiceGrupo].Add(v);
            }

            if (grupos.Count == 0) return 0f;

            float rtSerie = 0f;
            foreach (KeyValuePair<int, List<float>> grupo in grupos)
            {
                float rtGrupo = grupo.Value.Count > 1
                    ? ScenarioManager_Resistores.CalcularParalelo(grupo.Value)
                    : grupo.Value[0];
                rtSerie += rtGrupo;
            }
            return rtSerie;
        }

        private void AtualizarTextoRt()
        {
            if (txtRtCalculado)
                txtRtCalculado.text = _rtAtual > 0f
                    ? $"Rt = {FormatarOhms(_rtAtual)}"
                    : "Rt = ---";

            if (txtRtEsperado)
                txtRtEsperado.text = $"Esperado: ≈ {FormatarOhms(_rtEsperado)}";
        }

        private void AtualizarFormula(List<float> valores)
        {
            if (txtFormula == null || valores.Count == 0) return;

            List<string> partes = valores.ConvertAll(v => FormatarOhms(v));
            string formula = _tipoAtual switch
            {
                TipoLigacao.Serie    => $"Rt = {string.Join(" + ", partes)} = {FormatarOhms(_rtAtual)}",
                TipoLigacao.Paralelo => valores.Count == 2
                    ? $"Rt = ({partes[0]} × {partes[1]}) / ({partes[0]} + {partes[1]}) = {FormatarOhms(_rtAtual)}"
                    : $"Rt = 1/(1/{string.Join(" + 1/", partes)}) = {FormatarOhms(_rtAtual)}",
                TipoLigacao.Misto    => $"Rt = [paralelo] + [série] = {FormatarOhms(_rtAtual)}",
                _                    => ""
            };
            txtFormula.text = formula;
        }

        private void AtualizarBarraProximidade()
        {
            if (_rtAtual <= 0f || _rtEsperado <= 0f)
            {
                if (barraProximidade) barraProximidade.value = 0f;
                if (txtProximidade)   txtProximidade.text    = "0%";
                if (imgIndicadorRt)   imgIndicadorRt.color   = Color.gray;
                return;
            }

            float erro       = Mathf.Abs(_rtAtual - _rtEsperado) / _rtEsperado;
            float proximidade = Mathf.Clamp01(1f - erro);

            if (barraProximidade) barraProximidade.value = proximidade;
            if (txtProximidade)   txtProximidade.text    = $"{Mathf.RoundToInt(proximidade * 100f)}%";

            Color cor = erro <= _toleranciaPct / 100f
                ? new Color(0.2f, 0.85f, 0.2f)
                : erro <= 0.2f
                    ? new Color(1f, 0.65f, 0f)
                    : new Color(0.9f, 0.2f, 0.2f);

            if (imgIndicadorRt) imgIndicadorRt.color = cor;
        }

        // ─── Configuração visual ──────────────────────────────────────────────────

        private void ConfigurarCabecalho(TipoLigacao tipo, string descricao)
        {
            if (txtTituloDesafio)
                txtTituloDesafio.text = tipo switch
                {
                    TipoLigacao.Serie    => "Circuito em Série",
                    TipoLigacao.Paralelo => "Circuito em Paralelo",
                    TipoLigacao.Misto    => "Circuito Misto",
                    _                    => "Circuito"
                };

            if (txtDescricaoDesafio) txtDescricaoDesafio.text = descricao;

            if (txtTipoLigacao)
                txtTipoLigacao.text = tipo switch
                {
                    TipoLigacao.Serie    => "SÉRIE",
                    TipoLigacao.Paralelo => "PARALELO",
                    TipoLigacao.Misto    => "MISTO",
                    _                    => ""
                };

            if (imgBadgeTipo)
                imgBadgeTipo.color = tipo switch
                {
                    TipoLigacao.Serie    => corBadgeSerie,
                    TipoLigacao.Paralelo => corBadgeParalelo,
                    TipoLigacao.Misto    => corBadgeMisto,
                    _                    => Color.gray
                };
        }

        private void ConfigurarDiagrama(TipoLigacao tipo)
        {
            SetPainel(painelDiagramaSerie,    tipo == TipoLigacao.Serie);
            SetPainel(painelDiagramaParalelo, tipo == TipoLigacao.Paralelo);
            SetPainel(painelDiagramaMisto,    tipo == TipoLigacao.Misto);
        }

        private void ConfigurarSlots(TipoLigacao tipo, int qtdResistores)
        {
            DesmarcarTodosSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                bool visivel = i < qtdResistores;
                if (slots[i].btnSlot != null)
                    slots[i].btnSlot.gameObject.SetActive(visivel);

                if (visivel)
                {
                    AtualizarVisualSlot(slots[i].id, "");
                    // Atribuição de grupo para circuito misto
                    slots[i].grupo       = tipo;
                    slots[i].indiceGrupo = tipo == TipoLigacao.Misto ? i : 0;
                    string capturedId = slots[i].id;
                    slots[i].btnSlot?.onClick.RemoveAllListeners();
                    slots[i].btnSlot?.onClick.AddListener(() => SelecionarSlot(capturedId));
                }
            }
        }

        private void GerarFichasResistores(List<string> ids, Dictionary<string, float> valores)
        {
            // Limpa fichas antigas
            foreach (GameObject go in _fichasInstanciadas)
                if (go != null) Destroy(go);
            _fichasInstanciadas.Clear();

            if (prefabFichaResistor == null || containerFichas == null) return;

            foreach (string id in ids)
            {
                if (!valores.TryGetValue(id, out float valor)) continue;

                GameObject go = Instantiate(prefabFichaResistor, containerFichas);
                _fichasInstanciadas.Add(go);

                TMP_Text[] textos = go.GetComponentsInChildren<TMP_Text>();
                if (textos.Length > 0) textos[0].text = id;
                if (textos.Length > 1) textos[1].text = FormatarOhms(valor);

                Button btn = go.GetComponentInChildren<Button>();
                if (btn != null)
                {
                    string capturedId = id;
                    btn.onClick.AddListener(() => SelecionarFicha(capturedId));
                }
            }
        }

        // ─── Visuais de slots e fichas ────────────────────────────────────────────

        private void AtualizarVisualSlot(string slotId, string resistorId)
        {
            SlotProtoboard slot = BuscarSlot(slotId);
            if (slot == null) return;

            bool ocupado = !string.IsNullOrEmpty(resistorId);
            if (slot.imgFundo)   slot.imgFundo.color = ocupado ? corSlotOcupado : corSlotVazio;
            if (slot.txtLabel)   slot.txtLabel.text  = ocupado ? resistorId : "—";
        }

        private void AtualizarVisualFicha(string resistorId, bool emUso)
        {
            // Percorre fichas instanciadas e atualiza alpha/interatividade
            foreach (GameObject go in _fichasInstanciadas)
            {
                TMP_Text[] textos = go.GetComponentsInChildren<TMP_Text>();
                if (textos.Length == 0 || textos[0].text != resistorId) continue;

                CanvasGroup cg = go.GetComponent<CanvasGroup>();
                if (cg == null) cg = go.AddComponent<CanvasGroup>();
                cg.alpha         = emUso ? 0.4f : 1f;
                cg.interactable  = !emUso;
                break;
            }
        }

        private void DestacarSlot(string slotId)
        {
            DesmarcarTodosSlots();
            SlotProtoboard slot = BuscarSlot(slotId);
            if (slot?.imgFundo != null && !slot.ocupado)
                slot.imgFundo.color = corSlotSelecionado;
        }

        private void DestaccarResistorFaltando(string resistorId)
        {
            foreach (GameObject go in _fichasInstanciadas)
            {
                TMP_Text[] textos = go.GetComponentsInChildren<TMP_Text>();
                if (textos.Length == 0 || textos[0].text != resistorId) continue;
                StartCoroutine(FlashFicha(go));
                break;
            }
        }

        private IEnumerator FlashFicha(GameObject go)
        {
            CanvasGroup cg = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            for (int i = 0; i < 4; i++)
            {
                cg.alpha = 0.2f; yield return new WaitForSeconds(0.15f);
                cg.alpha = 1.0f; yield return new WaitForSeconds(0.15f);
            }
        }

        private void FlashSlotErro(string slotId)
        {
            SlotProtoboard slot = BuscarSlot(slotId);
            if (slot?.imgFundo == null) return;
            StartCoroutine(FlashCorSlot(slot.imgFundo, corSlotErro));
        }

        private IEnumerator FlashCorSlot(Image img, Color cor)
        {
            Color original = img.color;
            for (int i = 0; i < 3; i++)
            {
                img.color = cor;     yield return new WaitForSeconds(0.15f);
                img.color = original; yield return new WaitForSeconds(0.15f);
            }
        }

        private void DesmarcarTodosSlots()
        {
            foreach (SlotProtoboard s in slots)
                if (s.imgFundo != null)
                    s.imgFundo.color = s.ocupado ? corSlotOcupado : corSlotVazio;
        }

        private void DestacarFicha(string resistorId)
        {
            // Marca visualmente a ficha selecionada (implementar no prefab se necessário)
        }

        private void DesmarcarTodasFichas()
        {
            _fichaSelecionada = "";
        }

        // ─── Dica ─────────────────────────────────────────────────────────────────

        private void ExibirDica()
        {
            string formula = _tipoAtual switch
            {
                TipoLigacao.Serie =>
                    "Série: some todos os valores.\nRt = R1 + R2 + R3...",
                TipoLigacao.Paralelo =>
                    "Paralelo: use a fórmula inversa.\n" +
                    "Para 2 resistores: Rt = (R1×R2)/(R1+R2)\n" +
                    "Para mais: 1/Rt = 1/R1 + 1/R2 + ...",
                TipoLigacao.Misto =>
                    "Misto: resolva os grupos em paralelo primeiro,\n" +
                    "depois some os resultados em série.\n" +
                    "Identifique os grupos pelo diagrama acima.",
                _ => ""
            };

            string dica = $"{formula}\n\nEsperado: {FormatarOhms(_rtEsperado)}";
            HUDManager.Instance?.ExibirDica(dica);
            AudioManager.Instance?.TocarDica();
        }

        // ─── Input manual ─────────────────────────────────────────────────────────

        private void PreencherInputComRtBoard()
        {
            if (inputValorOhms != null && _rtAtual > 0f)
                inputValorOhms.text = _rtAtual.ToString("0.##");
        }

        // ─── Fechar com animação ──────────────────────────────────────────────────

        private IEnumerator FecharComAnimacao()
        {
            if (animPainel) animPainel.SetTrigger("Fechar");
            yield return new WaitForSeconds(0.3f);
            painelRaiz?.SetActive(false);
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        private SlotProtoboard BuscarSlot(string slotId) =>
            slots.Find(s => s.id == slotId);

        private string BuscarSlotDeResistor(string resistorId)
        {
            foreach (KeyValuePair<string, string> par in _encaixes)
                if (par.Value == resistorId) return par.Key;
            return "";
        }

        private static string FormatarOhms(float ohms)
        {
            if (ohms >= 1_000_000f) return $"{ohms / 1_000_000f:0.##} MΩ";
            if (ohms >= 1_000f)     return $"{ohms / 1_000f:0.##} kΩ";
            return $"{ohms:0.##} Ω";
        }

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
