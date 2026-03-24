using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EletricoSeguro.UI;

namespace EletricoSeguro.InstalacaoEletrica
{
    /// <summary>Estado físico da alavanca do disjuntor.</summary>
    public enum EstadoDisjuntor
    {
        Ligado,       // alavanca para cima  — circuito energizado
        Desligando,   // em transição (animação)
        Desligado,    // alavanca para baixo — circuito desenergizado
        Religando,
        Bloqueado     // travado por cadeado de segurança (LOTO)
    }

    /// <summary>
    /// Controla toda a lógica de interação com o disjuntor no cenário de Instalação Elétrica.
    ///
    /// Responsabilidades:
    ///   - Detectar o toque/grab do jogador via XR Interaction Toolkit 3.1.2
    ///   - Animar a alavanca entre as posições Ligado/Desligado
    ///   - Simular os efeitos visuais e sonoros (faíscas, LED, luz de status)
    ///   - Aplicar/remover o cadeado de segurança (procedimento LOTO)
    ///   - Avisar o ScenarioManager via AcionarDisjuntor()
    ///   - Detectar tentativas de uso fora de ordem e registrar erros pedagógicos
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class DisjuntorInteraction : MonoBehaviour
    {
        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("Referências de Cena")]
        [Tooltip("ScenarioManager da cena de Instalação Elétrica")]
        [SerializeField] private ScenarioManager_Instalacao scenarioManager;

        [Header("Alavanca")]
        [SerializeField] private Transform  trfAlavanca;
        [SerializeField] private Vector3    rotacaoLigado    = new Vector3(30f,  0f, 0f);
        [SerializeField] private Vector3    rotacaoDesligado = new Vector3(-30f, 0f, 0f);
        [SerializeField] private float      duracaoAnimacao  = 0.4f;

        [Header("Indicadores Visuais")]
        [SerializeField] private Renderer   rendererLED;
        [SerializeField] private Light      luzStatus;
        [SerializeField] private Color      corLEDLigado     = Color.red;
        [SerializeField] private Color      corLEDDesligado  = Color.green;
        [SerializeField] private Color      corLEDBloqueado  = new Color(1f, 0.55f, 0f);  // laranja
        [SerializeField] private string     propriedadeCor   = "_EmissionColor";

        [Header("Faíscas (opcional)")]
        [SerializeField] private ParticleSystem particulasFaiscas;
        [SerializeField] private float           duracaoFaiscas = 0.3f;

        [Header("Cadeado LOTO")]
        [SerializeField] private GameObject objetoCadeado;
        [Tooltip("Transform onde o cadeado aparece ao travar")]
        [SerializeField] private Transform  posicaoCadeado;

        [Header("Highlight de Interação")]
        [SerializeField] private Renderer[] renderersDestaque;
        [SerializeField] private Color      corDestaque  = new Color(1f, 0.92f, 0.1f);
        [SerializeField] private Color      corOriginal  = Color.white;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent    OnDisjuntorDesligado;
        public UnityEvent    OnDisjuntorReligado;
        public UnityEvent    OnBloqueioAplicado;
        public UnityEvent    OnBloqueioRemovido;
        public UnityEvent    OnTentativaForaOrdem;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoDisjuntor Estado { get; private set; } = EstadoDisjuntor.Ligado;

        private XRSimpleInteractable _interactable;
        private ScenarioManager_Instalacao _manager;
        private Coroutine _corAnimacao;
        private Coroutine _corFeedback;
        private MaterialPropertyBlock _mpb;
        private bool _cadeadoAplicado = false;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            _mpb          = new MaterialPropertyBlock();
            _manager      = scenarioManager != null
                            ? scenarioManager
                            : FindFirstObjectByType<ScenarioManager_Instalacao>();

            if (_manager == null)
                Debug.LogWarning("[Disjuntor] ScenarioManager_Instalacao não encontrado na cena.");
        }

        private void Start()
        {
            _interactable.selectEntered.AddListener(HandleSelectEntered);
            _interactable.hoverEntered.AddListener(HandleHoverEntered);
            _interactable.hoverExited.AddListener(HandleHoverExited);

            AplicarEstadoInicial();
        }

        private void OnDestroy()
        {
            _interactable.selectEntered.RemoveListener(HandleSelectEntered);
            _interactable.hoverEntered.RemoveListener(HandleHoverEntered);
            _interactable.hoverExited.RemoveListener(HandleHoverExited);
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            TentarAcionarDisjuntor();
        }

        private void HandleHoverEntered(HoverEnterEventArgs args)
        {
            if (Estado == EstadoDisjuntor.Bloqueado) return;
            AplicarCorDestaque(corDestaque);
        }

        private void HandleHoverExited(HoverExitEventArgs args)
        {
            AplicarCorDestaque(corOriginal);
        }

        // ─── Lógica de acionamento ────────────────────────────────────────────────

        private void TentarAcionarDisjuntor()
        {
            if (Estado == EstadoDisjuntor.Desligando || Estado == EstadoDisjuntor.Religando)
                return;  // em transição, ignora

            if (Estado == EstadoDisjuntor.Bloqueado)
            {
                HUDManager.Instance?.ExibirErro("Disjuntor bloqueado por cadeado de segurança (LOTO). Remova o cadeado primeiro.");
                AudioManager.Instance?.TocarErro();
                FlashLED(corLEDBloqueado);
                return;
            }

            if (Estado == EstadoDisjuntor.Ligado)
                StartCoroutine(SequenciaDesligar());
            else if (Estado == EstadoDisjuntor.Desligado)
                StartCoroutine(SequenciaReligar());
        }

        // ─── Sequências de animação ───────────────────────────────────────────────

        private IEnumerator SequenciaDesligar()
        {
            Estado = EstadoDisjuntor.Desligando;
            _interactable.enabled = false;

            // Faísca ao desligar (seguro — circuito desenergiza)
            DispafarFaiscas();
            AudioManager.Instance?.TocarDisjuntorDesligar();

            yield return AnimarAlavanca(rotacaoLigado, rotacaoDesligado, duracaoAnimacao);

            Estado = EstadoDisjuntor.Desligado;
            _interactable.enabled = true;

            AtualizarLED(corLEDDesligado);
            AtualizarLuzStatus(false);

            Debug.Log("[Disjuntor] Desligado.");
            OnDisjuntorDesligado?.Invoke();
            _manager?.AcionarDisjuntor();
        }

        private IEnumerator SequenciaReligar()
        {
            // Verifica se é seguro religar (o manager valida internamente)
            Estado = EstadoDisjuntor.Religando;
            _interactable.enabled = false;

            AudioManager.Instance?.TocarDisjuntorLigar();
            yield return AnimarAlavanca(rotacaoDesligado, rotacaoLigado, duracaoAnimacao);

            // Faísca ao religar (energização)
            DispafarFaiscas();
            yield return new WaitForSeconds(duracaoFaiscas);

            Estado = EstadoDisjuntor.Ligado;
            _interactable.enabled = true;

            AtualizarLED(corLEDLigado);
            AtualizarLuzStatus(true);

            Debug.Log("[Disjuntor] Religado.");
            OnDisjuntorReligado?.Invoke();
            _manager?.AcionarDisjuntor();  // manager decide se a fase permite religar
        }

        // ─── Cadeado LOTO ─────────────────────────────────────────────────────────

        /// <summary>
        /// Aplica o cadeado de segurança (Lock Out / Tag Out).
        /// Impede o religamento acidental durante a manutenção.
        /// Chamar após desligar o disjuntor.
        /// </summary>
        public void AplicarCadeado()
        {
            if (_cadeadoAplicado || Estado != EstadoDisjuntor.Desligado)
            {
                if (Estado != EstadoDisjuntor.Desligado)
                    HUDManager.Instance?.ExibirErro("Desligue o disjuntor antes de aplicar o cadeado LOTO.");
                return;
            }

            _cadeadoAplicado = true;
            Estado           = EstadoDisjuntor.Bloqueado;

            if (objetoCadeado != null)
            {
                objetoCadeado.SetActive(true);
                if (posicaoCadeado != null)
                {
                    objetoCadeado.transform.position = posicaoCadeado.position;
                    objetoCadeado.transform.rotation = posicaoCadeado.rotation;
                }
            }

            AtualizarLED(corLEDBloqueado);
            HUDManager.Instance?.ExibirSucesso("Cadeado LOTO aplicado. Disjuntor travado com segurança.");
            AudioManager.Instance?.TocarSucesso();
            Debug.Log("[Disjuntor] Cadeado LOTO aplicado.");
            OnBloqueioAplicado?.Invoke();
        }

        /// <summary>Remove o cadeado, permitindo religar o disjuntor.</summary>
        public void RemoverCadeado()
        {
            if (!_cadeadoAplicado) return;

            _cadeadoAplicado = false;
            Estado           = EstadoDisjuntor.Desligado;

            if (objetoCadeado != null)
                objetoCadeado.SetActive(false);

            AtualizarLED(corLEDDesligado);
            HUDManager.Instance?.ExibirSucesso("Cadeado removido. Disjuntor pronto para ser religado.");
            AudioManager.Instance?.TocarBotaoClick();
            Debug.Log("[Disjuntor] Cadeado removido.");
            OnBloqueioRemovido?.Invoke();
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Força o estado do disjuntor sem animação.
        /// Útil para reset de cena ou configuração inicial.
        /// </summary>
        public void SetEstado(EstadoDisjuntor novoEstado)
        {
            Estado = novoEstado;
            AplicarEstadoInicial();
        }

        public bool EstaDesligado  => Estado == EstadoDisjuntor.Desligado  || Estado == EstadoDisjuntor.Bloqueado;
        public bool EstaBloqueado  => Estado == EstadoDisjuntor.Bloqueado;

        // ─── Animação da alavanca ─────────────────────────────────────────────────

        private IEnumerator AnimarAlavanca(Vector3 rotInicio, Vector3 rotFim, float duracao)
        {
            if (trfAlavanca == null) { yield return new WaitForSeconds(duracao); yield break; }

            float t = 0f;
            Quaternion qInicio = Quaternion.Euler(rotInicio);
            Quaternion qFim    = Quaternion.Euler(rotFim);

            while (t < duracao)
            {
                t += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, t / duracao);
                trfAlavanca.localRotation = Quaternion.Lerp(qInicio, qFim, p);
                yield return null;
            }
            trfAlavanca.localRotation = qFim;
        }

        // ─── Efeitos visuais e sonoros ────────────────────────────────────────────

        private void DispafarFaiscas()
        {
            if (particulasFaiscas == null) return;
            particulasFaiscas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particulasFaiscas.Play();
            StartCoroutine(PararFaiscasApos(duracaoFaiscas));
        }

        private IEnumerator PararFaiscasApos(float segundos)
        {
            yield return new WaitForSeconds(segundos);
            particulasFaiscas?.Stop();
        }

        private void AtualizarLED(Color cor)
        {
            if (rendererLED == null) return;
            rendererLED.GetPropertyBlock(_mpb);
            _mpb.SetColor(propriedadeCor, cor * 2f);  // HDR para emissão
            _mpb.SetColor("_BaseColor", cor);
            rendererLED.SetPropertyBlock(_mpb);
        }

        private void AtualizarLuzStatus(bool energizado)
        {
            if (luzStatus == null) return;
            luzStatus.enabled = energizado;
            luzStatus.color   = energizado ? corLEDLigado : corLEDDesligado;
        }

        private void FlashLED(Color cor)
        {
            if (_corFeedback != null) StopCoroutine(_corFeedback);
            _corFeedback = StartCoroutine(CorotinaFlashLED(cor));
        }

        private IEnumerator CorotinaFlashLED(Color cor)
        {
            Color corAtual = Estado == EstadoDisjuntor.Ligado ? corLEDLigado
                           : Estado == EstadoDisjuntor.Bloqueado ? corLEDBloqueado
                           : corLEDDesligado;

            for (int i = 0; i < 4; i++)
            {
                AtualizarLED(cor);
                yield return new WaitForSeconds(0.12f);
                AtualizarLED(corAtual);
                yield return new WaitForSeconds(0.12f);
            }
        }

        private void AplicarCorDestaque(Color cor)
        {
            if (renderersDestaque == null) return;
            foreach (Renderer r in renderersDestaque)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", cor);
                r.SetPropertyBlock(_mpb);
            }
        }

        // ─── Estado inicial ───────────────────────────────────────────────────────

        private void AplicarEstadoInicial()
        {
            if (trfAlavanca != null)
                trfAlavanca.localRotation = Quaternion.Euler(
                    EstaDesligado ? rotacaoDesligado : rotacaoLigado);

            Color corLED = Estado switch
            {
                EstadoDisjuntor.Ligado    => corLEDLigado,
                EstadoDisjuntor.Desligado => corLEDDesligado,
                EstadoDisjuntor.Bloqueado => corLEDBloqueado,
                _                         => corLEDDesligado
            };

            AtualizarLED(corLED);
            AtualizarLuzStatus(Estado == EstadoDisjuntor.Ligado);

            if (objetoCadeado != null)
                objetoCadeado.SetActive(_cadeadoAplicado);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (trfAlavanca == null)
                Debug.LogWarning("[Disjuntor] trfAlavanca não atribuído. A animação não funcionará.", this);

            if (rendererLED == null)
                Debug.LogWarning("[Disjuntor] rendererLED não atribuído. O LED de status não funcionará.", this);
        }

        private void OnDrawGizmosSelected()
        {
            // Mostra a posição do cadeado no Editor
            if (posicaoCadeado == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(posicaoCadeado.position, Vector3.one * 0.05f);
            Gizmos.DrawLine(transform.position, posicaoCadeado.position);
        }
#endif
    }
}
