using System.Collections;
using UnityEngine;
using EletricoSeguro.UI;

namespace EletricoSeguro.Resistores
{
    /// <summary>Perfil de curvatura do cabo em função da distância e do estado.</summary>
    public enum PerfilCabo
    {
        Frouxo,     // muito comprimento livre — curva ampla para baixo
        Normal,     // comprimento adequado — leve catenária
        Tenso,      // probe esticada — curva mínima, praticamente reto
        Enrolado    // probe próxima do multímetro — loops visíveis
    }

    /// <summary>
    /// Renderiza o cabo físico que liga a jaqueta do multímetro à ponta de prova (PonteiraProbe).
    ///
    /// Responsabilidades:
    ///   - Atualizar um LineRenderer com uma curva Bézier cúbica a cada frame
    ///   - Calcular ponto de controle inferior com gravidade simulada (catenária)
    ///   - Adaptar curvatura ao perfil (Frouxo/Normal/Tenso/Enrolado) por distância
    ///   - Mudar cor do cabo conforme o estado da PonteiraProbe (livre/contato/erro)
    ///   - Pulsar suavemente a emissão ao entrar em contato (feedback pedagógico)
    ///   - Suportar dois segmentos (saída da jaqueta → meio do cabo → ponta da probe)
    ///   - Expor API para forçar cor/perfil externamente
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class CaboProbe : MonoBehaviour
    {
        // ─── Pontos de ancoragem ──────────────────────────────────────────────────

        [Header("Ancoragem")]
        [Tooltip("Jaqueta de saída no corpo do multímetro (onde o cabo sai do aparelho)")]
        [SerializeField] private Transform origem;

        [Tooltip("Ponta física da probe (extremidade distal do cabo)")]
        [SerializeField] private Transform destino;

        [Tooltip("PonteiraProbe associada — usada para ler estado e sincronizar cor")]
        [SerializeField] private PonteiraProbe ponteiraProbe;

        // ─── Curva Bézier ─────────────────────────────────────────────────────────

        [Header("Curvatura")]
        [Tooltip("Número de vértices da curva (mais = mais suave, maior custo)")]
        [SerializeField, Range(8, 64)] private int resolucao = 24;

        [Tooltip("Fator de queda da catenária: quanto maior, mais o cabo pende")]
        [SerializeField, Range(0f, 1f)] private float fatorGravidade = 0.35f;

        [Tooltip("Comprimento de referência do cabo (metros). " +
                 "Abaixo disso o cabo enrola; acima fica tenso.")]
        [SerializeField] private float comprimentoNominal = 0.6f;

        [Tooltip("Comprimento mínimo antes de considerar o cabo enrolado")]
        [SerializeField] private float comprimentoEnrolado = 0.08f;

        [Tooltip("Comprimento a partir do qual o cabo fica tenso")]
        [SerializeField] private float comprimentoTenso = 0.85f;

        [Tooltip("Ponto extra de curvatura no início do cabo (saída da jaqueta). " +
                 "Simula a rigidez do cabo próximo ao conector.")]
        [SerializeField] private Vector3 offsetSaidaJaqueta = new Vector3(0f, -0.05f, 0f);

        // ─── Cores ────────────────────────────────────────────────────────────────

        [Header("Cores")]
        [Tooltip("Cor base do cabo (deve coincidir com o tipo de ponteira — vermelho/preto)")]
        [SerializeField] private Color corBase         = Color.red;

        [SerializeField] private Color corContato      = new Color(0.3f, 1f, 0.3f);   // verde
        [SerializeField] private Color corContatoErro  = new Color(1f, 0.3f, 0.3f);   // vermelho vivo
        [SerializeField] private Color corTenso        = new Color(1f, 0.7f, 0.1f);   // laranja — aviso
        [SerializeField] private Color corEnrolado     = new Color(0.5f, 0.5f, 0.5f); // cinza neutro

        [Tooltip("Intensidade máxima de emissão HDR ao pulsar em contato")]
        [SerializeField, Range(0f, 3f)] private float intensidadePulso = 1.5f;

        [Tooltip("Velocidade do pulso de emissão (ciclos por segundo)")]
        [SerializeField, Range(0.5f, 5f)] private float velocidadePulso = 2f;

        // ─── Largura do cabo ──────────────────────────────────────────────────────

        [Header("Largura")]
        [SerializeField, Range(0.001f, 0.02f)] private float larguraOrigem  = 0.008f;
        [SerializeField, Range(0.001f, 0.02f)] private float larguraDestino = 0.006f;

        [Tooltip("Curva de largura ao longo do cabo — permite afinar na ponta")]
        [SerializeField] private AnimationCurve curvaLargura = AnimationCurve.Linear(0f, 1f, 1f, 0.6f);

        // ─── Estado interno ───────────────────────────────────────────────────────

        public PerfilCabo Perfil { get; private set; } = PerfilCabo.Normal;

        private LineRenderer _linha;
        private MaterialPropertyBlock _mpb;
        private Coroutine _corPulso;
        private Coroutine _corTransicaoCor;
        private Color _corAtual;

        private Vector3 _origemAnterior;
        private Vector3 _destinoAnterior;
        private bool    _sujo = true;   // força recalculo no próximo frame

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _linha = GetComponent<LineRenderer>();
            _mpb   = new MaterialPropertyBlock();

            ConfigurarLineRenderer();
            _corAtual = corBase;
        }

        private void Start()
        {
            // Escuta mudanças de estado da ponteira
            if (ponteiraProbe != null)
            {
                ponteiraProbe.OnContatoValido.AddListener(HandleContatoValido);
                ponteiraProbe.OnContatoPerdido.AddListener(HandleContatoPerdido);
                ponteiraProbe.OnHoverIniciado.AddListener(HandleHoverIniciado);
                ponteiraProbe.OnHoverEncerrado.AddListener(HandleHoverEncerrado);
            }

            AtualizarCurva(forcar: true);
        }

        private void OnDestroy()
        {
            if (ponteiraProbe != null)
            {
                ponteiraProbe.OnContatoValido.RemoveListener(HandleContatoValido);
                ponteiraProbe.OnContatoPerdido.RemoveListener(HandleContatoPerdido);
                ponteiraProbe.OnHoverIniciado.RemoveListener(HandleHoverIniciado);
                ponteiraProbe.OnHoverEncerrado.RemoveListener(HandleHoverEncerrado);
            }
        }

        private void LateUpdate()
        {
            // Recalcula apenas se algum ponto de ancoragem se moveu
            if (origem  != null && origem.position  != _origemAnterior)  _sujo = true;
            if (destino != null && destino.position != _destinoAnterior) _sujo = true;

            if (_sujo)
                AtualizarCurva(forcar: false);
        }

        // ─── Handlers da PonteiraProbe ────────────────────────────────────────────

        private void HandleContatoValido(PonteiraProbe p, string resistorId, float valor)
        {
            TransicionarCor(corContato, animado: true);
            IniciarPulso();
        }

        private void HandleContatoPerdido(PonteiraProbe p)
        {
            TransicionarCor(corBase, animado: true);
            PararPulso();
        }

        private void HandleHoverIniciado(PonteiraProbe p)
        {
            if (_corAtual == corContato) return;  // já em contato — não sobrescreve
            TransicionarCor(Color.Lerp(corBase, Color.yellow, 0.4f), animado: false);
        }

        private void HandleHoverEncerrado(PonteiraProbe p)
        {
            if (_corAtual == corContato) return;
            TransicionarCor(corBase, animado: false);
        }

        // ─── Curva Bézier ─────────────────────────────────────────────────────────

        private void AtualizarCurva(bool forcar)
        {
            if (origem == null || destino == null) return;

            _origemAnterior  = origem.position;
            _destinoAnterior = destino.position;
            _sujo            = false;

            Vector3 p0 = origem.position;
            Vector3 p3 = destino.position;
            float   dist = Vector3.Distance(p0, p3);

            // Determina perfil com base na distância
            PerfilCabo novoPerfil = ClassificarPerfil(dist);
            if (novoPerfil != Perfil)
            {
                Perfil = novoPerfil;
                OnPerfilMudou(Perfil);
            }

            // Pontos de controle da cúbica
            Vector3 tangente1 = origem.TransformDirection(offsetSaidaJaqueta);
            Vector3 p1        = p0 + tangente1;

            Vector3 p2 = CalcularPontoControle(p0, p3, dist);

            // Preenche os vértices do LineRenderer
            _linha.positionCount = resolucao;
            for (int i = 0; i < resolucao; i++)
            {
                float   t   = i / (float)(resolucao - 1);
                Vector3 pos = BezierCubica(p0, p1, p2, p3, t);
                _linha.SetPosition(i, pos);
            }

            AtualizarLargura();
        }

        private Vector3 CalcularPontoControle(Vector3 p0, Vector3 p3, float dist)
        {
            Vector3 meio = Vector3.Lerp(p0, p3, 0.5f);

            switch (Perfil)
            {
                case PerfilCabo.Enrolado:
                    // Cabo dobrado sobre si — control point acima e lateralizado
                    return meio + Vector3.up * 0.06f +
                           Vector3.Cross((p3 - p0).normalized, Vector3.up) * 0.05f;

                case PerfilCabo.Frouxo:
                    // Muita folga — curva ampla para baixo
                    float sagFrouxo = Mathf.Lerp(comprimentoNominal, dist, 0.5f) * fatorGravidade;
                    return meio + Vector3.down * sagFrouxo;

                case PerfilCabo.Tenso:
                    // Praticamente reto — catenária mínima
                    float sagTenso = dist * 0.02f;
                    return meio + Vector3.down * sagTenso;

                default: // Normal
                    float sagNormal = dist * fatorGravidade;
                    return meio + Vector3.down * sagNormal;
            }
        }

        private PerfilCabo ClassificarPerfil(float dist)
        {
            if (dist <= comprimentoEnrolado)    return PerfilCabo.Enrolado;
            if (dist >= comprimentoTenso)       return PerfilCabo.Tenso;
            if (dist < comprimentoNominal * 0.5f) return PerfilCabo.Frouxo;
            return PerfilCabo.Normal;
        }

        private void OnPerfilMudou(PerfilCabo perfil)
        {
            switch (perfil)
            {
                case PerfilCabo.Tenso:
                    if (_corAtual != corContato)
                        TransicionarCor(corTenso, animado: true);
                    HUDManager.Instance?.ExibirDica("Cabo esticado — aproxime a ponteira do resistor.");
                    break;

                case PerfilCabo.Enrolado:
                    if (_corAtual != corContato)
                        TransicionarCor(corEnrolado, animado: false);
                    break;

                default:
                    if (_corAtual == corTenso || _corAtual == corEnrolado)
                        TransicionarCor(corBase, animado: true);
                    break;
            }
        }

        // ─── Bézier cúbica ────────────────────────────────────────────────────────

        /// <summary>Curva de Bézier cúbica — 4 pontos de controle.</summary>
        private static Vector3 BezierCubica(Vector3 p0, Vector3 p1,
                                             Vector3 p2, Vector3 p3, float t)
        {
            float u  = 1f - t;
            float tt = t  * t;
            float uu = u  * u;
            return uu * u  * p0
                 + 3f * uu * t  * p1
                 + 3f * u  * tt * p2
                 + tt * t  * p3;
        }

        // ─── Largura ──────────────────────────────────────────────────────────────

        private void AtualizarLargura()
        {
            _linha.widthCurve = curvaLargura;
            _linha.startWidth = larguraOrigem;
            _linha.endWidth   = larguraDestino;
        }

        // ─── Cor e pulso ──────────────────────────────────────────────────────────

        private void TransicionarCor(Color destino, bool animado)
        {
            _corAtual = destino;

            if (animado)
            {
                if (_corTransicaoCor != null) StopCoroutine(_corTransicaoCor);
                _corTransicaoCor = StartCoroutine(CorotinaTransicaoCor(destino, 0.25f));
            }
            else
            {
                AplicarCorLinha(destino, intensidade: 0f);
            }
        }

        private IEnumerator CorotinaTransicaoCor(Color destino, float duracao)
        {
            Color inicio = ObterCorAtualLinha();
            float t      = 0f;

            while (t < duracao)
            {
                t += Time.deltaTime;
                AplicarCorLinha(Color.Lerp(inicio, destino, t / duracao), intensidade: 0f);
                yield return null;
            }
            AplicarCorLinha(destino, intensidade: 0f);
        }

        private void IniciarPulso()
        {
            PararPulso();
            _corPulso = StartCoroutine(CorotinaPulso());
        }

        private void PararPulso()
        {
            if (_corPulso != null)
            {
                StopCoroutine(_corPulso);
                _corPulso = null;
            }
            // Zera emissão residual
            AplicarCorLinha(_corAtual, intensidade: 0f);
        }

        private IEnumerator CorotinaPulso()
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * velocidadePulso;
                float intensidade = (Mathf.Sin(t * Mathf.PI * 2f) + 1f) / 2f * intensidadePulso;
                AplicarCorLinha(_corAtual, intensidade);
                yield return null;
            }
        }

        private void AplicarCorLinha(Color cor, float intensidade)
        {
            _linha.startColor = cor;
            _linha.endColor   = cor;

            // Emissão via MaterialPropertyBlock (se o material suportar HDR emission)
            _linha.GetPropertyBlock(_mpb);
            _mpb.SetColor("_EmissionColor", cor * intensidade);
            _linha.SetPropertyBlock(_mpb);
        }

        private Color ObterCorAtualLinha() => _linha.startColor;

        // ─── Configuração inicial do LineRenderer ─────────────────────────────────

        private void ConfigurarLineRenderer()
        {
            _linha.useWorldSpace     = true;
            _linha.loop              = false;
            _linha.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _linha.receiveShadows    = false;
            _linha.alignment         = LineAlignment.View;
            _linha.textureMode       = LineTextureMode.Stretch;
            _linha.positionCount     = resolucao;
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>Redefine os pontos de ancoragem em runtime (ex.: troca de probe).</summary>
        public void SetAncoragem(Transform novaOrigem, Transform novoDestino)
        {
            origem  = novaOrigem;
            destino = novoDestino;
            _sujo   = true;
        }

        /// <summary>
        /// Força uma cor específica, ignorando a sincronização com a PonteiraProbe.
        /// Útil para demonstrações pedagógicas ou estados especiais de cena.
        /// </summary>
        public void SetCorForçada(Color cor)
        {
            PararPulso();
            TransicionarCor(cor, animado: true);
        }

        /// <summary>Restaura a cor padrão do cabo.</summary>
        public void ResetarCor()
        {
            PararPulso();
            TransicionarCor(corBase, animado: true);
        }

        /// <summary>Ativa ou desativa a visibilidade do cabo.</summary>
        public void SetVisivel(bool visivel) => _linha.enabled = visivel;

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (origem == null)
                Debug.LogWarning("[CaboProbe] origem não atribuída — cabo não renderizado.", this);

            if (destino == null)
                Debug.LogWarning("[CaboProbe] destino não atribuído — cabo não renderizado.", this);

            comprimentoEnrolado = Mathf.Min(comprimentoEnrolado, comprimentoNominal);
            comprimentoTenso    = Mathf.Max(comprimentoTenso,    comprimentoNominal);
        }

        private void OnDrawGizmosSelected()
        {
            if (origem == null || destino == null) return;

            float dist = Vector3.Distance(origem.position, destino.position);

            // Esferas nos pontos de ancoragem
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(origem.position, 0.008f);
            Gizmos.color = Color.black;
            Gizmos.DrawWireSphere(destino.position, 0.008f);

            // Ponto de controle central simulado
            Vector3 meio  = Vector3.Lerp(origem.position, destino.position, 0.5f);
            Vector3 p2    = meio + Vector3.down * dist * fatorGravidade;

            Gizmos.color = new Color(1f, 0.8f, 0f, 0.7f);
            Gizmos.DrawWireSphere(p2, 0.005f);
            Gizmos.DrawLine(meio, p2);

            // Indicadores de limiar
#if UNITY_EDITOR
            Color corPerfil = ClassificarPerfil(dist) switch
            {
                PerfilCabo.Enrolado => Color.gray,
                PerfilCabo.Frouxo   => Color.cyan,
                PerfilCabo.Tenso    => Color.red,
                _                   => Color.green
            };
            UnityEditor.Handles.color = corPerfil;
            UnityEditor.Handles.Label(
                Vector3.Lerp(origem.position, destino.position, 0.5f) + Vector3.up * 0.03f,
                $"{ClassificarPerfil(dist)}  {dist:F2}m");
#endif
        }
#endif
    }
}
