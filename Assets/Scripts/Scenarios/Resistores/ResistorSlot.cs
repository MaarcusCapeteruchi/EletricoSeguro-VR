using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using EletricoSeguro.UI;

namespace EletricoSeguro.Resistores
{
    /// <summary>Estado atual do slot da protoboard.</summary>
    public enum EstadoSlot
    {
        Vazio,          // nenhum resistor inserido
        Ocupado,        // resistor correto inserido
        OcupadoErrado,  // resistor inserido mas não pertence ao desafio ativo
        Destacado       // pulsando para indicar que precisa ser preenchido
    }

    /// <summary>
    /// Representa um slot físico da protoboard no cenário de Resistores.
    ///
    /// Responsabilidades:
    ///   - Detectar a entrada de um ResistorInteraction via trigger 3D
    ///   - Chamar ResistorInteraction.InserirNoSlot para realizar o snap
    ///   - Validar se o resistor inserido pertence ao desafio ativo via ScenarioManager
    ///   - Liberar o slot quando o resistor é removido
    ///   - Comunicar ao CircuitoBoardUI (se presente) a mudança de ocupação
    ///   - Exibir highlight visual: idle, hover, ocupado correto/errado, destacado
    /// </summary>
    public class ResistorSlot : MonoBehaviour
    {
        // ─── Identificação ────────────────────────────────────────────────────────

        [Header("Identificação do Slot")]
        [Tooltip("ID único do slot (ex.: slot_A1). Deve ser único na protoboard.")]
        [SerializeField] private string slotId;

        [Tooltip("Resistor esperado neste slot para o desafio atual (ex.: R1). " +
                 "Vazio = aceita qualquer resistor do desafio.")]
        [SerializeField] private string resistorEsperadoId;

        [Tooltip("Grupo de ligação a que este slot pertence (Série, Paralelo ou Misto)")]
        [SerializeField] private TipoLigacao grupoLigacao = TipoLigacao.Serie;

        [Tooltip("Índice dentro do grupo (0, 1, 2...). Usado pelo CircuitoBoardUI para calcular Rt misto.")]
        [SerializeField] private int indiceGrupo = 0;

        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("Referências de Cena")]
        [SerializeField] private ScenarioManager_Resistores scenarioManager;

        [Tooltip("Renderer do slot (placa/trilha da protoboard) para feedback de cor")]
        [SerializeField] private Renderer rendererSlot;

        [Tooltip("Renderer do anel/indicador de encaixe ao redor do slot")]
        [SerializeField] private Renderer rendererAnel;

        [Tooltip("Transform exato onde o resistor é posicionado ao encaixar")]
        [SerializeField] private Transform pontoEncaixe;

        [Tooltip("Partículas ao encaixar corretamente")]
        [SerializeField] private ParticleSystem particulasEncaixe;

        [Tooltip("Partículas ao encaixar incorretamente")]
        [SerializeField] private ParticleSystem particulasErro;

        // ─── Cores de feedback ────────────────────────────────────────────────────

        [Header("Cores")]
        [SerializeField] private Color corVazio        = new Color(0.25f, 0.25f, 0.25f);   // cinza escuro
        [SerializeField] private Color corHover        = new Color(1.00f, 0.92f, 0.10f);   // amarelo
        [SerializeField] private Color corOcupado      = new Color(0.20f, 0.80f, 0.20f);   // verde
        [SerializeField] private Color corOcupadoErro  = new Color(0.90f, 0.20f, 0.20f);   // vermelho
        [SerializeField] private Color corDestacado    = new Color(0.20f, 0.60f, 1.00f);   // azul

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<ResistorSlot, ResistorInteraction>  OnResistorInserido;   // slot, resistor
        public UnityEvent<ResistorSlot, ResistorInteraction>  OnResistorRemovido;   // slot, resistor
        public UnityEvent<ResistorSlot>                       OnSlotHighlighted;    // slot
        public UnityEvent<ResistorSlot>                       OnSlotLiberado;       // slot

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoSlot           Estado          { get; private set; } = EstadoSlot.Vazio;
        public ResistorInteraction  ResistorAtual   { get; private set; } = null;
        public bool                 EstaOcupado     => ResistorAtual != null;

        private ScenarioManager_Resistores _manager;
        private MaterialPropertyBlock      _mpb;
        private Coroutine                  _corDestaque;
        private bool                       _slotAtivo = true;   // false durante transição de cena

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _mpb     = new MaterialPropertyBlock();
            _manager = scenarioManager != null
                       ? scenarioManager
                       : FindFirstObjectByType<ScenarioManager_Resistores>();

            if (_manager == null)
                Debug.LogWarning($"[Slot:{slotId}] ScenarioManager_Resistores não encontrado.");
        }

        private void Start()
        {
            AtualizarVisual(EstadoSlot.Vazio, false);
        }

        // ─── Detecção de proximidade (trigger 3D) ────────────────────────────────

        private void OnTriggerEnter(Collider other)
        {
            if (!_slotAtivo || EstaOcupado) return;

            ResistorInteraction resistor = other.GetComponentInParent<ResistorInteraction>();
            if (resistor == null) return;

            // Só aceita resistores que estejam sendo carregados (em mãos)
            if (resistor.Estado != EstadoResistor.EmMaos &&
                resistor.Estado != EstadoResistor.Inspecionado) return;

            TentarInserirResistor(resistor);
        }

        private void OnTriggerExit(Collider other)
        {
            if (Estado == EstadoSlot.Destacado) return;  // mantém destaque pedagógico

            ResistorInteraction resistor = other.GetComponentInParent<ResistorInteraction>();
            if (resistor == null || resistor != ResistorAtual) return;

            // Só reverte o hover — a remoção real ocorre quando o resistor é grabado de volta
            if (!EstaOcupado)
                AtualizarVisual(EstadoSlot.Vazio, false);
        }

        // ─── Inserção ─────────────────────────────────────────────────────────────

        private void TentarInserirResistor(ResistorInteraction resistor)
        {
            bool resistorCorreto = ValidarResistor(resistor);

            ResistorAtual = resistor;
            Estado        = resistorCorreto ? EstadoSlot.Ocupado : EstadoSlot.OcupadoErrado;

            // Instrui o ResistorInteraction a fazer snap para este slot
            resistor.InserirNoSlot(pontoEncaixe != null ? pontoEncaixe : transform);

            AtualizarVisual(Estado, false);

            if (resistorCorreto)
            {
                particulasEncaixe?.Play();
                AudioManager.Instance?.TocarSucesso();
                HUDManager.Instance?.ExibirSucesso($"{resistor.ResistorId} encaixado em {slotId}.");
            }
            else
            {
                particulasErro?.Play();
                AudioManager.Instance?.TocarErro();

                string esperado = string.IsNullOrEmpty(resistorEsperadoId)
                    ? "um resistor do desafio atual"
                    : resistorEsperadoId;

                HUDManager.Instance?.ExibirErro(
                    $"{resistor.ResistorId} não é o resistor esperado neste slot " +
                    $"({slotId} espera {esperado}). Remova e tente outro.");
            }

            OnResistorInserido?.Invoke(this, resistor);

            Debug.Log($"[Slot:{slotId}] Resistor inserido: {resistor.ResistorId} | " +
                      $"correto={resistorCorreto}");
        }

        /// <summary>
        /// Remove o resistor atualmente no slot e libera o espaço.
        /// Chamado quando ResistorInteraction detecta que o jogador grabou o resistor de volta.
        /// </summary>
        public void LiberarSlot()
        {
            if (!EstaOcupado) return;

            ResistorInteraction resistorSaindo = ResistorAtual;
            ResistorAtual = null;
            Estado        = EstadoSlot.Vazio;

            AtualizarVisual(EstadoSlot.Vazio, false);
            AudioManager.Instance?.TocarBotaoClick();

            OnResistorRemovido?.Invoke(this, resistorSaindo);
            OnSlotLiberado?.Invoke(this);

            Debug.Log($"[Slot:{slotId}] Liberado.");
        }

        // ─── Validação ────────────────────────────────────────────────────────────

        private bool ValidarResistor(ResistorInteraction resistor)
        {
            // Se não há ID esperado configurado, aceita qualquer resistor
            if (string.IsNullOrEmpty(resistorEsperadoId))
                return true;

            return resistor.ResistorId == resistorEsperadoId;
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        public string      SlotId           => slotId;
        public string      ResistorEsperado => resistorEsperadoId;
        public TipoLigacao GrupoLigacao     => grupoLigacao;
        public int         IndiceGrupo      => indiceGrupo;

        /// <summary>
        /// Define qual resistor este slot espera para o desafio atual.
        /// Chamado pelo gerenciador de desafios ao iniciar um novo circuito.
        /// </summary>
        public void ConfigurarParaDesafio(string novoResistorEsperadoId)
        {
            resistorEsperadoId = novoResistorEsperadoId;

            // Reavalia o resistor atual, se houver
            if (EstaOcupado)
            {
                bool correto = ValidarResistor(ResistorAtual);
                Estado = correto ? EstadoSlot.Ocupado : EstadoSlot.OcupadoErrado;
                AtualizarVisual(Estado, false);
            }
        }

        /// <summary>
        /// Remove e devolve o resistor atual à bancada (reset de desafio).
        /// </summary>
        public void EjetarResistor()
        {
            if (!EstaOcupado) return;

            ResistorAtual.ResetarParaBancada();
            LiberarSlot();
        }

        /// <summary>
        /// Habilita/desabilita o slot (ex.: durante transição de cena ou fase incorreta).
        /// </summary>
        public void SetAtivo(bool ativo)
        {
            _slotAtivo = ativo;
            if (!ativo && EstaOcupado)
                EjetarResistor();
        }

        // ─── Destaque pedagógico ──────────────────────────────────────────────────

        /// <summary>
        /// Inicia pulso de cor para guiar o jogador a preencher este slot.
        /// </summary>
        public void IniciarDestaque()
        {
            if (EstaOcupado) return;

            Estado = EstadoSlot.Destacado;

            if (_corDestaque != null) StopCoroutine(_corDestaque);
            _corDestaque = StartCoroutine(PulsarDestaque());

            OnSlotHighlighted?.Invoke(this);
        }

        /// <summary>
        /// Para o pulso de destaque pedagógico.
        /// </summary>
        public void PararDestaque()
        {
            if (_corDestaque != null)
            {
                StopCoroutine(_corDestaque);
                _corDestaque = null;
            }

            Estado = EstaOcupado
                ? (ValidarResistor(ResistorAtual) ? EstadoSlot.Ocupado : EstadoSlot.OcupadoErrado)
                : EstadoSlot.Vazio;

            AtualizarVisual(Estado, false);
        }

        private IEnumerator PulsarDestaque()
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * 2.5f;
                float alpha  = (Mathf.Sin(t * Mathf.PI) + 1f) / 2f;   // 0..1 suave
                Color pulso  = Color.Lerp(corVazio, corDestacado, alpha);
                AplicarCorSlot(pulso);
                AplicarCorAnel(pulso * 1.5f);   // HDR para brilho
                yield return null;
            }
        }

        // ─── Visual ──────────────────────────────────────────────────────────────

        private void AtualizarVisual(EstadoSlot estado, bool hover)
        {
            Color corBase = estado switch
            {
                EstadoSlot.Ocupado       => corOcupado,
                EstadoSlot.OcupadoErrado => corOcupadoErro,
                EstadoSlot.Destacado     => corDestacado,
                _                        => hover ? corHover : corVazio
            };

            AplicarCorSlot(corBase);
            AplicarCorAnel(corBase * (estado == EstadoSlot.Ocupado ? 2f : 1f));

            // Escala leve ao ocupar
            float escala = (estado == EstadoSlot.Ocupado || estado == EstadoSlot.OcupadoErrado)
                           ? 1.05f : 1f;
            transform.localScale = Vector3.one * escala;
        }

        private void AplicarCorSlot(Color cor)
        {
            if (rendererSlot == null) return;
            rendererSlot.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 0.4f);
            rendererSlot.SetPropertyBlock(_mpb);
        }

        private void AplicarCorAnel(Color cor)
        {
            if (rendererAnel == null) return;
            rendererAnel.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor);
            rendererAnel.SetPropertyBlock(_mpb);
        }

        // ─── Hover via XR (opcional — conectar via Inspector) ────────────────────

        /// <summary>
        /// Conectar ao HoverEntered do XRSimpleInteractable do slot, se houver.
        /// </summary>
        public void OnHoverEntrado()
        {
            if (EstaOcupado || Estado == EstadoSlot.Destacado) return;
            AtualizarVisual(EstadoSlot.Vazio, hover: true);
        }

        /// <summary>
        /// Conectar ao HoverExited do XRSimpleInteractable do slot, se houver.
        /// </summary>
        public void OnHoverSaido()
        {
            if (EstaOcupado || Estado == EstadoSlot.Destacado) return;
            AtualizarVisual(EstadoSlot.Vazio, hover: false);
        }

        // ─── Consultas ────────────────────────────────────────────────────────────

        /// <summary>
        /// Retorna o valor em Ohms do resistor inserido, ou 0 se vazio.
        /// Usado pelo CircuitoBoardUI para calcular Rt em tempo real.
        /// </summary>
        public float GetValorResistor()
        {
            if (!EstaOcupado) return 0f;
            return ResistorAtual.ValorNominal;
        }

        /// <summary>
        /// True se o slot está ocupado com o resistor correto para o desafio ativo.
        /// </summary>
        public bool EstaCorreto =>
            EstaOcupado && (string.IsNullOrEmpty(resistorEsperadoId) ||
                            ResistorAtual.ResistorId == resistorEsperadoId);

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(slotId))
                Debug.LogWarning($"[ResistorSlot] slotId vazio em {gameObject.name}.", this);

            if (rendererSlot == null)
                Debug.LogWarning($"[Slot:{slotId}] rendererSlot não atribuído — sem feedback visual.", this);
        }

        private void OnDrawGizmosSelected()
        {
            // Área de detecção do trigger
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                Gizmos.color = EstaOcupado ? Color.green : new Color(1f, 0.9f, 0f, 0.4f);
                Gizmos.matrix = transform.localToWorldMatrix;
                if (col is BoxCollider box)
                    Gizmos.DrawWireCube(box.center, box.size);
                else if (col is SphereCollider sphere)
                    Gizmos.DrawWireSphere(sphere.center, sphere.radius);
                Gizmos.matrix = Matrix4x4.identity;
            }

            // Ponto de encaixe
            if (pontoEncaixe != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(pontoEncaixe.position, 0.015f);
                Gizmos.DrawLine(transform.position, pontoEncaixe.position);
            }

            // Label com ID e estado
#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.white;
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.06f,
                $"{slotId}\n{(string.IsNullOrEmpty(resistorEsperadoId) ? "qualquer" : resistorEsperadoId)}"
            );
#endif
        }
#endif
    }
}
