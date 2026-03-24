using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using EletricoSeguro.UI;

namespace EletricoSeguro.Resistores
{
    /// <summary>Estado operacional da protoboard durante o cenário.</summary>
    public enum EstadoProtoboard
    {
        Inativa,        // aguardando início de desafio
        AguardandoMontagem,   // desafio ativo, slots esperando resistores
        MontandoCircuito,     // pelo menos um slot preenchido
        ProntoParaConfirmar,  // todos os slots obrigatórios preenchidos corretamente
        Confirmado,           // resultado enviado ao ScenarioManager
        Erro                  // montagem inválida detectada
    }

    /// <summary>Snapshot do resultado de cálculo de Rt para um desafio.</summary>
    public class ResultadoCalculo
    {
        public float    RtCalculado;
        public float    RtEsperado;
        public float    ErroPorcentagem;
        public bool     DentroTolerancia;
        public string   FormulaTexto;
        public TipoLigacao TipoLigacao;
    }

    /// <summary>
    /// Coordena todos os ResistorSlots da protoboard física 3D.
    ///
    /// Responsabilidades:
    ///   - Receber o desafio ativo do ScenarioManager e configurar os slots
    ///   - Ouvir inserção/remoção de resistores nos slots e recalcular Rt
    ///   - Calcular Rt para série, paralelo e misto (grupos por IndiceGrupo)
    ///   - Validar a montagem completa e chamar ScenarioManager.SubmeterCircuito
    ///   - Destacar slots vazios para orientação pedagógica
    ///   - Expor UnityEvents e propriedades de leitura para o HUD físico VR
    /// </summary>
    public class ProtoboardManager : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Referências de Cena")]
        [SerializeField] private ScenarioManager_Resistores scenarioManager;

        [Header("Slots da Protoboard")]
        [Tooltip("Todos os ResistorSlots desta protoboard. A ordem não importa — " +
                 "cada slot declara seu próprio GrupoLigacao e IndiceGrupo.")]
        [SerializeField] private List<ResistorSlot> slots = new List<ResistorSlot>();

        // ─── Display físico (VR) ──────────────────────────────────────────────────

        [Header("Display VR (opcional)")]
        [Tooltip("Renderer de um LCD/painel que exibe o Rt calculado em tempo real")]
        [SerializeField] private Renderer rendererDisplay;

        [Tooltip("Luz colorida que reflete o estado da montagem (verde=ok, vermelho=erro)")]
        [SerializeField] private Light luzEstado;

        [Tooltip("Botão físico de confirmação — habilitar apenas quando pronto")]
        [SerializeField] private GameObject botaoConfirmar;

        [Tooltip("Partículas ao confirmar montagem correta")]
        [SerializeField] private ParticleSystem particulasSucesso;

        [Tooltip("Partículas ao confirmar montagem incorreta")]
        [SerializeField] private ParticleSystem particulasErro;

        // ─── Tolerância de validação ──────────────────────────────────────────────

        [Header("Validação")]
        [Tooltip("Erro percentual máximo para considerar Rt dentro da tolerância")]
        [SerializeField, Range(0f, 20f)] private float toleranciaCalculo = 5f;

        [Tooltip("Segundos de debounce após inserção de resistor antes de recalcular")]
        [SerializeField, Range(0f, 1f)]  private float debounceRecalculo = 0.15f;

        // ─── UnityEvents ──────────────────────────────────────────────────────────

        [Header("Eventos")]
        public UnityEvent<ResultadoCalculo>   OnRtAtualizado;       // disparado a cada recalculo
        public UnityEvent<ResistorSlot>       OnSlotAlterado;       // inserção ou remoção
        public UnityEvent<ResultadoCalculo>   OnMontadoCorretamente;
        public UnityEvent<ResultadoCalculo>   OnMontadoIncorretamente;
        public UnityEvent                     OnDesafioIniciado;
        public UnityEvent                     OnDesafioReiniciado;

        // ─── Estado interno ───────────────────────────────────────────────────────

        public EstadoProtoboard Estado       { get; private set; } = EstadoProtoboard.Inativa;
        public ResultadoCalculo UltimoCalculo { get; private set; }
        public string           DesafioAtualId { get; private set; }

        private TipoLigacao    _tipoDesafio;
        private float          _rtEsperado;
        private List<string>   _idsDesafio   = new List<string>();
        private MaterialPropertyBlock _mpb;
        private Coroutine      _corDebounce;
        private Coroutine      _corFeedbackLuz;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _mpb         = new MaterialPropertyBlock();
            scenarioManager = scenarioManager != null
                              ? scenarioManager
                              : FindFirstObjectByType<ScenarioManager_Resistores>();

            if (scenarioManager == null)
                Debug.LogWarning("[ProtoboardManager] ScenarioManager_Resistores não encontrado.");
        }

        private void Start()
        {
            RegistrarCallbacksSlots();
            SetBotaoConfirmar(false);
            AtualizarDisplay("----");
            AtualizarLuzEstado(EstadoProtoboard.Inativa);
        }

        private void OnDestroy()
        {
            DesregistrarCallbacksSlots();
        }

        // ─── Registro de callbacks dos slots ─────────────────────────────────────

        private void RegistrarCallbacksSlots()
        {
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null) continue;
                slot.OnResistorInserido.AddListener(HandleResistorInserido);
                slot.OnResistorRemovido.AddListener(HandleResistorRemovido);
            }
        }

        private void DesregistrarCallbacksSlots()
        {
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null) continue;
                slot.OnResistorInserido.RemoveListener(HandleResistorInserido);
                slot.OnResistorRemovido.RemoveListener(HandleResistorRemovido);
            }
        }

        // ─── Handlers de slot ─────────────────────────────────────────────────────

        private void HandleResistorInserido(ResistorSlot slot, ResistorInteraction resistor)
        {
            if (Estado == EstadoProtoboard.Inativa) return;

            Estado = EstadoProtoboard.MontandoCircuito;
            OnSlotAlterado?.Invoke(slot);
            AgendarRecalculo();
        }

        private void HandleResistorRemovido(ResistorSlot slot, ResistorInteraction resistor)
        {
            if (Estado == EstadoProtoboard.Inativa) return;

            // Volta a destacar o slot que ficou vazio
            slot.IniciarDestaque();

            Estado = SlotsTodosPreenchidosCorretamente()
                     ? EstadoProtoboard.ProntoParaConfirmar
                     : EstadoProtoboard.MontandoCircuito;

            OnSlotAlterado?.Invoke(slot);
            AgendarRecalculo();
        }

        // ─── API pública ──────────────────────────────────────────────────────────

        /// <summary>
        /// Inicia um desafio de circuito. Configura quais slots participam e qual Rt é esperado.
        /// Chamado pelo ScenarioManager ou por um trigger de cena ao entrar na fase de circuito.
        /// </summary>
        public void IniciarDesafio(string desafioId, TipoLigacao tipo,
                                   List<string> idsResistores, float rtEsperado,
                                   float toleranciaPercent = 5f)
        {
            DesafioAtualId  = desafioId;
            _tipoDesafio    = tipo;
            _rtEsperado     = rtEsperado;
            _idsDesafio     = new List<string>(idsResistores);
            toleranciaCalculo = toleranciaPercent;

            Estado = EstadoProtoboard.AguardandoMontagem;

            ConfigurarSlots(tipo, idsResistores);
            DestagcarSlotsPendentes();

            AtualizarDisplay("0 Ω");
            AtualizarLuzEstado(EstadoProtoboard.AguardandoMontagem);
            SetBotaoConfirmar(false);

            OnDesafioIniciado?.Invoke();

            HUDManager.Instance?.ExibirDica(
                $"Monte o circuito {tipo}: {string.Join(", ", idsResistores)}. " +
                $"Rt esperado ≈ {MedidaUtils.FormatarOhms(rtEsperado)}");

            Debug.Log($"[ProtoboardManager] Desafio iniciado: {desafioId} | {tipo} | " +
                      $"Rt={rtEsperado:F1} Ω | resistores=[{string.Join(",", idsResistores)}]");
        }

        /// <summary>
        /// Esvazia todos os slots e reinicia o estado da protoboard para o desafio atual.
        /// </summary>
        public void ReiniciarDesafio()
        {
            foreach (ResistorSlot slot in slots)
                slot?.EjetarResistor();

            Estado = EstadoProtoboard.AguardandoMontagem;

            AtualizarDisplay("0 Ω");
            SetBotaoConfirmar(false);
            AtualizarLuzEstado(EstadoProtoboard.AguardandoMontagem);
            DestagcarSlotsPendentes();

            OnDesafioReiniciado?.Invoke();
            Debug.Log("[ProtoboardManager] Desafio reiniciado.");
        }

        /// <summary>
        /// Confirma a montagem atual e submete o Rt calculado ao ScenarioManager.
        /// Conectar ao botão físico de confirmação ou ao evento de seleção XR do botão.
        /// </summary>
        public void ConfirmarMontagem()
        {
            if (Estado == EstadoProtoboard.Inativa || Estado == EstadoProtoboard.Confirmado)
                return;

            // Recalcula de forma síncrona antes de confirmar
            if (_corDebounce != null) StopCoroutine(_corDebounce);
            ResultadoCalculo resultado = Recalcular();

            if (!ValidarMontagem(resultado))
                return;

            Estado = EstadoProtoboard.Confirmado;
            SetBotaoConfirmar(false);
            PararDestaques();

            scenarioManager?.SubmeterCircuito(DesafioAtualId, resultado.RtCalculado);

            if (resultado.DentroTolerancia)
            {
                particulasSucesso?.Play();
                AtualizarLuzEstado(EstadoProtoboard.Confirmado);
                HUDManager.Instance?.ExibirSucesso(
                    $"Circuito confirmado! Rt = {MedidaUtils.FormatarOhms(resultado.RtCalculado)} " +
                    $"(esperado {MedidaUtils.FormatarOhms(_rtEsperado)})");
                OnMontadoCorretamente?.Invoke(resultado);
            }
            else
            {
                particulasErro?.Play();
                AtualizarLuzEstado(EstadoProtoboard.Erro);
                HUDManager.Instance?.ExibirErro(
                    $"Rt incorreto: calculado {MedidaUtils.FormatarOhms(resultado.RtCalculado)}, " +
                    $"esperado {MedidaUtils.FormatarOhms(_rtEsperado)} (erro {resultado.ErroPorcentagem:F1}%).");
                OnMontadoIncorretamente?.Invoke(resultado);

                // Permite nova tentativa
                Estado = EstadoProtoboard.MontandoCircuito;
                SetBotaoConfirmar(true);
            }

            Debug.Log($"[ProtoboardManager] Confirmação: Rt={resultado.RtCalculado:F1} Ω | " +
                      $"ok={resultado.DentroTolerancia}");
        }

        // ─── Cálculo de Rt ────────────────────────────────────────────────────────

        private void AgendarRecalculo()
        {
            if (_corDebounce != null) StopCoroutine(_corDebounce);
            _corDebounce = StartCoroutine(DebounceRecalculo());
        }

        private WaitForSeconds _esperaDebounce;

        private IEnumerator DebounceRecalculo()
        {
            // Reconstrói o WaitForSeconds apenas se o valor configurável mudou
            if (_esperaDebounce == null)
                _esperaDebounce = new WaitForSeconds(debounceRecalculo);

            yield return _esperaDebounce;
            ResultadoCalculo resultado = Recalcular();
            AtualizarEstadoPosCalculo(resultado);
        }

        private ResultadoCalculo Recalcular()
        {
            float rt = _tipoDesafio switch
            {
                TipoLigacao.Serie    => CalcularRtSerie(),
                TipoLigacao.Paralelo => CalcularRtParalelo(),
                TipoLigacao.Misto    => CalcularRtMisto(),
                _                    => 0f
            };

            float erro = _rtEsperado > 0f
                         ? Mathf.Abs(rt - _rtEsperado) / _rtEsperado * 100f
                         : 0f;

            ResultadoCalculo resultado = new ResultadoCalculo
            {
                RtCalculado       = rt,
                RtEsperado        = _rtEsperado,
                ErroPorcentagem   = erro,
                DentroTolerancia  = erro <= toleranciaCalculo,
                FormulaTexto      = GerarFormulaTexto(_tipoDesafio, rt),
                TipoLigacao       = _tipoDesafio
            };

            UltimoCalculo = resultado;
            OnRtAtualizado?.Invoke(resultado);

            AtualizarDisplay(MedidaUtils.FormatarOhms(rt));
            return resultado;
        }

        // ── Série: Rt = R1 + R2 + ... ────────────────────────────────────────────

        private float CalcularRtSerie()
        {
            float total = 0f;
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null || !slot.EstaOcupado) continue;
                total += slot.GetValorResistor();
            }
            return total;
        }

        // ── Paralelo: 1/Rt = 1/R1 + 1/R2 + ... ─────────────────────────────────

        private float CalcularRtParalelo()
        {
            float soma = 0f;
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null || !slot.EstaOcupado) continue;
                float v = slot.GetValorResistor();
                if (v > 0f) soma += 1f / v;
            }
            return soma > 0f ? 1f / soma : 0f;
        }

        // ── Misto: agrupa por IndiceGrupo, paralelo dentro de cada grupo,
        //           depois soma os grupos em série ──────────────────────────────

        private float CalcularRtMisto()
        {
            // Mapeia indiceGrupo → lista de valores dos slots daquele grupo
            Dictionary<int, List<float>> grupos = new Dictionary<int, List<float>>();

            foreach (ResistorSlot slot in slots)
            {
                if (slot == null || !slot.EstaOcupado) continue;

                int idx = slot.IndiceGrupo;
                if (!grupos.ContainsKey(idx))
                    grupos[idx] = new List<float>();

                grupos[idx].Add(slot.GetValorResistor());
            }

            // Paralelo dentro de cada grupo, depois série entre grupos
            float rtTotal = 0f;
            foreach (KeyValuePair<int, List<float>> par in grupos)
            {
                float rtGrupo = CalcularParaleloDeValores(par.Value);
                rtTotal += rtGrupo;
            }
            return rtTotal;
        }

        private static float CalcularParaleloDeValores(List<float> valores)
        {
            float soma = 0f;
            foreach (float v in valores)
                if (v > 0f) soma += 1f / v;
            return soma > 0f ? 1f / soma : 0f;
        }

        // ─── Validação da montagem ────────────────────────────────────────────────

        private bool ValidarMontagem(ResultadoCalculo resultado)
        {
            // Verifica slots obrigatórios vazios
            List<ResistorSlot> vazios = SlotsPendentes();
            if (vazios.Count > 0)
            {
                string ids = string.Join(", ", vazios.ConvertAll(s => s.SlotId));
                HUDManager.Instance?.ExibirErro(
                    $"Slots ainda vazios: {ids}. Insira os resistores antes de confirmar.");
                AudioManager.Instance?.TocarErro();
                IniciarDestaquesLista(vazios);
                return false;
            }

            // Verifica resistores errados nos slots
            List<ResistorSlot> errados = SlotsComResistorErrado();
            if (errados.Count > 0)
            {
                string ids = string.Join(", ", errados.ConvertAll(s =>
                    $"{s.SlotId}({s.ResistorAtual?.ResistorId})"));
                HUDManager.Instance?.ExibirErro(
                    $"Resistores incorretos: {ids}. Verifique a montagem.");
                AudioManager.Instance?.TocarErro();
                return false;
            }

            return true;
        }

        // ─── Atualização de estado após cálculo ───────────────────────────────────

        private void AtualizarEstadoPosCalculo(ResultadoCalculo resultado)
        {
            bool prontoParaConfirmar = SlotsTodosPreenchidosCorretamente();

            if (prontoParaConfirmar)
            {
                Estado = EstadoProtoboard.ProntoParaConfirmar;
                SetBotaoConfirmar(true);
                AtualizarLuzEstado(resultado.DentroTolerancia
                    ? EstadoProtoboard.ProntoParaConfirmar
                    : EstadoProtoboard.Erro);
            }
            else
            {
                Estado = EstadoProtoboard.MontandoCircuito;
                SetBotaoConfirmar(false);
                AtualizarLuzEstado(EstadoProtoboard.MontandoCircuito);
            }
        }

        // ─── Configuração de slots para o desafio ────────────────────────────────

        private void ConfigurarSlots(TipoLigacao tipo, List<string> idsResistores)
        {
            // Desativa todos os slots que não pertencem ao desafio
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null) continue;
                bool pertenceAoDesafio = PertenceAoDesafio(slot, idsResistores);
                slot.SetAtivo(pertenceAoDesafio);
                slot.PararDestaque();
            }
        }

        private bool PertenceAoDesafio(ResistorSlot slot, List<string> ids)
        {
            if (string.IsNullOrEmpty(slot.ResistorEsperado)) return false;
            return ids.Contains(slot.ResistorEsperado);
        }

        // ─── Destaque pedagógico ──────────────────────────────────────────────────

        private void DestagcarSlotsPendentes()
        {
            foreach (ResistorSlot slot in SlotsPendentes())
                slot.IniciarDestaque();
        }

        private void IniciarDestaquesLista(List<ResistorSlot> lista)
        {
            foreach (ResistorSlot slot in lista)
                slot?.IniciarDestaque();
        }

        private void PararDestaques()
        {
            foreach (ResistorSlot slot in slots)
                slot?.PararDestaque();
        }

        // ─── Consultas de estado ──────────────────────────────────────────────────

        private List<ResistorSlot> SlotsPendentes()
        {
            return slots.FindAll(s =>
                s != null && !s.EstaOcupado &&
                !string.IsNullOrEmpty(s.ResistorEsperado) &&
                _idsDesafio.Contains(s.ResistorEsperado));
        }

        private List<ResistorSlot> SlotsComResistorErrado()
        {
            return slots.FindAll(s =>
                s != null && s.EstaOcupado && !s.EstaCorreto);
        }

        private bool SlotsTodosPreenchidosCorretamente()
        {
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null) continue;
                if (string.IsNullOrEmpty(slot.ResistorEsperado)) continue;
                if (!_idsDesafio.Contains(slot.ResistorEsperado)) continue;
                if (!slot.EstaOcupado || !slot.EstaCorreto) return false;
            }
            return true;
        }

        /// <summary>
        /// Retorna quantos slots do desafio ativo estão corretamente preenchidos.
        /// Exposto para o HUD físico exibir progresso "2/3 slots".
        /// </summary>
        public (int preenchidos, int total) GetProgressoSlots()
        {
            int total       = 0;
            int preenchidos = 0;
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null || !_idsDesafio.Contains(slot.ResistorEsperado)) continue;
                total++;
                if (slot.EstaOcupado && slot.EstaCorreto) preenchidos++;
            }
            return (preenchidos, total);
        }

        // ─── Display e feedback visual ────────────────────────────────────────────

        private void AtualizarDisplay(string texto)
        {
            if (rendererDisplay == null) return;
            rendererDisplay.GetPropertyBlock(_mpb);
            // Usa _DisplayText se o shader suportar; caso contrário, usa _BaseColor como fallback
            // Para texto real use TextMeshPro no GameObject filho do display
            _mpb.SetColor("_EmissionColor", Color.black);
            rendererDisplay.SetPropertyBlock(_mpb);

            // Tenta atualizar TextMeshPro filho do display
            TMPro.TMP_Text tmp = rendererDisplay.GetComponentInChildren<TMPro.TMP_Text>();
            if (tmp != null) tmp.text = texto;
        }

        private void AtualizarLuzEstado(EstadoProtoboard estado)
        {
            if (luzEstado == null) return;

            (Color cor, bool ativa) = estado switch
            {
                EstadoProtoboard.Inativa              => (Color.gray,    false),
                EstadoProtoboard.AguardandoMontagem   => (Color.yellow,  true),
                EstadoProtoboard.MontandoCircuito     => (Color.yellow,  true),
                EstadoProtoboard.ProntoParaConfirmar  => (Color.green,   true),
                EstadoProtoboard.Confirmado           => (Color.green,   true),
                EstadoProtoboard.Erro                 => (Color.red,     true),
                _                                     => (Color.gray,    false)
            };

            luzEstado.color   = cor;
            luzEstado.enabled = ativa;

            if (_corFeedbackLuz != null) StopCoroutine(_corFeedbackLuz);
            if (estado == EstadoProtoboard.ProntoParaConfirmar)
                _corFeedbackLuz = StartCoroutine(PulsarLuz());
        }

        private IEnumerator PulsarLuz()
        {
            float intensidadeBase = luzEstado.intensity;
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime * 3f;
                luzEstado.intensity = intensidadeBase * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
        }

        private void SetBotaoConfirmar(bool ativo)
        {
            if (botaoConfirmar != null)
                botaoConfirmar.SetActive(ativo);
        }

        // ─── Texto de fórmula pedagógica ──────────────────────────────────────────

        private string GerarFormulaTexto(TipoLigacao tipo, float rt)
        {
            List<string> valoresSlotsOcupados = new List<string>();
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null || !slot.EstaOcupado) continue;
                valoresSlotsOcupados.Add(MedidaUtils.FormatarOhms(slot.GetValorResistor()));
            }

            if (valoresSlotsOcupados.Count == 0)
                return "Rt = 0 Ω";

            return tipo switch
            {
                TipoLigacao.Serie =>
                    $"Rt = {string.Join(" + ", valoresSlotsOcupados)} = {MedidaUtils.FormatarOhms(rt)}",
                TipoLigacao.Paralelo =>
                    $"1/Rt = {string.Join(" + ", valoresSlotsOcupados.ConvertAll(v => $"1/{v}"))} → Rt = {MedidaUtils.FormatarOhms(rt)}",
                TipoLigacao.Misto =>
                    $"Rt (misto) = {MedidaUtils.FormatarOhms(rt)} [paralelo interno + série]",
                _ =>
                    $"Rt = {MedidaUtils.FormatarOhms(rt)}"
            };
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (slots == null || slots.Count == 0)
                Debug.LogWarning("[ProtoboardManager] Nenhum slot atribuído.", this);

            // Avisa sobre IDs de slot duplicados
            HashSet<string> ids = new HashSet<string>();
            foreach (ResistorSlot slot in slots)
            {
                if (slot == null) continue;
                if (!ids.Add(slot.SlotId))
                    Debug.LogWarning($"[ProtoboardManager] SlotId duplicado: '{slot.SlotId}'.", this);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Desenha linhas de ligação entre slots para visualizar o circuito
            if (slots == null || slots.Count < 2) return;

            Gizmos.color = _tipoDesafio switch
            {
                TipoLigacao.Serie    => Color.green,
                TipoLigacao.Paralelo => Color.cyan,
                TipoLigacao.Misto    => Color.yellow,
                _                    => Color.white
            };

            for (int i = 0; i < slots.Count - 1; i++)
            {
                if (slots[i] == null || slots[i + 1] == null) continue;
                Gizmos.DrawLine(slots[i].transform.position, slots[i + 1].transform.position);
            }

            // Fecha o loop para paralelo/misto
            if ((_tipoDesafio == TipoLigacao.Paralelo || _tipoDesafio == TipoLigacao.Misto)
                && slots.Count > 1 && slots[0] != null && slots[^1] != null)
            {
                Gizmos.DrawLine(slots[^1].transform.position, slots[0].transform.position);
            }
        }
#endif
    }
}
