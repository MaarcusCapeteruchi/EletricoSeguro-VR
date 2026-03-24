using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EletricoSeguro.UI;

namespace EletricoSeguro.Resistores
{
    /// <summary>Estado operacional do multímetro físico VR.</summary>
    public enum EstadoMultimetro
    {
        Desligado,          // sem energia
        Ligado,             // ligado, aguardando contato
        MedindoUmaPonta,    // apenas uma ponteira em contato
        MedindoAmbas,       // ambas as ponteiras em contato — display estabilizando
        Estabilizado,       // leitura convergiu — pode confirmar
        Confirmado          // medição enviada ao ScenarioManager
    }

    /// <summary>
    /// Controla o multímetro físico 3D no cenário de Resistores.
    ///
    /// Responsabilidades:
    ///   - Ser grabado e posicionado pelo jogador via XRGrabInteractable
    ///   - Hospedar duas ponteiras filhas (PonteiraProbe) que detectam contato
    ///     com ResistorInteraction via OverlapSphere
    ///   - Girar o dial físico 3D para selecionar a escala de Ohms
    ///   - Exibir a leitura no display físico (LCD renderer / TMP_Text filho)
    ///   - Validar escala, modo, contato e sobrecarga (mesmas regras do MultimetroUI)
    ///   - Chamar ScenarioManager_Resistores.SubmeterMedicaoMultimetro ao confirmar
    ///   - Sincronizar estado com MultimetroUI se aberto simultaneamente
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class MultimetroInteraction : MonoBehaviour
    {
        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("Referências de Cena")]
        [SerializeField] private ScenarioManager_Resistores scenarioManager;

        [Tooltip("MultimetroUI opcional — sincronizado quando aberto")]
        [SerializeField] private MultimetroUI multimetroUI;

        // ─── Ponteiras físicas ────────────────────────────────────────────────────

        [Header("Ponteiras")]
        [Tooltip("Transform da ponta de prova vermelha (COM/+)")]
        [SerializeField] private Transform ponteiraVermelha;

        [Tooltip("Transform da ponta de prova preta (COM/–)")]
        [SerializeField] private Transform ponteiraPreta;

        [Tooltip("Raio de detecção de contato com o resistor (metros)")]
        [SerializeField, Range(0.005f, 0.05f)] private float raioContato = 0.015f;

        [Tooltip("Layer dos objetos que são extremidades do resistor (PontaProvaResistor)")]
        [SerializeField] private LayerMask layerResistores;

        // ─── Dial físico ──────────────────────────────────────────────────────────

        [Header("Dial de Escala")]
        [Tooltip("Transform do dial rotativo no modelo 3D")]
        [SerializeField] private Transform trfDial;

        [Tooltip("Graus por passo de rotação do dial")]
        [SerializeField] private float grausPorPasso = 40f;

        [Tooltip("Duração da animação de clique do dial (segundos)")]
        [SerializeField, Range(0.05f, 0.3f)] private float duracaoClickDial = 0.12f;

        // ─── Display físico ───────────────────────────────────────────────────────

        [Header("Display LCD Físico")]
        [Tooltip("TMP_Text do display principal (valor numérico)")]
        [SerializeField] private TMPro.TMP_Text txtDisplayValor;

        [Tooltip("TMP_Text da unidade (Ω, kΩ)")]
        [SerializeField] private TMPro.TMP_Text txtDisplayUnidade;

        [Tooltip("TMP_Text do modo/escala atual")]
        [SerializeField] private TMPro.TMP_Text txtDisplayModo;

        [Tooltip("Renderer do fundo do LCD para trocar cor (ligado/desligado/erro)")]
        [SerializeField] private Renderer rendererLCD;

        [Tooltip("GameObject 'OL' ativado em caso de sobrecarga")]
        [SerializeField] private GameObject objOL;

        [SerializeField] private Color corLCDLigado    = new Color(0.13f, 0.20f, 0.13f);
        [SerializeField] private Color corLCDDesligado = new Color(0.05f, 0.05f, 0.05f);
        [SerializeField] private Color corLCDErro      = new Color(0.20f, 0.05f, 0.05f);

        // ─── Ponteiras — renderers de feedback ───────────────────────────────────

        [Header("Feedback Visual das Ponteiras")]
        [SerializeField] private Renderer rendererPonteiraVermelha;
        [SerializeField] private Renderer rendererPonteiraPreta;
        [SerializeField] private Color    corPonteiraConectada    = new Color(0.2f, 0.9f, 0.2f);
        [SerializeField] private Color    corPonteiraInativa      = Color.white;

        [SerializeField] private ParticleSystem particulasContato;

        // ─── Botão físico de confirmação ──────────────────────────────────────────

        [Header("Botão de Confirmação (XRSimpleInteractable)")]
        [Tooltip("XRSimpleInteractable do botão físico CONFIRMAR no corpo do multímetro")]
        [SerializeField] private XRSimpleInteractable botaoConfirmar;

        [Tooltip("Transform do botão — desce levemente ao clicar")]
        [SerializeField] private Transform trfBotaoConfirmar;

        [SerializeField] private float deslocamentoBotao = 0.004f;

        // ─── Ruído de medição ─────────────────────────────────────────────────────

        [Header("Simulação de Leitura")]
        [Tooltip("Ruído inicial máximo no display (% do valor nominal)")]
        [SerializeField, Range(0f, 15f)] private float ruidoInicial  = 8f;

        [Tooltip("Ruído residual após estabilização (%)")]
        [SerializeField, Range(0f, 2f)]  private float ruidoResidual = 0.5f;

        [Tooltip("Tempo de estabilização do display (segundos)")]
        [SerializeField, Range(0.5f, 3f)] private float tempoEstabilizacao = 1.5f;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent                   OnMultimetroLigado;
        public UnityEvent                   OnMultimetroDesligado;
        public UnityEvent<ModoMultimetro>   OnEscalaMudou;
        public UnityEvent<string, float>    OnMedicaoConfirmada;   // resistorId, valorMedido
        public UnityEvent                   OnContatoEstabelecido;
        public UnityEvent                   OnContatoPerdido;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoMultimetro Estado      { get; private set; } = EstadoMultimetro.Desligado;
        public ModoMultimetro   EscalaAtual { get; private set; } = ModoMultimetro.OhmsX1K;
        public float            ValorMedido { get; private set; } = 0f;

        private XRGrabInteractable _grab;
        private ScenarioManager_Resistores _manager;
        private MaterialPropertyBlock _mpb;

        private bool   _ponteiraVermelhaConectada = false;
        private bool   _ponteiraPretaConectada    = false;
        private string _resistorEmContatoId       = "";
        private float  _valorNominalEmContato     = 0f;

        private Coroutine _corDisplay;
        private Coroutine _corDial;
        private Coroutine _corBotao;
        private bool      _medindoAtivo = false;

        // Buffers pré-alocados para OverlapSphereNonAlloc
        private readonly Collider[] _hitBufferV = new Collider[4];
        private readonly Collider[] _hitBufferP = new Collider[4];

        // Ordem do dial — espelha OrdemDial do MultimetroUI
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
            _grab    = GetComponent<XRGrabInteractable>();
            _mpb     = new MaterialPropertyBlock();
            _manager = scenarioManager != null
                       ? scenarioManager
                       : FindFirstObjectByType<ScenarioManager_Resistores>();

            if (_manager == null)
                Debug.LogWarning("[Multimetro] ScenarioManager_Resistores não encontrado.");
        }

        private void Start()
        {
            _grab.selectEntered.AddListener(HandleGrabIniciado);
            _grab.selectExited.AddListener(HandleGrabSolto);

            if (botaoConfirmar != null)
                botaoConfirmar.selectEntered.AddListener(HandleBotaoConfirmarPressed);

            AtualizarLCD("----", "", MedidaUtils.NomeModo(EscalaAtual));
            SetCorLCD(corLCDDesligado);
            SetOL(false);
        }

        private void OnDestroy()
        {
            _grab.selectEntered.RemoveListener(HandleGrabIniciado);
            _grab.selectExited.RemoveListener(HandleGrabSolto);

            if (botaoConfirmar != null)
                botaoConfirmar.selectEntered.RemoveListener(HandleBotaoConfirmarPressed);
        }

        private void Update()
        {
            if (Estado == EstadoMultimetro.Desligado ||
                Estado == EstadoMultimetro.Confirmado) return;

            VerificarContato();
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleGrabIniciado(SelectEnterEventArgs args)
        {
            if (Estado == EstadoMultimetro.Desligado)
                Ligar();

            HUDManager.Instance?.ExibirDica(
                "Gire o dial para selecionar a escala de Ohms (Ω), " +
                "depois toque as ponteiras nas extremidades do resistor.");
        }

        private void HandleGrabSolto(SelectExitEventArgs args)
        {
            // Mantém ligado ao soltar — o jogador pode precisar reposicionar
        }

        private void HandleBotaoConfirmarPressed(SelectEnterEventArgs args)
        {
            ConfirmarMedicao();
        }

        // ─── Liga / Desliga ───────────────────────────────────────────────────────

        public void Ligar()
        {
            if (Estado != EstadoMultimetro.Desligado) return;

            Estado = EstadoMultimetro.Ligado;
            EscalaAtual = ModoMultimetro.OhmsX1K;

            SetCorLCD(corLCDLigado);
            AudioManager.Instance?.TocarBotaoClick();
            StartCoroutine(AnimacaoLigando());
            AtualizarRotacaoDial(animado: false);
            OnMultimetroLigado?.Invoke();

            Debug.Log("[Multimetro] Ligado.");
        }

        public void Desligar()
        {
            if (Estado == EstadoMultimetro.Desligado) return;

            PararDisplay();
            Estado = EstadoMultimetro.Desligado;
            _medindoAtivo = false;

            SetCorLCD(corLCDDesligado);
            AtualizarLCD("", "", "");
            SetOL(false);
            AtualizarFeedbackPonteiras(false, false);
            AudioManager.Instance?.TocarBotaoClick();
            OnMultimetroDesligado?.Invoke();

            Debug.Log("[Multimetro] Desligado.");
        }

        public void AlternarLigado()
        {
            if (Estado == EstadoMultimetro.Desligado) Ligar();
            else Desligar();
        }

        // ─── Dial de escala ───────────────────────────────────────────────────────

        /// <summary>
        /// Avança o dial em +1 ou -1 posição. Conectar ao XRSimpleInteractable dos botões
        /// laterais do dial, ou chamar diretamente de um script de rotação por joystick.
        /// </summary>
        public void CiclarEscala(int direcao)
        {
            if (Estado == EstadoMultimetro.Desligado) return;

            int idx = System.Array.IndexOf(OrdemDial, EscalaAtual);
            idx         = (int)Mathf.Repeat(idx + direcao, OrdemDial.Length);
            EscalaAtual = OrdemDial[idx];

            if (EscalaAtual == ModoMultimetro.Desligado)
            {
                Desligar();
                return;
            }

            AudioManager.Instance?.TocarBotaoClick();
            AtualizarRotacaoDial(animado: true);
            AtualizarDisplayPosContato();
            OnEscalaMudou?.Invoke(EscalaAtual);

            Debug.Log($"[Multimetro] Escala: {MedidaUtils.NomeModo(EscalaAtual)}");
        }

        /// <summary>Define a escala diretamente (ex.: seleção por menu VR radial).</summary>
        public void SetEscala(ModoMultimetro modo)
        {
            if (modo == ModoMultimetro.Desligado) { Desligar(); return; }
            if (Estado == EstadoMultimetro.Desligado) return;

            EscalaAtual = modo;
            AtualizarRotacaoDial(animado: true);
            AtualizarDisplayPosContato();
            OnEscalaMudou?.Invoke(EscalaAtual);
        }

        // ─── API para PonteiraProbe ───────────────────────────────────────────────

        /// <summary>
        /// Chamado por PonteiraProbe quando o estado de contato de uma ponteira muda.
        /// Substitui (ou complementa) a detecção interna por OverlapSphere.
        /// </summary>
        public void NotificarContatoPonteira(TipoPonteira tipo, bool emContato,
                                             string resistorId, float valorNominal)
        {
            if (tipo == TipoPonteira.Vermelha)
                _ponteiraVermelhaConectada = emContato;
            else
                _ponteiraPretaConectada = emContato;

            if (emContato && !string.IsNullOrEmpty(resistorId))
            {
                _resistorEmContatoId   = resistorId;
                _valorNominalEmContato = valorNominal;
            }
            else if (!_ponteiraVermelhaConectada && !_ponteiraPretaConectada)
            {
                _resistorEmContatoId   = "";
                _valorNominalEmContato = 0f;
            }

            ProcessarMudancaContato();
            AtualizarFeedbackPonteiras(_ponteiraVermelhaConectada, _ponteiraPretaConectada);
        }

        // ─── Detecção de contato com resistor ────────────────────────────────────

        private void VerificarContato()
        {
            bool v = DetectarContatoPonteira(ponteiraVermelha, _hitBufferV);
            bool p = DetectarContatoPonteira(ponteiraPreta,    _hitBufferP);

            bool mudou = (v != _ponteiraVermelhaConectada) || (p != _ponteiraPretaConectada);

            _ponteiraVermelhaConectada = v;
            _ponteiraPretaConectada    = p;

            if (mudou)
                ProcessarMudancaContato();

            AtualizarFeedbackPonteiras(v, p);
        }

        private bool DetectarContatoPonteira(Transform ponteira, Collider[] buffer)
        {
            if (ponteira == null) return false;

            int count = Physics.OverlapSphereNonAlloc(
                ponteira.position, raioContato, buffer, layerResistores);
            if (count == 0) return false;

            // Registra o resistor em contato para uso na medição
            ResistorInteraction resistor = buffer[0].GetComponentInParent<ResistorInteraction>();
            if (resistor != null)
            {
                _resistorEmContatoId   = resistor.ResistorId;
                _valorNominalEmContato = resistor.ValorNominal;
            }
            return true;
        }

        private void ProcessarMudancaContato()
        {
            bool ambas = _ponteiraVermelhaConectada && _ponteiraPretaConectada;
            bool alguma = _ponteiraVermelhaConectada || _ponteiraPretaConectada;

            if (ambas)
            {
                Estado = EstadoMultimetro.MedindoAmbas;
                _medindoAtivo = true;
                particulasContato?.Play();
                AudioManager.Instance?.TocarMedicao();
                IniciarDisplayMedicao();
                OnContatoEstabelecido?.Invoke();
            }
            else if (alguma)
            {
                Estado = EstadoMultimetro.MedindoUmaPonta;
                PararDisplay();
                AtualizarDisplayPosContato();
            }
            else
            {
                // Perdeu contato
                if (_medindoAtivo)
                {
                    _medindoAtivo = false;
                    PararDisplay();
                    Estado = EstadoMultimetro.Ligado;
                    AtualizarLCD("----", "", MedidaUtils.NomeModo(EscalaAtual));
                    SetOL(false);
                    _resistorEmContatoId   = "";
                    _valorNominalEmContato = 0f;
                    OnContatoPerdido?.Invoke();
                }
            }
        }

        // ─── Display de medição ───────────────────────────────────────────────────

        private void IniciarDisplayMedicao()
        {
            PararDisplay();

            if (!MedidaUtils.EhModoOhms(EscalaAtual))
            {
                SetCorLCD(corLCDErro);
                AtualizarLCD("Err", "", MedidaUtils.NomeModo(EscalaAtual));
                HUDManager.Instance?.ExibirErro(
                    $"Modo incorreto: {MedidaUtils.NomeModo(EscalaAtual)}. " +
                    "Selecione uma escala de Ohms (Ω) para medir resistência.");
                return;
            }

            SetCorLCD(corLCDLigado);

            float fator = MedidaUtils.FatorDaEscala(EscalaAtual);
            bool  sobrecarga = _valorNominalEmContato > fator * 200f;

            if (sobrecarga)
            {
                SetOL(true);
                AtualizarLCD("", "", MedidaUtils.NomeModo(EscalaAtual));
                HUDManager.Instance?.ExibirDica(
                    $"Sobrecarga (OL)! Aumente a escala. " +
                    $"Para {MedidaUtils.FormatarOhms(_valorNominalEmContato)}, use {MedidaUtils.NomeModo(MedidaUtils.ModoIdealParaValor(_valorNominalEmContato))}.");
                return;
            }

            SetOL(false);
            _corDisplay = StartCoroutine(CorotinaEstabilizarDisplay());
        }

        private IEnumerator CorotinaEstabilizarDisplay()
        {
            float t = 0f;

            // Fase 1: ruído alto convergindo
            while (t < tempoEstabilizacao)
            {
                t += Time.deltaTime;
                float fatorRuido  = Mathf.Lerp(ruidoInicial / 100f, ruidoResidual / 100f,
                                               t / tempoEstabilizacao);
                float valorRuidoso = _valorNominalEmContato *
                                     (1f + Random.Range(-fatorRuido, fatorRuido));
                ExibirValorNoDisplay(valorRuidoso);
                yield return new WaitForSeconds(0.08f);
            }

            // Fase 2: estabilizado com flutuação residual
            Estado    = EstadoMultimetro.Estabilizado;
            ValorMedido = _valorNominalEmContato;   // base para confirmação

            while (_ponteiraVermelhaConectada && _ponteiraPretaConectada)
            {
                float ruido       = _valorNominalEmContato * Random.Range(-ruidoResidual / 100f,
                                                                           ruidoResidual / 100f);
                ValorMedido = _valorNominalEmContato + ruido;
                ExibirValorNoDisplay(ValorMedido);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private void ExibirValorNoDisplay(float ohms)
        {
            (string display, string unidade) = MedidaUtils.FormatarDisplay(ohms, EscalaAtual);
            if (display == "----") return;
            AtualizarLCD(display, unidade, MedidaUtils.NomeModo(EscalaAtual));
        }

        private void AtualizarDisplayPosContato()
        {
            if (Estado == EstadoMultimetro.Desligado) return;

            if (!MedidaUtils.EhModoOhms(EscalaAtual))
            {
                SetCorLCD(corLCDErro);
                AtualizarLCD("Err", "", MedidaUtils.NomeModo(EscalaAtual));
                return;
            }

            SetCorLCD(corLCDLigado);
            AtualizarLCD("----", "", MedidaUtils.NomeModo(EscalaAtual));
            SetOL(false);
        }

        private void PararDisplay()
        {
            if (_corDisplay != null)
            {
                StopCoroutine(_corDisplay);
                _corDisplay = null;
            }
        }

        // ─── Confirmação de medição ───────────────────────────────────────────────

        /// <summary>
        /// Confirma a leitura atual e envia ao ScenarioManager.
        /// Conectar ao botão físico XRSimpleInteractable ou chamar de outro script.
        /// </summary>
        public void ConfirmarMedicao()
        {
            if (Estado == EstadoMultimetro.Confirmado) return;

            // Validações pedagógicas — mesma lógica do MultimetroUI
            if (Estado == EstadoMultimetro.Desligado)
            {
                HUDManager.Instance?.ExibirErro("Ligue o multímetro antes de medir.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (!MedidaUtils.EhModoOhms(EscalaAtual))
            {
                HUDManager.Instance?.ExibirErro(
                    $"Modo incorreto: {MedidaUtils.NomeModo(EscalaAtual)}. " +
                    "Selecione uma escala de Ohms (Ω).");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (!_ponteiraVermelhaConectada || !_ponteiraPretaConectada)
            {
                HUDManager.Instance?.ExibirErro(
                    "Mantenha ambas as ponteiras em contato com o resistor ao confirmar.");
                AudioManager.Instance?.TocarErro();
                DestaccarPonteirasFaltando();
                return;
            }

            if (Estado != EstadoMultimetro.Estabilizado)
            {
                HUDManager.Instance?.ExibirDica("Aguarde o display estabilizar antes de confirmar.");
                return;
            }

            float fator = MedidaUtils.FatorDaEscala(EscalaAtual);
            if (_valorNominalEmContato > fator * 200f)
            {
                HUDManager.Instance?.ExibirErro(
                    $"Sobrecarga (OL)! Use a escala {MedidaUtils.NomeModo(MedidaUtils.ModoIdealParaValor(_valorNominalEmContato))}.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (fator > 0f && _valorNominalEmContato < fator * 0.05f)
            {
                HUDManager.Instance?.ExibirErro(
                    "Escala muito alta. Reduza para uma leitura mais precisa.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            // Tudo ok — confirma
            Estado = EstadoMultimetro.Confirmado;
            PararDisplay();

            if (_corBotao != null) StopCoroutine(_corBotao);
            _corBotao = StartCoroutine(AnimarBotao());

            AudioManager.Instance?.TocarSucesso();
            ExibirValorNoDisplay(ValorMedido);

            _manager?.SubmeterMedicaoMultimetro(_resistorEmContatoId, ValorMedido);
            OnMedicaoConfirmada?.Invoke(_resistorEmContatoId, ValorMedido);

            HUDManager.Instance?.ExibirSucesso(
                $"Medição confirmada: {MedidaUtils.FormatarOhms(ValorMedido)} " +
                $"[{_resistorEmContatoId}]");

            Debug.Log($"[Multimetro] Confirmado: {_resistorEmContatoId} = {ValorMedido:F1} Ω " +
                      $"| escala={MedidaUtils.NomeModo(EscalaAtual)}");

            StartCoroutine(ResetarAposConfirmacao(2.5f));
        }

        private IEnumerator ResetarAposConfirmacao(float apos)
        {
            yield return new WaitForSeconds(apos);

            Estado                     = EstadoMultimetro.Ligado;
            _resistorEmContatoId       = "";
            _valorNominalEmContato     = 0f;
            _medindoAtivo              = false;
            _ponteiraVermelhaConectada = false;
            _ponteiraPretaConectada    = false;

            AtualizarLCD("----", "", MedidaUtils.NomeModo(EscalaAtual));
            SetOL(false);
            SetCorLCD(corLCDLigado);
            AtualizarFeedbackPonteiras(false, false);
        }

        // ─── Animações físicas ────────────────────────────────────────────────────

        private IEnumerator AnimacaoLigando()
        {
            AtualizarLCD("8888", "", "");
            yield return new WaitForSeconds(0.4f);
            AtualizarLCD("----", "", "");
            yield return new WaitForSeconds(0.3f);
            AtualizarLCD("----", "", MedidaUtils.NomeModo(EscalaAtual));
        }

        private void AtualizarRotacaoDial(bool animado)
        {
            if (trfDial == null) return;

            int   idx    = System.Array.IndexOf(OrdemDial, EscalaAtual);
            float angulo = idx * grausPorPasso;
            Quaternion destino = Quaternion.Euler(0f, angulo, 0f);

            if (animado)
            {
                if (_corDial != null) StopCoroutine(_corDial);
                _corDial = StartCoroutine(RotacionarDial(destino));
            }
            else
            {
                trfDial.localRotation = destino;
            }
        }

        private IEnumerator RotacionarDial(Quaternion destino)
        {
            Quaternion inicio = trfDial.localRotation;
            float      t      = 0f;

            while (t < duracaoClickDial)
            {
                t += Time.deltaTime;
                trfDial.localRotation = Quaternion.Slerp(inicio, destino,
                                        Mathf.SmoothStep(0f, 1f, t / duracaoClickDial));
                yield return null;
            }
            trfDial.localRotation = destino;
        }

        private IEnumerator AnimarBotao()
        {
            if (trfBotaoConfirmar == null) yield break;

            Vector3 pos = trfBotaoConfirmar.localPosition;
            Vector3 pressionado = pos - Vector3.up * deslocamentoBotao;

            trfBotaoConfirmar.localPosition = pressionado;
            yield return new WaitForSeconds(0.1f);
            trfBotaoConfirmar.localPosition = pos;
        }

        // ─── Feedback visual ──────────────────────────────────────────────────────

        private void AtualizarFeedbackPonteiras(bool vermelha, bool preta)
        {
            SetCorRenderer(rendererPonteiraVermelha,
                           vermelha ? corPonteiraConectada : corPonteiraInativa);
            SetCorRenderer(rendererPonteiraPreta,
                           preta    ? corPonteiraConectada : corPonteiraInativa);
        }

        private void DestaccarPonteirasFaltando()
        {
            StartCoroutine(FlashRenderer(
                !_ponteiraVermelhaConectada ? rendererPonteiraVermelha : null,
                !_ponteiraPretaConectada    ? rendererPonteiraPreta    : null));
        }

        private IEnumerator FlashRenderer(Renderer r1, Renderer r2)
        {
            for (int i = 0; i < 4; i++)
            {
                SetCorRenderer(r1, Color.red);
                SetCorRenderer(r2, Color.red);
                yield return new WaitForSeconds(0.12f);
                SetCorRenderer(r1, corPonteiraInativa);
                SetCorRenderer(r2, corPonteiraInativa);
                yield return new WaitForSeconds(0.12f);
            }
        }

        private void SetCorRenderer(Renderer r, Color cor)
        {
            if (r == null) return;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            r.SetPropertyBlock(_mpb);
        }

        private void AtualizarLCD(string valor, string unidade, string modo)
        {
            if (txtDisplayValor  != null) txtDisplayValor.text  = valor;
            if (txtDisplayUnidade!= null) txtDisplayUnidade.text = unidade;
            if (txtDisplayModo   != null) txtDisplayModo.text   = modo;
        }

        private void SetCorLCD(Color cor)
        {
            if (rendererLCD == null) return;
            rendererLCD.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 0.5f);
            rendererLCD.SetPropertyBlock(_mpb);
        }

        private void SetOL(bool ativo)
        {
            if (objOL != null) objOL.SetActive(ativo);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (ponteiraVermelha == null)
                Debug.LogWarning("[Multimetro] ponteiraVermelha não atribuída.", this);
            if (ponteiraPreta == null)
                Debug.LogWarning("[Multimetro] ponteiraPreta não atribuída.", this);
            if (txtDisplayValor == null)
                Debug.LogWarning("[Multimetro] txtDisplayValor não atribuído — display inativo.", this);
        }

        private void OnDrawGizmosSelected()
        {
            // Esferas de detecção de contato das ponteiras
            if (ponteiraVermelha != null)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
                Gizmos.DrawWireSphere(ponteiraVermelha.position, raioContato);
                Gizmos.DrawLine(transform.position, ponteiraVermelha.position);
            }
            if (ponteiraPreta != null)
            {
                Gizmos.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
                Gizmos.DrawWireSphere(ponteiraPreta.position, raioContato);
                Gizmos.DrawLine(transform.position, ponteiraPreta.position);
            }
        }
#endif
    }
}
