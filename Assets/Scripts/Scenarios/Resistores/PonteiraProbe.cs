using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace EletricoSeguro.Resistores
{
    /// <summary>Identifica qual das duas ponteiras esta instância representa.</summary>
    public enum TipoPonteira
    {
        Vermelha,   // COM/+ — ponta quente
        Preta       // COM/– — referência
    }

    /// <summary>Estado de contato atual da ponteira.</summary>
    public enum EstadoContato
    {
        Livre,          // no ar, sem contato
        Aproximando,    // dentro do raio de hover mas sem toque físico
        EmContato,      // tocando uma superfície condutora
        ContatoValido   // tocando um resistor reconhecido (ResistorInteraction)
    }

    /// <summary>
    /// Componente autônomo para cada ponta de prova física do multímetro VR.
    ///
    /// Responsabilidades:
    ///   - Detectar contato com alvos condutores via OnTriggerEnter/Exit (collider trigger)
    ///   - Identificar se o alvo é um ResistorInteraction e extrair id / valor nominal
    ///   - Notificar MultimetroInteraction via callback registrado em Start
    ///   - Exibir feedback visual na ponteira: LED colorido, emissão, partículas
    ///   - Disparar haptic no controller que está segurando o multímetro
    ///   - Exibir indicador de proximidade (hover) antes do toque físico
    ///   - Expor UnityEvents para integrações extras via Inspector
    /// </summary>
    public class PonteiraProbe : MonoBehaviour
    {
        // ─── Identificação ────────────────────────────────────────────────────────

        [Header("Identificação")]
        [SerializeField] private TipoPonteira tipoPonteira = TipoPonteira.Vermelha;

        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Referências")]
        [Tooltip("MultimetroInteraction pai — auto-resolve via GetComponentInParent se vazio")]
        [SerializeField] private MultimetroInteraction multimetro;

        [Header("Visual da Ponteira")]
        [Tooltip("Renderer da ponta metálica (tip) — recebe cor de contato")]
        [SerializeField] private Renderer rendererTip;

        [Tooltip("Renderer do fio/cabo da ponteira — emissão sutil ao ativar")]
        [SerializeField] private Renderer rendererCabo;

        [Tooltip("Light pequena na ponta para reforçar o feedback de contato")]
        [SerializeField] private Light luzContato;

        [Header("Partículas")]
        [Tooltip("Partículas de faísca/brilho ao tocar um alvo condutor")]
        [SerializeField] private ParticleSystem particulasContato;

        [Tooltip("Partículas de hover — anel de proximidade antes do toque")]
        [SerializeField] private ParticleSystem particulasHover;

        // ─── Cores ────────────────────────────────────────────────────────────────

        [Header("Cores")]
        [SerializeField] private Color corOciosa      = Color.white;
        [SerializeField] private Color corAproximando = new Color(1f, 0.9f, 0.3f);   // amarelo
        [SerializeField] private Color corContato     = new Color(0.3f, 1f, 0.3f);   // verde
        [SerializeField] private Color corContatoErro = new Color(1f, 0.3f, 0.3f);   // vermelho

        // Cores base por tipo (sobrepõem corOciosa no estado livre)
        [SerializeField] private Color corBasePretaVermelha  = new Color(0.85f, 0.1f, 0.1f);
        [SerializeField] private Color corBasePretaPreta     = new Color(0.1f, 0.1f, 0.1f);

        // ─── Haptic ───────────────────────────────────────────────────────────────

        [Header("Haptic")]
        [SerializeField, Range(0f, 1f)]  private float hapticAmplitudeContato    = 0.4f;
        [SerializeField, Range(0f, 1f)]  private float hapticAmplitudeAproximando = 0.15f;
        [SerializeField, Range(0f, 0.3f)] private float hapticDuracao = 0.06f;

        // ─── Raio de hover ────────────────────────────────────────────────────────

        [Header("Proximidade")]
        [Tooltip("Raio de hover — feedback antes do toque físico (metros)")]
        [SerializeField, Range(0.01f, 0.1f)] private float raioHover   = 0.04f;

        [Tooltip("Layer dos alvos condutores (resistores, terminais)")]
        [SerializeField] private LayerMask layerCondutores;

        [Tooltip("Intervalo de verificação de hover em segundos (menor = mais responsivo)")]
        [SerializeField, Range(0.02f, 0.15f)] private float intervaloHover = 0.05f;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<PonteiraProbe, string, float> OnContatoValido;    // ponteira, resistorId, valor
        public UnityEvent<PonteiraProbe>                OnContatoPerdido;   // ponteira
        public UnityEvent<PonteiraProbe>                OnHoverIniciado;    // ponteira
        public UnityEvent<PonteiraProbe>                OnHoverEncerrado;   // ponteira

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoContato Estado           { get; private set; } = EstadoContato.Livre;
        public string        ResistorEmContato { get; private set; } = "";
        public float         ValorEmContato    { get; private set; } = 0f;
        public bool          EmContato         => Estado == EstadoContato.EmContato ||
                                                  Estado == EstadoContato.ContatoValido;
        public TipoPonteira  Tipo              => tipoPonteira;

        private MaterialPropertyBlock _mpb;
        private IXRSelectInteractor   _interactorPai;   // controller que segura o multímetro

        private Coroutine _corHover;
        private Coroutine _corFlash;
        private int       _contatosAtivos = 0;   // contador de triggers sobrepostos

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();

            if (multimetro == null)
                multimetro = GetComponentInParent<MultimetroInteraction>();

            if (multimetro == null)
                Debug.LogWarning($"[Ponteira:{tipoPonteira}] MultimetroInteraction não encontrado.", this);
        }

        private void Start()
        {
            // Escuta o grab do multímetro pai para rastrear o controller ativo
            if (multimetro != null)
            {
                XRGrabInteractable grabPai = multimetro.GetComponent<XRGrabInteractable>();
                if (grabPai != null)
                {
                    grabPai.selectEntered.AddListener(OnMultimetroGrabado);
                    grabPai.selectExited.AddListener(OnMultimetroSolto);
                }
            }

            AplicarCorEstado(EstadoContato.Livre);
            SetLuzContato(false);

            _corHover = StartCoroutine(LoopVerificarHover());
        }

        private void OnDisable()
        {
            // Garante reset do contador ao desativar o objeto (ex.: reload de cena)
            _contatosAtivos = 0;
        }

        private void OnDestroy()
        {
            if (multimetro != null)
            {
                XRGrabInteractable grabPai = multimetro.GetComponent<XRGrabInteractable>();
                if (grabPai != null)
                {
                    grabPai.selectEntered.RemoveListener(OnMultimetroGrabado);
                    grabPai.selectExited.RemoveListener(OnMultimetroSolto);
                }
            }
        }

        // ─── Rastreamento do controller pai ──────────────────────────────────────

        private void OnMultimetroGrabado(SelectEnterEventArgs args)
        {
            _interactorPai = args.interactorObject;
        }

        private void OnMultimetroSolto(SelectExitEventArgs args)
        {
            _interactorPai = null;
        }

        // ─── Detecção de contato (collider trigger) ───────────────────────────────

        private void OnTriggerEnter(Collider other)
        {
            _contatosAtivos++;

            ResistorInteraction resistor = other.GetComponentInParent<ResistorInteraction>();
            if (resistor != null)
            {
                EntrarContatoValido(resistor);
                return;
            }

            // Alvo condutor genérico (terminal, fio, etc.) sem ResistorInteraction
            if (((1 << other.gameObject.layer) & layerCondutores) != 0)
                EntrarContatoGenerico();
        }

        private void OnTriggerExit(Collider other)
        {
            _contatosAtivos = Mathf.Max(0, _contatosAtivos - 1);

            if (_contatosAtivos == 0)
                SairContato();
        }

        // ─── Lógica de contato ────────────────────────────────────────────────────

        private void EntrarContatoValido(ResistorInteraction resistor)
        {
            ResistorEmContato = resistor.ResistorId;
            ValorEmContato    = resistor.ValorNominal;
            Estado            = EstadoContato.ContatoValido;

            AplicarCorEstado(EstadoContato.ContatoValido);
            SetLuzContato(true, corContato);
            particulasContato?.Play();
            particulasHover?.Stop();

            EnviarHaptic(hapticAmplitudeContato);
            AudioManager.Instance?.TocarMedicao();

            // Notifica o multímetro
            multimetro?.NotificarContatoPonteira(tipoPonteira, true,
                                                  ResistorEmContato, ValorEmContato);

            OnContatoValido?.Invoke(this, ResistorEmContato, ValorEmContato);

            Debug.Log($"[Ponteira:{tipoPonteira}] Contato válido: {ResistorEmContato} " +
                      $"({ValorEmContato:F0} Ω)");
        }

        private void EntrarContatoGenerico()
        {
            if (Estado == EstadoContato.ContatoValido) return;  // prioridade ao válido

            Estado = EstadoContato.EmContato;
            AplicarCorEstado(EstadoContato.EmContato);
            SetLuzContato(true, corContatoErro);
            EnviarHaptic(hapticAmplitudeContato * 0.5f);
        }

        private void SairContato()
        {
            if (Estado == EstadoContato.Livre || Estado == EstadoContato.Aproximando)
                return;

            string resistorAnterior = ResistorEmContato;
            ResistorEmContato = "";
            ValorEmContato    = 0f;
            Estado            = EstadoContato.Livre;

            AplicarCorEstado(EstadoContato.Livre);
            SetLuzContato(false);
            particulasContato?.Stop();

            multimetro?.NotificarContatoPonteira(tipoPonteira, false, "", 0f);

            OnContatoPerdido?.Invoke(this);

            if (!string.IsNullOrEmpty(resistorAnterior))
                Debug.Log($"[Ponteira:{tipoPonteira}] Contato perdido: {resistorAnterior}");
        }

        // ─── Loop de hover por OverlapSphere ─────────────────────────────────────

        private IEnumerator LoopVerificarHover()
        {
            WaitForSeconds espera = new WaitForSeconds(intervaloHover);

            while (true)
            {
                yield return espera;

                if (EmContato) continue;  // já em contato — hover desnecessário

                bool haAlvoProximo = Physics.CheckSphere(
                    transform.position, raioHover, layerCondutores);

                if (haAlvoProximo && Estado != EstadoContato.Aproximando)
                    EntrarHover();
                else if (!haAlvoProximo && Estado == EstadoContato.Aproximando)
                    SairHover();
            }
        }

        private void EntrarHover()
        {
            Estado = EstadoContato.Aproximando;
            AplicarCorEstado(EstadoContato.Aproximando);
            particulasHover?.Play();
            EnviarHaptic(hapticAmplitudeAproximando);
            OnHoverIniciado?.Invoke(this);
        }

        private void SairHover()
        {
            Estado = EstadoContato.Livre;
            AplicarCorEstado(EstadoContato.Livre);
            particulasHover?.Stop();
            OnHoverEncerrado?.Invoke(this);
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Força a ponteira para o estado Livre (ex.: reset de cena ou multímetro desligado).
        /// </summary>
        public void Resetar()
        {
            _contatosAtivos   = 0;
            ResistorEmContato = "";
            ValorEmContato    = 0f;
            Estado            = EstadoContato.Livre;

            AplicarCorEstado(EstadoContato.Livre);
            SetLuzContato(false);
            particulasContato?.Stop();
            particulasHover?.Stop();
        }

        /// <summary>
        /// Simula um flash de feedback de erro (ex.: escala errada detectada pelo multímetro).
        /// </summary>
        public void FlashErro()
        {
            if (_corFlash != null) StopCoroutine(_corFlash);
            _corFlash = StartCoroutine(CorotinaFlash(corContatoErro, 3));
        }

        /// <summary>
        /// Simula um flash de feedback de sucesso (ex.: medição confirmada).
        /// </summary>
        public void FlashSucesso()
        {
            if (_corFlash != null) StopCoroutine(_corFlash);
            _corFlash = StartCoroutine(CorotinaFlash(corContato, 3));
        }

        /// <summary>
        /// Registra externamente o interactor que está segurando o multímetro,
        /// para envio de haptic. Chamado por MultimetroInteraction se necessário.
        /// </summary>
        public void SetInteractorPai(IXRSelectInteractor interactor)
        {
            _interactorPai = interactor;
        }

        // ─── Flash ────────────────────────────────────────────────────────────────

        private IEnumerator CorotinaFlash(Color cor, int vezes)
        {
            Color base_ = CorBaseEstado(Estado);
            for (int i = 0; i < vezes; i++)
            {
                AplicarCorTip(cor);
                SetLuzContato(true, cor);
                yield return new WaitForSeconds(0.1f);
                AplicarCorTip(base_);
                SetLuzContato(EmContato, base_);
                yield return new WaitForSeconds(0.1f);
            }
        }

        // ─── Visual ───────────────────────────────────────────────────────────────

        private void AplicarCorEstado(EstadoContato estado)
        {
            AplicarCorTip(CorBaseEstado(estado));
            AplicarEmissaoCabo(estado != EstadoContato.Livre);
        }

        private Color CorBaseEstado(EstadoContato estado)
        {
            return estado switch
            {
                EstadoContato.ContatoValido => corContato,
                EstadoContato.EmContato     => corContatoErro,
                EstadoContato.Aproximando   => corAproximando,
                _ => tipoPonteira == TipoPonteira.Vermelha
                     ? corBasePretaVermelha
                     : corBasePretaPreta
            };
        }

        private void AplicarCorTip(Color cor)
        {
            if (rendererTip == null) return;
            rendererTip.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor",    cor);
            _mpb.SetColor("_EmissionColor", cor * 1.5f);  // HDR
            rendererTip.SetPropertyBlock(_mpb);
        }

        private void AplicarEmissaoCabo(Color cor)
        {
            if (rendererCabo == null) return;
            rendererCabo.GetPropertyBlock(_mpb);
            _mpb.SetColor("_EmissionColor", cor * 0.3f);
            rendererCabo.SetPropertyBlock(_mpb);
        }

        private void AplicarEmissaoCabo(bool ativo)
        {
            Color emissao = ativo
                ? CorBaseEstado(Estado) * 0.3f
                : Color.black;
            AplicarEmissaoCabo(emissao);
        }

        private void SetLuzContato(bool ativa, Color cor = default)
        {
            if (luzContato == null) return;
            luzContato.enabled = ativa;
            if (ativa && cor != default)
                luzContato.color = cor;
        }

        // ─── Haptic ───────────────────────────────────────────────────────────────

        private void EnviarHaptic(float amplitude)
        {
            if (_interactorPai == null || amplitude <= 0f) return;

            if (_interactorPai is XRBaseInputInteractor ctrl)
                ctrl.SendHapticImpulse(amplitude, hapticDuracao);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (rendererTip == null)
                Debug.LogWarning($"[Ponteira:{tipoPonteira}] rendererTip não atribuído " +
                                 "— sem feedback visual na ponta.", this);

            if (GetComponent<Collider>() == null)
                Debug.LogWarning($"[Ponteira:{tipoPonteira}] Nenhum Collider encontrado. " +
                                 "Adicione um SphereCollider trigger na ponta.", this);
        }

        private void OnDrawGizmosSelected()
        {
            // Raio de hover
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.35f);
            Gizmos.DrawSphere(transform.position, raioHover);
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, raioHover);

            // Raio de contato (collider trigger — usa o SphereCollider se existir)
            SphereCollider sc = GetComponent<SphereCollider>();
            if (sc != null)
            {
                Color corTipo = tipoPonteira == TipoPonteira.Vermelha
                                ? new Color(1f, 0.2f, 0.2f, 0.5f)
                                : new Color(0.3f, 0.3f, 0.3f, 0.5f);
                Gizmos.color = corTipo;
                Gizmos.DrawWireSphere(
                    transform.TransformPoint(sc.center),
                    sc.radius * transform.lossyScale.x);
            }

            // Label
#if UNITY_EDITOR
            UnityEditor.Handles.color = tipoPonteira == TipoPonteira.Vermelha
                                        ? Color.red : Color.white;
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.025f,
                $"{tipoPonteira}\n{Estado}");
#endif
        }
#endif
    }
}
