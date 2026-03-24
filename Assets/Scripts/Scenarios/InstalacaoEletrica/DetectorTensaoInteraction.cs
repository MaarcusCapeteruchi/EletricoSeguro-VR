using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EletricoSeguro.UI;

namespace EletricoSeguro.InstalacaoEletrica
{
    // ─── Tipos ────────────────────────────────────────────────────────────────────

    /// <summary>Resultado da medição de um ponto testado.</summary>
    public enum ResultadoMedicao
    {
        NaoTestado,
        TensaoPresente,      // circuito ainda energizado — PERIGO
        AusenciaConfirmada,  // sem tensão — seguro para trabalhar
        ErroDeUso            // procedimento incorreto (ex: detector sem bateria)
    }

    /// <summary>Ponto elétrico que pode ser testado com o detector.</summary>
    [System.Serializable]
    public class PontoTeste
    {
        public string          id;
        public string          descricao;       // "Terminal L1 do disjuntor"
        public bool            obrigatorio = true;
        public ResultadoMedicao resultado   = ResultadoMedicao.NaoTestado;

        [Tooltip("Transform do ponto 3D na cena onde a ponteira deve ser encostada")]
        public Transform posicao3D;
    }

    // ─── DetectorTensaoInteraction ────────────────────────────────────────────────

    /// <summary>
    /// Simula um detector/testador de ausência de tensão (caneta detectora ou multímetro)
    /// no cenário de Instalação Elétrica.
    ///
    /// Fluxo correto:
    ///   1. Jogador pega o detector (XRGrabInteractable)
    ///   2. Encosta a ponteira em cada PontoTeste obrigatório
    ///   3. LED e bipe confirmam: tensão presente (vermelho) ou ausente (verde)
    ///   4. Ao testar todos os pontos obrigatórios sem tensão → VerificarTensao()
    ///
    /// Erros pedagógicos detectados:
    ///   - Usar o detector sem tê-lo pego (grab)
    ///   - Testar antes de desligar o disjuntor
    ///   - Pular pontos obrigatórios e tentar confirmar
    ///   - Detector sem bateria (opcional — toggle no Inspector)
    ///   - Confirmar ausência com tensão ainda presente em algum ponto
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class DetectorTensaoInteraction : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Referências")]
        [SerializeField] private ScenarioManager_Instalacao scenarioManager;
        [SerializeField] private DisjuntorInteraction        disjuntor;

        // ─── Ponteira e detecção ──────────────────────────────────────────────────

        [Header("Ponteira")]
        [SerializeField] private Transform   ponteira;
        [SerializeField] private float       raioDeteccao   = 0.06f;
        [SerializeField] private LayerMask   layerPontosTeste;

        [Header("Pontos a Testar")]
        [SerializeField] private PontoTeste[] pontosTeste;

        // ─── Display / LED ────────────────────────────────────────────────────────

        [Header("Display e LED")]
        [SerializeField] private Renderer    rendererLED;
        [SerializeField] private Light       luzLED;
        [SerializeField] private string      propEmissao    = "_EmissionColor";
        [SerializeField] private Color       corLEDOcioso   = new Color(0.15f, 0.15f, 0.15f);
        [SerializeField] private Color       corLEDTensao   = Color.red;
        [SerializeField] private Color       corLEDAusencia = Color.green;
        [SerializeField] private Color       corLEDErro     = new Color(1f, 0.55f, 0f);

        [Header("Display LCD (opcional)")]
        [SerializeField] private TMPro.TMP_Text txtDisplay;  // "220V" ou "0V" ou "---"
        [SerializeField] private TMPro.TMP_Text txtStatus;   // "TENSÃO" / "SEGURO" / "ERRO"

        // ─── Áudio do detector ────────────────────────────────────────────────────

        [Header("Áudio do Detector")]
        [SerializeField] private AudioSource audioDetector;
        [SerializeField] private AudioClip   clipBipeTensao;    // bipe contínuo/rápido — perigo
        [SerializeField] private AudioClip   clipBipeAusencia;  // bipe único curto — seguro
        [SerializeField] private AudioClip   clipBipeErro;      // bipe triplo — erro de uso

        // ─── Corpo do aparelho ────────────────────────────────────────────────────

        [Header("Corpo")]
        [SerializeField] private Renderer[]  renderersCorpo;
        [SerializeField] private Color       corDestaque     = new Color(1f, 0.92f, 0.10f);
        [SerializeField] private Color       corCorpoOcioso  = Color.white;

        [Header("Partículas")]
        [SerializeField] private ParticleSystem particulasTensao;   // faísca ao detectar tensão
        [SerializeField] private ParticleSystem particulasSeguro;   // brilho verde ao confirmar

        // ─── Comportamento pedagógico ─────────────────────────────────────────────

        [Header("Comportamento")]
        [Tooltip("Se verdadeiro, o detector finge não funcionar até o jogador 'trocar a bateria'")]
        [SerializeField] private bool   semBateria          = false;
        [Tooltip("Tensão simulada quando o circuito está energizado (V)")]
        [SerializeField] private float  tensaoSimulada      = 220f;
        [Tooltip("Segundos que o LED permanece aceso após afastar a ponteira")]
        [SerializeField] private float  duracaoLEDResidual  = 1.2f;
        [Tooltip("Intervalo mínimo entre medições do mesmo ponto (segundos)")]
        [SerializeField] private float  cooldownMedicao     = 0.8f;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<string, ResultadoMedicao> OnPontoTestado;   // pontoId, resultado
        public UnityEvent<bool>                     OnAusenciaConfirmada; // true=todos ok
        public UnityEvent                           OnTentativaComTensao; // perigo detectado
        public UnityEvent                           OnBateriaInsuficiente;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public bool EmMaos          { get; private set; } = false;
        public bool AusenciaTotal   { get; private set; } = false;

        private XRGrabInteractable          _grab;
        private ScenarioManager_Instalacao  _manager;
        private DisjuntorInteraction        _disjuntor;
        private MaterialPropertyBlock       _mpb;

        private Coroutine  _corLED;
        private Coroutine  _corMedicao;
        private Coroutine  _corBipe;
        private float      _ultimaMedicao = -999f;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _grab      = GetComponent<XRGrabInteractable>();
            _mpb       = new MaterialPropertyBlock();
            _manager   = scenarioManager ?? FindFirstObjectByType<ScenarioManager_Instalacao>();
            _disjuntor = disjuntor       ?? FindFirstObjectByType<DisjuntorInteraction>();
        }

        private void Start()
        {
            _grab.selectEntered.AddListener(HandleGrabIniciado);
            _grab.selectExited .AddListener(HandleGrabSolto);
            _grab.hoverEntered .AddListener(HandleHoverEntered);
            _grab.hoverExited  .AddListener(HandleHoverExited);

            SetLED(corLEDOcioso, false);
            AtualizarDisplay("---", "");
        }

        private void OnDestroy()
        {
            _grab.selectEntered.RemoveListener(HandleGrabIniciado);
            _grab.selectExited .RemoveListener(HandleGrabSolto);
            _grab.hoverEntered .RemoveListener(HandleHoverEntered);
            _grab.hoverExited  .RemoveListener(HandleHoverExited);
        }

        private void Update()
        {
            if (!EmMaos) return;
            VerificarContato();
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleGrabIniciado(SelectEnterEventArgs args)
        {
            EmMaos = true;
            AplicarCorCorpo(corDestaque);
            Debug.Log("[Detector] Pego pelo jogador.");
        }

        private void HandleGrabSolto(SelectExitEventArgs args)
        {
            EmMaos = false;
            PararBipe();
            SetLED(corLEDOcioso, false);
            AtualizarDisplay("---", "");
            AplicarCorCorpo(corCorpoOcioso);
            Debug.Log("[Detector] Solto.");
        }

        private void HandleHoverEntered(HoverEnterEventArgs args) => AplicarCorCorpo(corDestaque);
        private void HandleHoverExited(HoverExitEventArgs args)   => AplicarCorCorpo(corCorpoOcioso);

        // ─── Detecção de contato com pontos de teste ──────────────────────────────

        private void VerificarContato()
        {
            if (Time.time - _ultimaMedicao < cooldownMedicao) return;

            Vector3 pos = ponteira != null ? ponteira.position : transform.position;
            Collider[] hits = Physics.OverlapSphere(pos, raioDeteccao, layerPontosTeste);

            foreach (Collider c in hits)
            {
                PontoTesteMarker marker = c.GetComponent<PontoTesteMarker>();
                if (marker == null) continue;

                PontoTeste ponto = BuscarPonto(marker.PontoId);
                if (ponto == null) continue;

                _ultimaMedicao = Time.time;
                ExecutarMedicao(ponto, marker);
                return;   // um ponto por frame
            }
        }

        private void ExecutarMedicao(PontoTeste ponto, PontoTesteMarker marker)
        {
            // Sem bateria
            if (semBateria)
            {
                SetLED(corLEDErro, false);
                AtualizarDisplay("ERR", "SEM BAT");
                TocarAudio(clipBipeErro);
                OnBateriaInsuficiente?.Invoke();
                HUDManager.Instance?.ExibirErro("Detector sem bateria! Troque as pilhas antes de usar.");
                return;
            }

            bool circuitoEnergizado = _disjuntor != null && !_disjuntor.EstaDesligado;
            ResultadoMedicao resultado;

            if (circuitoEnergizado)
            {
                resultado = ResultadoMedicao.TensaoPresente;
                ponto.resultado = resultado;

                SetLED(corLEDTensao, true);
                AtualizarDisplay($"{tensaoSimulada:0}V", "TENSÃO!");
                DispafarParticular(particulasTensao);
                IniciarBipeTensao();

                // Feedback pedagógico: não é erro do jogador testar com tensão —
                // é o procedimento correto. Ele deve desligar o disjuntor e testar de novo.
                HUDManager.Instance?.ExibirErro(
                    $"⚡ TENSÃO DETECTADA em '{ponto.descricao}'! " +
                    "Desligue o disjuntor antes de prosseguir.");
                OnTentativaComTensao?.Invoke();
            }
            else
            {
                resultado = ResultadoMedicao.AusenciaConfirmada;
                ponto.resultado = resultado;

                SetLED(corLEDAusencia, true);
                AtualizarDisplay("0V", "SEGURO");
                DispafarParticular(particulasSeguro);
                TocarAudio(clipBipeAusencia);

                HUDManager.Instance?.ExibirSucesso($"Ausência de tensão confirmada em '{ponto.descricao}'.");
                AudioManager.Instance?.TocarVerificacaoTensao();
            }

            OnPontoTestado?.Invoke(ponto.id, resultado);
            Debug.Log($"[Detector] Ponto '{ponto.id}': {resultado}");

            StartCoroutine(ApagarLEDApos(duracaoLEDResidual));
            VerificarConclusao();
        }

        // ─── Verificação de conclusão ─────────────────────────────────────────────

        private void VerificarConclusao()
        {
            if (pontosTeste == null) return;

            foreach (PontoTeste p in pontosTeste)
            {
                if (!p.obrigatorio) continue;
                if (p.resultado != ResultadoMedicao.AusenciaConfirmada) return;
            }

            // Todos os pontos obrigatórios confirmados sem tensão
            AusenciaTotal = true;
            DispafarParticular(particulasSeguro);

            HUDManager.Instance?.ExibirSucesso("Todos os pontos verificados. Ausência de tensão confirmada!");
            AudioManager.Instance?.TocarVerificacaoTensao();

            _manager?.VerificarTensao();
            OnAusenciaConfirmada?.Invoke(true);
            Debug.Log("[Detector] Ausência de tensão confirmada em todos os pontos obrigatórios.");
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Permite ao jogador confirmar manualmente (ex: botão na UI).
        /// Valida se todos os pontos obrigatórios foram testados.
        /// </summary>
        public void ConfirmarAusencia()
        {
            if (!EmMaos)
            {
                HUDManager.Instance?.ExibirErro("Pegue o detector antes de confirmar.");
                return;
            }

            if (semBateria)
            {
                HUDManager.Instance?.ExibirErro("O detector não está funcionando. Troque as pilhas.");
                OnBateriaInsuficiente?.Invoke();
                return;
            }

            // Verifica pontos com tensão ainda presente
            foreach (PontoTeste p in pontosTeste)
            {
                if (!p.obrigatorio) continue;
                if (p.resultado == ResultadoMedicao.TensaoPresente)
                {
                    HUDManager.Instance?.ExibirErro(
                        $"Tensão ainda presente em '{p.descricao}'! " +
                        "Não é seguro prosseguir.");
                    AudioManager.Instance?.TocarErro();
                    OnAusenciaConfirmada?.Invoke(false);
                    return;
                }
            }

            // Verifica pontos não testados
            foreach (PontoTeste p in pontosTeste)
            {
                if (!p.obrigatorio) continue;
                if (p.resultado == ResultadoMedicao.NaoTestado)
                {
                    HUDManager.Instance?.ExibirErro(
                        $"'{p.descricao}' ainda não foi testado. " +
                        "Teste todos os pontos antes de confirmar.");
                    AudioManager.Instance?.TocarErro();
                    DestaccarPontoFaltando(p);
                    return;
                }
            }

            VerificarConclusao();
        }

        /// <summary>Liga/desliga a simulação de bateria fraca (uso pedagógico).</summary>
        public void SetSemBateria(bool valor)
        {
            semBateria = valor;
            if (valor)
            {
                SetLED(corLEDErro, false);
                AtualizarDisplay("ERR", "SEM BAT");
            }
            else
            {
                SetLED(corLEDOcioso, false);
                AtualizarDisplay("---", "");
            }
        }

        /// <summary>Reseta todos os pontos para NaoTestado (reinício de cena).</summary>
        public void Resetar()
        {
            AusenciaTotal = false;
            if (pontosTeste != null)
                foreach (PontoTeste p in pontosTeste)
                    p.resultado = ResultadoMedicao.NaoTestado;

            SetLED(corLEDOcioso, false);
            AtualizarDisplay("---", "");
        }

        // ─── LED e display ────────────────────────────────────────────────────────

        private void SetLED(Color cor, bool aceso)
        {
            if (rendererLED != null)
            {
                rendererLED.GetPropertyBlock(_mpb);
                _mpb.SetColor(propEmissao, aceso ? cor * 3f : corLEDOcioso);
                _mpb.SetColor("_BaseColor", cor);
                rendererLED.SetPropertyBlock(_mpb);
            }

            if (luzLED != null)
            {
                luzLED.enabled = aceso;
                luzLED.color   = cor;
            }
        }

        private IEnumerator ApagarLEDApos(float segundos)
        {
            if (_corLED != null) StopCoroutine(_corLED);
            yield return new WaitForSeconds(segundos);
            if (!EmMaos) yield break;

            // Fade suave do LED
            float t = 0f;
            float durFade = 0.3f;
            while (t < durFade)
            {
                t += Time.deltaTime;
                float p = 1f - (t / durFade);
                if (luzLED != null) luzLED.intensity = Mathf.Lerp(luzLED.intensity, 0f, 1f - p);
                yield return null;
            }
            SetLED(corLEDOcioso, false);
            AtualizarDisplay("---", "");
        }

        private void AtualizarDisplay(string valor, string status)
        {
            if (txtDisplay) txtDisplay.text = valor;
            if (txtStatus)  txtStatus.text  = status;
        }

        // ─── Áudio ────────────────────────────────────────────────────────────────

        private void IniciarBipeTensao()
        {
            PararBipe();
            if (audioDetector != null && clipBipeTensao != null)
                _corBipe = StartCoroutine(CorotinaRepetirBipe(clipBipeTensao, 0.25f));
        }

        private void PararBipe()
        {
            if (_corBipe != null) { StopCoroutine(_corBipe); _corBipe = null; }
            if (audioDetector != null) audioDetector.Stop();
        }

        private IEnumerator CorotinaRepetirBipe(AudioClip clip, float intervalo)
        {
            while (true)
            {
                if (audioDetector != null)
                {
                    audioDetector.clip = clip;
                    audioDetector.Play();
                }
                yield return new WaitForSeconds(intervalo);
            }
        }

        private void TocarAudio(AudioClip clip)
        {
            PararBipe();
            if (audioDetector != null && clip != null)
            {
                audioDetector.clip = clip;
                audioDetector.Play();
            }
        }

        // ─── Destaque de ponto faltando ───────────────────────────────────────────

        private void DestaccarPontoFaltando(PontoTeste ponto)
        {
            if (ponto.posicao3D == null) return;
            StartCoroutine(PulsarPonto(ponto.posicao3D));
        }

        private IEnumerator PulsarPonto(Transform alvo)
        {
            Vector3 escalaOriginal = alvo.localScale;
            for (int i = 0; i < 4; i++)
            {
                alvo.localScale = escalaOriginal * 1.3f;
                yield return new WaitForSeconds(0.15f);
                alvo.localScale = escalaOriginal;
                yield return new WaitForSeconds(0.15f);
            }
        }

        // ─── Partículas ───────────────────────────────────────────────────────────

        private static void DispafarParticular(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play();
        }

        // ─── Visuais do corpo ─────────────────────────────────────────────────────

        private void AplicarCorCorpo(Color cor)
        {
            if (renderersCorpo == null) return;
            foreach (Renderer r in renderersCorpo)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", cor);
                r.SetPropertyBlock(_mpb);
            }
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        private PontoTeste BuscarPonto(string id)
        {
            if (pontosTeste == null) return null;
            foreach (PontoTeste p in pontosTeste)
                if (p.id == id) return p;
            return null;
        }

        public ResultadoMedicao GetResultadoPonto(string id) =>
            BuscarPonto(id)?.resultado ?? ResultadoMedicao.NaoTestado;

        public int TotalPontosTestados()
        {
            if (pontosTeste == null) return 0;
            int count = 0;
            foreach (PontoTeste p in pontosTeste)
                if (p.resultado != ResultadoMedicao.NaoTestado) count++;
            return count;
        }

        public int TotalPontosObrigatorios()
        {
            if (pontosTeste == null) return 0;
            int count = 0;
            foreach (PontoTeste p in pontosTeste)
                if (p.obrigatorio) count++;
            return count;
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (ponteira == null)
                Debug.LogWarning("[Detector] ponteira não atribuída. A detecção de contato não funcionará.", this);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 pos = ponteira != null ? ponteira.position : transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(pos, raioDeteccao);

            if (pontosTeste == null) return;
            foreach (PontoTeste p in pontosTeste)
            {
                if (p.posicao3D == null) continue;
                Gizmos.color = p.resultado switch
                {
                    ResultadoMedicao.AusenciaConfirmada => Color.green,
                    ResultadoMedicao.TensaoPresente     => Color.red,
                    _                                   => Color.white
                };
                Gizmos.DrawSphere(p.posicao3D.position, 0.02f);
                Gizmos.DrawLine(pos, p.posicao3D.position);
            }
        }
#endif
    }

    // ─── PontoTesteMarker ─────────────────────────────────────────────────────────

    /// <summary>
    /// Marker colocado nos GameObjects que representam pontos testáveis na cena
    /// (terminais, barramentos, fios expostos).
    /// O DetectorTensaoInteraction detecta este componente via OverlapSphere.
    /// </summary>
    public class PontoTesteMarker : MonoBehaviour
    {
        [Tooltip("Deve bater com o id de PontoTeste no DetectorTensaoInteraction")]
        [SerializeField] private string pontoId;

        public string PontoId => pontoId;

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
            Gizmos.DrawSphere(transform.position, 0.025f);
        }

        private void OnValidate()
        {
            if (string.IsNullOrEmpty(pontoId))
                Debug.LogWarning($"[PontoTesteMarker] '{name}': pontoId vazio.", this);
        }
#endif
    }
}
