using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EletricoSeguro.UI;

namespace EletricoSeguro.InstalacaoEletrica
{
    // ─── Tipos ────────────────────────────────────────────────────────────────────

    /// <summary>Etapa de vida do cabo dentro do procedimento.</summary>
    public enum EstadoCabo
    {
        NaBancada,          // cabo sobre a bancada, ainda não pego
        EmMaos,             // jogador está segurando
        NoEletroduto,       // passado pelo eletroduto, aguardando conexão no terminal
        Conectado,          // fixado no terminal correto
        ConectadoErrado,    // fixado no terminal errado (erro pedagógico)
        Danificado          // isolamento rompido — interação proibida
    }

    // ─── CaboEletricoInteraction ──────────────────────────────────────────────────

    /// <summary>
    /// Gerencia o ciclo completo de interação com um condutor elétrico
    /// no cenário de Instalação Elétrica.
    ///
    /// Fases da interação:
    ///   1. Jogador pega o cabo (XRGrabInteractable → EmMaos)
    ///   2. Encosta no colisor do eletroduto → PassarPeloEletroduto()
    ///   3. Solta perto de um terminal → TentarConectar(terminalId)
    ///   4. ScenarioManager valida cor × terminal → feedback verde/vermelho
    ///
    /// Erros pedagógicos detectados:
    ///   - Tocar cabo com circuito energizado (disjuntor ligado)
    ///   - Tentar conectar antes de passar pelo eletroduto
    ///   - Conectar ao terminal errado (cor/função incorreta)
    ///   - Manipular cabo danificado
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class CaboEletricoInteraction : MonoBehaviour
    {
        // ─── Identificação ────────────────────────────────────────────────────────

        [Header("Identificação")]
        [Tooltip("Deve bater com o id do Condutor no ScenarioManager (ex: 'fase', 'neutro', 'terra')")]
        [SerializeField] private string condutorId;
        [SerializeField] private string nomeCabo        = "Condutor";

        // ─── Referências de cena ──────────────────────────────────────────────────

        [Header("Referências")]
        [SerializeField] private ScenarioManager_Instalacao scenarioManager;
        [SerializeField] private DisjuntorInteraction        disjuntor;

        // ─── Visual do cabo ───────────────────────────────────────────────────────

        [Header("Visual")]
        [SerializeField] private Renderer   rendererIsolamento;      // corpo principal
        [SerializeField] private Renderer   rendererPonteira;        // extremidade metálica
        [SerializeField] private Color      corIsolamento;           // setada via Inspector (preto/azul/amarelo-verde)
        [SerializeField] private Color      corPonteiraOcioso   = new Color(0.75f, 0.75f, 0.75f);
        [SerializeField] private Color      corPonteiraAtiva    = new Color(1.00f, 0.90f, 0.20f);
        [SerializeField] private Color      corConectadoCerto   = new Color(0.15f, 0.85f, 0.20f);
        [SerializeField] private Color      corConectadoErrado  = new Color(0.90f, 0.15f, 0.15f);
        [SerializeField] private Color      corDanificado       = new Color(0.40f, 0.40f, 0.40f);

        [Header("LineRenderer do cabo")]
        [Tooltip("LineRenderer para desenhar a curva do cabo entre origem e terminal")]
        [SerializeField] private LineRenderer linhaCabo;
        [SerializeField] private Transform    pontoOrigem;     // onde o cabo nasce (bancada)
        [SerializeField] private Transform    pontoExtremidade; // ponta do cabo (segue a mão)
        [SerializeField] private int          resolucaoCurva   = 12;

        [Header("Partículas")]
        [SerializeField] private ParticleSystem particulasConexao;   // faísca leve ao conectar
        [SerializeField] private ParticleSystem particulasChoque;    // faísca forte (erro)
        [SerializeField] private ParticleSystem particulasDanificado;

        // ─── Física e snap ────────────────────────────────────────────────────────

        [Header("Snap para Terminal")]
        [Tooltip("Distância máxima para snap automático ao terminal (metros)")]
        [SerializeField] private float  raioSnap       = 0.08f;
        [SerializeField] private float  duracaoSnap    = 0.25f;
        [Tooltip("Layer dos terminais elétricos na cena")]
        [SerializeField] private LayerMask layerTerminais;

        // ─── Highlight ────────────────────────────────────────────────────────────

        [Header("Highlight")]
        [SerializeField] private Color  corDestaque = new Color(1f, 0.92f, 0.10f);
        [SerializeField] private Color  corErroDestaque = new Color(1f, 0.20f, 0.20f);

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<string>        OnCaboPego;               // condutorId
        public UnityEvent<string>        OnCaboSolto;
        public UnityEvent<string>        OnPassouEletroduto;
        public UnityEvent<string, bool>  OnConectado;              // condutorId, correto
        public UnityEvent<string>        OnChoqueTentativa;        // erro — circuito energizado

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoCabo Estado    { get; private set; } = EstadoCabo.NaBancada;
        public string     TerminalConectado { get; private set; } = "";

        private XRGrabInteractable _grab;
        private ScenarioManager_Instalacao _manager;
        private DisjuntorInteraction       _disjuntor;
        private MaterialPropertyBlock      _mpb;
        private Coroutine                  _corSnap;
        private Coroutine                  _corFeedback;
        private Vector3                    _posicaoOriginal;
        private Quaternion                 _rotacaoOriginal;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _grab      = GetComponent<XRGrabInteractable>();
            _mpb       = new MaterialPropertyBlock();
            _manager   = scenarioManager != null ? scenarioManager
                         : FindFirstObjectByType<ScenarioManager_Instalacao>();
            _disjuntor = disjuntor != null ? disjuntor
                         : FindFirstObjectByType<DisjuntorInteraction>();

            _posicaoOriginal = transform.position;
            _rotacaoOriginal = transform.rotation;
        }

        private void Start()
        {
            _grab.selectEntered.AddListener(HandleGrabIniciado);
            _grab.selectExited .AddListener(HandleGrabSolto);
            _grab.hoverEntered .AddListener(HandleHoverEntered);
            _grab.hoverExited  .AddListener(HandleHoverExited);

            AplicarCorIsolamento(corIsolamento);
            AplicarCorPonteira(corPonteiraOcioso);
            ConfigurarLinha(false);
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
            if (Estado == EstadoCabo.EmMaos || Estado == EstadoCabo.NoEletroduto)
                AtualizarLinhaCabo();
        }

        // ─── Handlers XR ─────────────────────────────────────────────────────────

        private void HandleGrabIniciado(SelectEnterEventArgs args)
        {
            if (Estado == EstadoCabo.Danificado)
            {
                SoltarImediatamente(args.interactorObject);
                HUDManager.Instance?.ExibirErro($"{nomeCabo} danificado! Não manipule cabos com isolamento rompido.");
                AudioManager.Instance?.TocarErro();
                return;
            }

            if (Estado == EstadoCabo.Conectado)
            {
                SoltarImediatamente(args.interactorObject);
                HUDManager.Instance?.ExibirErro($"{nomeCabo} já está conectado ao terminal.");
                return;
            }

            // Verifica se o circuito está energizado (perigo!)
            if (_disjuntor != null && !_disjuntor.EstaDesligado)
            {
                SoltarImediatamente(args.interactorObject);
                DispafarParticulasChoque();
                AudioManager.Instance?.TocarErro();
                _manager?.RegistrarErro($"PERIGO! Tocou o {nomeCabo} com o circuito energizado!", -25);
                HUDManager.Instance?.ExibirErro($"PERIGO! Desligue o disjuntor antes de tocar os condutores!");
                OnChoqueTentativa?.Invoke(condutorId);
                return;
            }

            Estado = EstadoCabo.EmMaos;
            AplicarCorPonteira(corPonteiraAtiva);
            ConfigurarLinha(true);
            OnCaboPego?.Invoke(condutorId);
            Debug.Log($"[Cabo:{condutorId}] Pego.");
        }

        private void HandleGrabSolto(SelectExitEventArgs args)
        {
            if (Estado != EstadoCabo.EmMaos && Estado != EstadoCabo.NoEletroduto) return;

            OnCaboSolto?.Invoke(condutorId);

            // Verifica snap para terminal próximo
            TerminalEletrico terminal = DetectarTerminalProximo();

            if (terminal != null)
            {
                TentarConectar(terminal);
            }
            else if (Estado == EstadoCabo.EmMaos)
            {
                // Devolvido à bancada sem passar pelo eletroduto
                StartCoroutine(RetornarParaPosicaoOriginal());
            }
            else
            {
                // Estava no eletroduto — permanece lá aguardando conexão
                AplicarCorPonteira(corPonteiraOcioso);
            }
        }

        private void HandleHoverEntered(HoverEnterEventArgs args)
        {
            if (Estado == EstadoCabo.Danificado)     { AplicarCorDestaque(corErroDestaque); return; }
            if (Estado == EstadoCabo.Conectado)       return;
            AplicarCorDestaque(corDestaque);
        }

        private void HandleHoverExited(HoverExitEventArgs args)
        {
            AplicarCorDestaque(corIsolamento);
        }

        // ─── Eletroduto ───────────────────────────────────────────────────────────

        private void OnTriggerEnter(Collider other)
        {
            if (Estado != EstadoCabo.EmMaos) return;
            if (!other.CompareTag("Eletroduto")) return;

            Estado = EstadoCabo.NoEletroduto;
            HUDManager.Instance?.ExibirSucesso($"{nomeCabo} passado pelo eletroduto.");
            AudioManager.Instance?.TocarCaboConectado();
            OnPassouEletroduto?.Invoke(condutorId);
            _manager?.InstalarCondutor(condutorId);
            Debug.Log($"[Cabo:{condutorId}] Passou pelo eletroduto.");
        }

        // ─── Conexão no terminal ──────────────────────────────────────────────────

        private void TentarConectar(TerminalEletrico terminal)
        {
            if (Estado == EstadoCabo.NaBancada)
            {
                HUDManager.Instance?.ExibirErro($"Passe o {nomeCabo} pelo eletroduto antes de conectar ao terminal.");
                AudioManager.Instance?.TocarErro();
                StartCoroutine(RetornarParaPosicaoOriginal());
                return;
            }

            string terminalId = terminal.TerminalId;
            TerminalConectado = terminalId;

            // Snap visual suave
            if (_corSnap != null) StopCoroutine(_corSnap);
            _corSnap = StartCoroutine(SnapParaTerminal(terminal.PontaDeConexao));

            // Notifica manager — ele decide se está correto
            _manager?.ConectarTerminal(condutorId, terminalId);
        }

        /// <summary>
        /// Callback conectado ao UnityEvent OnCondutorConectado(Condutor, bool) do ScenarioManager.
        /// Aplica feedback visual final após a validação.
        /// </summary>
        public void OnConexaoValidada(bool correto)
        {
            Estado = correto ? EstadoCabo.Conectado : EstadoCabo.ConectadoErrado;

            AplicarCorPonteira(correto ? corConectadoCerto : corConectadoErrado);
            AplicarCorIsolamento(correto ? corConectadoCerto : corConectadoErrado);

            if (correto)
            {
                DispafarParticulasConexao();
                AudioManager.Instance?.TocarCaboConectado();
                _grab.enabled = false;   // impede remoção acidental após conexão correta
            }
            else
            {
                AudioManager.Instance?.TocarCaboErro();
                // Permite tentar novamente — devolve à posição do eletroduto
                StartCoroutine(FeedbackErroeRetornar());
            }

            OnConectado?.Invoke(condutorId, correto);
            Debug.Log($"[Cabo:{condutorId}] Conexão no terminal '{TerminalConectado}': {(correto ? "CORRETA" : "ERRADA")}");
        }

        private IEnumerator FeedbackErroeRetornar()
        {
            // Pisca vermelho por 1.5s e libera para nova tentativa
            yield return FlashIsolamento(corConectadoErrado, corIsolamento, 3, 0.25f);
            Estado = EstadoCabo.NoEletroduto;
            TerminalConectado = "";
            AplicarCorPonteira(corPonteiraOcioso);
            AplicarCorIsolamento(corIsolamento);
        }

        // ─── Dano ao cabo ─────────────────────────────────────────────────────────

        /// <summary>
        /// Marca o cabo como danificado (isolamento rompido).
        /// Pode ser chamado por outros scripts (ex: colisão com tensão).
        /// </summary>
        public void DanificarCabo()
        {
            if (Estado == EstadoCabo.Danificado) return;

            Estado = EstadoCabo.Danificado;
            _grab.enabled = false;
            AplicarCorIsolamento(corDanificado);
            DispafarParticulasDanificado();
            HUDManager.Instance?.ExibirErro($"{nomeCabo} danificado! Substitua o cabo.");
            AudioManager.Instance?.TocarErro();
            Debug.LogWarning($"[Cabo:{condutorId}] Danificado!");
        }

        /// <summary>Reseta o cabo à posição original (chamado pelo ScenarioManager ao reiniciar).</summary>
        public void Resetar()
        {
            if (_corSnap != null) StopCoroutine(_corSnap);
            StopAllCoroutines();

            Estado            = EstadoCabo.NaBancada;
            TerminalConectado = "";
            _grab.enabled     = true;

            transform.position = _posicaoOriginal;
            transform.rotation = _rotacaoOriginal;

            AplicarCorIsolamento(corIsolamento);
            AplicarCorPonteira(corPonteiraOcioso);
            ConfigurarLinha(false);
        }

        // ─── LineRenderer — curva do cabo ─────────────────────────────────────────

        private void AtualizarLinhaCabo()
        {
            if (linhaCabo == null || pontoOrigem == null || pontoExtremidade == null) return;

            Vector3 inicio = pontoOrigem.position;
            Vector3 fim    = pontoExtremidade.position;
            Vector3 meio   = Vector3.Lerp(inicio, fim, 0.5f) + Vector3.down * 0.15f; // catenária leve

            linhaCabo.positionCount = resolucaoCurva;
            for (int i = 0; i < resolucaoCurva; i++)
            {
                float   t   = i / (float)(resolucaoCurva - 1);
                Vector3 p   = BezierQuadratica(inicio, meio, fim, t);
                linhaCabo.SetPosition(i, p);
            }
        }

        private static Vector3 BezierQuadratica(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return u * u * p0 + 2f * u * t * p1 + t * t * p2;
        }

        private void ConfigurarLinha(bool ativa)
        {
            if (linhaCabo == null) return;
            linhaCabo.enabled = ativa;
        }

        // ─── Snap e retorno ───────────────────────────────────────────────────────

        private IEnumerator SnapParaTerminal(Transform alvo)
        {
            _grab.enabled = false;
            float   t    = 0f;
            Vector3 pIni = transform.position;
            Quaternion rIni = transform.rotation;

            while (t < duracaoSnap)
            {
                t += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, t / duracaoSnap);
                transform.position = Vector3.Lerp(pIni, alvo.position, p);
                transform.rotation = Quaternion.Lerp(rIni, alvo.rotation, p);
                yield return null;
            }

            transform.position = alvo.position;
            transform.rotation = alvo.rotation;
        }

        private IEnumerator RetornarParaPosicaoOriginal()
        {
            _grab.enabled = false;
            float   t    = 0f;
            Vector3 pIni = transform.position;
            float duracao = 0.4f;

            while (t < duracao)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(pIni, _posicaoOriginal, Mathf.SmoothStep(0f, 1f, t / duracao));
                yield return null;
            }

            transform.position = _posicaoOriginal;
            transform.rotation = _rotacaoOriginal;
            Estado             = EstadoCabo.NaBancada;
            _grab.enabled      = true;
            AplicarCorPonteira(corPonteiraOcioso);
            ConfigurarLinha(false);
        }

        private void SoltarImediatamente(IXRInteractor interactor)
        {
            if (interactor is XRBaseInteractor xrBase)
                xrBase.interactionManager?.CancelInteractorSelection((IXRSelectInteractor)xrBase);
        }

        // ─── Detecção de terminal próximo ─────────────────────────────────────────

        private TerminalEletrico DetectarTerminalProximo()
        {
            Collider[] hits = Physics.OverlapSphere(
                pontoExtremidade != null ? pontoExtremidade.position : transform.position,
                raioSnap, layerTerminais);

            TerminalEletrico mais_proximo = null;
            float menor_dist             = float.MaxValue;

            foreach (Collider c in hits)
            {
                TerminalEletrico t = c.GetComponent<TerminalEletrico>();
                if (t == null || t.Ocupado) continue;

                float d = Vector3.Distance(transform.position, c.transform.position);
                if (d < menor_dist) { menor_dist = mais_proximo != null ? menor_dist : d; mais_proximo = t; }
            }
            return mais_proximo;
        }

        // ─── Partículas ───────────────────────────────────────────────────────────

        private void DispafarParticulasConexao()  => DispafarParticular(particulasConexao);
        private void DispafarParticulasChoque()   => DispafarParticular(particulasChoque);
        private void DispafarParticulasDanificado() => DispafarParticular(particulasDanificado);

        private static void DispafarParticular(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play();
        }

        // ─── Visuais ──────────────────────────────────────────────────────────────

        private void AplicarCorIsolamento(Color cor)
        {
            if (rendererIsolamento == null) return;
            rendererIsolamento.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            rendererIsolamento.SetPropertyBlock(_mpb);
        }

        private void AplicarCorPonteira(Color cor)
        {
            if (rendererPonteira == null) return;
            rendererPonteira.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 1.5f);
            rendererPonteira.SetPropertyBlock(_mpb);
        }

        private void AplicarCorDestaque(Color cor)
        {
            if (rendererIsolamento == null) return;
            rendererIsolamento.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            rendererIsolamento.SetPropertyBlock(_mpb);
        }

        private IEnumerator FlashIsolamento(Color corA, Color corB, int vezes, float intervalo)
        {
            for (int i = 0; i < vezes; i++)
            {
                AplicarCorIsolamento(corA); yield return new WaitForSeconds(intervalo);
                AplicarCorIsolamento(corB); yield return new WaitForSeconds(intervalo);
            }
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(condutorId))
                Debug.LogWarning($"[Cabo] '{name}': condutorId vazio. Deve bater com o id do Condutor no ScenarioManager.", this);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 pos = pontoExtremidade != null ? pontoExtremidade.position : transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(pos, raioSnap);
        }
#endif
    }

    // ─── TerminalEletrico ─────────────────────────────────────────────────────────

    /// <summary>
    /// Componente colocado em cada terminal da caixa elétrica na cena.
    /// Serve de alvo de snap para o CaboEletricoInteraction.
    /// </summary>
    public class TerminalEletrico : MonoBehaviour
    {
        [Header("Identificação")]
        [Tooltip("Deve bater com terminalDestino do Condutor (ex: 'fase', 'neutro', 'terra')")]
        [SerializeField] private string terminalId;

        [Header("Ponto de Encaixe")]
        [SerializeField] private Transform pontaDeConexao;

        [Header("Visual")]
        [SerializeField] private Renderer  rendererTerminal;
        [SerializeField] private Color     corLivre    = new Color(0.80f, 0.80f, 0.80f);
        [SerializeField] private Color     corOcupado  = new Color(0.15f, 0.70f, 0.15f);
        [SerializeField] private Color     corErro     = new Color(0.80f, 0.15f, 0.15f);

        public string    TerminalId       => terminalId;
        public Transform PontaDeConexao   => pontaDeConexao != null ? pontaDeConexao : transform;
        public bool      Ocupado          { get; private set; } = false;

        private MaterialPropertyBlock _mpb;

        private void Awake() => _mpb = new MaterialPropertyBlock();

        /// <summary>Marca o terminal como ocupado com um condutor conectado.</summary>
        public void MarcarOcupado(bool correto)
        {
            Ocupado = true;
            AplicarCor(correto ? corOcupado : corErro);
        }

        /// <summary>Libera o terminal (cabo removido).</summary>
        public void Liberar()
        {
            Ocupado = false;
            AplicarCor(corLivre);
        }

        private void AplicarCor(Color cor)
        {
            if (rendererTerminal == null) return;
            rendererTerminal.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", cor);
            _mpb.SetColor("_EmissionColor", cor * 0.8f);
            rendererTerminal.SetPropertyBlock(_mpb);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(terminalId))
                Debug.LogWarning($"[Terminal] '{name}': terminalId vazio.", this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Ocupado ? Color.green : Color.white;
            Gizmos.DrawWireCube(PontaDeConexao.position, Vector3.one * 0.03f);
        }
#endif
    }
}
