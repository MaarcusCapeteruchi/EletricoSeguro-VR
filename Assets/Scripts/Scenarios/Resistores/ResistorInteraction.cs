using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EletricoSeguro.UI;

namespace EletricoSeguro.Resistores
{
    /// <summary>Estado do resistor físico no ciclo de interação do cenário.</summary>
    public enum EstadoResistor
    {
        NaBancada,          // em repouso, disponível para interação
        EmMaos,             // sendo segurado pelo jogador (grab ativo)
        EmLeitura,          // parado sobre a mesa de leitura — exibindo painel de faixas
        NaProtoboard,       // inserido em um slot da protoboard para montagem de circuito
        Inspecionado        // leitura de código concluída (pode ainda ser medido/inserido)
    }

    /// <summary>
    /// Controla a interação individual com um resistor físico no cenário de Resistores.
    ///
    /// Responsabilidades:
    ///   - Detectar grab/release via XR Interaction Toolkit 3.1.2
    ///   - Disparar a UI de leitura de código de cores (ResistorColorCodeUI) ao pousar na mesa
    ///   - Detectar contato com as pontas do multímetro via OverlapSphere
    ///   - Detectar inserção em slot da protoboard via trigger
    ///   - Chamar ScenarioManager_Resistores.SubmeterLeituraCodigo / SubmeterMedicaoMultimetro
    ///   - Exibir as faixas de cor visualmente no objeto 3D (MaterialPropertyBlock por banda)
    ///   - Animar snap para slot da protoboard / retorno à bancada
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ResistorInteraction : MonoBehaviour
    {
        // ─── Identificação ────────────────────────────────────────────────────────

        [Header("Identificação")]
        [Tooltip("Deve corresponder exatamente ao Resistor.id no ScenarioManager_Resistores (ex.: R1, R2)")]
        [SerializeField] private string resistorId;

        [Tooltip("Valor nominal do resistor em Ohms — usado pelo multímetro para simular a medição")]
        [SerializeField] private float valorNominalOhms = 1000f;

        [Tooltip("Tolerância percentual do resistor (5 = Ouro, 10 = Prata, 20 = Nenhum)")]
        [SerializeField] private Tolerancia tolerancia = Tolerancia.Ouro;

        // ─── Faixas de cor ────────────────────────────────────────────────────────

        [Header("Código de Cores (4 faixas)")]
        [SerializeField] private FaixaCor faixa1       = FaixaCor.Marrom;
        [SerializeField] private FaixaCor faixa2       = FaixaCor.Preto;
        [SerializeField] private FaixaCor multiplicador = FaixaCor.Vermelho;

        // ─── Renderers das faixas ─────────────────────────────────────────────────

        [Header("Renderers das Faixas (corpo do resistor)")]
        [Tooltip("Renderer da faixa 1 (dígito 1)")]
        [SerializeField] private Renderer rendererFaixa1;
        [Tooltip("Renderer da faixa 2 (dígito 2)")]
        [SerializeField] private Renderer rendererFaixa2;
        [Tooltip("Renderer da faixa multiplicador")]
        [SerializeField] private Renderer rendererMultiplicador;
        [Tooltip("Renderer da faixa de tolerância")]
        [SerializeField] private Renderer rendererTolerancia;
        [Tooltip("Renderer do corpo principal (bege)")]
        [SerializeField] private Renderer rendererCorpo;

        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("Referências de Cena")]
        [SerializeField] private ScenarioManager_Resistores scenarioManager;

        [Tooltip("UI de leitura de código de cores — aberta ao pousar na mesa de leitura")]
        [SerializeField] private ResistorColorCodeUI colorCodeUI;

        [Header("Mesa de Leitura")]
        [Tooltip("Collider trigger da mesa/suporte de leitura de cores")]
        [SerializeField] private Collider zonaMesaLeitura;

        [Tooltip("Transform de snap quando pousado na mesa de leitura")]
        [SerializeField] private Transform posicaoMesaLeitura;

        [Header("Posição de Retorno")]
        [SerializeField] private Transform posicaoBancada;

        // ─── Multímetro ───────────────────────────────────────────────────────────

        [Header("Medição com Multímetro")]
        [Tooltip("Layer dos objetos que são pontas de prova do multímetro")]
        [SerializeField] private LayerMask layerPontaProva;

        [Tooltip("Raio de detecção de contato entre resistor e ponta de prova")]
        [SerializeField] private float raioContato = 0.02f;

        [Tooltip("Transform das extremidades do resistor onde as pontas encostam")]
        [SerializeField] private Transform extremidade1;
        [SerializeField] private Transform extremidade2;

        [Tooltip("Ruído aplicado ao valor medido simulando imprecisão (±%). 0 = perfeito.")]
        [SerializeField, Range(0f, 5f)] private float ruidoMedicao = 1.5f;

        // ─── Feedback visual ──────────────────────────────────────────────────────

        [Header("Feedback Visual")]
        [SerializeField] private Color corHighlightHover  = new Color(1f, 0.92f, 0.1f);   // amarelo
        [SerializeField] private Color corSucesso         = Color.green;
        [SerializeField] private Color corErro            = Color.red;
        [SerializeField] private Color corNaProtoboard    = new Color(0.2f, 0.6f, 1f);    // azul

        [Header("Efeitos de Partícula (opcionais)")]
        [SerializeField] private ParticleSystem particulasConexao;
        [SerializeField] private ParticleSystem particulasErro;

        [Header("Indicador de Leitura")]
        [Tooltip("Renderer de um quad/plano que exibe ícone de lupa durante a leitura")]
        [SerializeField] private Renderer rendererIconeLeitura;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<string>         OnResistorGrabado;        // resistorId
        public UnityEvent<string>         OnResistorSolto;          // resistorId
        public UnityEvent<string>         OnLeituraIniciada;        // resistorId
        public UnityEvent<string, bool>   OnLeituraConcluida;       // resistorId, correto
        public UnityEvent<string, float>  OnMedicaoRealizada;       // resistorId, valorMedido
        public UnityEvent<string>         OnInseridoNaProtoboard;   // resistorId
        public UnityEvent<string>         OnRemovidoDaProtoboard;   // resistorId

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoResistor Estado { get; private set; } = EstadoResistor.NaBancada;

        private XRGrabInteractable       _grabInteractable;
        private ScenarioManager_Resistores _manager;
        private MaterialPropertyBlock    _mpb;

        private bool _foiLido      = false;
        private bool _foiMedido    = false;
        private bool _estaNaPlaca  = false;

        // Buffer pré-alocado para OverlapSphereNonAlloc — evita GC a cada frame
        private readonly Collider[] _hitBuffer = new Collider[4];

        private Coroutine _corSnap;
        private Coroutine _corFeedback;

        // Slot atual na protoboard (preenchido por ResistorSlot ao inserir)
        private Transform _slotAtual = null;

        // ─── Tabela de cores das faixas ───────────────────────────────────────────

        private static readonly Color[] CoresTabela = new Color[]
        {
            Color.black,                              // 0 Preto
            new Color(0.40f, 0.20f, 0.00f),          // 1 Marrom
            Color.red,                                // 2 Vermelho
            new Color(1.00f, 0.50f, 0.00f),          // 3 Laranja
            Color.yellow,                             // 4 Amarelo
            Color.green,                              // 5 Verde
            Color.blue,                               // 6 Azul
            new Color(0.56f, 0.00f, 1.00f),          // 7 Violeta
            Color.gray,                               // 8 Cinza
            Color.white,                              // 9 Branco
        };

        private static readonly Color CorOuro   = new Color(1.00f, 0.84f, 0.00f);
        private static readonly Color CorPrata   = new Color(0.75f, 0.75f, 0.75f);
        private static readonly Color CorSemFaixa = new Color(0.9f, 0.85f, 0.7f);

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _grabInteractable = GetComponent<XRGrabInteractable>();
            _mpb              = new MaterialPropertyBlock();
            _manager          = scenarioManager != null
                                ? scenarioManager
                                : FindFirstObjectByType<ScenarioManager_Resistores>();

            if (_manager == null)
                Debug.LogWarning($"[Resistor:{resistorId}] ScenarioManager_Resistores não encontrado.");

            if (string.IsNullOrEmpty(resistorId))
                Debug.LogWarning($"[ResistorInteraction] resistorId vazio em {gameObject.name}.");
        }

        private void Start()
        {
            _grabInteractable.selectEntered.AddListener(HandleGrabIniciado);
            _grabInteractable.selectExited.AddListener(HandleGrabSolto);
            _grabInteractable.hoverEntered.AddListener(HandleHoverEntered);
            _grabInteractable.hoverExited.AddListener(HandleHoverExited);

            AplicarCoresFaixas();
            AtualizarIconeLeitura(false);
        }

        private void OnDestroy()
        {
            _grabInteractable.selectEntered.RemoveListener(HandleGrabIniciado);
            _grabInteractable.selectExited.RemoveListener(HandleGrabSolto);
            _grabInteractable.hoverEntered.RemoveListener(HandleHoverEntered);
            _grabInteractable.hoverExited.RemoveListener(HandleHoverExited);
        }

        private void Update()
        {
            // Detecta contato com pontas do multímetro enquanto em mãos ou sobre a bancada
            if (Estado == EstadoResistor.EmMaos || Estado == EstadoResistor.Inspecionado)
                VerificarContatoMultimetro();
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleGrabIniciado(SelectEnterEventArgs args)
        {
            if (Estado == EstadoResistor.NaProtoboard)
            {
                RemoverDaProtoboard();
                return;
            }

            Estado = EstadoResistor.EmMaos;
            OnResistorGrabado?.Invoke(resistorId);

            HUDManager.Instance?.ExibirDica(
                $"{resistorId} ({MedidaUtils.FormatarOhms(valorNominalOhms)}) — " +
                "Pouse na mesa de leitura para identificar as faixas de cor."
            );
        }

        private void HandleGrabSolto(SelectExitEventArgs args)
        {
            OnResistorSolto?.Invoke(resistorId);

            if (Estado == EstadoResistor.NaProtoboard) return;

            // Se solto fora de qualquer zona, retorna à bancada após 2 s
            if (Estado != EstadoResistor.EmLeitura)
            {
                Estado = EstadoResistor.NaBancada;
                StartCoroutine(RetornarParaBancada(2f));
            }
        }

        private void HandleHoverEntered(HoverEnterEventArgs args)
        {
            if (Estado == EstadoResistor.NaProtoboard) return;
            AplicarCorCorpo(corHighlightHover);
        }

        private void HandleHoverExited(HoverExitEventArgs args)
        {
            if (Estado == EstadoResistor.NaProtoboard) return;
            AplicarCorCorpo(Color.white);
        }

        // ─── Mesa de Leitura ──────────────────────────────────────────────────────

        private void OnTriggerEnter(Collider other)
        {
            // Entra na zona da mesa de leitura
            if (zonaMesaLeitura != null && other == zonaMesaLeitura
                && Estado == EstadoResistor.EmMaos && !_foiLido)
            {
                EntrarMesaLeitura();
                return;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (zonaMesaLeitura != null && other == zonaMesaLeitura
                && Estado == EstadoResistor.EmLeitura)
            {
                SairMesaLeitura();
            }
        }

        private void EntrarMesaLeitura()
        {
            Estado = EstadoResistor.EmLeitura;

            // Snap suave para a posição de leitura
            if (posicaoMesaLeitura != null)
            {
                _grabInteractable.enabled = false;
                if (_corSnap != null) StopCoroutine(_corSnap);
                _corSnap = StartCoroutine(SnapParaPosicao(
                    posicaoMesaLeitura.position,
                    posicaoMesaLeitura.rotation,
                    0.25f,
                    reativarGrabAoTerminar: false));
            }

            AtualizarIconeLeitura(true);
            OnLeituraIniciada?.Invoke(resistorId);
            HUDManager.Instance?.ExibirDica("Observe as faixas de cor e selecione os valores no painel.");

            // Abre o painel de leitura
            if (colorCodeUI != null)
            {
                colorCodeUI.AbrirParaResistor(
                    resistorId,
                    faixa1, faixa2, multiplicador, tolerancia,
                    $"{resistorId} — {MedidaUtils.FormatarOhms(valorNominalOhms)} ±{(int)tolerancia}%"
                );
            }
            else
            {
                HUDManager.Instance?.ExibirErro("[Resistor] ResistorColorCodeUI não atribuído.");
            }
        }

        private void SairMesaLeitura()
        {
            AtualizarIconeLeitura(false);
            _grabInteractable.enabled = true;

            if (Estado == EstadoResistor.EmLeitura)
                Estado = EstadoResistor.EmMaos;
        }

        /// <summary>
        /// Chamado pelo ResistorColorCodeUI quando o jogador confirma a leitura.
        /// </summary>
        /// <param name="valorInformado">Valor em Ohms informado pelo jogador via seletores de faixa.</param>
        public void OnLeituraConfirmada(float valorInformado)
        {
            if (_foiLido) return;

            _foiLido = true;
            Estado   = EstadoResistor.Inspecionado;

            _grabInteractable.enabled = true;
            AtualizarIconeLeitura(false);

            bool correto = Mathf.Abs(valorInformado - valorNominalOhms) <=
                           valorNominalOhms * ((int)tolerancia / 100f);

            _manager?.SubmeterLeituraCodigo(resistorId, valorInformado);
            OnLeituraConcluida?.Invoke(resistorId, correto);

            if (correto)
                FeedbackVisual(corSucesso);
            else
                FeedbackVisual(corErro);

            Debug.Log($"[Resistor:{resistorId}] Leitura confirmada: {valorInformado:F0} Ω | correto={correto}");
        }

        // ─── Medição com Multímetro ───────────────────────────────────────────────

        private void VerificarContatoMultimetro()
        {
            if (_foiMedido) return;
            if (_manager?.FaseAtual != ResistoresPhase.MedicaoMultimetro) return;

            bool ext1Contato = VerificarExtremidade(extremidade1);
            bool ext2Contato = VerificarExtremidade(extremidade2);

            if (ext1Contato && ext2Contato)
                RealizarMedicao();
        }

        private bool VerificarExtremidade(Transform extremidade)
        {
            if (extremidade == null) return false;

            int hits = Physics.OverlapSphereNonAlloc(
                extremidade.position, raioContato, _hitBuffer, layerPontaProva);

            return hits > 0;
        }

        private void RealizarMedicao()
        {
            _foiMedido = true;
            Estado     = EstadoResistor.Inspecionado;

            // Aplica ruído realista à medição (±ruidoMedicao%)
            float fatorRuido  = 1f + Random.Range(-ruidoMedicao, ruidoMedicao) / 100f;
            float valorMedido = valorNominalOhms * fatorRuido;

            AudioManager.Instance?.TocarMedicao();
            particulasConexao?.Play();

            _manager?.SubmeterMedicaoMultimetro(resistorId, valorMedido);
            OnMedicaoRealizada?.Invoke(resistorId, valorMedido);

            FeedbackVisual(corSucesso);
            HUDManager.Instance?.ExibirSucesso(
                $"{resistorId} medido: {MedidaUtils.FormatarOhms(valorMedido)} (nominal: {MedidaUtils.FormatarOhms(valorNominalOhms)})");

            Debug.Log($"[Resistor:{resistorId}] Medição: {valorMedido:F1} Ω (ruído {fatorRuido:F4}×)");
        }

        // ─── Protoboard ───────────────────────────────────────────────────────────

        /// <summary>
        /// Chamado por ResistorSlot (componente do slot da protoboard) ao detectar o resistor.
        /// </summary>
        public void InserirNoSlot(Transform slot)
        {
            if (Estado == EstadoResistor.NaProtoboard) return;

            _slotAtual = slot;
            Estado     = EstadoResistor.NaProtoboard;
            _estaNaPlaca = true;

            _grabInteractable.enabled = false;

            if (_corSnap != null) StopCoroutine(_corSnap);
            _corSnap = StartCoroutine(SnapParaPosicao(
                slot.position, slot.rotation, 0.2f, reativarGrabAoTerminar: false));

            AplicarCorCorpo(corNaProtoboard);
            particulasConexao?.Play();
            AudioManager.Instance?.TocarCircuitoMontado();

            OnInseridoNaProtoboard?.Invoke(resistorId);

            Debug.Log($"[Resistor:{resistorId}] Inserido na protoboard.");
        }

        private void RemoverDaProtoboard()
        {
            if (!_estaNaPlaca) return;

            _slotAtual   = null;
            _estaNaPlaca = false;
            Estado       = EstadoResistor.EmMaos;

            _grabInteractable.enabled = true;
            AplicarCorCorpo(Color.white);

            OnRemovidoDaProtoboard?.Invoke(resistorId);

            Debug.Log($"[Resistor:{resistorId}] Removido da protoboard.");
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        public string ResistorId       => resistorId;
        public float  ValorNominal     => valorNominalOhms;
        public bool   FoiLido          => _foiLido;
        public bool   FoiMedido        => _foiMedido;
        public bool   EstaNaProtoboard => _estaNaPlaca;

        /// <summary>Retorna o resistor à bancada e reseta o estado de interação.</summary>
        public void ResetarParaBancada()
        {
            StopAllCoroutines();

            _foiLido     = false;
            _foiMedido   = false;
            _estaNaPlaca = false;
            _slotAtual   = null;
            Estado       = EstadoResistor.NaBancada;

            _grabInteractable.enabled = true;
            AtualizarIconeLeitura(false);
            AplicarCorCorpo(Color.white);

            if (posicaoBancada != null)
            {
                transform.position = posicaoBancada.position;
                transform.rotation = posicaoBancada.rotation;
            }
        }

        // ─── Animação de snap ─────────────────────────────────────────────────────

        private IEnumerator SnapParaPosicao(Vector3 destPos, Quaternion destRot,
                                            float duracao, bool reativarGrabAoTerminar)
        {
            Vector3    startPos = transform.position;
            Quaternion startRot = transform.rotation;
            float      t        = 0f;

            while (t < duracao)
            {
                t += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, t / duracao);
                transform.position = Vector3.Lerp(startPos, destPos, p);
                transform.rotation = Quaternion.Slerp(startRot, destRot, p);
                yield return null;
            }

            transform.position = destPos;
            transform.rotation = destRot;

            if (reativarGrabAoTerminar)
                _grabInteractable.enabled = true;
        }

        private IEnumerator RetornarParaBancada(float apos)
        {
            yield return new WaitForSeconds(apos);

            if (Estado == EstadoResistor.NaBancada && posicaoBancada != null)
            {
                yield return SnapParaPosicao(
                    posicaoBancada.position,
                    posicaoBancada.rotation,
                    0.5f,
                    reativarGrabAoTerminar: true);
            }
        }

        // ─── Faixas de cor no objeto 3D ───────────────────────────────────────────

        private void AplicarCoresFaixas()
        {
            SetCorRenderer(rendererFaixa1,       CoresTabela[(int)faixa1]);
            SetCorRenderer(rendererFaixa2,       CoresTabela[(int)faixa2]);
            SetCorRenderer(rendererMultiplicador, CoresTabela[(int)multiplicador]);
            SetCorRenderer(rendererTolerancia,   tolerancia == Tolerancia.Ouro   ? CorOuro
                                               : tolerancia == Tolerancia.Prata  ? CorPrata
                                               : CorSemFaixa);
        }

        private void SetCorRenderer(Renderer r, Color cor)
        {
            if (r == null) return;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 0.15f);
            r.SetPropertyBlock(_mpb);
        }

        private void AplicarCorCorpo(Color cor)
        {
            if (rendererCorpo == null) return;
            rendererCorpo.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            rendererCorpo.SetPropertyBlock(_mpb);
        }

        private void AtualizarIconeLeitura(bool ativo)
        {
            if (rendererIconeLeitura == null) return;
            rendererIconeLeitura.enabled = ativo;
        }

        // ─── Feedback visual ──────────────────────────────────────────────────────

        private void FeedbackVisual(Color cor)
        {
            if (_corFeedback != null) StopCoroutine(_corFeedback);
            _corFeedback = StartCoroutine(FlashCorpo(cor, 3));
        }

        private IEnumerator FlashCorpo(Color cor, int vezes)
        {
            for (int i = 0; i < vezes; i++)
            {
                AplicarCorCorpo(cor);
                yield return new WaitForSeconds(0.12f);
                AplicarCorCorpo(Color.white);
                yield return new WaitForSeconds(0.12f);
            }
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(resistorId))
                Debug.LogWarning($"[ResistorInteraction] resistorId vazio em {gameObject.name}.", this);

            if (rendererCorpo == null)
                Debug.LogWarning($"[Resistor:{resistorId}] rendererCorpo não atribuído — feedback visual desativado.", this);

            if (colorCodeUI == null)
                Debug.LogWarning($"[Resistor:{resistorId}] colorCodeUI não atribuído — leitura de código desativada.", this);

            // Recalcula valor nominal ao editar faixas no Inspector
            float calculado = ((int)faixa1 * 10 + (int)faixa2) * Mathf.Pow(10, (int)multiplicador);
            if (Mathf.Abs(calculado - valorNominalOhms) > 1f)
            {
                Debug.LogWarning(
                    $"[Resistor:{resistorId}] valorNominalOhms ({valorNominalOhms:F0} Ω) não coincide com " +
                    $"as faixas configuradas ({calculado:F0} Ω). Atualize o campo manualmente.", this);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Raios de detecção nas extremidades (contato com multímetro)
            if (extremidade1 != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(extremidade1.position, raioContato);
            }
            if (extremidade2 != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(extremidade2.position, raioContato);
            }

            // Posição na bancada
            if (posicaoBancada != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(posicaoBancada.position, 0.02f);
            }

            // Posição na mesa de leitura
            if (posicaoMesaLeitura != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f);  // laranja
                Gizmos.DrawWireSphere(posicaoMesaLeitura.position, 0.02f);
                Gizmos.DrawLine(transform.position, posicaoMesaLeitura.position);
            }

            // Zona da mesa de leitura
            if (zonaMesaLeitura != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f, 0.2f);
                Gizmos.DrawCube(zonaMesaLeitura.bounds.center, zonaMesaLeitura.bounds.size);
            }
        }
#endif
    }
}
