using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace EletricoSeguro.VR
{
    /// <summary>
    /// Tipo de ação que este objeto VR executa quando interagido.
    /// Configurado no Inspector para cada objeto da cena.
    /// </summary>
    public enum TipoInteracaoVR
    {
        // ── NR-10 / EPI ──────────────────────────────────────────────
        NR10_IdentificarEPI,
        NR10_VerificarEPI,
        NR10_EquiparEPI,

        // ── Instalação Elétrica ───────────────────────────────────────
        Instalacao_AcionarDisjuntor,
        Instalacao_VerificarTensao,
        Instalacao_InstalarCondutor,
        Instalacao_ConectarTerminal,

        // ── Resistores ────────────────────────────────────────────────
        Resistores_LerCodigo,
        Resistores_MedirMultimetro,
        Resistores_SubmeterCircuito,
    }

    /// <summary>
    /// Conecta um XRBaseInteractable de qualquer objeto da cena ao ScenarioManager correto.
    ///
    /// Como usar:
    ///   1. Adicione este componente no mesmo GameObject que tem XRGrabInteractable
    ///      ou XRSimpleInteractable.
    ///   2. Configure TipoInteracao e os parâmetros no Inspector.
    ///   3. O handler escuta SelectEntered / Activated e despacha para o manager.
    ///
    /// Não é necessário referência direta ao ScenarioManager — ele é buscado
    /// na cena via FindObjectOfType na inicialização.
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public class VRInteractionHandler : MonoBehaviour
    {
        // ─── Configuração ──────────────────────────────────────────────────────────

        [Header("Identificação")]
        [Tooltip("ID do objeto dentro do ScenarioManager (ex: 'luvas', 'R1', 'fase')")]
        [SerializeField] private string objetoId;

        [Tooltip("Tipo de ação que esta interação representa")]
        [SerializeField] private TipoInteracaoVR tipoInteracao;

        [Header("Instalação Elétrica — Conexão de Terminal")]
        [Tooltip("ID do terminal ao qual este condutor está sendo conectado")]
        [SerializeField] private string terminalDestinoId;

        [Header("Resistores — Leitura/Medição")]
        [Tooltip("Valor em Ohms que este objeto representa (leitura ou medição)")]
        [SerializeField] private float valorOhms;

        [Header("Resistores — Circuito")]
        [Tooltip("ID do desafio de circuito a ser submetido")]
        [SerializeField] private string desafioId;
        [Tooltip("Resistência calculada/medida pelo jogador para submeter")]
        [SerializeField] private float resistenciaCalculadaOhms;

        [Header("Feedback Visual")]
        [Tooltip("Highlight ao passar o ray sobre o objeto")]
        [SerializeField] private Renderer[] renderersDestaque;
        [SerializeField] private Color      corDestaque  = new Color(0.3f, 0.8f, 1f, 1f);
        [SerializeField] private Color      corOriginal  = Color.white;
        [SerializeField] private Color      corSucesso   = new Color(0.2f, 1f, 0.2f, 1f);
        [SerializeField] private Color      corErro      = new Color(1f, 0.2f, 0.2f, 1f);
        [Tooltip("Segundos que o feedback de cor permanece")]
        [SerializeField] private float      duracaoFeedbackCor = 1.5f;

        // ─── Referências aos ScenarioManagers (resolvidas no Start) ──────────────

        private NR10_EPI.ScenarioManager_NR10                       _managerNR10;
        private InstalacaoEletrica.ScenarioManager_Instalacao        _managerInstalacao;
        private Resistores.ScenarioManager_Resistores                _managerResistores;

        private XRBaseInteractable _interactable;
        private Coroutine          _corFeedback;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _interactable = GetComponent<XRBaseInteractable>();
        }

        private void Start()
        {
            ResolverManagers();
            RegistrarEventosXR();
        }

        private void OnDestroy()
        {
            DesregistrarEventosXR();
        }

        // ─── Resolução dos managers ───────────────────────────────────────────────

        private void ResolverManagers()
        {
            switch (tipoInteracao)
            {
                case TipoInteracaoVR.NR10_IdentificarEPI:
                case TipoInteracaoVR.NR10_VerificarEPI:
                case TipoInteracaoVR.NR10_EquiparEPI:
                    _managerNR10 = FindFirstObjectByType<NR10_EPI.ScenarioManager_NR10>();
                    if (_managerNR10 == null)
                        Debug.LogWarning($"[VRHandler:{objetoId}] ScenarioManager_NR10 não encontrado na cena.");
                    break;

                case TipoInteracaoVR.Instalacao_AcionarDisjuntor:
                case TipoInteracaoVR.Instalacao_VerificarTensao:
                case TipoInteracaoVR.Instalacao_InstalarCondutor:
                case TipoInteracaoVR.Instalacao_ConectarTerminal:
                    _managerInstalacao = FindFirstObjectByType<InstalacaoEletrica.ScenarioManager_Instalacao>();
                    if (_managerInstalacao == null)
                        Debug.LogWarning($"[VRHandler:{objetoId}] ScenarioManager_Instalacao não encontrado na cena.");
                    break;

                case TipoInteracaoVR.Resistores_LerCodigo:
                case TipoInteracaoVR.Resistores_MedirMultimetro:
                case TipoInteracaoVR.Resistores_SubmeterCircuito:
                    _managerResistores = FindFirstObjectByType<Resistores.ScenarioManager_Resistores>();
                    if (_managerResistores == null)
                        Debug.LogWarning($"[VRHandler:{objetoId}] ScenarioManager_Resistores não encontrado na cena.");
                    break;
            }
        }

        // ─── Registro de eventos XR ───────────────────────────────────────────────

        private void RegistrarEventosXR()
        {
            if (_interactable == null) return;

            // SelectEntered — objeto agarrado/tocado
            _interactable.selectEntered.AddListener(HandleSelectEntered);

            // HoverEntered/Exited — ray apontando para o objeto
            _interactable.hoverEntered.AddListener(HandleHoverEntered);
            _interactable.hoverExited.AddListener(HandleHoverExited);
        }

        private void DesregistrarEventosXR()
        {
            if (_interactable == null) return;

            _interactable.selectEntered.RemoveListener(HandleSelectEntered);
            _interactable.hoverEntered.RemoveListener(HandleHoverEntered);
            _interactable.hoverExited.RemoveListener(HandleHoverExited);
        }

        // ─── Handlers de eventos XR ───────────────────────────────────────────────

        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            Debug.Log($"[VRHandler] SelectEntered: {objetoId} ({tipoInteracao})");
            DespacharAcao();
        }

        private void HandleHoverEntered(HoverEnterEventArgs args)
        {
            AplicarCorDestaque(corDestaque);
        }

        private void HandleHoverExited(HoverExitEventArgs args)
        {
            AplicarCorDestaque(corOriginal);
        }

        // ─── Despacho para o ScenarioManager correto ─────────────────────────────

        private void DespacharAcao()
        {
            switch (tipoInteracao)
            {
                // ── NR-10 / EPI ───────────────────────────────────────────────────
                case TipoInteracaoVR.NR10_IdentificarEPI:
                    _managerNR10?.IdentificarEPI(objetoId);
                    break;

                case TipoInteracaoVR.NR10_VerificarEPI:
                    _managerNR10?.VerificarEPI(objetoId);
                    break;

                case TipoInteracaoVR.NR10_EquiparEPI:
                    _managerNR10?.EquiparEPI(objetoId);
                    break;

                // ── Instalação Elétrica ───────────────────────────────────────────
                case TipoInteracaoVR.Instalacao_AcionarDisjuntor:
                    _managerInstalacao?.AcionarDisjuntor();
                    break;

                case TipoInteracaoVR.Instalacao_VerificarTensao:
                    _managerInstalacao?.VerificarTensao();
                    break;

                case TipoInteracaoVR.Instalacao_InstalarCondutor:
                    _managerInstalacao?.InstalarCondutor(objetoId);
                    break;

                case TipoInteracaoVR.Instalacao_ConectarTerminal:
                    if (string.IsNullOrEmpty(terminalDestinoId))
                        Debug.LogWarning($"[VRHandler:{objetoId}] terminalDestinoId não configurado.");
                    else
                        _managerInstalacao?.ConectarTerminal(objetoId, terminalDestinoId);
                    break;

                // ── Resistores ────────────────────────────────────────────────────
                case TipoInteracaoVR.Resistores_LerCodigo:
                    _managerResistores?.SubmeterLeituraCodigo(objetoId, valorOhms);
                    break;

                case TipoInteracaoVR.Resistores_MedirMultimetro:
                    _managerResistores?.SubmeterMedicaoMultimetro(objetoId, valorOhms);
                    break;

                case TipoInteracaoVR.Resistores_SubmeterCircuito:
                    if (string.IsNullOrEmpty(desafioId))
                        Debug.LogWarning($"[VRHandler:{objetoId}] desafioId não configurado.");
                    else
                        _managerResistores?.SubmeterCircuito(desafioId, resistenciaCalculadaOhms);
                    break;
            }
        }

        // ─── Feedback visual de resultado ─────────────────────────────────────────

        /// <summary>
        /// Chamado externamente (ex: pelo UnityEvent OnEPIIdentificado do ScenarioManager)
        /// para dar feedback de cor verde/vermelho no objeto.
        /// </summary>
        public void FeedbackSucesso() => IniciarFeedbackCor(corSucesso);
        public void FeedbackErro()    => IniciarFeedbackCor(corErro);

        private void IniciarFeedbackCor(Color cor)
        {
            if (_corFeedback != null) StopCoroutine(_corFeedback);
            _corFeedback = StartCoroutine(CorotinaFeedbackCor(cor));
        }

        private System.Collections.IEnumerator CorotinaFeedbackCor(Color cor)
        {
            AplicarCorDestaque(cor);
            yield return new WaitForSeconds(duracaoFeedbackCor);
            AplicarCorDestaque(corOriginal);
        }

        private void AplicarCorDestaque(Color cor)
        {
            if (renderersDestaque == null) return;
            foreach (Renderer r in renderersDestaque)
            {
                if (r == null) continue;
                // Suporta URP (BaseColor) e Built-in (_Color)
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", cor);
                mpb.SetColor("_Color",     cor);
                r.SetPropertyBlock(mpb);
            }
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(objetoId))
                Debug.LogWarning($"[VRHandler] GameObject '{name}': objetoId está vazio.", this);

            if (tipoInteracao == TipoInteracaoVR.Instalacao_ConectarTerminal
                && string.IsNullOrEmpty(terminalDestinoId))
                Debug.LogWarning($"[VRHandler] GameObject '{name}': terminalDestinoId obrigatório para ConectarTerminal.", this);

            if ((tipoInteracao == TipoInteracaoVR.Resistores_LerCodigo
                 || tipoInteracao == TipoInteracaoVR.Resistores_MedirMultimetro)
                && valorOhms <= 0f)
                Debug.LogWarning($"[VRHandler] GameObject '{name}': valorOhms deve ser > 0 para interações de Resistores.", this);

            if (tipoInteracao == TipoInteracaoVR.Resistores_SubmeterCircuito
                && string.IsNullOrEmpty(desafioId))
                Debug.LogWarning($"[VRHandler] GameObject '{name}': desafioId obrigatório para SubmeterCircuito.", this);
        }
#endif
    }
}
