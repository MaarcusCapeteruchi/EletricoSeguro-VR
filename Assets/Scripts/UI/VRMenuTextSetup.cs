using UnityEngine;
using TMPro;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// Aplica as configurações tipográficas do MainMenu VR em todos os textos
    /// de título, subtítulo, nomes e descrições dos cards.
    ///
    /// Hierarquia esperada na cena:
    ///   [MenuRoot]
    ///     ├─ TxtTitulo          → "Eletricista Seguro"  (72, Bold)
    ///     ├─ TxtSubtitulo       → "Selecione um módulo…" (32)
    ///     ├─ Card_NR10
    ///     │   ├─ TxtNome        → "NR-10 / EPI"         (48, Bold)
    ///     │   └─ TxtDescricao   → descrição curta        (28, máx 2 linhas)
    ///     ├─ Card_Instalacao
    ///     │   ├─ TxtNome        → "Instalação Elétrica"  (48, Bold)
    ///     │   └─ TxtDescricao   → ...
    ///     └─ Card_Resistores
    ///         ├─ TxtNome        → "Resistores"           (48, Bold)
    ///         └─ TxtDescricao   → ...
    ///
    /// O método AplicarConfiguracoes() é chamado no Start() e também pode ser
    /// acionado via Context Menu no Editor para preview em tempo de edição.
    /// </summary>
    [AddComponentMenu("EletricoSeguro/UI/VR Menu Text Setup")]
    public class VRMenuTextSetup : MonoBehaviour
    {
        // ─── Título e subtítulo ───────────────────────────────────────────────────

        [Header("Título Principal")]
        [SerializeField] private TMP_Text txtTitulo;

        [Tooltip("Conteúdo do título. Deixe vazio para não alterar o texto existente.")]
        [SerializeField] private string conteudoTitulo = "Eletricista Seguro";

        [Header("Subtítulo")]
        [SerializeField] private TMP_Text txtSubtitulo;

        [Tooltip("Conteúdo do subtítulo. Deixe vazio para não alterar o texto existente.")]
        [SerializeField] private string conteudoSubtitulo = "Selecione um módulo para iniciar";

        // ─── Card NR-10 / EPI ─────────────────────────────────────────────────────

        [Header("Card NR-10 / EPI (azul)")]
        [SerializeField] private TMP_Text txtNomeNR10;
        [SerializeField] private TMP_Text txtDescricaoNR10;

        // ─── Card Instalação Elétrica ─────────────────────────────────────────────

        [Header("Card Instalação Elétrica (laranja)")]
        [SerializeField] private TMP_Text txtNomeInstalacao;
        [SerializeField] private TMP_Text txtDescricaoInstalacao;

        // ─── Card Resistores ──────────────────────────────────────────────────────

        [Header("Card Resistores (verde)")]
        [SerializeField] private TMP_Text txtNomeResistores;
        [SerializeField] private TMP_Text txtDescricaoResistores;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Start()
        {
            AplicarConfiguracoes();
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Aplica todas as configurações tipográficas.
        /// Pode ser chamado via Context Menu no Editor para preview.
        /// </summary>
        [ContextMenu("Aplicar Configurações de Texto")]
        public void AplicarConfiguracoes()
        {
            // Título: 72, Bold
            ConfigurarCabecalho(txtTitulo, conteudoTitulo, fontSize: 72f, FontStyles.Bold);

            // Subtítulo: 32, Normal
            ConfigurarCabecalho(txtSubtitulo, conteudoSubtitulo, fontSize: 32f, FontStyles.Normal);

            // Nomes dos cards: 48, Bold
            ConfigurarNomeCard(txtNomeNR10);
            ConfigurarNomeCard(txtNomeInstalacao);
            ConfigurarNomeCard(txtNomeResistores);

            // Descrições dos cards: 28, máximo 2 linhas, Ellipsis
            ConfigurarDescricaoCard(txtDescricaoNR10);
            ConfigurarDescricaoCard(txtDescricaoInstalacao);
            ConfigurarDescricaoCard(txtDescricaoResistores);
        }

        // ─── Helpers internos ─────────────────────────────────────────────────────

        private static void ConfigurarCabecalho(TMP_Text txt, string conteudo, float fontSize, FontStyles estilo)
        {
            if (txt == null) return;

            txt.fontSize  = fontSize;
            txt.fontStyle = estilo;

            // Só sobrescreve o conteúdo se um valor foi fornecido
            if (!string.IsNullOrEmpty(conteudo))
                txt.text = conteudo;
        }

        private static void ConfigurarNomeCard(TMP_Text txt)
        {
            if (txt == null) return;

            txt.fontSize  = 48f;
            txt.fontStyle = FontStyles.Bold;
            // Nomes são definidos pelos dados do GameManager/ScenarioCardUI — não alteramos o .text aqui
        }

        private static void ConfigurarDescricaoCard(TMP_Text txt)
        {
            if (txt == null) return;

            txt.fontSize      = 28f;
            txt.fontStyle     = FontStyles.Normal;
            txt.maxVisibleLines = 2;
            txt.overflowMode  = TextOverflowModes.Ellipsis;
            // enableWordWrapping já deve ser true no componente; garantir aqui:
            txt.enableWordWrapping = true;
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Preview automático toda vez que o Inspector muda (somente em edit mode)
            if (!Application.isPlaying)
                AplicarConfiguracoes();
        }
#endif
    }
}
