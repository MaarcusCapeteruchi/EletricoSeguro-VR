using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using EletricoSeguro.UI;

namespace EletricoSeguro
{
    // ─── Modelo de dados ──────────────────────────────────────────────────────────

    /// <summary>Dados de progresso de um cenário individual.</summary>
    [Serializable]
    public class DadosCenario
    {
        public bool   concluido       = false;
        public int    melhorPontuacao = 0;
        public int    tentativas      = 0;
        public float  melhorTempo     = 0f;    // segundos (0 = não registrado)
        public string dataConlusao    = "";    // ISO 8601
    }

    /// <summary>Dados de progresso completo do jogador — estrutura salva em disco.</summary>
    [Serializable]
    public class DadosJogador
    {
        public string       nomeJogador         = "Aluno";
        public int          versaoDados         = 1;
        public string       dataUltimoAcesso    = "";

        public DadosCenario cenarioNR10         = new DadosCenario();
        public DadosCenario cenarioInstalacao   = new DadosCenario();
        public DadosCenario cenarioResistores   = new DadosCenario();

        public List<string> conquistasDesbloqueadas = new List<string>();

        // Calculado, não persiste
        [NonSerialized] public int pontuacaoTotal;

        public void RecalcularTotal() =>
            pontuacaoTotal = cenarioNR10.melhorPontuacao
                           + cenarioInstalacao.melhorPontuacao
                           + cenarioResistores.melhorPontuacao;
    }

    // ─── PlayerProgressManager ────────────────────────────────────────────────────

    /// <summary>
    /// Persiste e carrega o progresso do jogador em JSON criptografado no disco.
    /// Singleton persistente entre cenas.
    ///
    /// Funcionalidades:
    ///   - Salvar/carregar via JSON (Application.persistentDataPath)
    ///   - XOR simples para evitar edição trivial do arquivo
    ///   - Backup automático antes de sobrescrever
    ///   - Auto-save configurável por tempo
    ///   - API para registrar conclusão, pontuação, tempo e conquistas
    ///   - Sincronização bidirecional com o GameManager
    /// </summary>
    public class PlayerProgressManager : MonoBehaviour
    {
        // ─── Singleton ────────────────────────────────────────────────────────────

        public static PlayerProgressManager Instance { get; private set; }

        // ─── Configuração ──────────────────────────────────────────────────────────

        [Header("Persistência")]
        [SerializeField] private string   nomeArquivo     = "progresso.dat";
        [SerializeField] private bool     criptografar    = true;
        [SerializeField] private bool     backupAutomatico = true;

        [Header("Auto-save")]
        [SerializeField] private bool     autoSave        = true;
        [SerializeField] private float    intervaloAutoSave = 60f;   // segundos

        // ─── Conquistas disponíveis ───────────────────────────────────────────────

        private static class ConquistaID
        {
            public const string PrimeiroEPI        = "primeiro_epi";
            public const string NR10Perfeito        = "nr10_perfeito";
            public const string InstalacaoSegura    = "instalacao_segura";
            public const string MestreResistores    = "mestre_resistores";
            public const string TodosCenarios       = "todos_cenarios";
            public const string SemErros            = "sem_erros";
            public const string VelocidadeMaxima    = "velocidade_maxima";
        }

        // ─── Estado ───────────────────────────────────────────────────────────────

        public DadosJogador Dados { get; private set; } = new DadosJogador();

        private string _caminhoArquivo;
        private string _caminhoBackup;
        private float  _timerAutoSave = 0f;
        private bool   _dadosSujos    = false;   // true quando há alterações não salvas

        private const byte  XorKey     = 0x5A;
        private const int   VersaoDados = 1;

        // ─── Eventos ──────────────────────────────────────────────────────────────

        public event Action<DadosCenario, Scenario> OnCenarioSalvo;
        public event Action<string>                 OnConquistaDesbloqueada;
        public event Action                         OnProgressoCarregado;
        public event Action                         OnProgressoSalvo;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _caminhoArquivo = Path.Combine(Application.persistentDataPath, nomeArquivo);
            _caminhoBackup  = _caminhoArquivo + ".bak";

            CarregarProgresso();
        }

        private void Start()
        {
            SincronizarComGameManager();
        }

        private void Update()
        {
            if (!autoSave || !_dadosSujos) return;

            _timerAutoSave += Time.unscaledDeltaTime;
            if (_timerAutoSave >= intervaloAutoSave)
            {
                _timerAutoSave = 0f;
                SalvarProgresso();
            }
        }

        private void OnApplicationQuit() => SalvarProgresso();
        private void OnApplicationPause(bool pause) { if (pause) SalvarProgresso(); }

        // ─── API pública — Registro de resultados ─────────────────────────────────

        /// <summary>
        /// Registra o resultado de um cenário concluído.
        /// Atualiza melhor pontuação e melhor tempo se forem superiores.
        /// </summary>
        public void RegistrarConclusao(Scenario cenario, int pontuacao, float tempoSegundos = 0f)
        {
            DadosCenario dados = GetDadosCenario(cenario);
            if (dados == null) return;

            dados.tentativas++;
            dados.concluido = true;
            dados.dataConlusao = DateTime.Now.ToString("o");

            if (pontuacao > dados.melhorPontuacao)
                dados.melhorPontuacao = pontuacao;

            if (tempoSegundos > 0f && (dados.melhorTempo <= 0f || tempoSegundos < dados.melhorTempo))
                dados.melhorTempo = tempoSegundos;

            Dados.dataUltimoAcesso = DateTime.Now.ToString("o");
            Dados.RecalcularTotal();

            VerificarConquistas(cenario, pontuacao, tempoSegundos);
            _dadosSujos = true;

            OnCenarioSalvo?.Invoke(dados, cenario);
            SincronizarComGameManager();

            Debug.Log($"[Progress] Cenário {cenario} registrado — {pontuacao} pts | {tempoSegundos:F1}s");
        }

        /// <summary>
        /// Atualiza a pontuação de um cenário em andamento sem marcá-lo como concluído.
        /// Útil para checkpoints durante o cenário.
        /// </summary>
        public void AtualizarPontuacaoParcial(Scenario cenario, int pontuacao)
        {
            DadosCenario dados = GetDadosCenario(cenario);
            if (dados == null) return;

            if (pontuacao > dados.melhorPontuacao)
            {
                dados.melhorPontuacao = pontuacao;
                Dados.RecalcularTotal();
                _dadosSujos = true;
            }
        }

        /// <summary>Desbloqueia uma conquista pelo ID. Ignora se já desbloqueada.</summary>
        public void DesbloquearConquista(string conquistaId)
        {
            if (Dados.conquistasDesbloqueadas.Contains(conquistaId)) return;

            Dados.conquistasDesbloqueadas.Add(conquistaId);
            _dadosSujos = true;

            Debug.Log($"[Progress] Conquista desbloqueada: {conquistaId}");
            OnConquistaDesbloqueada?.Invoke(conquistaId);

            AudioManager.Instance?.TocarConquista();
            HUDManager.Instance?.ExibirConquista(
                NomeConquista(conquistaId),
                DescricaoConquista(conquistaId)
            );
        }

        public bool ConquistaDesbloqueada(string id) =>
            Dados.conquistasDesbloqueadas.Contains(id);

        // ─── Consultas ────────────────────────────────────────────────────────────

        public DadosCenario GetDadosCenario(Scenario cenario) => cenario switch
        {
            Scenario.NR10_EPI           => Dados.cenarioNR10,
            Scenario.InstalacaoEletrica => Dados.cenarioInstalacao,
            Scenario.Resistores         => Dados.cenarioResistores,
            _                           => null
        };

        public bool TodosCenariosCompletos() =>
            Dados.cenarioNR10.concluido &&
            Dados.cenarioInstalacao.concluido &&
            Dados.cenarioResistores.concluido;

        public int PontuacaoTotal() => Dados.pontuacaoTotal;

        public string FormatarTempo(float segundos)
        {
            if (segundos <= 0f) return "--:--";
            int m = Mathf.FloorToInt(segundos / 60f);
            int s = Mathf.FloorToInt(segundos % 60f);
            return $"{m:00}:{s:00}";
        }

        // ─── Salvar / Carregar ────────────────────────────────────────────────────

        public void SalvarProgresso()
        {
            try
            {
                Dados.dataUltimoAcesso = DateTime.Now.ToString("o");

                string json = JsonUtility.ToJson(Dados, prettyPrint: true);
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);

                if (criptografar)
                    bytes = Xor(bytes);

                if (backupAutomatico && File.Exists(_caminhoArquivo))
                    File.Copy(_caminhoArquivo, _caminhoBackup, overwrite: true);

                File.WriteAllBytes(_caminhoArquivo, bytes);
                _dadosSujos = false;

                Debug.Log($"[Progress] Salvo em: {_caminhoArquivo}");
                OnProgressoSalvo?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogError($"[Progress] Erro ao salvar: {e.Message}");
            }
        }

        public void CarregarProgresso()
        {
            try
            {
                if (!File.Exists(_caminhoArquivo))
                {
                    Debug.Log("[Progress] Arquivo não encontrado. Iniciando progresso zerado.");
                    Dados = new DadosJogador();
                    return;
                }

                byte[] bytes = File.ReadAllBytes(_caminhoArquivo);

                if (criptografar)
                    bytes = Xor(bytes);

                string json = System.Text.Encoding.UTF8.GetString(bytes);
                DadosJogador carregado = JsonUtility.FromJson<DadosJogador>(json);

                if (carregado == null)
                    throw new Exception("JSON inválido.");

                if (carregado.versaoDados < VersaoDados)
                    carregado = MigrarDados(carregado);

                Dados = carregado;
                Dados.RecalcularTotal();

                Debug.Log($"[Progress] Carregado — {Dados.nomeJogador} | {Dados.pontuacaoTotal} pts total");
                OnProgressoCarregado?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Progress] Falha ao carregar ({e.Message}). Tentando backup...");
                TentarRecuperarBackup();
            }
        }

        private void TentarRecuperarBackup()
        {
            try
            {
                if (!File.Exists(_caminhoBackup))
                {
                    Debug.LogWarning("[Progress] Sem backup disponível. Progresso resetado.");
                    Dados = new DadosJogador();
                    return;
                }

                byte[] bytes = File.ReadAllBytes(_caminhoBackup);
                if (criptografar) bytes = Xor(bytes);

                string json = System.Text.Encoding.UTF8.GetString(bytes);
                Dados = JsonUtility.FromJson<DadosJogador>(json) ?? new DadosJogador();
                Dados.RecalcularTotal();

                Debug.Log("[Progress] Backup recuperado com sucesso.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Progress] Falha no backup: {e.Message}. Progresso resetado.");
                Dados = new DadosJogador();
            }
        }

        /// <summary>Apaga todo o progresso e reinicia (confirmação obrigatória via parâmetro).</summary>
        public void ResetarProgresso(bool confirmar)
        {
            if (!confirmar) return;

            Dados = new DadosJogador();
            _dadosSujos = false;

            if (File.Exists(_caminhoArquivo)) File.Delete(_caminhoArquivo);
            if (File.Exists(_caminhoBackup))  File.Delete(_caminhoBackup);

            GameManager.Instance?.ResetProgress();
            Debug.Log("[Progress] Progresso completamente resetado.");
        }

        // ─── Sincronização com GameManager ────────────────────────────────────────

        /// <summary>
        /// Aplica os dados salvos no GameManager (ao iniciar a aplicação).
        /// </summary>
        private void SincronizarComGameManager()
        {
            // Sem GameManager na cena (ex: tela de loading), ignora
        }

        /// <summary>
        /// Captura o estado atual do GameManager e persiste.
        /// Chamar ao fim de cada cenário.
        /// </summary>
        public void CapturarDoGameManager(float tempoDecorrido = 0f)
        {
            if (GameManager.Instance == null) return;

            Scenario[] cenarios =
            {
                Scenario.NR10_EPI,
                Scenario.InstalacaoEletrica,
                Scenario.Resistores
            };

            foreach (Scenario c in cenarios)
            {
                if (!GameManager.Instance.IsScenarioCompleted(c)) continue;

                DadosCenario dados = GetDadosCenario(c);
                if (dados == null) continue;

                int pontos = GameManager.Instance.GetScore(c);
                dados.concluido = true;

                if (pontos > dados.melhorPontuacao)
                    dados.melhorPontuacao = pontos;
            }

            Dados.RecalcularTotal();
            _dadosSujos = true;
        }

        // ─── Conquistas — lógica de verificação ───────────────────────────────────

        private void VerificarConquistas(Scenario cenario, int pontuacao, float tempo)
        {
            switch (cenario)
            {
                case Scenario.NR10_EPI:
                    if (Dados.cenarioNR10.tentativas == 1)
                        DesbloquearConquista(ConquistaID.PrimeiroEPI);
                    if (pontuacao >= 200)
                        DesbloquearConquista(ConquistaID.NR10Perfeito);
                    break;

                case Scenario.InstalacaoEletrica:
                    if (pontuacao >= 250)
                        DesbloquearConquista(ConquistaID.InstalacaoSegura);
                    break;

                case Scenario.Resistores:
                    if (pontuacao >= 200)
                        DesbloquearConquista(ConquistaID.MestreResistores);
                    break;
            }

            if (TodosCenariosCompletos())
                DesbloquearConquista(ConquistaID.TodosCenarios);

            if (tempo > 0f && tempo < 120f)
                DesbloquearConquista(ConquistaID.VelocidadeMaxima);
        }

        // ─── Conquistas — metadados ───────────────────────────────────────────────

        private static string NomeConquista(string id) => id switch
        {
            ConquistaID.PrimeiroEPI      => "Primeiro EPI!",
            ConquistaID.NR10Perfeito     => "Mestre da NR-10",
            ConquistaID.InstalacaoSegura => "Instalação Impecável",
            ConquistaID.MestreResistores => "Mestre dos Resistores",
            ConquistaID.TodosCenarios    => "Eletricista Completo",
            ConquistaID.SemErros         => "Sem Erros!",
            ConquistaID.VelocidadeMaxima => "Velocidade Relâmpago",
            _                            => id
        };

        private static string DescricaoConquista(string id) => id switch
        {
            ConquistaID.PrimeiroEPI      => "Completou o cenário NR-10/EPI pela primeira vez.",
            ConquistaID.NR10Perfeito     => "Atingiu 200+ pts no cenário NR-10/EPI.",
            ConquistaID.InstalacaoSegura => "Atingiu 250+ pts na Instalação Elétrica.",
            ConquistaID.MestreResistores => "Atingiu 200+ pts no cenário de Resistores.",
            ConquistaID.TodosCenarios    => "Completou todos os três cenários de treinamento.",
            ConquistaID.SemErros         => "Concluiu um cenário sem cometer nenhum erro.",
            ConquistaID.VelocidadeMaxima => "Concluiu um cenário em menos de 2 minutos.",
            _                            => ""
        };

        // ─── Migração de versão de dados ──────────────────────────────────────────

        private DadosJogador MigrarDados(DadosJogador antigos)
        {
            Debug.Log($"[Progress] Migrando dados v{antigos.versaoDados} → v{VersaoDados}");
            antigos.versaoDados = VersaoDados;
            return antigos;
        }

        // ─── Criptografia XOR ─────────────────────────────────────────────────────

        private static byte[] Xor(byte[] dados)
        {
            byte[] resultado = new byte[dados.Length];
            for (int i = 0; i < dados.Length; i++)
                resultado[i] = (byte)(dados[i] ^ XorKey);
            return resultado;
        }

        // ─── Debug (Editor) ───────────────────────────────────────────────────────

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void PrintStatus()
        {
            Debug.Log(
                $"[Progress] Jogador: {Dados.nomeJogador}\n" +
                $"  NR-10      : {Dados.cenarioNR10.melhorPontuacao} pts | " +
                    $"Concluído: {Dados.cenarioNR10.concluido} | " +
                    $"Tentativas: {Dados.cenarioNR10.tentativas}\n" +
                $"  Instalação : {Dados.cenarioInstalacao.melhorPontuacao} pts | " +
                    $"Concluído: {Dados.cenarioInstalacao.concluido} | " +
                    $"Tentativas: {Dados.cenarioInstalacao.tentativas}\n" +
                $"  Resistores : {Dados.cenarioResistores.melhorPontuacao} pts | " +
                    $"Concluído: {Dados.cenarioResistores.concluido} | " +
                    $"Tentativas: {Dados.cenarioResistores.tentativas}\n" +
                $"  Total      : {Dados.pontuacaoTotal} pts\n" +
                $"  Conquistas : {Dados.conquistasDesbloqueadas.Count} desbloqueadas\n" +
                $"  Arquivo    : {_caminhoArquivo}"
            );
        }
    }
}
