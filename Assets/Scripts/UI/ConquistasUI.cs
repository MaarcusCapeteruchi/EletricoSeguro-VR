using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace EletricoSeguro.UI
{
    // ─── Modelo de exibição ───────────────────────────────────────────────────────

    /// <summary>Dados estáticos de uma conquista para exibição na UI.</summary>
    [System.Serializable]
    public class ConquistaInfo
    {
        public string  id;
        public string  nome;
        public string  descricao;
        public string  categoria;      // "NR-10", "Instalação", "Resistores", "Geral"
        public Sprite  icone;
        public Sprite  iconeBloqueado; // silhueta cinza
        public int     pontosBonus;
    }

    // ─── ConquistaItemUI ──────────────────────────────────────────────────────────

    /// <summary>
    /// Componente de um item individual na lista de conquistas.
    /// Attach no prefab ConquistaItem.
    /// </summary>
    public class ConquistaItemUI : MonoBehaviour
    {
        [SerializeField] private Image       imgIcone;
        [SerializeField] private TMP_Text    txtNome;
        [SerializeField] private TMP_Text    txtDescricao;
        [SerializeField] private TMP_Text    txtCategoria;
        [SerializeField] private TMP_Text    txtPontos;
        [SerializeField] private TMP_Text    txtData;
        [SerializeField] private GameObject  sinalNovo;       // badge "NOVO"
        [SerializeField] private Image       painelFundo;
        [SerializeField] private Color       corDesbloqueada  = new Color(1f, 0.85f, 0.1f);   // dourado
        [SerializeField] private Color       corBloqueada     = new Color(0.25f, 0.25f, 0.25f);

        public void Preencher(ConquistaInfo info, bool desbloqueada, string dataDesbloqueio = "", bool novo = false)
        {
            if (imgIcone)    imgIcone.sprite   = desbloqueada ? info.icone : info.iconeBloqueado;
            if (imgIcone)    imgIcone.color    = desbloqueada ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            if (txtNome)     txtNome.text       = info.nome;
            if (txtDescricao) txtDescricao.text = desbloqueada ? info.descricao : "???";
            if (txtCategoria) txtCategoria.text = info.categoria;
            if (txtPontos)   txtPontos.text     = desbloqueada ? $"+{info.pontosBonus} pts" : "";
            if (painelFundo) painelFundo.color  = desbloqueada ? corDesbloqueada : corBloqueada;

            if (txtData)
            {
                txtData.gameObject.SetActive(desbloqueada && !string.IsNullOrEmpty(dataDesbloqueio));
                txtData.text = FormatarData(dataDesbloqueio);
            }

            if (sinalNovo) sinalNovo.SetActive(novo);
        }

        private static string FormatarData(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "";
            if (System.DateTime.TryParse(iso, out System.DateTime dt))
                return dt.ToString("dd/MM/yyyy");
            return "";
        }
    }

    // ─── ConquistasUI ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Painel completo de conquistas do EletricoSeguro VR.
    ///
    /// Funcionalidades:
    ///   - Lista todas as conquistas (desbloqueadas e bloqueadas)
    ///   - Filtragem por categoria
    ///   - Contador e barra de progresso geral
    ///   - Badge "NOVO" nas conquistas desbloqueadas nesta sessão
    ///   - Animação de entrada ao abrir o painel
    ///   - Reage ao evento OnConquistaDesbloqueada do PlayerProgressManager
    /// </summary>
    public class ConquistasUI : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Painel")]
        [SerializeField] private GameObject painelRaiz;
        [SerializeField] private Button     btnFechar;
        [SerializeField] private Animator   animPainel;

        [Header("Cabeçalho")]
        [SerializeField] private TMP_Text   txtTitulo;
        [SerializeField] private TMP_Text   txtContador;      // "4 / 7 conquistas"
        [SerializeField] private Slider     barraProgresso;
        [SerializeField] private TMP_Text   txtPontosBonus;   // "Bônus total: 150 pts"

        [Header("Filtros de Categoria")]
        [SerializeField] private Button     btnFiltroTodas;
        [SerializeField] private Button     btnFiltroNR10;
        [SerializeField] private Button     btnFiltroInstalacao;
        [SerializeField] private Button     btnFiltroResistores;
        [SerializeField] private Button     btnFiltroGeral;
        [SerializeField] private Color      corFiltroAtivo   = new Color(0.2f, 0.6f, 1f);
        [SerializeField] private Color      corFiltroInativo = new Color(0.35f, 0.35f, 0.35f);

        [Header("Lista")]
        [SerializeField] private Transform       containerItens;
        [SerializeField] private GameObject      prefabConquistaItem;
        [SerializeField] private ScrollRect      scrollRect;

        [Header("Estado vazio")]
        [SerializeField] private GameObject painelVazio;      // "Nenhuma conquista nesta categoria"

        [Header("Definições das Conquistas")]
        [SerializeField] private List<ConquistaInfo> todasConquistas = new List<ConquistaInfo>
        {
            new ConquistaInfo { id = "primeiro_epi",       nome = "Primeiro EPI!",          categoria = "NR-10",      descricao = "Completou o cenário NR-10/EPI pela primeira vez.",          pontosBonus = 20  },
            new ConquistaInfo { id = "nr10_perfeito",      nome = "Mestre da NR-10",         categoria = "NR-10",      descricao = "Atingiu 200+ pts no cenário NR-10/EPI.",                    pontosBonus = 50  },
            new ConquistaInfo { id = "instalacao_segura",  nome = "Instalação Impecável",    categoria = "Instalação", descricao = "Atingiu 250+ pts na Instalação Elétrica.",                  pontosBonus = 50  },
            new ConquistaInfo { id = "mestre_resistores",  nome = "Mestre dos Resistores",   categoria = "Resistores", descricao = "Atingiu 200+ pts no cenário de Resistores.",                pontosBonus = 50  },
            new ConquistaInfo { id = "todos_cenarios",     nome = "Eletricista Completo",    categoria = "Geral",      descricao = "Completou todos os três cenários de treinamento.",           pontosBonus = 100 },
            new ConquistaInfo { id = "sem_erros",          nome = "Sem Erros!",              categoria = "Geral",      descricao = "Concluiu um cenário sem cometer nenhum erro.",               pontosBonus = 75  },
            new ConquistaInfo { id = "velocidade_maxima",  nome = "Velocidade Relâmpago",    categoria = "Geral",      descricao = "Concluiu um cenário em menos de 2 minutos.",                pontosBonus = 60  },
        };

        // ─── Estado interno ───────────────────────────────────────────────────────

        private string              _filtroAtivo     = "Todas";
        private List<string>        _novasSessao     = new List<string>();   // IDs desbloqueados nesta sessão
        private List<GameObject>    _itensInstanciados = new List<GameObject>();
        private bool                _painelAberto    = false;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            painelRaiz?.SetActive(false);
        }

        private void Start()
        {
            RegistrarBotoes();
            RegistrarEventos();
        }

        private void OnDestroy()
        {
            DesregistrarEventos();
        }

        // ─── Registro de eventos e botões ────────────────────────────────────────

        private void RegistrarBotoes()
        {
            btnFechar?.onClick.AddListener(FecharPainel);
            btnFiltroTodas?     .onClick.AddListener(() => AplicarFiltro("Todas"));
            btnFiltroNR10?      .onClick.AddListener(() => AplicarFiltro("NR-10"));
            btnFiltroInstalacao?.onClick.AddListener(() => AplicarFiltro("Instalação"));
            btnFiltroResistores?.onClick.AddListener(() => AplicarFiltro("Resistores"));
            btnFiltroGeral?     .onClick.AddListener(() => AplicarFiltro("Geral"));
        }

        private void RegistrarEventos()
        {
            if (PlayerProgressManager.Instance == null) return;
            PlayerProgressManager.Instance.OnConquistaDesbloqueada += HandleConquistaDesbloqueada;
            PlayerProgressManager.Instance.OnProgressoCarregado    += () => { if (_painelAberto) Atualizar(); };
        }

        private void DesregistrarEventos()
        {
            if (PlayerProgressManager.Instance == null) return;
            PlayerProgressManager.Instance.OnConquistaDesbloqueada -= HandleConquistaDesbloqueada;
        }

        // ─── Abrir / Fechar ───────────────────────────────────────────────────────

        public void AbrirPainel()
        {
            _painelAberto = true;
            painelRaiz?.SetActive(true);
            AudioManager.Instance?.TocarPainelAbrir();

            if (animPainel != null)
                animPainel.SetTrigger("Abrir");

            _filtroAtivo = "Todas";
            Atualizar();
            AtualizarBotoesFilto();

            if (scrollRect != null)
                scrollRect.normalizedPosition = new Vector2(0f, 1f);
        }

        public void FecharPainel()
        {
            _painelAberto = false;
            AudioManager.Instance?.TocarPainelFechar();

            if (animPainel != null)
                StartCoroutine(FecharComAnimacao());
            else
                painelRaiz?.SetActive(false);
        }

        private IEnumerator FecharComAnimacao()
        {
            animPainel.SetTrigger("Fechar");
            yield return new WaitForSeconds(0.3f);
            painelRaiz?.SetActive(false);
        }

        // ─── Atualização da lista ─────────────────────────────────────────────────

        private void Atualizar()
        {
            LimparItens();
            AtualizarCabecalho();

            List<ConquistaInfo> filtradas = FiltrarConquistas(_filtroAtivo);

            SetPainel(painelVazio, filtradas.Count == 0);

            foreach (ConquistaInfo info in filtradas)
                CriarItem(info);
        }

        private void CriarItem(ConquistaInfo info)
        {
            if (prefabConquistaItem == null || containerItens == null) return;

            bool       desbloqueada = PlayerProgressManager.Instance?
                                        .ConquistaDesbloqueada(info.id) ?? false;
            bool       novo         = _novasSessao.Contains(info.id);
            DadosJogador dados      = PlayerProgressManager.Instance?.Dados;
            string     data         = "";

            // Tenta recuperar a data (se existir no campo de cenário correspondente)
            if (desbloqueada && dados != null)
                data = ResolverDataConquista(info.id, dados);

            GameObject go   = Instantiate(prefabConquistaItem, containerItens);
            ConquistaItemUI item = go.GetComponent<ConquistaItemUI>();
            item?.Preencher(info, desbloqueada, data, novo);

            _itensInstanciados.Add(go);
        }

        private void AtualizarCabecalho()
        {
            int total        = todasConquistas.Count;
            int desbloqueadas = ContarDesbloqueadas();
            int pontosBonus  = CalcularPontosBonus();

            if (txtContador)    txtContador.text    = $"{desbloqueadas} / {total} conquistas";
            if (barraProgresso) barraProgresso.value = total > 0 ? (float)desbloqueadas / total : 0f;
            if (txtPontosBonus) txtPontosBonus.text  = $"Bônus total desbloqueado: {pontosBonus} pts";
        }

        // ─── Filtro ───────────────────────────────────────────────────────────────

        private void AplicarFiltro(string categoria)
        {
            if (_filtroAtivo == categoria) return;
            _filtroAtivo = categoria;
            AtualizarBotoesFilto();
            Atualizar();
            AudioManager.Instance?.TocarBotaoClick();
        }

        private void AtualizarBotoesFilto()
        {
            SetCorFiltro(btnFiltroTodas,      "Todas");
            SetCorFiltro(btnFiltroNR10,       "NR-10");
            SetCorFiltro(btnFiltroInstalacao, "Instalação");
            SetCorFiltro(btnFiltroResistores, "Resistores");
            SetCorFiltro(btnFiltroGeral,      "Geral");
        }

        private void SetCorFiltro(Button btn, string categoria)
        {
            if (btn == null) return;
            ColorBlock cb   = btn.colors;
            cb.normalColor  = _filtroAtivo == categoria ? corFiltroAtivo : corFiltroInativo;
            btn.colors      = cb;
        }

        private List<ConquistaInfo> FiltrarConquistas(string categoria)
        {
            if (categoria == "Todas") return new List<ConquistaInfo>(todasConquistas);
            return todasConquistas.FindAll(c => c.categoria == categoria);
        }

        // ─── Handler de nova conquista ────────────────────────────────────────────

        private void HandleConquistaDesbloqueada(string id)
        {
            if (!_novasSessao.Contains(id))
                _novasSessao.Add(id);

            if (_painelAberto)
                Atualizar();
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private void LimparItens()
        {
            foreach (GameObject go in _itensInstanciados)
                if (go != null) Destroy(go);
            _itensInstanciados.Clear();
        }

        private int ContarDesbloqueadas()
        {
            if (PlayerProgressManager.Instance == null) return 0;
            int count = 0;
            foreach (ConquistaInfo c in todasConquistas)
                if (PlayerProgressManager.Instance.ConquistaDesbloqueada(c.id)) count++;
            return count;
        }

        private int CalcularPontosBonus()
        {
            if (PlayerProgressManager.Instance == null) return 0;
            int total = 0;
            foreach (ConquistaInfo c in todasConquistas)
                if (PlayerProgressManager.Instance.ConquistaDesbloqueada(c.id))
                    total += c.pontosBonus;
            return total;
        }

        private static string ResolverDataConquista(string id, DadosJogador dados)
        {
            return id switch
            {
                "primeiro_epi" or "nr10_perfeito"       => dados.cenarioNR10.dataConlusao,
                "instalacao_segura"                      => dados.cenarioInstalacao.dataConlusao,
                "mestre_resistores"                      => dados.cenarioResistores.dataConlusao,
                "todos_cenarios" or "sem_erros"
                    or "velocidade_maxima"               => dados.dataUltimoAcesso,
                _                                        => ""
            };
        }

        private static void SetPainel(GameObject painel, bool ativo)
        {
            if (painel != null) painel.SetActive(ativo);
        }
    }
}
