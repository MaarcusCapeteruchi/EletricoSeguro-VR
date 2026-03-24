using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// Gerencia toda a interface do menu principal do EletricoSeguro VR.
    ///
    /// Responsabilidades:
    ///   - Exibir/ocultar painéis (menu, detalhes de cenário, configurações, créditos)
    ///   - Mostrar progresso e pontuação de cada cenário
    ///   - Reagir a eventos do GameManager
    ///   - Controlar feedback visual de seleção de cenário
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        // ─── Painéis principais ───────────────────────────────────────────────────

        [Header("Painéis")]
        [SerializeField] private GameObject painelMenuPrincipal;
        [SerializeField] private GameObject painelDetalheCenario;
        [SerializeField] private GameObject painelConfiguracoes;
        [SerializeField] private GameObject painelCreditos;
        [SerializeField] private GameObject painelCarregando;

        // ─── Menu Principal ───────────────────────────────────────────────────────

        [Header("Menu Principal — Botões")]
        [SerializeField] private Button btnNR10_EPI;
        [SerializeField] private Button btnInstalacaoEletrica;
        [SerializeField] private Button btnResistores;
        [SerializeField] private Button btnConfiguracoes;
        [SerializeField] private Button btnCreditos;
        [SerializeField] private Button btnSair;

        [Header("Menu Principal — Textos")]
        [SerializeField] private TMP_Text txtTitulo;
        [SerializeField] private TMP_Text txtSubtitulo;
        [SerializeField] private TMP_Text txtPontuacaoTotal;
        [SerializeField] private TMP_Text txtProgressoGeral;

        // ─── Cards de cenário no menu ─────────────────────────────────────────────

        [Header("Cards dos Cenários")]
        [SerializeField] private ScenarioCardUI cardNR10;
        [SerializeField] private ScenarioCardUI cardInstalacao;
        [SerializeField] private ScenarioCardUI cardResistores;

        // ─── Painel de detalhe de cenário ─────────────────────────────────────────

        [Header("Detalhe do Cenário")]
        [SerializeField] private TMP_Text txtNomeCenario;
        [SerializeField] private TMP_Text txtDescricaoCenario;
        [SerializeField] private TMP_Text txtPontuacaoCenario;
        [SerializeField] private Image    imgIconeCenario;
        [SerializeField] private Image    imgStatusConcluido;
        [SerializeField] private Button   btnIniciarCenario;
        [SerializeField] private Button   btnFecharDetalhe;
        [SerializeField] private Sprite   spriteConcluidoSim;
        [SerializeField] private Sprite   spriteConcluidoNao;

        // ─── Painel de carregamento ───────────────────────────────────────────────

        [Header("Carregando")]
        [SerializeField] private TMP_Text   txtCarregando;
        [SerializeField] private Slider     barraProgresso;
        [SerializeField] private Image      imgIconeCarregando;

        // ─── Painel de configurações ──────────────────────────────────────────────

        [Header("Configurações")]
        [SerializeField] private Slider  sliderVolume;
        [SerializeField] private Toggle  toggleConfortMode;
        [SerializeField] private Toggle  toggleSubtitulos;
        [SerializeField] private Button  btnSalvarConfig;
        [SerializeField] private Button  btnFecharConfig;

        // ─── Estado interno ───────────────────────────────────────────────────────

        private Scenario _cenarioSelecionado;
        private Coroutine _animacaoCarregando;

        // ─── Dados estáticos dos cenários ─────────────────────────────────────────

        private static readonly string[] NomesCenarios =
        {
            "",                         // MainMenu (índice 0, não usado)
            "NR-10 / EPI",
            "Instalação Elétrica",
            "Resistores"
        };

        private static readonly string[] DescricoesCenarios =
        {
            "",
            "Aprenda a identificar, verificar e utilizar corretamente os Equipamentos de Proteção Individual exigidos pela norma NR-10.",
            "Realize uma instalação elétrica segura: desligamento do disjuntor, verificação de ausência de tensão e conexão correta dos condutores.",
            "Leia o código de cores de resistores, utilize o multímetro virtual e monte circuitos em série, paralelo e misto."
        };

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            RegistrarBotoes();
        }

        private void Start()
        {
            RegistrarEventosGameManager();
            AbrirMenuPrincipal();
            AtualizarPontuacaoTotal();
            AtualizarCardsStatus();
        }

        private void OnDestroy()
        {
            DesregistrarEventosGameManager();
        }

        // ─── Registro de eventos ──────────────────────────────────────────────────

        private void RegistrarEventosGameManager()
        {
            if (GameManager.Instance == null) return;
            GameManager.Instance.OnScoreUpdated          += HandleScoreUpdated;
            GameManager.Instance.OnAllScenariosCompleted += HandleAllCompleted;
        }

        private void DesregistrarEventosGameManager()
        {
            if (GameManager.Instance == null) return;
            GameManager.Instance.OnScoreUpdated          -= HandleScoreUpdated;
            GameManager.Instance.OnAllScenariosCompleted -= HandleAllCompleted;
        }

        private void RegistrarBotoes()
        {
            btnNR10_EPI?          .onClick.AddListener(() => AbrirDetalheCenario(Scenario.NR10_EPI));
            btnInstalacaoEletrica?.onClick.AddListener(() => AbrirDetalheCenario(Scenario.InstalacaoEletrica));
            btnResistores?        .onClick.AddListener(() => AbrirDetalheCenario(Scenario.Resistores));
            btnConfiguracoes?     .onClick.AddListener(AbrirConfiguracoes);
            btnCreditos?          .onClick.AddListener(AbrirCreditos);
            btnSair?              .onClick.AddListener(SairAplicacao);

            btnIniciarCenario?.onClick.AddListener(IniciarCenarioSelecionado);
            btnFecharDetalhe? .onClick.AddListener(FecharDetalheCenario);
            btnFecharConfig?  .onClick.AddListener(FecharConfiguracoes);
            btnSalvarConfig?  .onClick.AddListener(SalvarConfiguracoes);
        }

        // ─── Navegação entre painéis ──────────────────────────────────────────────

        public void AbrirMenuPrincipal()
        {
            SetPainel(painelMenuPrincipal,    true);
            SetPainel(painelDetalheCenario,   false);
            SetPainel(painelConfiguracoes,    false);
            SetPainel(painelCreditos,         false);
            SetPainel(painelCarregando,       false);
        }

        public void AbrirDetalheCenario(Scenario cenario)
        {
            _cenarioSelecionado = cenario;

            int idx = (int)cenario;
            if (txtNomeCenario)      txtNomeCenario.text      = NomesCenarios[idx];
            if (txtDescricaoCenario) txtDescricaoCenario.text = DescricoesCenarios[idx];

            int pontos    = GameManager.Instance?.GetScore(cenario) ?? 0;
            bool concluido = GameManager.Instance?.IsScenarioCompleted(cenario) ?? false;

            if (txtPontuacaoCenario) txtPontuacaoCenario.text = $"Pontuação: {pontos} pts";
            if (imgStatusConcluido)  imgStatusConcluido.sprite = concluido ? spriteConcluidoSim : spriteConcluidoNao;
            if (btnIniciarCenario)   btnIniciarCenario.GetComponentInChildren<TMP_Text>().text =
                                         concluido ? "Jogar Novamente" : "Iniciar";

            SetPainel(painelDetalheCenario, true);
            SetPainel(painelMenuPrincipal,  false);
        }

        public void FecharDetalheCenario() => AbrirMenuPrincipal();

        public void AbrirConfiguracoes()
        {
            CarregarConfiguracoes();
            SetPainel(painelConfiguracoes,   true);
            SetPainel(painelMenuPrincipal,   false);
        }

        public void FecharConfiguracoes() => AbrirMenuPrincipal();

        public void AbrirCreditos()
        {
            SetPainel(painelCreditos,        true);
            SetPainel(painelMenuPrincipal,   false);
        }

        public void FecharCreditos() => AbrirMenuPrincipal();

        // ─── Iniciar cenário ──────────────────────────────────────────────────────

        private void IniciarCenarioSelecionado()
        {
            if (GameManager.Instance == null) return;

            ExibirCarregando(_cenarioSelecionado);
            GameManager.Instance.LoadScenario(_cenarioSelecionado);
        }

        // ─── Tela de carregamento ─────────────────────────────────────────────────

        private void ExibirCarregando(Scenario cenario)
        {
            SetPainel(painelCarregando,     true);
            SetPainel(painelDetalheCenario, false);
            SetPainel(painelMenuPrincipal,  false);

            int idx = (int)cenario;
            if (txtCarregando) txtCarregando.text = $"Carregando {NomesCenarios[idx]}...";
            if (barraProgresso) barraProgresso.value = 0f;

            if (_animacaoCarregando != null) StopCoroutine(_animacaoCarregando);
            _animacaoCarregando = StartCoroutine(AnimarBarraProgresso());
        }

        private IEnumerator AnimarBarraProgresso()
        {
            float progresso = 0f;
            while (progresso < 0.9f)
            {
                progresso += Time.deltaTime * 0.4f;
                if (barraProgresso) barraProgresso.value = progresso;
                yield return null;
            }
        }

        // ─── Pontuação e status ───────────────────────────────────────────────────

        private void AtualizarPontuacaoTotal()
        {
            if (txtPontuacaoTotal == null || GameManager.Instance == null) return;
            txtPontuacaoTotal.text = $"Total: {GameManager.Instance.GetTotalScore()} pts";
        }

        private void AtualizarProgressoGeral()
        {
            if (txtProgressoGeral == null || GameManager.Instance == null) return;

            int concluidos = 0;
            if (GameManager.Instance.IsScenarioCompleted(Scenario.NR10_EPI))           concluidos++;
            if (GameManager.Instance.IsScenarioCompleted(Scenario.InstalacaoEletrica)) concluidos++;
            if (GameManager.Instance.IsScenarioCompleted(Scenario.Resistores))         concluidos++;

            txtProgressoGeral.text = $"Progresso: {concluidos}/3 cenários concluídos";
        }

        private void AtualizarCardsStatus()
        {
            if (GameManager.Instance == null) return;

            AtualizarCard(cardNR10,        Scenario.NR10_EPI);
            AtualizarCard(cardInstalacao,  Scenario.InstalacaoEletrica);
            AtualizarCard(cardResistores,  Scenario.Resistores);
        }

        private void AtualizarCard(ScenarioCardUI card, Scenario cenario)
        {
            if (card == null) return;
            card.SetStatus(
                GameManager.Instance.IsScenarioCompleted(cenario),
                GameManager.Instance.GetScore(cenario)
            );
        }

        // ─── Configurações ────────────────────────────────────────────────────────

        private void CarregarConfiguracoes()
        {
            if (sliderVolume)      sliderVolume.value      = PlayerPrefs.GetFloat("volume",        0.8f);
            if (toggleConfortMode) toggleConfortMode.isOn  = PlayerPrefs.GetInt("confort_mode",    1) == 1;
            if (toggleSubtitulos)  toggleSubtitulos.isOn   = PlayerPrefs.GetInt("subtitulos",      1) == 1;
        }

        private void SalvarConfiguracoes()
        {
            if (sliderVolume)      PlayerPrefs.SetFloat("volume",        sliderVolume.value);
            if (toggleConfortMode) PlayerPrefs.SetInt("confort_mode",    toggleConfortMode.isOn ? 1 : 0);
            if (toggleSubtitulos)  PlayerPrefs.SetInt("subtitulos",      toggleSubtitulos.isOn  ? 1 : 0);
            PlayerPrefs.Save();

            AplicarConfiguracoes();
            FecharConfiguracoes();
        }

        private void AplicarConfiguracoes()
        {
            if (sliderVolume)
                AudioListener.volume = sliderVolume.value;
        }

        // ─── Sair ─────────────────────────────────────────────────────────────────

        private void SairAplicacao()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ─── Handlers de eventos do GameManager ──────────────────────────────────

        private void HandleScoreUpdated(Scenario cenario, int novaPontuacao)
        {
            AtualizarPontuacaoTotal();
            AtualizarProgressoGeral();
            AtualizarCardsStatus();
        }

        private void HandleAllCompleted()
        {
            AtualizarProgressoGeral();
            if (txtProgressoGeral)
                txtProgressoGeral.text = "Parabéns! Todos os cenários concluídos!";
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
