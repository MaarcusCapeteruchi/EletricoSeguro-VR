using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EletricoSeguro
{
    // ─── Tipos ────────────────────────────────────────────────────────────────────

    /// <summary>Estilos de transição disponíveis.</summary>
    public enum TipoTransicao
    {
        Fade,           // escurece e clareia (padrão)
        FadeBranco,     // clareia para branco (sensação de flash elétrico)
        Instantaneo     // sem animação (útil em testes)
    }

    // ─── SceneLoader ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Gerencia todas as transições de cena do EletricoSeguro VR.
    /// Singleton persistente entre cenas.
    ///
    /// Funcionalidades:
    ///   - Fade preto ou branco configurável por transição
    ///   - Carregamento assíncrono com progresso exposto
    ///   - Tela de loading com barra e dicas contextuais
    ///   - Mínimo de tempo na tela de loading (evita flash rápido)
    ///   - Callbacks de início e fim de transição
    ///   - Integrado ao GameManager para atualizar CurrentScenario
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        // ─── Singleton ────────────────────────────────────────────────────────────

        public static SceneLoader Instance { get; private set; }

        // ─── Fade ─────────────────────────────────────────────────────────────────

        [Header("Fade")]
        [Tooltip("Image que cobre toda a tela para o fade. Deve estar no topo do Canvas.")]
        [SerializeField] private Image     imagemFade;
        [SerializeField] private float     duracaoFadeOut  = 0.4f;   // tela → preto
        [SerializeField] private float     duracaoFadeIn   = 0.5f;   // preto → tela
        [SerializeField] private Color     corFadePadrao   = Color.black;
        [SerializeField] private Color     corFadeBranco   = Color.white;

        // ─── Tela de Loading ──────────────────────────────────────────────────────

        [Header("Tela de Loading")]
        [SerializeField] private GameObject painelLoading;
        [SerializeField] private Slider     barraProgresso;
        [SerializeField] private TMPro.TMP_Text txtProgresso;      // "73%"
        [SerializeField] private TMPro.TMP_Text txtNomeCena;
        [SerializeField] private TMPro.TMP_Text txtDica;
        [SerializeField] private float          tempoMinimoLoading = 1.5f;  // segundos

        // ─── Dicas contextuais por cenário ────────────────────────────────────────

        private static readonly string[] DicasNR10 =
        {
            "Nunca trabalhe em circuitos energizados sem os EPIs corretos.",
            "Verifique o Certificado de Aprovação (CA) de cada EPI antes do uso.",
            "Luvas isolantes devem ser testadas a cada 6 meses.",
            "A NR-10 exige bloqueio e etiquetagem antes de qualquer intervenção.",
        };

        private static readonly string[] DicasInstalacao =
        {
            "Sempre desligue o disjuntor antes de iniciar qualquer instalação.",
            "Use o detector de tensão em todos os fios antes de tocá-los.",
            "Fio verde-amarelo é exclusivo para aterramento.",
            "Aperte cada terminal com o torque correto para evitar aquecimento.",
        };

        private static readonly string[] DicasResistores =
        {
            "Memorize a sequência: Preto, Marrom, Vermelho, Laranja, Amarelo...",
            "Em série: Rt = R1 + R2. A corrente é igual em todos os resistores.",
            "Em paralelo: a tensão é igual. Use 1/Rt = 1/R1 + 1/R2.",
            "A 4ª faixa indica a tolerância: Ouro = ±5%, Prata = ±10%.",
        };

        private static readonly string[] DicasGerais =
        {
            "Segurança elétrica salva vidas. Nunca improvise.",
            "Lembre-se: a corrente elétrica não avisa.",
            "Concentre-se nos procedimentos de cada etapa.",
        };

        // ─── Estado interno ───────────────────────────────────────────────────────

        public bool   EmTransicao   { get; private set; } = false;
        public float  Progresso     { get; private set; } = 0f;

        private Coroutine _corTransicao;

        // ─── Eventos ──────────────────────────────────────────────────────────────

        public event System.Action          OnTransicaoIniciada;
        public event System.Action<float>   OnProgressoAtualizado;
        public event System.Action          OnTransicaoConcluida;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Inicia com fade opaco para clarear na primeira cena
            SetAlphaFade(1f, corFadePadrao);
        }

        private void Start()
        {
            // Clareia ao entrar na primeira cena
            StartCoroutine(FadeIn(corFadePadrao, duracaoFadeIn));
            SetPainel(painelLoading, false);
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>Carrega uma cena pelo nome com transição de fade.</summary>
        public void CarregarCena(string nomeCena,
                                 TipoTransicao transicao = TipoTransicao.Fade,
                                 Scenario cenarioEnum   = Scenario.MainMenu)
        {
            if (EmTransicao) return;
            if (_corTransicao != null) StopCoroutine(_corTransicao);
            _corTransicao = StartCoroutine(CorotinaTransicao(nomeCena, transicao, cenarioEnum));
        }

        /// <summary>Atalhos integrados ao GameManager.</summary>
        public void CarregarMainMenu()
        {
            GameManager.Instance?.LoadMainMenu();
        }

        public void CarregarNR10()
        {
            CarregarCena("NR10_EPI", TipoTransicao.Fade, Scenario.NR10_EPI);
        }

        public void CarregarInstalacao()
        {
            CarregarCena("InstalacaoEletrica", TipoTransicao.Fade, Scenario.InstalacaoEletrica);
        }

        public void CarregarResistores()
        {
            CarregarCena("Resistores", TipoTransicao.Fade, Scenario.Resistores);
        }

        /// <summary>
        /// Recarrega a cena atual (reiniciar cenário).
        /// </summary>
        public void RecarregarCenaAtual()
        {
            string nome = SceneManager.GetActiveScene().name;
            CarregarCena(nome);
        }

        /// <summary>
        /// Executa apenas o fade in (útil ao inicializar uma cena já carregada).
        /// </summary>
        public void ExecutarFadeIn(TipoTransicao tipo = TipoTransicao.Fade)
        {
            Color cor = tipo == TipoTransicao.FadeBranco ? corFadeBranco : corFadePadrao;
            StartCoroutine(FadeIn(cor, duracaoFadeIn));
        }

        // ─── Corrotina principal de transição ─────────────────────────────────────

        private IEnumerator CorotinaTransicao(string nomeCena, TipoTransicao transicao, Scenario cenario)
        {
            EmTransicao = true;
            Progresso   = 0f;
            OnTransicaoIniciada?.Invoke();

            // Notifica AudioManager para silenciar (opcional, se existir)
            AudioManager.Instance?.PararNarracao();

            Color corFade = transicao == TipoTransicao.FadeBranco ? corFadeBranco : corFadePadrao;

            // 1. Fade OUT (tela → cor sólida)
            if (transicao != TipoTransicao.Instantaneo)
                yield return FadeOut(corFade, duracaoFadeOut);
            else
                SetAlphaFade(1f, corFade);

            // 2. Exibe painel de loading
            ExibirPainelLoading(nomeCena, cenario);

            // 3. Inicia carregamento assíncrono
            AsyncOperation op = SceneManager.LoadSceneAsync(nomeCena);
            op.allowSceneActivation = false;

            float tempoInicio    = Time.unscaledTime;
            float progressoFake  = 0f;   // suaviza a barra nos primeiros frames

            while (!op.isDone)
            {
                // Unity trava em 0.9 enquanto allowSceneActivation = false
                float progressoReal = Mathf.Clamp01(op.progress / 0.9f);

                // Interpola para evitar saltos bruscos
                progressoFake  = Mathf.MoveTowards(progressoFake, progressoReal, Time.unscaledDeltaTime * 0.8f);
                Progresso      = progressoFake;

                AtualizarBarraLoading(progressoFake);

                bool tempoMinimoCumprido = (Time.unscaledTime - tempoInicio) >= tempoMinimoLoading;

                if (op.progress >= 0.9f && tempoMinimoCumprido)
                {
                    // Completa a barra visualmente antes de ativar
                    AtualizarBarraLoading(1f);
                    yield return new WaitForSecondsRealtime(0.2f);
                    op.allowSceneActivation = true;
                }

                yield return null;
            }

            // 4. Oculta painel de loading
            SetPainel(painelLoading, false);

            // 5. Fade IN (cor sólida → nova cena)
            if (transicao != TipoTransicao.Instantaneo)
                yield return FadeIn(corFade, duracaoFadeIn);
            else
                SetAlphaFade(0f, corFade);

            Progresso   = 1f;
            EmTransicao = false;
            OnTransicaoConcluida?.Invoke();
        }

        // ─── Fade ─────────────────────────────────────────────────────────────────

        private IEnumerator FadeOut(Color cor, float duracao)
        {
            if (imagemFade == null) yield break;
            imagemFade.gameObject.SetActive(true);

            float t = 0f;
            Color inicio = new Color(cor.r, cor.g, cor.b, 0f);
            Color alvo   = new Color(cor.r, cor.g, cor.b, 1f);

            while (t < duracao)
            {
                t += Time.unscaledDeltaTime;
                imagemFade.color = Color.Lerp(inicio, alvo, t / duracao);
                yield return null;
            }
            imagemFade.color = alvo;
        }

        private IEnumerator FadeIn(Color cor, float duracao)
        {
            if (imagemFade == null) yield break;
            imagemFade.gameObject.SetActive(true);

            float t = 0f;
            Color inicio = new Color(cor.r, cor.g, cor.b, 1f);
            Color alvo   = new Color(cor.r, cor.g, cor.b, 0f);

            while (t < duracao)
            {
                t += Time.unscaledDeltaTime;
                imagemFade.color = Color.Lerp(inicio, alvo, t / duracao);
                yield return null;
            }

            imagemFade.color = alvo;
            imagemFade.gameObject.SetActive(false);
        }

        private void SetAlphaFade(float alpha, Color cor)
        {
            if (imagemFade == null) return;
            imagemFade.color = new Color(cor.r, cor.g, cor.b, alpha);
            imagemFade.gameObject.SetActive(alpha > 0f);
        }

        // ─── Painel de loading ────────────────────────────────────────────────────

        private void ExibirPainelLoading(string nomeCena, Scenario cenario)
        {
            SetPainel(painelLoading, true);
            AtualizarBarraLoading(0f);

            if (txtNomeCena) txtNomeCena.text = NomeLegivel(cenario);
            if (txtDica)     txtDica.text     = SelecionarDica(cenario);
        }

        private void AtualizarBarraLoading(float valor)
        {
            if (barraProgresso) barraProgresso.value = valor;
            if (txtProgresso)   txtProgresso.text    = $"{Mathf.RoundToInt(valor * 100)}%";

            OnProgressoAtualizado?.Invoke(valor);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private string NomeLegivel(Scenario cenario) => cenario switch
        {
            Scenario.NR10_EPI           => "NR-10 / EPI",
            Scenario.InstalacaoEletrica => "Instalação Elétrica",
            Scenario.Resistores         => "Resistores",
            _                           => "Menu Principal"
        };

        private string SelecionarDica(Scenario cenario)
        {
            string[] dicas = cenario switch
            {
                Scenario.NR10_EPI           => DicasNR10,
                Scenario.InstalacaoEletrica => DicasInstalacao,
                Scenario.Resistores         => DicasResistores,
                _                           => DicasGerais
            };
            return dicas[Random.Range(0, dicas.Length)];
        }

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
