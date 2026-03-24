using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using EletricoSeguro.UI;

namespace EletricoSeguro.NR10_EPI
{
    /// <summary>Estado operacional da zona de equipamento.</summary>
    public enum EstadoZona
    {
        Aguardando,     // vazia, esperando o EPI correto
        EPIProximo,     // EPI correto e verificado dentro do trigger (hover)
        EPIErrado,      // EPI incompatível entrou na zona
        Ocupada         // EPI correto equipado — zona bloqueada
    }

    /// <summary>
    /// Zona de equipamento de EPI no corpo do jogador (cabeça, mãos, pés...).
    ///
    /// Responsabilidades:
    ///   - Identificar qual epiId este ponto do corpo aceita
    ///   - Fornecer feedback visual (emissão, luz, partículas) em 4 estados
    ///   - Detectar EPIs que entram/saem via OnTriggerEnter/Exit
    ///   - Rejeitar EPIs errados ou não verificados com feedback de erro
    ///   - Expor PosicaoSnap para que EPIItemInteraction posicione o objeto equipado
    ///   - Transicionar para Ocupada via NotificarEquipado (chamado pelo UnityEvent
    ///     OnEPIEquipado de EPIItemInteraction, conectado no Inspector)
    ///   - Suportar reset de cenário via Liberar()
    ///
    /// Configuração no Inspector:
    ///   1. Atribua epiIdEsperado e nomeZona.
    ///   2. Crie um Transform filho como posicaoSnap (ponto de snap no corpo).
    ///   3. No EPIItemInteraction correspondente, conecte:
    ///        OnEPIEquipado → EPIEquipZone.NotificarEquipado
    ///      e aponte posicaoEquipado → posicaoSnap deste GameObject.
    ///   4. Certifique-se de que o Collider neste GameObject é isTrigger = true
    ///      e está no layer EquipZone.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class EPIEquipZone : MonoBehaviour
    {
        // ─── Identificação ────────────────────────────────────────────────────────

        [Header("Identificação")]
        [Tooltip("ID do EPI aceito por esta zona — deve coincidir com EPIItemInteraction.epiId")]
        [SerializeField] private string epiIdEsperado;

        [Tooltip("Nome legível desta zona (ex.: 'Cabeça', 'Mão Esquerda', 'Pés')")]
        [SerializeField] private string nomeZona;

        // ─── Snap ─────────────────────────────────────────────────────────────────

        [Header("Ponto de Snap")]
        [Tooltip("Transform filho onde o EPI se posiciona ao ser equipado. " +
                 "Aponte EPIItemInteraction.posicaoEquipado para este Transform.")]
        [SerializeField] private Transform posicaoSnap;

        // ─── Visual ───────────────────────────────────────────────────────────────

        [Header("Visual da Zona")]
        [Tooltip("Renderer do objeto que representa a zona (quad, cilindro holográfico, etc.)")]
        [SerializeField] private Renderer rendererZona;

        [Tooltip("Luz pontual da zona — desativada ao ocupar")]
        [SerializeField] private Light luzZona;

        // ─── Cores ────────────────────────────────────────────────────────────────

        [Header("Cores")]
        [SerializeField] private Color corAguardando = new Color(1f, 0.92f, 0.1f);   // amarelo
        [SerializeField] private Color corProximo    = new Color(0.3f, 0.8f, 1f);    // azul claro
        [SerializeField] private Color corOcupada    = new Color(0.2f, 0.85f, 0.2f); // verde
        [SerializeField] private Color corErro       = new Color(1f, 0.25f, 0.25f);  // vermelho

        // ─── Partículas ───────────────────────────────────────────────────────────

        [Header("Partículas (opcionais)")]
        [Tooltip("Partículas de idle — pulso suave enquanto aguarda")]
        [SerializeField] private ParticleSystem particulasAguardando;

        [Tooltip("Partículas de sucesso ao equipar o EPI correto")]
        [SerializeField] private ParticleSystem particulasSucesso;

        [Tooltip("Partículas de erro ao receber EPI errado ou não verificado")]
        [SerializeField] private ParticleSystem particulasErro;

        // ─── Ícone flutuante ──────────────────────────────────────────────────────

        [Header("Ícone Flutuante (opcional)")]
        [Tooltip("Silhueta/ícone 3D do EPI esperado — rotaciona e flutua enquanto a zona está vazia")]
        [SerializeField] private GameObject icone3D;

        [SerializeField, Range(0.2f, 3f)]  private float velocidadeFlutuar  = 1f;
        [SerializeField, Range(0.005f, 0.05f)] private float amplitudeFlutuar = 0.02f;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<string>         OnEPICorretoEquipado;   // epiId equipado
        public UnityEvent<string, string> OnEPIErradoTentado;     // (epiIdTentado, epiIdEsperado)
        public UnityEvent<EPIEquipZone>   OnZonaOcupada;
        public UnityEvent<EPIEquipZone>   OnZonaLiberada;

        // ─── Propriedades públicas ────────────────────────────────────────────────

        public EstadoZona Estado        { get; private set; } = EstadoZona.Aguardando;
        public bool       EstaOcupada   { get; private set; } = false;
        public string     EpiIdEsperado => epiIdEsperado;

        /// <summary>
        /// Ponto onde o EPI deve ser posicionado ao equipar.
        /// Aponte EPIItemInteraction.posicaoEquipado para este Transform.
        /// </summary>
        public Transform PosicaoSnap => posicaoSnap != null ? posicaoSnap : transform;

        // ─── Estado interno ───────────────────────────────────────────────────────

        private MaterialPropertyBlock _mpb;
        private Coroutine _corPulso;
        private Coroutine _corFlash;
        private Coroutine _corIcone;
        private int       _episNaZona = 0;   // contador de triggers sobrepostos

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();

            Collider col = GetComponent<Collider>();
            if (!col.isTrigger)
            {
                col.isTrigger = true;
                Debug.LogWarning($"[EPIEquipZone:{nomeZona}] Collider.isTrigger era false — corrigido.", this);
            }
        }

        private void Start()
        {
            TransicionarEstado(EstadoZona.Aguardando);
            SetIconeAtivo(true);
            particulasAguardando?.Play();
        }

        private void OnDisable()
        {
            _episNaZona = 0;
        }

        // ─── Detecção de EPIs ─────────────────────────────────────────────────────

        private void OnTriggerEnter(Collider other)
        {
            if (EstaOcupada) return;

            EPIItemInteraction epi = other.GetComponentInParent<EPIItemInteraction>();
            if (epi == null) return;

            _episNaZona++;

            if (epi.EpiId == epiIdEsperado)
                ProcessarEPICorretoEntrando(epi);
            else
                ProcessarEPIErrado(epi);
        }

        private void OnTriggerExit(Collider other)
        {
            if (EstaOcupada) return;

            EPIItemInteraction epi = other.GetComponentInParent<EPIItemInteraction>();
            if (epi == null) return;

            _episNaZona = Mathf.Max(0, _episNaZona - 1);

            if (_episNaZona == 0 && Estado == EstadoZona.EPIProximo)
                TransicionarEstado(EstadoZona.Aguardando);
        }

        // ─── Lógica de entrada ────────────────────────────────────────────────────

        private void ProcessarEPICorretoEntrando(EPIItemInteraction epi)
        {
            if (!epi.FoiVerificado)
            {
                // EPI certo mas não inspecionado — orienta sem bloquear
                HUDManager.Instance?.ExibirDica(
                    $"Inspecione o {epi.EpiId} antes de equipá-lo. " +
                    "Segure o item por alguns segundos.");
                AudioManager.Instance?.TocarErro();
                FlashTemporario(corErro);
                return;
            }

            TransicionarEstado(EstadoZona.EPIProximo);
            HUDManager.Instance?.ExibirDica($"Solte aqui para equipar: {nomeZona}!");
            AudioManager.Instance?.TocarConexao();
        }

        private void ProcessarEPIErrado(EPIItemInteraction epi)
        {
            HUDManager.Instance?.ExibirErro(
                $"EPI incorreto para {nomeZona}. " +
                $"Este local requer: {epiIdEsperado}.");
            AudioManager.Instance?.TocarErro();

            FlashTemporario(corErro);
            particulasErro?.Play();
            OnEPIErradoTentado?.Invoke(epi.EpiId, epiIdEsperado);

            Debug.Log($"[EPIEquipZone:{nomeZona}] EPI errado: '{epi.EpiId}' " +
                      $"(esperado '{epiIdEsperado}')");
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Confirma que o EPI correto foi equipado nesta zona.
        ///
        /// Como conectar:
        ///   No Inspector do EPIItemInteraction, adicione um listener em OnEPIEquipado
        ///   apontando para este método. O string do evento (epiId) é passado
        ///   automaticamente ao método.
        /// </summary>
        public void NotificarEquipado(string epiId)
        {
            if (epiId != epiIdEsperado) return;
            if (EstaOcupada) return;

            EstaOcupada = true;
            _episNaZona = 0;
            TransicionarEstado(EstadoZona.Ocupada);

            particulasAguardando?.Stop();
            particulasSucesso?.Play();
            SetIconeAtivo(false);

            OnEPICorretoEquipado?.Invoke(epiId);
            OnZonaOcupada?.Invoke(this);

            Debug.Log($"[EPIEquipZone:{nomeZona}] Ocupada com '{epiId}'.");
        }

        /// <summary>
        /// Libera a zona para reutilização (reset de cenário).
        /// O EPIItemInteraction correspondente deve também chamar ResetarParaBancada().
        /// </summary>
        public void Liberar()
        {
            EstaOcupada = false;
            _episNaZona = 0;

            TransicionarEstado(EstadoZona.Aguardando);
            SetIconeAtivo(true);

            if (particulasAguardando != null && !particulasAguardando.isPlaying)
                particulasAguardando.Play();

            OnZonaLiberada?.Invoke(this);
        }

        /// <summary>
        /// Ativa ou desativa a zona inteira (ex.: EPIs opcionais fora do desafio atual).
        /// </summary>
        public void SetAtiva(bool ativa)
        {
            gameObject.SetActive(ativa);
        }

        // ─── Transição de estado ──────────────────────────────────────────────────

        private void TransicionarEstado(EstadoZona novoEstado)
        {
            Estado = novoEstado;

            Color cor = novoEstado switch
            {
                EstadoZona.Aguardando => corAguardando,
                EstadoZona.EPIProximo => corProximo,
                EstadoZona.EPIErrado  => corErro,
                EstadoZona.Ocupada    => corOcupada,
                _                    => corAguardando
            };

            AplicarCor(cor);
            AtualizarLuz(novoEstado, cor);

            // Pulso só nos estados ativos
            if (_corPulso != null) StopCoroutine(_corPulso);

            if (novoEstado == EstadoZona.Aguardando || novoEstado == EstadoZona.EPIProximo)
            {
                float velocidade = novoEstado == EstadoZona.EPIProximo ? 6f : 2f;
                _corPulso = StartCoroutine(CorotinaPublso(cor, velocidade));
            }
        }

        private void AtualizarLuz(EstadoZona estado, Color cor)
        {
            if (luzZona == null) return;
            luzZona.color   = cor;
            luzZona.enabled = estado != EstadoZona.Ocupada;

            if (estado == EstadoZona.EPIProximo)
                luzZona.intensity = 1.5f;
            else
                luzZona.intensity = 0.8f;
        }

        // ─── Corrotinas de visual ─────────────────────────────────────────────────

        private IEnumerator CorotinaPublso(Color corBase, float velocidade)
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * velocidade;
                float fator = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI);
                Color c = new Color(corBase.r, corBase.g, corBase.b, 0.2f + 0.8f * fator);
                AplicarCor(c);
                if (luzZona != null && luzZona.enabled)
                    luzZona.intensity = 0.4f + 1.1f * fator;
                yield return null;
            }
        }

        private void FlashTemporario(Color cor)
        {
            if (_corFlash != null) StopCoroutine(_corFlash);
            _corFlash = StartCoroutine(CorotinaFlash(cor));
        }

        private IEnumerator CorotinaFlash(Color cor)
        {
            WaitForSeconds espera = new WaitForSeconds(0.1f);
            Color corBase = Estado switch
            {
                EstadoZona.EPIProximo => corProximo,
                EstadoZona.Ocupada    => corOcupada,
                _                    => corAguardando
            };

            for (int i = 0; i < 3; i++)
            {
                AplicarCor(cor);
                yield return espera;
                AplicarCor(corBase);
                yield return espera;
            }

            // Restaura o pulso do estado atual
            TransicionarEstado(Estado);
        }

        // ─── MaterialPropertyBlock ────────────────────────────────────────────────

        private void AplicarCor(Color cor)
        {
            if (rendererZona == null) return;
            rendererZona.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor",     cor);
            _mpb.SetColor("_EmissionColor", cor * 0.5f);
            rendererZona.SetPropertyBlock(_mpb);
        }

        // ─── Ícone flutuante ──────────────────────────────────────────────────────

        private void SetIconeAtivo(bool visivel)
        {
            if (icone3D == null) return;
            icone3D.SetActive(visivel);

            if (_corIcone != null) StopCoroutine(_corIcone);
            if (visivel)
                _corIcone = StartCoroutine(AnimarIcone());
        }

        private IEnumerator AnimarIcone()
        {
            if (icone3D == null) yield break;

            Vector3 posBase = icone3D.transform.localPosition;
            float t = 0f;

            while (icone3D != null && icone3D.activeSelf)
            {
                t += Time.deltaTime * velocidadeFlutuar;
                icone3D.transform.localPosition =
                    posBase + Vector3.up * (Mathf.Sin(t * Mathf.PI * 2f) * amplitudeFlutuar);
                icone3D.transform.Rotate(Vector3.up * 45f * Time.deltaTime, Space.Self);
                yield return null;
            }
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(epiIdEsperado))
                Debug.LogWarning($"[EPIEquipZone:{gameObject.name}] epiIdEsperado não definido.", this);

            if (string.IsNullOrEmpty(nomeZona))
                Debug.LogWarning($"[EPIEquipZone:{gameObject.name}] nomeZona não definido.", this);

            Collider col = GetComponent<Collider>();
            if (col != null && !col.isTrigger)
                Debug.LogWarning($"[EPIEquipZone:{nomeZona}] Collider deve ser isTrigger = true.", this);
        }

        private void OnDrawGizmosSelected()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                Gizmos.color = EstaOcupada
                    ? new Color(0.2f, 0.9f, 0.2f, 0.25f)
                    : new Color(1f, 0.9f, 0.1f, 0.25f);
                Gizmos.DrawCube(col.bounds.center, col.bounds.size);

                Gizmos.color = EstaOcupada ? Color.green : Color.yellow;
                Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
            }

            if (posicaoSnap != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(posicaoSnap.position, 0.03f);
                Gizmos.DrawLine(transform.position, posicaoSnap.position);
            }

            UnityEditor.Handles.color = Color.white;
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.12f,
                $"[{nomeZona}]\n← {epiIdEsperado}\n{Estado}");
        }
#endif
    }
}
