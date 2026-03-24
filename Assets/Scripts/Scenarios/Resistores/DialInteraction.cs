using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace EletricoSeguro.Resistores
{
    /// <summary>Método de controle do dial pelo jogador.</summary>
    public enum ModoControleDial
    {
        Rotacao,    // jogador gira fisicamente o dial agarrando-o (twist do controller)
        Arrasto,    // jogador arrasta horizontalmente enquanto segura (swipe)
        Botoes      // dois XRSimpleInteractable laterais (◄ ►) incrementam/decrementam
    }

    /// <summary>
    /// Controla a interação física com o dial rotativo do multímetro no VR.
    ///
    /// Responsabilidades:
    ///   - Rastrear a rotação do controller enquanto o jogador segura o dial (XRGrabInteractable)
    ///   - Converter a rotação acumulada em passos discretos (detent/clique)
    ///   - Alternativamente, aceitar arrasto horizontal como controle de dial
    ///   - Animar o Transform do dial com Slerp suave ao mudar de posição
    ///   - Emitir som de clique a cada passo
    ///   - Chamar MultimetroInteraction.CiclarEscala(±1) ao mudar de posição
    ///   - Suportar também dois botões laterais como fallback (ModoControleDial.Botoes)
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class DialInteraction : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Referências")]
        [Tooltip("MultimetroInteraction que recebe CiclarEscala(±1)")]
        [SerializeField] private MultimetroInteraction multimetro;

        [Tooltip("Transform do dial — rotacionado visualmente. " +
                 "Pode ser o próprio GameObject ou um filho dedicado.")]
        [SerializeField] private Transform trfDial;

        [Header("Botões Laterais (ModoControleDial.Botoes)")]
        [Tooltip("XRSimpleInteractable do botão ◄ (sentido anti-horário / escala anterior)")]
        [SerializeField] private XRSimpleInteractable botaoAnterior;

        [Tooltip("XRSimpleInteractable do botão ► (sentido horário / próxima escala)")]
        [SerializeField] private XRSimpleInteractable botaoProximo;

        // ─── Configuração ─────────────────────────────────────────────────────────

        [Header("Configuração do Dial")]
        [SerializeField] private ModoControleDial modoControle = ModoControleDial.Rotacao;

        [Tooltip("Eixo local de rotação do dial (geralmente Y para dial horizontal)")]
        [SerializeField] private Vector3 eixoRotacao = Vector3.up;

        [Tooltip("Graus que o controller precisa girar para avançar um passo")]
        [SerializeField, Range(10f, 90f)] private float grausPorPasso = 40f;

        [Tooltip("Duração da animação de snap para a posição discreta (segundos)")]
        [SerializeField, Range(0.05f, 0.4f)] private float duracaoSnap = 0.1f;

        [Tooltip("Número total de posições do dial (deve coincidir com OrdemDial no MultimetroInteraction)")]
        [SerializeField] private int totalPosicoes = 9;

        [Tooltip("Sensibilidade do modo Arrasto (unidades de mundo por passo)")]
        [SerializeField, Range(0.01f, 0.2f)] private float sensibilidadeArrasto = 0.04f;

        [Header("Feedback")]
        [Tooltip("Haptic ao clicar um passo (amplitude 0–1)")]
        [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.3f;

        [Tooltip("Duração do haptic em segundos")]
        [SerializeField, Range(0f, 0.2f)] private float hapticDuracao = 0.05f;

        [Tooltip("Renderer do anel do dial — recebe corHover ao segurar")]
        [SerializeField] private Renderer rendererAnel;

        [SerializeField] private Color corHover    = new Color(1f, 0.92f, 0.1f);
        [SerializeField] private Color corOriginal = Color.white;
        [SerializeField] private Color corAtivo    = new Color(0.4f, 0.8f, 1f);  // azul quando grabado

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<int>  OnPassoAvancado;    // posição atual (0..totalPosicoes-1)
        public UnityEvent<int>  OnPassoRetrocedido; // posição atual
        public UnityEvent       OnDialGrabado;
        public UnityEvent       OnDialSolto;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public int  PosicaoAtual  { get; private set; } = 0;
        public bool EstaSegurando { get; private set; } = false;

        private XRGrabInteractable _grab;
        private MaterialPropertyBlock _mpb;
        private IXRSelectInteractor   _interactorAtual;
        private XRBaseInteractor      _baseInteractor;   // cache da conversão — evita cast por frame

        // Rastreamento de rotação (modo Rotacao)
        private Quaternion _rotacaoInicialController;
        private Quaternion _rotacaoInicialDial;
        private float      _acumuladoGraus = 0f;

        // Rastreamento de posição (modo Arrasto)
        private Vector3 _posicaoInicialController;
        private float   _acumuladoArrasto = 0f;

        // Animação de snap
        private Coroutine _corSnap;

        // Debounce de botões
        private float _tempoUltimoClique = 0f;
        private const float DebounceClique = 0.15f;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _mpb  = new MaterialPropertyBlock();

            if (multimetro == null)
                multimetro = GetComponentInParent<MultimetroInteraction>();

            if (multimetro == null)
                Debug.LogWarning("[DialInteraction] MultimetroInteraction não encontrado.", this);

            if (trfDial == null)
                trfDial = transform;
        }

        private void Start()
        {
            _grab.selectEntered.AddListener(HandleGrabIniciado);
            _grab.selectExited.AddListener(HandleGrabSolto);
            _grab.hoverEntered.AddListener(HandleHoverEntered);
            _grab.hoverExited.AddListener(HandleHoverExited);

            if (botaoAnterior != null)
                botaoAnterior.selectEntered.AddListener(_ => PressionarBotao(-1));
            if (botaoProximo != null)
                botaoProximo.selectEntered.AddListener(_ => PressionarBotao(+1));

            AplicarCorAnel(corOriginal);
            SincronizarPosicaoVisual(animado: false);
        }

        private void OnDestroy()
        {
            _grab.selectEntered.RemoveListener(HandleGrabIniciado);
            _grab.selectExited.RemoveListener(HandleGrabSolto);
            _grab.hoverEntered.RemoveListener(HandleHoverEntered);
            _grab.hoverExited.RemoveListener(HandleHoverExited);
        }

        private void Update()
        {
            if (!EstaSegurando || _interactorAtual == null) return;

            switch (modoControle)
            {
                case ModoControleDial.Rotacao: AtualizarRotacao(); break;
                case ModoControleDial.Arrasto: AtualizarArrasto(); break;
            }
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleGrabIniciado(SelectEnterEventArgs args)
        {
            EstaSegurando    = true;
            _interactorAtual = args.interactorObject;
            _baseInteractor  = _interactorAtual as XRBaseInteractor;

            _rotacaoInicialController = ObterRotacaoController();
            _rotacaoInicialDial       = trfDial.localRotation;
            _posicaoInicialController = ObterPosicaoController();
            _acumuladoGraus           = 0f;
            _acumuladoArrasto         = 0f;

            AplicarCorAnel(corAtivo);
            OnDialGrabado?.Invoke();
        }

        private void HandleGrabSolto(SelectExitEventArgs args)
        {
            EstaSegurando    = false;
            _interactorAtual = null;
            _baseInteractor  = null;
            _acumuladoGraus  = 0f;
            _acumuladoArrasto = 0f;

            // Snap para a posição discreta mais próxima
            SincronizarPosicaoVisual(animado: true);
            AplicarCorAnel(corOriginal);
            OnDialSolto?.Invoke();
        }

        private void HandleHoverEntered(HoverEnterEventArgs args)
        {
            if (EstaSegurando) return;
            AplicarCorAnel(corHover);
        }

        private void HandleHoverExited(HoverExitEventArgs args)
        {
            if (EstaSegurando) return;
            AplicarCorAnel(corOriginal);
        }

        // ─── Modo Rotação ─────────────────────────────────────────────────────────

        private void AtualizarRotacao()
        {
            Quaternion rotacaoAtual = ObterRotacaoController();

            // Diferença de rotação em relação ao início do grab, projetada no eixo do dial
            Quaternion delta = rotacaoAtual * Quaternion.Inverse(_rotacaoInicialController);
            delta.ToAngleAxis(out float angulo, out Vector3 eixo);

            // Normaliza para evitar flips de 360°
            if (angulo > 180f) angulo -= 360f;

            // Projeta no eixo local do dial
            float sinal = Mathf.Sign(Vector3.Dot(
                trfDial.TransformDirection(eixoRotacao), eixo.normalized));

            float grausProjetados = angulo * sinal;

            // Gira o dial livremente enquanto segura (feedback visual imediato)
            trfDial.localRotation = _rotacaoInicialDial *
                                    Quaternion.AngleAxis(grausProjetados, eixoRotacao);

            // Acumula para detectar passos discretos
            float deltaAcumulado = grausProjetados - _acumuladoGraus;

            if (Mathf.Abs(grausProjetados) >= grausPorPasso)
            {
                int passos = Mathf.FloorToInt(Mathf.Abs(grausProjetados) / grausPorPasso);
                int direcao = grausProjetados > 0f ? +1 : -1;

                for (int i = 0; i < passos; i++)
                    AvancarPasso(direcao);

                // Reinicia acumulador e referência após o passo
                _rotacaoInicialController = rotacaoAtual;
                _rotacaoInicialDial       = trfDial.localRotation;
                _acumuladoGraus           = 0f;
            }
        }

        // ─── Modo Arrasto ─────────────────────────────────────────────────────────

        private void AtualizarArrasto()
        {
            Vector3 posAtual = ObterPosicaoController();
            float   delta    = posAtual.x - _posicaoInicialController.x;

            _acumuladoArrasto += delta;
            _posicaoInicialController = posAtual;  // incremental

            // Rotação visual contínua proporcional ao arrasto
            float grausVisuais = _acumuladoArrasto / sensibilidadeArrasto * grausPorPasso;
            trfDial.localRotation = _rotacaoInicialDial *
                                    Quaternion.AngleAxis(grausVisuais, eixoRotacao);

            if (Mathf.Abs(_acumuladoArrasto) >= sensibilidadeArrasto)
            {
                int direcao = _acumuladoArrasto > 0f ? +1 : -1;
                AvancarPasso(direcao);

                // Reinicia acumulador parcialmente (subtrai um passo)
                _acumuladoArrasto  -= direcao * sensibilidadeArrasto;
                _rotacaoInicialDial = trfDial.localRotation;
            }
        }

        // ─── Modo Botões ──────────────────────────────────────────────────────────

        private void PressionarBotao(int direcao)
        {
            if (Time.unscaledTime - _tempoUltimoClique < DebounceClique) return;
            _tempoUltimoClique = Time.unscaledTime;

            AvancarPasso(direcao);
        }

        // ─── Avanço de passo ──────────────────────────────────────────────────────

        private void AvancarPasso(int direcao)
        {
            int novaPosicao = Mathf.Clamp(
                PosicaoAtual + direcao, 0, totalPosicoes - 1);

            // Wrap-around
            if (PosicaoAtual == 0 && direcao < 0)
                novaPosicao = totalPosicoes - 1;
            else if (PosicaoAtual == totalPosicoes - 1 && direcao > 0)
                novaPosicao = 0;

            if (novaPosicao == PosicaoAtual) return;

            PosicaoAtual = novaPosicao;

            // Som de clique + haptic
            AudioManager.Instance?.TocarBotaoClick();
            EnviarHaptic();

            // Notifica o multímetro
            multimetro?.CiclarEscala(direcao);

            // Snap visual (só se não estiver sendo arrastado — o arrasto já move o dial)
            if (!EstaSegurando || modoControle == ModoControleDial.Botoes)
                SincronizarPosicaoVisual(animado: true);

            if (direcao > 0)
                OnPassoAvancado?.Invoke(PosicaoAtual);
            else
                OnPassoRetrocedido?.Invoke(PosicaoAtual);

            Debug.Log($"[Dial] Passo {direcao:+#;-#}: posição {PosicaoAtual}/{totalPosicoes - 1}");
        }

        // ─── Sincronia visual ─────────────────────────────────────────────────────

        private void SincronizarPosicaoVisual(bool animado)
        {
            if (trfDial == null) return;

            float angulo = PosicaoAtual * grausPorPasso;
            Quaternion destino = Quaternion.AngleAxis(angulo, eixoRotacao);

            if (animado)
            {
                if (_corSnap != null) StopCoroutine(_corSnap);
                _corSnap = StartCoroutine(SnapParaAngulo(destino));
            }
            else
            {
                trfDial.localRotation = destino;
            }
        }

        private IEnumerator SnapParaAngulo(Quaternion destino)
        {
            Quaternion inicio = trfDial.localRotation;
            float t = 0f;

            while (t < duracaoSnap)
            {
                t += Time.deltaTime;
                trfDial.localRotation = Quaternion.Slerp(
                    inicio, destino,
                    Mathf.SmoothStep(0f, 1f, t / duracaoSnap));
                yield return null;
            }

            trfDial.localRotation = destino;
        }

        // ─── Helpers de controller ────────────────────────────────────────────────

        private Quaternion ObterRotacaoController()
        {
            if (_baseInteractor == null) return Quaternion.identity;
            return _baseInteractor.attachTransform != null
                   ? _baseInteractor.attachTransform.rotation
                   : _baseInteractor.transform.rotation;
        }

        private Vector3 ObterPosicaoController()
        {
            if (_baseInteractor == null) return Vector3.zero;
            return _baseInteractor.attachTransform != null
                   ? _baseInteractor.attachTransform.position
                   : _baseInteractor.transform.position;
        }

        // ─── Haptic ───────────────────────────────────────────────────────────────

        private void EnviarHaptic()
        {
            if (_baseInteractor == null || hapticAmplitude <= 0f) return;

            if (_baseInteractor is XRBaseInputInteractor controllerInteractor)
                controllerInteractor.SendHapticImpulse(hapticAmplitude, hapticDuracao);
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Força o dial para uma posição específica (ex.: reset de cena).
        /// </summary>
        public void SetPosicao(int posicao, bool animado = false)
        {
            PosicaoAtual = Mathf.Clamp(posicao, 0, totalPosicoes - 1);
            SincronizarPosicaoVisual(animado);
        }

        /// <summary>
        /// Troca o modo de controle em tempo de execução (ex.: acessibilidade).
        /// </summary>
        public void SetModoControle(ModoControleDial modo)
        {
            modoControle = modo;
            Debug.Log($"[Dial] Modo de controle alterado para: {modo}");
        }

        // ─── Feedback visual ──────────────────────────────────────────────────────

        private void AplicarCorAnel(Color cor)
        {
            if (rendererAnel == null) return;
            rendererAnel.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 0.4f);
            rendererAnel.SetPropertyBlock(_mpb);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            totalPosicoes = Mathf.Max(2, totalPosicoes);

            if (multimetro == null && GetComponentInParent<MultimetroInteraction>() == null)
                Debug.LogWarning("[DialInteraction] MultimetroInteraction não atribuído " +
                                 "e não encontrado no pai.", this);

            if (modoControle == ModoControleDial.Botoes &&
                botaoAnterior == null && botaoProximo == null)
                Debug.LogWarning("[DialInteraction] Modo Botões selecionado mas " +
                                 "botaoAnterior e botaoProximo não atribuídos.", this);
        }

        private void OnDrawGizmosSelected()
        {
            if (trfDial == null) return;

            // Arco indicando as posições discretas do dial
            Vector3 centro = trfDial.position;
            Vector3 eixoMundo = trfDial.TransformDirection(eixoRotacao).normalized;
            float raio = 0.03f;

            for (int i = 0; i < totalPosicoes; i++)
            {
                float angulo  = i * grausPorPasso * Mathf.Deg2Rad;
                // Escolhe um eixo perpendicular ao eixo de rotação
                Vector3 perp  = Vector3.Cross(eixoMundo,
                                    Mathf.Abs(eixoMundo.y) < 0.9f ? Vector3.up : Vector3.forward)
                                .normalized;
                Quaternion rot = Quaternion.AngleAxis(i * grausPorPasso, eixoMundo);
                Vector3 dir    = rot * perp;
                Vector3 ponto  = centro + dir * raio;

                Gizmos.color = (i == PosicaoAtual) ? Color.green : Color.yellow;
                Gizmos.DrawSphere(ponto, i == PosicaoAtual ? 0.005f : 0.003f);

                // Linha do centro até o ponto da posição atual
                if (i == PosicaoAtual)
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawLine(centro, ponto);
                }
            }

            // Eixo de rotação
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(centro - eixoMundo * 0.04f, centro + eixoMundo * 0.04f);
        }
#endif
    }
}
