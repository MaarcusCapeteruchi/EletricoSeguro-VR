using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EletricoSeguro
{
    /// <summary>
    /// Cenários disponíveis no treinamento VR EletricoSeguro.
    /// </summary>
    public enum Scenario
    {
        MainMenu,
        NR10_EPI,
        InstalacaoEletrica,
        Resistores
    }

    /// <summary>
    /// Gerenciador central do treinamento VR EletricoSeguro.
    /// Controla fluxo de cenas, pontuação, progresso e estado global.
    /// Singleton persistente entre cenas.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        // ─── Singleton ────────────────────────────────────────────────────────────

        public static GameManager Instance { get; private set; }

        // ─── Configuração de cenas ────────────────────────────────────────────────

        [Header("Nomes das Cenas (Build Settings)")]
        [SerializeField] private string sceneMainMenu          = "MainMenu";
        [SerializeField] private string sceneNR10_EPI          = "NR10_EPI";
        [SerializeField] private string sceneInstalacaoEletrica = "InstalacaoEletrica";
        [SerializeField] private string sceneResistores        = "Resistores";

        // ─── Estado do jogador ────────────────────────────────────────────────────

        [Header("Progresso do Jogador")]
        [SerializeField] private int scoreNR10_EPI          = 0;
        [SerializeField] private int scoreInstalacaoEletrica = 0;
        [SerializeField] private int scoreResistores        = 0;

        private Dictionary<Scenario, bool> _completedScenarios = new Dictionary<Scenario, bool>
        {
            { Scenario.NR10_EPI,           false },
            { Scenario.InstalacaoEletrica, false },
            { Scenario.Resistores,         false }
        };

        // ─── Estado atual ─────────────────────────────────────────────────────────

        public Scenario CurrentScenario { get; private set; } = Scenario.MainMenu;
        public bool IsLoading           { get; private set; } = false;

        // ─── Eventos ──────────────────────────────────────────────────────────────

        public event System.Action<Scenario>      OnScenarioChanged;
        public event System.Action<Scenario, int> OnScoreUpdated;
        public event System.Action                OnAllScenariosCompleted;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("[GameManager] Inicializado — EletricoSeguro VR");
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        // ─── Navegação de cenas ───────────────────────────────────────────────────

        /// <summary>Carrega um cenário pelo enum.</summary>
        public void LoadScenario(Scenario scenario)
        {
            if (IsLoading) return;

            string sceneName = GetSceneName(scenario);
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogError($"[GameManager] Nome de cena não configurado para: {scenario}");
                return;
            }

            StartCoroutine(LoadSceneAsync(sceneName, scenario));
        }

        public void LoadMainMenu()    => LoadScenario(Scenario.MainMenu);
        public void LoadNR10_EPI()    => LoadScenario(Scenario.NR10_EPI);
        public void LoadInstalacao()  => LoadScenario(Scenario.InstalacaoEletrica);
        public void LoadResistores()  => LoadScenario(Scenario.Resistores);

        private IEnumerator LoadSceneAsync(string sceneName, Scenario scenario)
        {
            IsLoading = true;
            Debug.Log($"[GameManager] Carregando cena: {sceneName}");

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;

            while (op.progress < 0.9f)
                yield return null;

            op.allowSceneActivation = true;
            CurrentScenario = scenario;
            IsLoading = false;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Debug.Log($"[GameManager] Cena carregada: {scene.name}");
            OnScenarioChanged?.Invoke(CurrentScenario);
        }

        // ─── Pontuação ────────────────────────────────────────────────────────────

        /// <summary>Adiciona pontos ao cenário atual.</summary>
        public void AddScore(int points)
        {
            if (points <= 0) return;

            switch (CurrentScenario)
            {
                case Scenario.NR10_EPI:
                    scoreNR10_EPI += points;
                    break;
                case Scenario.InstalacaoEletrica:
                    scoreInstalacaoEletrica += points;
                    break;
                case Scenario.Resistores:
                    scoreResistores += points;
                    break;
                default:
                    return;
            }

            Debug.Log($"[GameManager] +{points} pts em {CurrentScenario}. Total: {GetScore(CurrentScenario)}");
            OnScoreUpdated?.Invoke(CurrentScenario, GetScore(CurrentScenario));
        }

        /// <summary>Retorna a pontuação de um cenário específico.</summary>
        public int GetScore(Scenario scenario)
        {
            return scenario switch
            {
                Scenario.NR10_EPI           => scoreNR10_EPI,
                Scenario.InstalacaoEletrica => scoreInstalacaoEletrica,
                Scenario.Resistores         => scoreResistores,
                _                           => 0
            };
        }

        /// <summary>Pontuação total somada de todos os cenários.</summary>
        public int GetTotalScore() =>
            scoreNR10_EPI + scoreInstalacaoEletrica + scoreResistores;

        // ─── Conclusão de cenários ────────────────────────────────────────────────

        /// <summary>Marca o cenário atual como concluído.</summary>
        public void CompleteCurrentScenario()
        {
            if (CurrentScenario == Scenario.MainMenu) return;

            _completedScenarios[CurrentScenario] = true;
            Debug.Log($"[GameManager] Cenário concluído: {CurrentScenario}");

            if (AllScenariosCompleted())
            {
                Debug.Log("[GameManager] Todos os cenários concluídos!");
                OnAllScenariosCompleted?.Invoke();
            }
        }

        public bool IsScenarioCompleted(Scenario scenario) =>
            _completedScenarios.TryGetValue(scenario, out bool done) && done;

        public bool AllScenariosCompleted() =>
            _completedScenarios[Scenario.NR10_EPI]           &&
            _completedScenarios[Scenario.InstalacaoEletrica] &&
            _completedScenarios[Scenario.Resistores];

        // ─── Reset ────────────────────────────────────────────────────────────────

        /// <summary>Reinicia todo o progresso do jogador.</summary>
        public void ResetProgress()
        {
            scoreNR10_EPI          = 0;
            scoreInstalacaoEletrica = 0;
            scoreResistores        = 0;

            _completedScenarios[Scenario.NR10_EPI]           = false;
            _completedScenarios[Scenario.InstalacaoEletrica] = false;
            _completedScenarios[Scenario.Resistores]         = false;

            Debug.Log("[GameManager] Progresso resetado.");
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private string GetSceneName(Scenario scenario)
        {
            return scenario switch
            {
                Scenario.MainMenu           => sceneMainMenu,
                Scenario.NR10_EPI           => sceneNR10_EPI,
                Scenario.InstalacaoEletrica => sceneInstalacaoEletrica,
                Scenario.Resistores         => sceneResistores,
                _                           => string.Empty
            };
        }

        // ─── Debug (Editor) ───────────────────────────────────────────────────────

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void PrintStatus()
        {
            Debug.Log(
                $"[GameManager] Status:\n" +
                $"  Cena atual : {CurrentScenario}\n" +
                $"  NR-10/EPI  : {scoreNR10_EPI} pts | Concluído: {IsScenarioCompleted(Scenario.NR10_EPI)}\n" +
                $"  Instalação : {scoreInstalacaoEletrica} pts | Concluído: {IsScenarioCompleted(Scenario.InstalacaoEletrica)}\n" +
                $"  Resistores : {scoreResistores} pts | Concluído: {IsScenarioCompleted(Scenario.Resistores)}\n" +
                $"  Total      : {GetTotalScore()} pts"
            );
        }
    }
}
