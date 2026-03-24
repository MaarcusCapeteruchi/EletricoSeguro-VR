using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EletricoSeguro.UI;

namespace EletricoSeguro.NR10_EPI
{
    /// <summary>Fase do ciclo de vida em que este EPI está.</summary>
    public enum EstadoEPI
    {
        NaBancada,          // repouso — ainda não interagido
        EmExame,            // sendo segurado pelo jogador (grab ativo)
        Verificado,         // inspeção concluída, devolvido à bancada
        Equipado,           // vestido no corpo do jogador
        ForaDeLugar,        // solto no cenário (dropped fora da zona de equip)
        Danificado          // marcado como impróprio para uso (resultado da verificação)
    }

    /// <summary>
    /// Controla a interação individual com um objeto EPI físico no cenário NR-10.
    ///
    /// Responsabilidades:
    ///   - Detectar grab/release do jogador via XR Interaction Toolkit 3.1.2
    ///   - Chamar ScenarioManager_NR10.IdentificarEPI / VerificarEPI / EquiparEPI
    ///   - Simular a inspeção visual do EPI (animação de rotação, leitura do CA)
    ///   - Detectar zona de equipamento (SnapZone ou collider tipo trigger)
    ///   - Exibir highlight de hover, feedback de sucesso/erro via MaterialPropertyBlock
    ///   - Expor UnityEvents para conectar sons/animações extras via Inspector
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class EPIItemInteraction : MonoBehaviour
    {
        // ─── Identificação ────────────────────────────────────────────────────────

        [Header("Identificação do EPI")]
        [Tooltip("Deve corresponder exatamente ao EPIItem.id no ScenarioManager_NR10")]
        [SerializeField] private string epiId;

        [Tooltip("Nome exibido no HUD ao interagir")]
        [SerializeField] private string nomeExibicao;

        [Tooltip("Descrição pedagógica exibida durante a verificação")]
        [SerializeField, TextArea(2, 4)] private string descricaoVerificacao =
            "Verifique o CA (Certificado de Aprovação), a validade e o estado de conservação.";

        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("Referências de Cena")]
        [Tooltip("ScenarioManager do cenário NR-10 (opcional — auto-resolve via FindFirstObjectByType)")]
        [SerializeField] private ScenarioManager_NR10 scenarioManager;

        [Header("Zona de Equipamento")]
        [Tooltip("Collider trigger que representa o ponto do corpo onde o EPI deve ser colocado")]
        [SerializeField] private Collider zonaEquipamento;

        [Tooltip("Layer da zona de equipamento — evita string hardcoded em SoltoNaZonaEquipamento")]
        [SerializeField] private LayerMask layerEquipZone = ~0;

        [Tooltip("Transform de snap quando o EPI é equipado corretamente")]
        [SerializeField] private Transform posicaoEquipado;

        [Header("Posição de Retorno (bancada)")]
        [Tooltip("Posição/rotação de origem para devolver o EPI quando solto fora da zona")]
        [SerializeField] private Transform posicaoBancada;

        // ─── Inspeção (rotação para leitura do CA) ────────────────────────────────

        [Header("Inspeção Visual")]
        [Tooltip("Tempo em segundos segurando o EPI para concluir a verificação")]
        [SerializeField] private float tempoVerificacao  = 3f;

        [Tooltip("Eixo local de rotação lenta durante a inspeção")]
        [SerializeField] private Vector3 eixoRotacaoInspecao = Vector3.up;

        [SerializeField] private float velocidadeRotacao = 45f;   // graus/s

        // ─── Indicadores visuais ──────────────────────────────────────────────────

        [Header("Indicadores Visuais")]
        [SerializeField] private Renderer   rendererPrincipal;
        [SerializeField] private Renderer   rendererCA;           // etiqueta/CA do EPI
        [SerializeField] private Light      luzDestaque;

        [SerializeField] private Color corHighlight   = new Color(1f, 0.92f, 0.1f);   // amarelo
        [SerializeField] private Color corOriginal    = Color.white;
        [SerializeField] private Color corSucesso     = Color.green;
        [SerializeField] private Color corErro        = Color.red;
        [SerializeField] private Color corDanificado  = new Color(0.4f, 0.2f, 0f);    // marrom
        [SerializeField] private Color corEquipado    = new Color(0.2f, 0.8f, 0.2f);  // verde claro

        // ─── Barra de progresso de inspeção ──────────────────────────────────────

        [Header("Barra de Verificação (opcional)")]
        [Tooltip("Renderer de um quad/cilindro usado como barra de progresso da inspeção")]
        [SerializeField] private Renderer rendererBarraVerificacao;
        [SerializeField] private string   propriedadePreenchimento = "_FillAmount";

        // ─── Partículas ───────────────────────────────────────────────────────────

        [Header("Efeitos de Partícula (opcionais)")]
        [SerializeField] private ParticleSystem particulasSucesso;
        [SerializeField] private ParticleSystem particulasErro;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<string>  OnEPIIdentificado;    // epiId
        public UnityEvent<string>  OnEPIVerificado;      // epiId
        public UnityEvent<string>  OnEPIEquipado;        // epiId
        public UnityEvent<string>  OnEPIDanificado;      // epiId
        public UnityEvent<float>   OnProgressoVerificacao; // 0..1

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoEPI Estado { get; private set; } = EstadoEPI.NaBancada;

        private XRGrabInteractable _grabInteractable;
        private ScenarioManager_NR10 _manager;
        private MaterialPropertyBlock _mpb;

        private bool  _foiIdentificado  = false;
        private bool  _foiVerificado    = false;
        private bool  _foiEquipado      = false;
        private float _tempoSegurando   = 0f;
        private bool  _inspecaoAtiva    = false;

        private Coroutine _corFeedback;
        private Coroutine _corSnap;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _grabInteractable = GetComponent<XRGrabInteractable>();
            _mpb              = new MaterialPropertyBlock();
            _manager          = scenarioManager != null
                                ? scenarioManager
                                : FindFirstObjectByType<ScenarioManager_NR10>();

            if (_manager == null)
                Debug.LogWarning($"[EPIItem:{epiId}] ScenarioManager_NR10 não encontrado na cena.");

            if (string.IsNullOrEmpty(epiId))
                Debug.LogWarning($"[EPIItem] epiId não definido em {gameObject.name}.");
        }

        private void Start()
        {
            _grabInteractable.selectEntered.AddListener(HandleGrabIniciado);
            _grabInteractable.selectExited.AddListener(HandleGrabSolto);
            _grabInteractable.hoverEntered.AddListener(HandleHoverEntered);
            _grabInteractable.hoverExited.AddListener(HandleHoverExited);

            AplicarCor(corOriginal);

            if (luzDestaque != null)
                luzDestaque.enabled = false;

            if (rendererBarraVerificacao != null)
                rendererBarraVerificacao.gameObject.SetActive(false);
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
            if (_inspecaoAtiva)
                AtualizarInspecao();
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleGrabIniciado(SelectEnterEventArgs args)
        {
            if (Estado == EstadoEPI.Danificado)
            {
                HUDManager.Instance?.ExibirErro($"{nomeExibicao} está danificado e não pode ser utilizado.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (Estado == EstadoEPI.Equipado)
                return;  // não permitir regravar após equipar

            // Primeira interação → registra identificação
            if (!_foiIdentificado)
            {
                _foiIdentificado = true;
                _manager?.IdentificarEPI(epiId);
                OnEPIIdentificado?.Invoke(epiId);
                HUDManager.Instance?.ExibirSucesso($"{nomeExibicao} identificado!");
                AudioManager.Instance?.TocarSucesso();
            }

            Estado = EstadoEPI.EmExame;

            // Inicia inspeção se ainda não verificado
            if (!_foiVerificado)
            {
                IniciarInspecao();
            }

            if (luzDestaque != null)
                luzDestaque.enabled = true;

            HUDManager.Instance?.ExibirDica(descricaoVerificacao);
        }

        private void HandleGrabSolto(SelectExitEventArgs args)
        {
            PararInspecao();

            if (luzDestaque != null)
                luzDestaque.enabled = false;

            if (Estado == EstadoEPI.Equipado)
                return;

            // Verifica se foi solto dentro da zona de equipamento
            if (zonaEquipamento != null && _foiVerificado && !_foiEquipado)
            {
                if (SoltoNaZonaEquipamento())
                {
                    EquiparEPI();
                    return;
                }
            }

            // Verifica se foi solto em posição aleatória (fora da bancada)
            Estado = EstadoEPI.ForaDeLugar;
            StartCoroutine(RetornarParaBancada(2f));
        }

        private void HandleHoverEntered(HoverEnterEventArgs args)
        {
            if (Estado == EstadoEPI.Equipado || Estado == EstadoEPI.Danificado) return;
            AplicarCor(corHighlight);
        }

        private void HandleHoverExited(HoverExitEventArgs args)
        {
            if (Estado == EstadoEPI.Equipado) return;
            AplicarCorEstado();
        }

        // ─── Inspeção / Verificação ───────────────────────────────────────────────

        private void IniciarInspecao()
        {
            _inspecaoAtiva  = true;
            _tempoSegurando = 0f;

            if (rendererBarraVerificacao != null)
                rendererBarraVerificacao.gameObject.SetActive(true);

            AtualizarBarraVerificacao(0f);
        }

        private void PararInspecao()
        {
            _inspecaoAtiva = false;

            if (rendererBarraVerificacao != null)
                rendererBarraVerificacao.gameObject.SetActive(false);
        }

        private void AtualizarInspecao()
        {
            _tempoSegurando += Time.deltaTime;
            float progresso = Mathf.Clamp01(_tempoSegurando / tempoVerificacao);

            // Rotação lenta durante inspeção
            transform.Rotate(eixoRotacaoInspecao * velocidadeRotacao * Time.deltaTime, Space.Self);

            AtualizarBarraVerificacao(progresso);
            OnProgressoVerificacao?.Invoke(progresso);

            if (_tempoSegurando >= tempoVerificacao)
                ConcluirVerificacao();
        }

        private void ConcluirVerificacao()
        {
            PararInspecao();

            if (_foiVerificado) return;

            _foiVerificado = true;
            _manager?.VerificarEPI(epiId);
            OnEPIVerificado?.Invoke(epiId);

            HUDManager.Instance?.ExibirSucesso($"{nomeExibicao} verificado! Pode ser equipado.");
            AudioManager.Instance?.TocarSucesso();
            FeedbackSucesso();

            Estado = EstadoEPI.Verificado;
        }

        // ─── Equipamento ──────────────────────────────────────────────────────────

        private bool SoltoNaZonaEquipamento()
        {
            if (zonaEquipamento == null) return false;

            // Verifica sobreposição entre o collider do EPI e a zona
            Collider[] resultado = Physics.OverlapSphere(
                transform.position,
                0.15f,
                layerEquipZone);

            foreach (Collider col in resultado)
            {
                if (col == zonaEquipamento)
                    return true;
            }

            // Fallback: distância direta ao centro da zona
            return Vector3.Distance(transform.position, zonaEquipamento.bounds.center) < 0.25f;
        }

        private void EquiparEPI()
        {
            _foiEquipado = true;
            Estado       = EstadoEPI.Equipado;

            // Desabilita grab após equipar (EPI está no corpo)
            _grabInteractable.enabled = false;

            // Snap para posição correta no corpo
            if (_corSnap != null) StopCoroutine(_corSnap);
            _corSnap = StartCoroutine(SnapParaPosicao(
                posicaoEquipado != null ? posicaoEquipado.position : transform.position,
                posicaoEquipado != null ? posicaoEquipado.rotation : transform.rotation,
                0.3f));

            _manager?.EquiparEPI(epiId);
            OnEPIEquipado?.Invoke(epiId);

            AplicarCor(corEquipado);
            FeedbackSucesso();
            HUDManager.Instance?.ExibirSucesso($"{nomeExibicao} equipado corretamente!");
            AudioManager.Instance?.TocarSucesso();

            Debug.Log($"[EPIItem:{epiId}] Equipado.");
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Marca o EPI como danificado/impróprio para uso.
        /// Pode ser chamado por inspetores externos ou triggers de cena.
        /// </summary>
        public void MarcarDanificado(string motivo = "EPI danificado ou vencido.")
        {
            if (Estado == EstadoEPI.Equipado) return;

            Estado = EstadoEPI.Danificado;
            _grabInteractable.enabled = false;

            AplicarCor(corDanificado);
            particulasErro?.Play();
            HUDManager.Instance?.ExibirErro($"{nomeExibicao}: {motivo}");
            AudioManager.Instance?.TocarErro();
            _manager?.RegistrarErro($"{nomeExibicao} danificado: {motivo}");
            OnEPIDanificado?.Invoke(epiId);

            Debug.LogWarning($"[EPIItem:{epiId}] Danificado: {motivo}");
        }

        /// <summary>Retorna o EPI à bancada imediatamente (sem animação).</summary>
        public void ResetarParaBancada()
        {
            if (posicaoBancada == null) return;

            StopAllCoroutines();
            _grabInteractable.enabled = true;
            _foiIdentificado          = false;
            _foiVerificado            = false;
            _foiEquipado              = false;
            Estado                    = EstadoEPI.NaBancada;
            _inspecaoAtiva            = false;
            _tempoSegurando           = 0f;

            transform.position = posicaoBancada.position;
            transform.rotation = posicaoBancada.rotation;

            AplicarCor(corOriginal);
        }

        public bool FoiIdentificado => _foiIdentificado;
        public bool FoiVerificado   => _foiVerificado;
        public bool FoiEquipado     => _foiEquipado;
        public string EpiId         => epiId;

        // ─── Movimento suave ──────────────────────────────────────────────────────

        private IEnumerator SnapParaPosicao(Vector3 destPos, Quaternion destRot, float duracao)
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
        }

        private IEnumerator RetornarParaBancada(float apos)
        {
            yield return new WaitForSeconds(apos);

            if (Estado == EstadoEPI.ForaDeLugar && posicaoBancada != null)
            {
                Estado = EstadoEPI.NaBancada;
                yield return SnapParaPosicao(posicaoBancada.position, posicaoBancada.rotation, 0.5f);
                AplicarCorEstado();
            }
        }

        // ─── Feedback visual ──────────────────────────────────────────────────────

        private void FeedbackSucesso()
        {
            if (_corFeedback != null) StopCoroutine(_corFeedback);
            _corFeedback = StartCoroutine(FlashCor(corSucesso, 3));
            particulasSucesso?.Play();
        }

        private void FeedbackErro()
        {
            if (_corFeedback != null) StopCoroutine(_corFeedback);
            _corFeedback = StartCoroutine(FlashCor(corErro, 3));
            particulasErro?.Play();
        }

        private IEnumerator FlashCor(Color cor, int vezes)
        {
            Color base_ = ObterCorBase();
            for (int i = 0; i < vezes; i++)
            {
                AplicarCor(cor);
                yield return new WaitForSeconds(0.12f);
                AplicarCor(base_);
                yield return new WaitForSeconds(0.12f);
            }
            AplicarCorEstado();
        }

        private void AplicarCorEstado()
        {
            Color cor = Estado switch
            {
                EstadoEPI.Equipado   => corEquipado,
                EstadoEPI.Danificado => corDanificado,
                EstadoEPI.Verificado => corSucesso,
                _                    => corOriginal
            };
            AplicarCor(cor);
        }

        private Color ObterCorBase() => Estado switch
        {
            EstadoEPI.Equipado   => corEquipado,
            EstadoEPI.Danificado => corDanificado,
            EstadoEPI.Verificado => corSucesso,
            _                    => corOriginal
        };

        private void AplicarCor(Color cor)
        {
            if (rendererPrincipal == null) return;
            rendererPrincipal.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 0.3f);
            rendererPrincipal.SetPropertyBlock(_mpb);
        }

        private void AtualizarBarraVerificacao(float progresso)
        {
            if (rendererBarraVerificacao == null) return;
            rendererBarraVerificacao.GetPropertyBlock(_mpb);
            _mpb.SetFloat(propriedadePreenchimento, progresso);
            rendererBarraVerificacao.SetPropertyBlock(_mpb);
        }

        // ─── Triggers de zona de equipamento ─────────────────────────────────────

        private void OnTriggerEnter(Collider other)
        {
            // Equipamento automático ao entrar na zona (alternativa ao release)
            if (Estado != EstadoEPI.EmExame || !_foiVerificado || _foiEquipado) return;

            if (zonaEquipamento != null && other == zonaEquipamento)
            {
                EquiparEPI();
            }
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(epiId))
                Debug.LogWarning($"[EPIItem] epiId vazio em {gameObject.name}. Defina o ID para integrar ao ScenarioManager.", this);

            if (rendererPrincipal == null)
                Debug.LogWarning($"[EPIItem:{epiId}] rendererPrincipal não atribuído. O feedback visual não funcionará.", this);

            if (posicaoBancada == null)
                Debug.LogWarning($"[EPIItem:{epiId}] posicaoBancada não atribuído. O retorno automático não funcionará.", this);
        }

        private void OnDrawGizmosSelected()
        {
            // Zona de equipamento
            if (zonaEquipamento != null)
            {
                Gizmos.color = new Color(0f, 1f, 0f, 0.25f);
                Gizmos.DrawCube(zonaEquipamento.bounds.center, zonaEquipamento.bounds.size);
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(zonaEquipamento.bounds.center, zonaEquipamento.bounds.size);
            }

            // Posição de snap equipado
            if (posicaoEquipado != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(posicaoEquipado.position, 0.04f);
                Gizmos.DrawLine(transform.position, posicaoEquipado.position);
            }

            // Posição da bancada
            if (posicaoBancada != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(posicaoBancada.position, 0.03f);
            }
        }
#endif
    }
}
