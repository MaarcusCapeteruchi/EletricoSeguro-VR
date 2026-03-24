using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// Card de cenário exibido no menu principal do EletricoSeguro VR.
    ///
    /// Responsabilidades:
    ///   - Exibir nome, ícone, descrição curta, pontuação, badge de concluído e cadeado
    ///   - Calcular e exibir rating de estrelas (1–3) com base na pontuação
    ///   - Exibir tentativas e melhor tempo via PlayerProgressManager
    ///   - Animar hover (escala) e clique
    ///   - Disparar OnCardClicado com o Scenario associado ao ser pressionado
    ///   - Manter API retrocompatível com UIManager (SetNome / SetStatus / SetBloqueado)
    /// </summary>
    public class ScenarioCardUI : MonoBehaviour
    {
        // ─── Identidade do card ───────────────────────────────────────────────────

        [Header("Cenário")]
        [Tooltip("Cenário que este card representa. Usado por AtualizarCompleto() e OnCardClicado.")]
        [SerializeField] private Scenario cenario = Scenario.NR10_EPI;

        // ─── Elementos visuais principais ─────────────────────────────────────────

        [Header("Elementos Visuais")]
        [SerializeField] private TMP_Text   txtNome;
        [SerializeField] private TMP_Text   txtDescricao;
        [SerializeField] private TMP_Text   txtPontuacao;
        [SerializeField] private Image      imgIcone;
        [SerializeField] private Image      imgFundo;
        [SerializeField] private Image      imgBadgeConcluido;
        [SerializeField] private Image      imgBloqueado;

        // ─── Estrelas de rating ───────────────────────────────────────────────────

        [Header("Estrelas (1–3)")]
        [Tooltip("Imagens das 3 estrelas, na ordem 1, 2, 3.")]
        [SerializeField] private Image[]    imgEstrelas = new Image[3];

        [SerializeField] private Sprite     spriteEstrelaCheio;
        [SerializeField] private Sprite     spriteEstrelaVazio;
        [SerializeField] private Color      corEstrelaCheio  = new Color(1f, 0.85f, 0.1f);  // dourado
        [SerializeField] private Color      corEstrelaVazio  = new Color(0.3f, 0.3f, 0.3f);

        // Limites de pontuação para 2 e 3 estrelas (1 estrela = qualquer conclusão > 0)
        [SerializeField] private int        limiarDuasEstrelas  = 120;   // ex.: ≥ 120 pts
        [SerializeField] private int        limiarTresEstrelas  = 180;   // ex.: ≥ 180 pts

        // ─── Estatísticas extras (PlayerProgressManager) ──────────────────────────

        [Header("Estatísticas Extras")]
        [SerializeField] private TMP_Text   txtTentativas;
        [SerializeField] private TMP_Text   txtMelhorTempo;

        // ─── Cores de estado ──────────────────────────────────────────────────────

        [Header("Cores de Estado")]
        [SerializeField] private Color      corNomeConcluido = new Color(0.2f, 0.8f, 0.2f);
        [SerializeField] private Color      corNomePendente  = new Color(0.9f, 0.9f, 0.9f);
        [SerializeField] private Color      corFundoConcluido = new Color(0.10f, 0.22f, 0.10f);
        [SerializeField] private Color      corFundoPendente  = new Color(0.12f, 0.12f, 0.18f);
        [SerializeField] private Color      corFundoBloqueado = new Color(0.10f, 0.10f, 0.10f);

        // ─── Animação hover / clique ──────────────────────────────────────────────

        [Header("Animação")]
        [SerializeField] private float      escalaHover  = 1.06f;
        [SerializeField] private float      escalaClique = 0.94f;
        [SerializeField] private float      duracaoAnim  = 0.12f;

        // ─── Evento ───────────────────────────────────────────────────────────────

        [Header("Evento")]
        [Tooltip("Disparado ao clicar no card. Parâmetro: o Scenario associado.")]
        public UnityEvent<Scenario> OnCardClicado;

        // ─── Estado interno ───────────────────────────────────────────────────────

        private Button      _btn;
        private Vector3     _escalaOriginal;
        private Coroutine   _corAnim;
        private bool        _bloqueado  = false;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _btn          = GetComponent<Button>();
            _escalaOriginal = transform.localScale;

            if (_btn != null)
                _btn.onClick.AddListener(HandleClique);
        }

        private void OnDestroy()
        {
            if (_btn != null)
                _btn.onClick.RemoveListener(HandleClique);
        }

        // ─── API principal ────────────────────────────────────────────────────────

        /// <summary>
        /// Atualiza o card completo buscando dados do GameManager e PlayerProgressManager.
        /// Deve ser chamado pelo UIManager ou MainMenuUI ao montar ou atualizar o menu.
        /// </summary>
        public void AtualizarCompleto()
        {
            bool   concluido  = GameManager.Instance?.IsScenarioCompleted(cenario) ?? false;
            int    pontuacao  = GameManager.Instance?.GetScore(cenario)             ?? 0;

            // PlayerProgressManager pode ter melhor score histórico
            DadosCenario dados = PlayerProgressManager.Instance?.GetDadosCenario(cenario);
            if (dados != null && dados.melhorPontuacao > pontuacao)
                pontuacao = dados.melhorPontuacao;

            AplicarEstado(concluido, pontuacao, _bloqueado);
            AtualizarEstatisticasExtras(dados);
        }

        /// <summary>
        /// Variante que recebe os valores diretamente (chamada pelo UIManager).
        /// Retrocompatível com a API original de SetStatus.
        /// </summary>
        public void AtualizarCompleto(bool concluido, int pontuacao)
        {
            AplicarEstado(concluido, pontuacao, _bloqueado);
            AtualizarEstatisticasExtras(PlayerProgressManager.Instance?.GetDadosCenario(cenario));
        }

        // ─── API retrocompatível (chamada pelo UIManager) ─────────────────────────

        /// <summary>Define o nome exibido no card.</summary>
        public void SetNome(string nome)
        {
            if (txtNome) txtNome.text = nome;
        }

        /// <summary>Atualiza badge de conclusão, pontuação e cor do nome.</summary>
        public void SetStatus(bool concluido, int pontuacao)
        {
            AplicarEstado(concluido, pontuacao, _bloqueado);
        }

        /// <summary>Exibe/oculta o overlay de cadeado e desativa o botão.</summary>
        public void SetBloqueado(bool bloqueado)
        {
            _bloqueado = bloqueado;

            if (imgBloqueado) imgBloqueado.gameObject.SetActive(bloqueado);
            if (_btn)         _btn.interactable = !bloqueado;

            if (imgFundo)
                imgFundo.color = bloqueado ? corFundoBloqueado
                               : (GameManager.Instance?.IsScenarioCompleted(cenario) ?? false)
                                 ? corFundoConcluido : corFundoPendente;
        }

        /// <summary>Define o ícone do cenário.</summary>
        public void SetIcone(Sprite icone)
        {
            if (imgIcone != null) imgIcone.sprite = icone;
        }

        /// <summary>Define a descrição curta exibida abaixo do nome.</summary>
        public void SetDescricao(string descricao)
        {
            if (txtDescricao) txtDescricao.text = descricao;
        }

        // ─── Lógica interna de estado ─────────────────────────────────────────────

        private void AplicarEstado(bool concluido, int pontuacao, bool bloqueado)
        {
            // Pontuação
            if (txtPontuacao)
                txtPontuacao.text = pontuacao > 0 ? $"{pontuacao} pts" : "—";

            // Badge de conclusão
            if (imgBadgeConcluido)
                imgBadgeConcluido.gameObject.SetActive(concluido);

            // Cor do nome
            if (txtNome)
                txtNome.color = concluido ? corNomeConcluido : corNomePendente;

            // Cor de fundo
            if (imgFundo && !bloqueado)
                imgFundo.color = concluido ? corFundoConcluido : corFundoPendente;

            // Estrelas
            AtualizarEstrelas(concluido, pontuacao);
        }

        private void AtualizarEstrelas(bool concluido, int pontuacao)
        {
            if (imgEstrelas == null || imgEstrelas.Length < 3) return;

            int estrelas = 0;
            if (concluido)
            {
                estrelas = pontuacao >= limiarTresEstrelas ? 3
                         : pontuacao >= limiarDuasEstrelas ? 2
                         : 1;
            }

            for (int i = 0; i < imgEstrelas.Length; i++)
            {
                Image img = imgEstrelas[i];
                if (img == null) continue;

                bool ativa = i < estrelas;
                if (spriteEstrelaCheio != null && spriteEstrelaVazio != null)
                    img.sprite = ativa ? spriteEstrelaCheio : spriteEstrelaVazio;

                img.color = ativa ? corEstrelaCheio : corEstrelaVazio;
            }
        }

        private void AtualizarEstatisticasExtras(DadosCenario dados)
        {
            if (txtTentativas != null)
                txtTentativas.text = dados != null && dados.tentativas > 0
                    ? $"{dados.tentativas}× jogado"
                    : "";

            if (txtMelhorTempo != null)
            {
                if (dados != null && dados.melhorTempo > 0f)
                {
                    string tempo = PlayerProgressManager.Instance?.FormatarTempo(dados.melhorTempo)
                                   ?? FormatarTempoLocal(dados.melhorTempo);
                    txtMelhorTempo.text = tempo;
                }
                else
                {
                    txtMelhorTempo.text = "";
                }
            }
        }

        // ─── Interação ────────────────────────────────────────────────────────────

        private void HandleClique()
        {
            if (_bloqueado) return;

            AudioManager.Instance?.TocarBotaoClick();
            OnCardClicado?.Invoke(cenario);

            if (_corAnim != null) StopCoroutine(_corAnim);
            _corAnim = StartCoroutine(AnimacaoClique());
        }

        // ─── Animações ────────────────────────────────────────────────────────────

        /// <summary>
        /// Chamado pelo EventTrigger do Unity (PointerEnter) para feedback de hover.
        /// Conectar via EventTrigger no Inspector ou via código de VR ray cast.
        /// </summary>
        public void OnHoverEnter()
        {
            if (_bloqueado) return;
            if (_corAnim != null) StopCoroutine(_corAnim);
            _corAnim = StartCoroutine(AnimarEscala(_escalaOriginal * escalaHover, duracaoAnim));
        }

        /// <summary>Chamado ao sair do hover (PointerExit ou VR ray cast saindo).</summary>
        public void OnHoverExit()
        {
            if (_corAnim != null) StopCoroutine(_corAnim);
            _corAnim = StartCoroutine(AnimarEscala(_escalaOriginal, duracaoAnim));
        }

        private IEnumerator AnimacaoClique()
        {
            // Encolhe rapidamente e depois volta ao tamanho original
            yield return AnimarEscala(_escalaOriginal * escalaClique, duracaoAnim * 0.5f);
            yield return AnimarEscala(_escalaOriginal, duracaoAnim * 0.5f);
        }

        private IEnumerator AnimarEscala(Vector3 destino, float duracao)
        {
            Vector3 inicio = transform.localScale;
            float   t      = 0f;

            while (t < duracao)
            {
                t += Time.unscaledDeltaTime;
                transform.localScale = Vector3.Lerp(inicio, destino,
                                       Mathf.SmoothStep(0f, 1f, t / duracao));
                yield return null;
            }

            transform.localScale = destino;
        }

        // ─── Helper local de formatação (fallback sem PlayerProgressManager) ─────

        private static string FormatarTempoLocal(float segundos)
        {
            int m = Mathf.FloorToInt(segundos / 60f);
            int s = Mathf.FloorToInt(segundos % 60f);
            return $"{m:00}:{s:00}";
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (imgEstrelas != null && imgEstrelas.Length != 3)
                Debug.LogWarning($"[ScenarioCardUI:{gameObject.name}] imgEstrelas deve ter exatamente 3 elementos.", this);

            if (limiarDuasEstrelas >= limiarTresEstrelas)
                Debug.LogWarning($"[ScenarioCardUI:{gameObject.name}] limiarDuasEstrelas deve ser menor que limiarTresEstrelas.", this);
        }
#endif
    }
}
