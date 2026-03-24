using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace EletricoSeguro.Resistores
{
    // ─── Tipos de dados ───────────────────────────────────────────────────────────

    /// <summary>Fases sequenciais do cenário de Resistores.</summary>
    public enum ResistoresPhase
    {
        Introducao,             // briefing e objetivos
        LeituraCodigo,          // identificar valor pelo código de cores
        MedicaoMultimetro,      // medir resistência com multímetro virtual
        CircuitoSerie,          // montar e calcular circuito em série
        CircuitoParalelo,       // montar e calcular circuito em paralelo
        CircuitoMisto,          // circuito com série e paralelo combinados
        ChecklistFinal,         // revisão dos conceitos aplicados
        Concluido
    }

    /// <summary>Faixas de cor de um resistor (código de 4 faixas).</summary>
    public enum FaixaCor
    {
        Preto  = 0,
        Marrom = 1,
        Vermelho = 2,
        Laranja  = 3,
        Amarelo  = 4,
        Verde    = 5,
        Azul     = 6,
        Violeta  = 7,
        Cinza    = 8,
        Branco   = 9
    }

    /// <summary>Tolerância do resistor (4ª faixa).</summary>
    public enum Tolerancia
    {
        Ouro   = 5,
        Prata  = 10,
        Nenhum = 20
    }

    /// <summary>Tipo de ligação entre resistores.</summary>
    public enum TipoLigacao
    {
        Serie,
        Paralelo,
        Misto
    }

    // ─── Classes de suporte ───────────────────────────────────────────────────────

    /// <summary>Representa um resistor físico na cena VR.</summary>
    [System.Serializable]
    public class Resistor
    {
        public string   id;
        public string   nome;
        public FaixaCor faixa1;
        public FaixaCor faixa2;
        public FaixaCor multiplicador;
        public Tolerancia tolerancia    = Tolerancia.Ouro;
        public bool     foiLido         = false;
        public bool     leituraCorreta  = false;
        public bool     foiMedido       = false;
        public bool     medicaoCorreta  = false;
        public bool     estaNaPlaca     = false;

        [Tooltip("Transform do objeto 3D do resistor na cena")]
        public Transform objeto3D;

        /// <summary>Valor nominal calculado pelas faixas de cor.</summary>
        public float ValorNominalOhms =>
            ((int)faixa1 * 10 + (int)faixa2) * Mathf.Pow(10, (int)multiplicador);

        /// <summary>Faixa de tolerância mínima (Ohms).</summary>
        public float ValorMinimo => ValorNominalOhms * (1f - (int)tolerancia / 100f);

        /// <summary>Faixa de tolerância máxima (Ohms).</summary>
        public float ValorMaximo => ValorNominalOhms * (1f + (int)tolerancia / 100f);

        /// <summary>Verifica se um valor medido está dentro da tolerância.</summary>
        public bool ValorDentroTolerancia(float valorMedido) =>
            valorMedido >= ValorMinimo && valorMedido <= ValorMaximo;
    }

    /// <summary>Desafio de circuito a ser montado e calculado pelo jogador.</summary>
    [System.Serializable]
    public class DesafioCircuito
    {
        public string       id;
        public string       descricao;
        public TipoLigacao  tipo;
        public List<string> idsResistores   = new List<string>(); // referências por id
        public float        resistenciaEsperada;   // Ohms
        public float        toleranciaCalculo      = 5f;    // % de erro aceito
        public bool         foiResolvido            = false;
        public bool         resolvidoCorretamente   = false;
        public int          pontosCertos             = 30;
        public int          pontosErrado             = -10;
    }

    // ─── ScenarioManager_Resistores ──────────────────────────────────────────────

    /// <summary>
    /// Gerencia o fluxo completo do cenário de Resistores.
    ///
    /// Responsabilidades:
    ///   - Ensinar leitura de código de cores (4 faixas)
    ///   - Simular medição com multímetro virtual
    ///   - Validar montagem e cálculo de circuitos série, paralelo e misto
    ///   - Comunicar pontuação e conclusão ao GameManager
    ///   - Expor UnityEvents para UI e feedback VR
    /// </summary>
    public class ScenarioManager_Resistores : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Resistores da Cena")]
        [SerializeField] private List<Resistor> resistores = new List<Resistor>
        {
            new Resistor { id = "R1", nome = "Resistor R1", faixa1 = FaixaCor.Marrom, faixa2 = FaixaCor.Preto,   multiplicador = FaixaCor.Vermelho, tolerancia = Tolerancia.Ouro   }, // 1000 Ω
            new Resistor { id = "R2", nome = "Resistor R2", faixa1 = FaixaCor.Vermelho, faixa2 = FaixaCor.Vermelho, multiplicador = FaixaCor.Laranja, tolerancia = Tolerancia.Ouro  }, // 22000 Ω
            new Resistor { id = "R3", nome = "Resistor R3", faixa1 = FaixaCor.Laranja, faixa2 = FaixaCor.Laranja,  multiplicador = FaixaCor.Preto,   tolerancia = Tolerancia.Prata  }, // 33 Ω
            new Resistor { id = "R4", nome = "Resistor R4", faixa1 = FaixaCor.Amarelo, faixa2 = FaixaCor.Violeta,  multiplicador = FaixaCor.Marrom,  tolerancia = Tolerancia.Ouro   }, // 470 Ω
        };

        [Header("Desafios de Circuito")]
        [SerializeField] private List<DesafioCircuito> desafios = new List<DesafioCircuito>
        {
            new DesafioCircuito
            {
                id = "serie_R1_R3",
                descricao = "Monte R1 e R3 em série e calcule a resistência total.",
                tipo = TipoLigacao.Serie,
                idsResistores = new List<string> { "R1", "R3" },
                resistenciaEsperada = 1033f,  // 1000 + 33
                pontosCertos = 30
            },
            new DesafioCircuito
            {
                id = "paralelo_R1_R4",
                descricao = "Monte R1 e R4 em paralelo e calcule a resistência equivalente.",
                tipo = TipoLigacao.Paralelo,
                idsResistores = new List<string> { "R1", "R4" },
                resistenciaEsperada = 319.7f, // (1000 * 470) / (1000 + 470)
                pontosCertos = 35
            },
            new DesafioCircuito
            {
                id = "misto_R1_R3_R4",
                descricao = "Monte R3 em série com o paralelo de R1 e R4.",
                tipo = TipoLigacao.Misto,
                idsResistores = new List<string> { "R1", "R3", "R4" },
                resistenciaEsperada = 352.7f, // 33 + (1000||470)
                pontosCertos = 40
            },
        };

        [Header("Configuração de Pontuação")]
        [SerializeField] private int pontosPorLeituraCorreta  = 15;
        [SerializeField] private int penalizacaoLeituraErrada = -5;
        [SerializeField] private int pontosPorMedicaoCorreta  = 10;
        [SerializeField] private int bonusChecklistCompleto   = 50;

        [Header("Tempo por Fase (segundos, 0 = sem limite)")]
        [SerializeField] private float tempoLeituraCodigo   = 180f;
        [SerializeField] private float tempoMedicao         = 120f;
        [SerializeField] private float tempoCircuitoSerie   = 150f;
        [SerializeField] private float tempoCircuitoParalelo = 150f;
        [SerializeField] private float tempoCircuitoMisto   = 180f;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public ResistoresPhase FaseAtual        { get; private set; } = ResistoresPhase.Introducao;
        public bool            CenarioConcluido  { get; private set; } = false;
        public float           TempoRestante    { get; private set; } = 0f;

        private int       _pontuacaoLocal  = 0;
        private float     _timerFase       = 0f;
        private bool      _timerAtivo      = false;
        private Coroutine _corotinaFase;

        // ─── UnityEvents (conectáveis pelo Inspector) ─────────────────────────────

        [Header("Eventos")]
        public UnityEvent                            OnCenarioIniciado;
        public UnityEvent<ResistoresPhase>           OnFaseMudou;
        public UnityEvent<Resistor, bool>            OnResistorLido;       // resistor, correto
        public UnityEvent<Resistor, float, bool>     OnResistorMedido;     // resistor, valor, correto
        public UnityEvent<DesafioCircuito, bool>     OnCircuitoAvaliado;   // desafio, correto
        public UnityEvent<int>                       OnPontuacaoAtualizada;
        public UnityEvent<string>                    OnFeedbackErro;
        public UnityEvent<string>                    OnFeedbackSucesso;
        public UnityEvent<string>                    OnDicaExibida;
        public UnityEvent                            OnCenarioConcluido;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Start()
        {
            IniciarCenario();
        }

        private void Update()
        {
            if (_timerAtivo && _timerFase > 0f)
            {
                _timerFase    -= Time.deltaTime;
                TempoRestante  = Mathf.Max(0f, _timerFase);

                if (_timerFase <= 0f)
                    HandleTimeoutFase();
            }
        }

        // ─── Fluxo principal ──────────────────────────────────────────────────────

        public void IniciarCenario()
        {
            _pontuacaoLocal  = 0;
            CenarioConcluido = false;
            FaseAtual        = ResistoresPhase.Introducao;

            ResetarResistores();
            ResetarDesafios();
            OnCenarioIniciado?.Invoke();
            Debug.Log("[Resistores] Cenário iniciado.");

            _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.LeituraCodigo));
        }

        private IEnumerator TransicaoFase(ResistoresPhase proxima)
        {
            yield return new WaitForSeconds(1f);
            MudarFase(proxima);
        }

        private void MudarFase(ResistoresPhase novaFase)
        {
            FaseAtual   = novaFase;
            _timerAtivo = false;
            Debug.Log($"[Resistores] Fase: {novaFase}");
            OnFaseMudou?.Invoke(novaFase);

            switch (novaFase)
            {
                case ResistoresPhase.LeituraCodigo:
                    ExibirDica("Lembre-se: as faixas de cor representam dígitos. Use a tabela de cores!");
                    IniciarTimer(tempoLeituraCodigo);
                    break;
                case ResistoresPhase.MedicaoMultimetro:
                    ExibirDica("Ajuste o multímetro para a escala de Ohms (Ω) antes de medir.");
                    IniciarTimer(tempoMedicao);
                    break;
                case ResistoresPhase.CircuitoSerie:
                    ExibirDica("Em série: Rt = R1 + R2 + ... A corrente é a mesma em todos.");
                    IniciarTimer(tempoCircuitoSerie);
                    break;
                case ResistoresPhase.CircuitoParalelo:
                    ExibirDica("Em paralelo: 1/Rt = 1/R1 + 1/R2 + ... A tensão é a mesma em todos.");
                    IniciarTimer(tempoCircuitoParalelo);
                    break;
                case ResistoresPhase.CircuitoMisto:
                    ExibirDica("No misto: resolva os blocos paralelos primeiro, depois some em série.");
                    IniciarTimer(tempoCircuitoMisto);
                    break;
                case ResistoresPhase.ChecklistFinal:
                    ExecutarChecklistFinal();
                    break;
                case ResistoresPhase.Concluido:
                    FinalizarCenario();
                    break;
            }
        }

        // ─── Ações do jogador ─────────────────────────────────────────────────────

        /// <summary>
        /// Jogador informa o valor lido no código de cores de um resistor.
        /// Conectar à UI de input ou ao evento de seleção de faixa no objeto 3D.
        /// </summary>
        /// <param name="resistorId">ID do resistor inspecionado.</param>
        /// <param name="valorInformadoOhms">Valor que o jogador acredita que o resistor tem.</param>
        public void SubmeterLeituraCodigo(string resistorId, float valorInformadoOhms)
        {
            if (FaseAtual != ResistoresPhase.LeituraCodigo) return;

            Resistor r = BuscarResistor(resistorId);
            if (r == null) return;

            if (r.foiLido)
            {
                OnFeedbackErro?.Invoke($"{r.nome} já foi lido.");
                return;
            }

            bool correto = r.ValorDentroTolerancia(valorInformadoOhms);
            r.foiLido       = true;
            r.leituraCorreta = correto;

            if (correto)
            {
                AdicionarPontos(pontosPorLeituraCorreta);
                OnFeedbackSucesso?.Invoke(
                    $"Correto! {r.nome} = {r.ValorNominalOhms:F0} Ω " +
                    $"(±{(int)r.tolerancia}%)."
                );
            }
            else
            {
                AdicionarPontos(penalizacaoLeituraErrada);
                OnFeedbackErro?.Invoke(
                    $"Incorreto. {r.nome}: você informou {valorInformadoOhms:F0} Ω, " +
                    $"mas o valor correto é {r.ValorNominalOhms:F0} Ω " +
                    $"(faixas: {r.faixa1}-{r.faixa2}-{r.multiplicador}-{r.tolerancia})."
                );
            }

            OnResistorLido?.Invoke(r, correto);
            Debug.Log($"[Resistores] Leitura {resistorId}: informado={valorInformadoOhms:F0} Ω | correto={correto}");

            if (TodosResistoresLidos())
                _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.MedicaoMultimetro));
        }

        /// <summary>
        /// Simula a medição com multímetro. O valor medido pode ter ruído (realismo).
        /// Conectar ao SelectEntered no objeto multímetro VR.
        /// </summary>
        /// <param name="resistorId">ID do resistor em contato com as pontas do multímetro.</param>
        /// <param name="valorMedidoOhms">Valor que o multímetro exibiu (pode incluir ruído ±2%).</param>
        public void SubmeterMedicaoMultimetro(string resistorId, float valorMedidoOhms)
        {
            if (FaseAtual != ResistoresPhase.MedicaoMultimetro) return;

            Resistor r = BuscarResistor(resistorId);
            if (r == null) return;

            if (r.foiMedido)
            {
                OnFeedbackErro?.Invoke($"{r.nome} já foi medido.");
                return;
            }

            bool correto = r.ValorDentroTolerancia(valorMedidoOhms);
            r.foiMedido      = true;
            r.medicaoCorreta = correto;

            if (correto)
            {
                AdicionarPontos(pontosPorMedicaoCorreta);
                OnFeedbackSucesso?.Invoke(
                    $"Medição de {r.nome}: {valorMedidoOhms:F1} Ω ✓ " +
                    $"(nominal: {r.ValorNominalOhms:F0} Ω)."
                );
            }
            else
            {
                OnFeedbackErro?.Invoke(
                    $"Medição suspeita! {r.nome}: {valorMedidoOhms:F1} Ω está fora da tolerância. " +
                    "Verifique o ajuste de escala do multímetro."
                );
            }

            OnResistorMedido?.Invoke(r, valorMedidoOhms, correto);
            Debug.Log($"[Resistores] Medição {resistorId}: {valorMedidoOhms:F1} Ω | correto={correto}");

            if (TodosResistoresMedidos())
                _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.CircuitoSerie));
        }

        /// <summary>
        /// Jogador monta um circuito na protoboard/bancada e informa a resistência calculada.
        /// Conectar à UI de cálculo ou ao evento de "confirmar montagem" na bancada VR.
        /// </summary>
        /// <param name="desafioId">ID do desafio de circuito.</param>
        /// <param name="resistenciaCalculadaOhms">Valor calculado/medido pelo jogador.</param>
        public void SubmeterCircuito(string desafioId, float resistenciaCalculadaOhms)
        {
            DesafioCircuito desafio = BuscarDesafio(desafioId);
            if (desafio == null)
            {
                Debug.LogWarning($"[Resistores] Desafio não encontrado: {desafioId}");
                return;
            }

            if (!FaseCompativel(desafio.tipo))
            {
                OnFeedbackErro?.Invoke("Complete a fase atual antes de avançar para este circuito.");
                return;
            }

            if (desafio.foiResolvido)
            {
                OnFeedbackErro?.Invoke("Este desafio já foi resolvido.");
                return;
            }

            float margemOhms  = desafio.resistenciaEsperada * (desafio.toleranciaCalculo / 100f);
            bool  correto     = Mathf.Abs(resistenciaCalculadaOhms - desafio.resistenciaEsperada) <= margemOhms;

            desafio.foiResolvido          = true;
            desafio.resolvidoCorretamente = correto;

            if (correto)
            {
                AdicionarPontos(desafio.pontosCertos);
                OnFeedbackSucesso?.Invoke(
                    $"Correto! {desafio.descricao}\n" +
                    $"Rt calculado: {resistenciaCalculadaOhms:F1} Ω | " +
                    $"Esperado: {desafio.resistenciaEsperada:F1} Ω."
                );
                ExibirDica(GerarExplicacaoCircuito(desafio));
            }
            else
            {
                AdicionarPontos(desafio.pontosErrado);
                OnFeedbackErro?.Invoke(
                    $"Incorreto. Você calculou {resistenciaCalculadaOhms:F1} Ω, " +
                    $"mas o esperado é ≈{desafio.resistenciaEsperada:F1} Ω. " +
                    $"Revise a fórmula de {desafio.tipo}."
                );
                ExibirDica(GerarDicaCircuito(desafio));
            }

            OnCircuitoAvaliado?.Invoke(desafio, correto);
            Debug.Log($"[Resistores] Circuito {desafioId}: calculado={resistenciaCalculadaOhms:F1} Ω | correto={correto}");

            VerificarAvancoDeFase(desafio.tipo);
        }

        // ─── Lógica de avanço de fase por tipo de circuito ────────────────────────

        private void VerificarAvancoDeFase(TipoLigacao tipo)
        {
            switch (tipo)
            {
                case TipoLigacao.Serie when DesafiosDeTipoResolvidos(TipoLigacao.Serie):
                    _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.CircuitoParalelo));
                    break;
                case TipoLigacao.Paralelo when DesafiosDeTipoResolvidos(TipoLigacao.Paralelo):
                    _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.CircuitoMisto));
                    break;
                case TipoLigacao.Misto when DesafiosDeTipoResolvidos(TipoLigacao.Misto):
                    _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.ChecklistFinal));
                    break;
            }
        }

        private bool FaseCompativel(TipoLigacao tipo)
        {
            return tipo switch
            {
                TipoLigacao.Serie     => FaseAtual == ResistoresPhase.CircuitoSerie,
                TipoLigacao.Paralelo  => FaseAtual == ResistoresPhase.CircuitoParalelo,
                TipoLigacao.Misto     => FaseAtual == ResistoresPhase.CircuitoMisto,
                _                     => false
            };
        }

        private bool DesafiosDeTipoResolvidos(TipoLigacao tipo) =>
            desafios.TrueForAll(d => d.tipo != tipo || d.foiResolvido);

        // ─── Checklist e conclusão ────────────────────────────────────────────────

        private void ExecutarChecklistFinal()
        {
            int corretos   = desafios.FindAll(d => d.resolvidoCorretamente).Count;
            int total      = desafios.Count;
            bool aprovado  = corretos == total &&
                             TodosResistoresLidos() &&
                             TodosResistoresMedidos();

            if (aprovado)
            {
                AdicionarPontos(bonusChecklistCompleto);
                OnFeedbackSucesso?.Invoke(
                    $"Excelente! Todos os {total} circuitos resolvidos corretamente. " +
                    $"Bônus: +{bonusChecklistCompleto} pts"
                );
            }
            else
            {
                OnFeedbackErro?.Invoke(
                    $"Checklist: {corretos}/{total} circuitos corretos. " +
                    "Revise os conceitos de série, paralelo e misto."
                );
            }

            _corotinaFase = StartCoroutine(TransicaoFase(ResistoresPhase.Concluido));
        }

        private void FinalizarCenario()
        {
            CenarioConcluido = true;
            _timerAtivo      = false;

            Debug.Log($"[Resistores] Cenário concluído. Pontuação local: {_pontuacaoLocal} pts");

            GameManager.Instance?.CompleteCurrentScenario();
            OnCenarioConcluido?.Invoke();
        }

        // ─── Timer ────────────────────────────────────────────────────────────────

        private void IniciarTimer(float segundos)
        {
            if (segundos <= 0f) return;
            _timerFase    = segundos;
            TempoRestante = segundos;
            _timerAtivo   = true;
        }

        private void HandleTimeoutFase()
        {
            _timerAtivo = false;
            Debug.LogWarning($"[Resistores] Tempo esgotado na fase: {FaseAtual}");
            OnFeedbackErro?.Invoke("Tempo esgotado! Avançando para a próxima fase.");

            ResistoresPhase proxima = FaseAtual switch
            {
                ResistoresPhase.LeituraCodigo    => ResistoresPhase.MedicaoMultimetro,
                ResistoresPhase.MedicaoMultimetro => ResistoresPhase.CircuitoSerie,
                ResistoresPhase.CircuitoSerie    => ResistoresPhase.CircuitoParalelo,
                ResistoresPhase.CircuitoParalelo => ResistoresPhase.CircuitoMisto,
                ResistoresPhase.CircuitoMisto    => ResistoresPhase.ChecklistFinal,
                _                                => ResistoresPhase.Concluido
            };

            _corotinaFase = StartCoroutine(TransicaoFase(proxima));
        }

        // ─── Pontuação ────────────────────────────────────────────────────────────

        private void AdicionarPontos(int pontos)
        {
            _pontuacaoLocal = Mathf.Max(0, _pontuacaoLocal + pontos);
            GameManager.Instance?.AddScore(pontos > 0 ? pontos : 0);
            OnPontuacaoAtualizada?.Invoke(_pontuacaoLocal);
        }

        public int GetPontuacaoLocal() => _pontuacaoLocal;

        // ─── Consultas de estado ──────────────────────────────────────────────────

        public bool TodosResistoresLidos()  => resistores.TrueForAll(r => r.foiLido);
        public bool TodosResistoresMedidos() => resistores.TrueForAll(r => r.foiMedido);

        public int TotalDesafiosCorretos() =>
            desafios.FindAll(d => d.resolvidoCorretamente).Count;

        /// <summary>Progresso geral do cenário (0..1).</summary>
        public float GetProgressoGeral()
        {
            int lidos   = resistores.FindAll(r => r.foiLido).Count;
            int medidos = resistores.FindAll(r => r.foiMedido).Count;
            int resolv  = desafios.FindAll(d => d.foiResolvido).Count;
            int total   = resistores.Count * 2 + desafios.Count;
            return (float)(lidos + medidos + resolv) / Mathf.Max(1, total);
        }

        // ─── Utilitários de feedback pedagógico ───────────────────────────────────

        private string GerarExplicacaoCircuito(DesafioCircuito d)
        {
            var nomes = d.idsResistores.ConvertAll(id => {
                Resistor r = BuscarResistor(id);
                return r != null ? $"{id}={r.ValorNominalOhms:F0}Ω" : id;
            });

            return d.tipo switch
            {
                TipoLigacao.Serie    => $"Série: Rt = {string.Join(" + ", nomes)} = {d.resistenciaEsperada:F1} Ω",
                TipoLigacao.Paralelo => $"Paralelo: Rt = 1/(1/{string.Join(" + 1/", nomes)}) = {d.resistenciaEsperada:F1} Ω",
                TipoLigacao.Misto    => $"Misto: resolva o paralelo interno primeiro, depois some em série. Rt = {d.resistenciaEsperada:F1} Ω",
                _                    => string.Empty
            };
        }

        private string GerarDicaCircuito(DesafioCircuito d)
        {
            return d.tipo switch
            {
                TipoLigacao.Serie    => "Dica Série: some todos os valores diretamente. Rt = R1 + R2 + ...",
                TipoLigacao.Paralelo => "Dica Paralelo: use 1/Rt = 1/R1 + 1/R2. Para 2 resistores: Rt = (R1×R2)/(R1+R2).",
                TipoLigacao.Misto    => "Dica Misto: identifique os grupos paralelos, calcule cada um, depois some os resultados em série.",
                _                    => string.Empty
            };
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private void ExibirDica(string dica)
        {
            if (!string.IsNullOrEmpty(dica))
                OnDicaExibida?.Invoke(dica);
        }

        private Resistor BuscarResistor(string id) =>
            resistores.Find(r => r.id == id);

        private DesafioCircuito BuscarDesafio(string id) =>
            desafios.Find(d => d.id == id);

        private void ResetarResistores()
        {
            foreach (Resistor r in resistores)
            {
                r.foiLido        = false;
                r.leituraCorreta = false;
                r.foiMedido      = false;
                r.medicaoCorreta = false;
                r.estaNaPlaca    = false;
            }
        }

        private void ResetarDesafios()
        {
            foreach (DesafioCircuito d in desafios)
            {
                d.foiResolvido          = false;
                d.resolvidoCorretamente = false;
            }
        }

        // ─── Cálculos estáticos de resistência ───────────────────────────────────

        /// <summary>Calcula resistência equivalente em série.</summary>
        public static float CalcularSerie(IEnumerable<float> valores)
        {
            float total = 0f;
            foreach (float v in valores) total += v;
            return total;
        }

        /// <summary>Calcula resistência equivalente em paralelo.</summary>
        public static float CalcularParalelo(IEnumerable<float> valores)
        {
            float soma = 0f;
            foreach (float v in valores)
            {
                if (v <= 0f) continue;
                soma += 1f / v;
            }
            return soma > 0f ? 1f / soma : 0f;
        }

        // ─── Debug (Editor) ───────────────────────────────────────────────────────

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void PrintStatus()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Resistores] Fase: {FaseAtual} | Pts: {_pontuacaoLocal} | Timer: {TempoRestante:F1}s");
            sb.AppendLine("  Resistores:");
            foreach (Resistor r in resistores)
            {
                string lido  = r.foiLido  ? (r.leituraCorreta  ? "L✓" : "L✗") : "L_";
                string medid = r.foiMedido ? (r.medicaoCorreta  ? "M✓" : "M✗") : "M_";
                sb.AppendLine($"    [{lido}][{medid}] {r.nome} = {r.ValorNominalOhms:F0} Ω ±{(int)r.tolerancia}%");
            }
            sb.AppendLine("  Desafios:");
            foreach (DesafioCircuito d in desafios)
            {
                string res = !d.foiResolvido ? "pendente" : (d.resolvidoCorretamente ? "correto" : "errado");
                sb.AppendLine($"    [{d.tipo}] {d.id}: {res} (esperado {d.resistenciaEsperada:F1} Ω)");
            }
            Debug.Log(sb.ToString());
        }
    }
}
