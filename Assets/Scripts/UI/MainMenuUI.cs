using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// Controller principal da cena MainMenu do EletricoSeguro VR.
    ///
    /// Complementa o UIManager cobrindo o que ele não oferece:
    ///   - Navegação via SceneLoader (fade + tela de loading em vez de LoadSceneAsync direto)
    ///   - Sincronização com PlayerProgressManager (tentativas, melhor tempo, melhor score, data)
    ///   - Saudação personalizada ao jogador pelo nome salvo
    ///   - Painel "Eletricista Completo" ao concluir os 3 cenários
    ///   - Reset de progresso com confirmação em dois passos
    ///   - Botão de conquistas que abre ConquistasUI
    ///   - Exibição de estatísticas detalhadas no painel de detalhe do cenário
    ///
    /// Relação com UIManager:
    ///   Ambos os componentes coexistem no mesmo GameObject da cena MainMenu.
    ///   UIManager controla qual painel está visível.
    ///   MainMenuUI alimenta os campos de dados e orquestra navegação/eventos de sistema.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        // ─── Referências ao UIManager ─────────────────────────────────────────────

        [Header("UIManager (mesmo GameObject)")]
        [SerializeField] private UIManager uiManager;

        // ─── Saudação ao jogador ──────────────────────────────────────────────────

        [Header("Saudação")]
        [Tooltip("Texto 'Bem-vindo, [Nome]!' exibido no menu principal")]
        [SerializeField] private TMP_Text txtSaudacao;

        [Tooltip("Texto de última sessão — 'Última sessão: 15/03/2026'")]
        [SerializeField] private TMP_Text txtUltimaVisita;

        // ─── Estatísticas detalhadas no painel de detalhe de cenário ─────────────

        [Header("Detalhe do Cenário — Estatísticas (PlayerProgressManager)")]
        [Tooltip("Número de tentativas no cenário exibido")]
        [SerializeField] private TMP_Text txtTentativas;

        [Tooltip("Melhor tempo no cenário exibido")]
        [SerializeField] private TMP_Text txtMelhorTempo;

        [Tooltip("Melhor pontuação no cenário exibido (fonte: PlayerProgressManager)")]
        [SerializeField] private TMP_Text txtMelhorScore;

        [Tooltip("Data da última conclusão")]
        [SerializeField] private TMP_Text txtDataConclusao;

        // ─── Painel 'Eletricista Completo' ────────────────────────────────────────

        [Header("Painel Conclusão Geral")]
        [SerializeField] private GameObject painelConcluso;
        [SerializeField] private TMP_Text   txtConcluso;
        [SerializeField] private TMP_Text   txtPontuacaoFinal;
        [SerializeField] private Button     btnFecharConcluso;
        [SerializeField] private ParticleSystem particulasCelebracao;

        // ─── Painel de confirmação de reset ───────────────────────────────────────

        [Header("Painel Confirmar Reset")]
        [SerializeField] private GameObject painelConfirmacaoReset;
        [SerializeField] private TMP_Text   txtAvisoReset;
        [SerializeField] private Button     btnConfirmarReset;
        [SerializeField] private Button     btnCancelarReset;

        // ─── Botões extras (não cobertos pelo UIManager) ──────────────────────────

        [Header("Botões Extras")]
        [Tooltip("Abre o painel de conquistas (ConquistasUI)")]
        [SerializeField] private Button btnConquistas;

        [Tooltip("Abre o painel de confirmação de reset")]
        [SerializeField] private Button btnResetarProgresso;

        // ─── ConquistasUI ─────────────────────────────────────────────────────────

        [Header("Conquistas")]
        [SerializeField] private ConquistasUI conquistasUI;

        // ─── Animação de entrada VR ───────────────────────────────────────────────

        [Header("Animação de Entrada")]
        [Tooltip("Canvas World Space do menu — reposicionado para a câmera VR ao iniciar")]
        [SerializeField] private Canvas canvasWorldSpace;

        [Tooltip("Câmera principal do VR (XR Camera). Se null, usa Camera.main.")]
        [SerializeField] private Camera cameraVR;

        [Tooltip("Distância do canvas em relação à câmera (metros)")]
        [SerializeField] private float distanciaCanvas = 2f;

        [Tooltip("Tempo de delay antes de exibir o menu (aguarda XR inicializar)")]
        [SerializeField, Range(0f, 3f)] private float delayEntrada = 0.8f;

        // ─── Estado interno ───────────────────────────────────────────────────────

        // Cenário selecionado — espelha o do UIManager para alimentar os stats PPM
        private Scenario _cenarioSelecionado = Scenario.NR10_EPI;

        // true após exibir o painel de conclusão geral nesta sessão
        private bool _conclusaoExibida = false;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            if (uiManager == null)
                uiManager = GetComponent<UIManager>();

            SetPainel(painelConcluso,          false);
            SetPainel(painelConfirmacaoReset,  false);
        }

        private void Start()
        {
            RegistrarBotoes();
            RegistrarEventos();
            StartCoroutine(InicializarComDelay());
        }

        private void OnDestroy()
        {
            DesregistrarEventos();
        }

        // ─── Inicialização ────────────────────────────────────────────────────────

        private IEnumerator InicializarComDelay()
        {
            // Aguarda XR Rig estabilizar antes de posicionar o canvas
            yield return new WaitForSeconds(delayEntrada);

            PosicionarCanvasVR();
            SincronizarPlayerProgress();
            AtualizarSaudacao();
            VerificarConclusaoGeral();

            AudioManager.Instance?.TocarMusica(null);
        }

        /// <summary>
        /// Posiciona o World Space Canvas à frente da câmera VR,
        /// com altura e orientação ajustadas ao headset.
        /// </summary>
        private void PosicionarCanvasVR()
        {
            if (canvasWorldSpace == null) return;

            Camera cam = cameraVR != null ? cameraVR : Camera.main;
            if (cam == null) return;

            // Projeta à frente da câmera desconsiderando inclinação vertical
            Vector3 direcaoHorizontal = cam.transform.forward;
            direcaoHorizontal.y = 0f;

            if (direcaoHorizontal.sqrMagnitude < 0.001f)
                direcaoHorizontal = Vector3.forward;
            else
                direcaoHorizontal.Normalize();

            canvasWorldSpace.transform.position = cam.transform.position
                                                + direcaoHorizontal * distanciaCanvas;

            // Canvas sempre encarando o jogador
            canvasWorldSpace.transform.rotation = Quaternion.LookRotation(
                canvasWorldSpace.transform.position - cam.transform.position);
        }

        // ─── Sincronização com PlayerProgressManager ──────────────────────────────

        /// <summary>
        /// Captura dados do GameManager para o PlayerProgressManager (caso o jogador
        /// venha de uma sessão recém-concluída) e atualiza toda a UI.
        /// </summary>
        private void SincronizarPlayerProgress()
        {
            PlayerProgressManager ppm = PlayerProgressManager.Instance;
            if (ppm == null) return;

            // Persiste resultado da sessão anterior se existir
            ppm.CapturarDoGameManager();
        }

        private void AtualizarSaudacao()
        {
            if (txtSaudacao == null && txtUltimaVisita == null) return;

            PlayerProgressManager ppm = PlayerProgressManager.Instance;
            string nome = ppm?.Dados?.nomeJogador ?? "Aluno";

            if (txtSaudacao != null)
                txtSaudacao.text = $"Bem-vindo de volta, {nome}!";

            if (txtUltimaVisita != null)
            {
                string ultima = ppm?.Dados?.dataUltimoAcesso ?? "";
                if (!string.IsNullOrEmpty(ultima)
                    && System.DateTime.TryParse(ultima, out System.DateTime dt))
                    txtUltimaVisita.text = $"Última sessão: {dt:dd/MM/yyyy}";
                else
                    txtUltimaVisita.text = "Primeira visita — bem-vindo!";
            }
        }

        // ─── Registro de botões ───────────────────────────────────────────────────

        private void RegistrarBotoes()
        {
            btnConquistas?        .onClick.AddListener(AbrirConquistas);
            btnResetarProgresso?  .onClick.AddListener(AbrirConfirmacaoReset);
            btnConfirmarReset?    .onClick.AddListener(ExecutarReset);
            btnCancelarReset?     .onClick.AddListener(FecharConfirmacaoReset);
            btnFecharConcluso?    .onClick.AddListener(FecharPainelConcluso);
        }

        // ─── Registro de eventos ──────────────────────────────────────────────────

        private void RegistrarEventos()
        {
            if (PlayerProgressManager.Instance != null)
            {
                PlayerProgressManager.Instance.OnProgressoCarregado    += HandleProgressoCarregado;
                PlayerProgressManager.Instance.OnConquistaDesbloqueada += HandleConquistaDesbloqueada;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnAllScenariosCompleted += HandleTodosConcluidos;
            }
        }

        private void DesregistrarEventos()
        {
            if (PlayerProgressManager.Instance != null)
            {
                PlayerProgressManager.Instance.OnProgressoCarregado    -= HandleProgressoCarregado;
                PlayerProgressManager.Instance.OnConquistaDesbloqueada -= HandleConquistaDesbloqueada;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnAllScenariosCompleted -= HandleTodosConcluidos;
            }
        }

        // ─── API pública — Navegação via SceneLoader ──────────────────────────────

        /// <summary>Carrega o cenário NR-10/EPI com fade e tela de loading.</summary>
        public void IrParaNR10()
        {
            if (SceneLoader.Instance == null) { GameManager.Instance?.LoadNR10_EPI(); return; }
            SceneLoader.Instance.CarregarNR10();
        }

        /// <summary>Carrega o cenário de Instalação Elétrica.</summary>
        public void IrParaInstalacao()
        {
            if (SceneLoader.Instance == null) { GameManager.Instance?.LoadInstalacao(); return; }
            SceneLoader.Instance.CarregarInstalacao();
        }

        /// <summary>Carrega o cenário de Resistores.</summary>
        public void IrParaResistores()
        {
            if (SceneLoader.Instance == null) { GameManager.Instance?.LoadResistores(); return; }
            SceneLoader.Instance.CarregarResistores();
        }

        // ─── API pública — Painel de detalhe ─────────────────────────────────────

        /// <summary>
        /// Chamado pelo UIManager (ou por botões de card) ao abrir o detalhe de um cenário.
        /// Popula os campos de estatísticas extras do PlayerProgressManager.
        /// </summary>
        public void ExibirEstatisticasCenario(Scenario cenario)
        {
            _cenarioSelecionado = cenario;

            PlayerProgressManager ppm = PlayerProgressManager.Instance;
            DadosCenario dados = ppm?.GetDadosCenario(cenario);

            if (txtTentativas != null)
                txtTentativas.text = dados != null
                    ? $"Tentativas: {dados.tentativas}"
                    : "Tentativas: —";

            if (txtMelhorTempo != null)
                txtMelhorTempo.text = dados != null && dados.melhorTempo > 0f
                    ? $"Melhor tempo: {ppm.FormatarTempo(dados.melhorTempo)}"
                    : "Melhor tempo: —";

            if (txtMelhorScore != null)
                txtMelhorScore.text = dados != null
                    ? $"Melhor score: {dados.melhorPontuacao} pts"
                    : "Melhor score: —";

            if (txtDataConclusao != null)
            {
                string data = dados?.dataConlusao ?? "";
                if (!string.IsNullOrEmpty(data)
                    && System.DateTime.TryParse(data, out System.DateTime dt))
                    txtDataConclusao.text = $"Concluído em: {dt:dd/MM/yyyy}";
                else
                    txtDataConclusao.text = dados?.concluido == true ? "Concluído" : "Não concluído";
            }
        }

        // ─── Conquistas ───────────────────────────────────────────────────────────

        public void AbrirConquistas()
        {
            if (conquistasUI != null)
            {
                conquistasUI.AbrirPainel();
                AudioManager.Instance?.TocarPainelAbrir();
            }
            else
            {
                Debug.LogWarning("[MainMenuUI] ConquistasUI não atribuído.");
            }
        }

        // ─── Painel 'Eletricista Completo' ────────────────────────────────────────

        private void VerificarConclusaoGeral()
        {
            if (_conclusaoExibida) return;

            bool ppmConcluso = PlayerProgressManager.Instance?.TodosCenariosCompletos() ?? false;
            bool gmConcluso  = GameManager.Instance?.AllScenariosCompleted() ?? false;

            if (ppmConcluso || gmConcluso)
                StartCoroutine(ExibirConclusaoComDelay(1.2f));
        }

        private IEnumerator ExibirConclusaoComDelay(float apos)
        {
            yield return new WaitForSeconds(apos);
            ExibirPainelConcluso();
        }

        private void ExibirPainelConcluso()
        {
            _conclusaoExibida = true;
            SetPainel(painelConcluso, true);

            if (txtConcluso != null)
                txtConcluso.text =
                    "Parabéns!\nVocê completou todos os cenários de treinamento\n" +
                    "e está pronto para trabalhar com segurança elétrica.";

            int total = PlayerProgressManager.Instance?.PontuacaoTotal()
                      ?? GameManager.Instance?.GetTotalScore()
                      ?? 0;

            if (txtPontuacaoFinal != null)
                txtPontuacaoFinal.text = $"Pontuação total: {total} pts";

            particulasCelebracao?.Play();
            AudioManager.Instance?.TocarSucesso();
        }

        private void FecharPainelConcluso()
        {
            SetPainel(painelConcluso, false);
            particulasCelebracao?.Stop();
        }

        // ─── Reset de progresso com confirmação ───────────────────────────────────

        private void AbrirConfirmacaoReset()
        {
            SetPainel(painelConfirmacaoReset, true);

            if (txtAvisoReset != null)
                txtAvisoReset.text =
                    "Tem certeza?\nTodo o progresso, pontuações e conquistas serão perdidos.\n" +
                    "Esta ação não pode ser desfeita.";

            AudioManager.Instance?.TocarBotaoClick();
        }

        private void FecharConfirmacaoReset()
        {
            SetPainel(painelConfirmacaoReset, false);
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void ExecutarReset()
        {
            PlayerProgressManager.Instance?.ResetarProgresso(confirmar: true);
            SetPainel(painelConfirmacaoReset, false);
            _conclusaoExibida = false;

            // Recarrega a UI depois do reset
            AtualizarSaudacao();
            uiManager?.AbrirMenuPrincipal();

            AudioManager.Instance?.TocarBotaoClick();
            Debug.Log("[MainMenuUI] Progresso resetado pelo jogador.");
        }

        // ─── Handlers de eventos ──────────────────────────────────────────────────

        private void HandleProgressoCarregado()
        {
            AtualizarSaudacao();
            VerificarConclusaoGeral();
        }

        private void HandleConquistaDesbloqueada(string id)
        {
            // PlayerProgressManager já chama HUDManager.ExibirConquista — sem ação extra.
        }

        private void HandleTodosConcluidos()
        {
            if (!_conclusaoExibida)
                StartCoroutine(ExibirConclusaoComDelay(0.5f));
        }

        // ─── Helper ───────────────────────────────────────────────────────────────

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (uiManager == null)
                uiManager = GetComponent<UIManager>();
        }
#endif
    }
}
