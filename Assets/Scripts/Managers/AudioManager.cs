using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EletricoSeguro
{
    // ─── Tipos ────────────────────────────────────────────────────────────────────

    /// <summary>Categorias de efeitos sonoros do projeto.</summary>
    public enum SomID
    {
        // Feedback geral
        Sucesso,
        Erro,
        Dica,
        Timeout,
        Pontuacao,
        PontuacaoNegativa,
        Conquista,
        CenarioConcluido,

        // Navegação / UI
        BotaoClick,
        BotaoHover,
        PainelAbrir,
        PainelFechar,
        Carregando,

        // NR-10 / EPI
        EPI_Identificado,
        EPI_Verificado,
        EPI_Equipado,
        EPI_Invalido,

        // Instalação Elétrica
        Instalacao_DisjuntorDesligar,
        Instalacao_DisjuntorLigar,
        Instalacao_VerificacaoTensao,
        Instalacao_CaboConectado,
        Instalacao_CaboErro,
        Instalacao_ChaveAperto,

        // Resistores
        Resistores_LeituraCerta,
        Resistores_LeituraErrada,
        Resistores_Medicao,
        Resistores_CircuitoMontado,
        Resistores_CircuitoErro,
        Resistores_Multimetro,
    }

    /// <summary>Entrada de som mapeada no Inspector.</summary>
    [System.Serializable]
    public class EntradaSom
    {
        public SomID         id;
        public AudioClip     clip;
        [Range(0f, 1f)]
        public float         volume    = 1f;
        [Range(0.5f, 2f)]
        public float         pitch     = 1f;
        [Range(0f, 0.1f)]
        public float         variacao  = 0.05f;   // variação aleatória de pitch
        public bool          loop      = false;
    }

    // ─── AudioManager ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Gerenciador centralizado de áudio do EletricoSeguro VR.
    /// Singleton persistente entre cenas.
    ///
    /// Funcionalidades:
    ///   - Pool de AudioSources para efeitos (SFX) sem alocação por chamada
    ///   - Canal dedicado para música ambiente
    ///   - Canal dedicado para narração/voz (um de cada vez, cancelável)
    ///   - Volume global, SFX e música independentes com persistência via PlayerPrefs
    ///   - Fade in/out de música
    ///   - Posicionamento 3D opcional para sons de objeto
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        // ─── Singleton ────────────────────────────────────────────────────────────

        public static AudioManager Instance { get; private set; }

        // ─── Configuração de sons ─────────────────────────────────────────────────

        [Header("Biblioteca de Sons")]
        [SerializeField] private List<EntradaSom> biblioteca = new List<EntradaSom>();

        // ─── Canais de áudio ──────────────────────────────────────────────────────

        [Header("Canais Dedicados")]
        [SerializeField] private AudioSource canalMusica;
        [SerializeField] private AudioSource canalNarracao;

        [Header("Pool de SFX")]
        [Tooltip("Número de AudioSources disponíveis simultaneamente para efeitos")]
        [SerializeField] private int tamanhoPoo = 8;

        // ─── Volume ───────────────────────────────────────────────────────────────

        [Header("Volume Inicial")]
        [SerializeField, Range(0f, 1f)] private float volumeGlobal  = 1f;
        [SerializeField, Range(0f, 1f)] private float volumeSFX     = 1f;
        [SerializeField, Range(0f, 1f)] private float volumeMusica  = 0.4f;
        [SerializeField, Range(0f, 1f)] private float volumeNarracao = 1f;

        // ─── Constantes PlayerPrefs ───────────────────────────────────────────────

        private const string PrefGlobal   = "audio_global";
        private const string PrefSFX      = "audio_sfx";
        private const string PrefMusica   = "audio_musica";
        private const string PrefNarracao = "audio_narracao";

        // ─── Estado interno ───────────────────────────────────────────────────────

        private AudioSource[]          _poolSFX;
        private int                    _poolIndex    = 0;
        private Dictionary<SomID, EntradaSom> _mapa  = new Dictionary<SomID, EntradaSom>();
        private Coroutine              _corFadeMusica;
        private Coroutine              _corFadeNarracao;

        // ─── Propriedades de volume ───────────────────────────────────────────────

        public float VolumeGlobal
        {
            get => volumeGlobal;
            set { volumeGlobal = Mathf.Clamp01(value); AplicarVolumes(); SalvarPrefs(); }
        }

        public float VolumeSFX
        {
            get => volumeSFX;
            set { volumeSFX = Mathf.Clamp01(value); AplicarVolumes(); SalvarPrefs(); }
        }

        public float VolumeMusica
        {
            get => volumeMusica;
            set { volumeMusica = Mathf.Clamp01(value); AplicarVolumes(); SalvarPrefs(); }
        }

        public float VolumeNarracao
        {
            get => volumeNarracao;
            set { volumeNarracao = Mathf.Clamp01(value); AplicarVolumes(); SalvarPrefs(); }
        }

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            CarregarPrefs();
            ConstruirMapa();
            CriarPoolSFX();
            AplicarVolumes();
        }

        // ─── Inicialização ────────────────────────────────────────────────────────

        private void ConstruirMapa()
        {
            _mapa.Clear();
            foreach (EntradaSom entrada in biblioteca)
            {
                if (!_mapa.ContainsKey(entrada.id))
                    _mapa[entrada.id] = entrada;
                else
                    Debug.LogWarning($"[AudioManager] SomID duplicado: {entrada.id}");
            }
        }

        private void CriarPoolSFX()
        {
            _poolSFX = new AudioSource[tamanhoPoo];
            for (int i = 0; i < tamanhoPoo; i++)
            {
                GameObject go = new GameObject($"SFX_Pool_{i}");
                go.transform.SetParent(transform);
                _poolSFX[i] = go.AddComponent<AudioSource>();
                _poolSFX[i].playOnAwake = false;
            }
        }

        // ─── API pública — SFX ────────────────────────────────────────────────────

        /// <summary>Reproduz um efeito sonoro 2D (UI, feedback).</summary>
        public void Tocar(SomID id)
        {
            if (!_mapa.TryGetValue(id, out EntradaSom entrada) || entrada.clip == null)
            {
                Debug.LogWarning($"[AudioManager] Som não encontrado ou sem clip: {id}");
                return;
            }

            AudioSource source = ProximoSourceDoPool();
            ConfigurarSource(source, entrada, null);
            source.Play();
        }

        /// <summary>Reproduz um efeito sonoro posicionado no espaço 3D.</summary>
        public void Tocar3D(SomID id, Vector3 posicao)
        {
            if (!_mapa.TryGetValue(id, out EntradaSom entrada) || entrada.clip == null) return;

            AudioSource source = ProximoSourceDoPool();
            source.transform.position = posicao;
            ConfigurarSource(source, entrada, posicao);
            source.Play();
        }

        /// <summary>Reproduz um efeito sonoro anexado a um Transform (segue o objeto).</summary>
        public void TocarAnexado(SomID id, Transform alvo)
        {
            if (!_mapa.TryGetValue(id, out EntradaSom entrada) || entrada.clip == null) return;
            if (alvo == null) { Tocar(id); return; }

            AudioSource source = ProximoSourceDoPool();
            source.transform.SetParent(alvo);
            source.transform.localPosition = Vector3.zero;
            ConfigurarSource(source, entrada, alvo.position);
            source.Play();
            StartCoroutine(LiberarAoTerminar(source, alvo));
        }

        /// <summary>Para todos os SFX do pool imediatamente.</summary>
        public void PararTodosSFX()
        {
            foreach (AudioSource s in _poolSFX)
                if (s.isPlaying) s.Stop();
        }

        // ─── API pública — Música ─────────────────────────────────────────────────

        /// <summary>Inicia a música ambiente com fade in.</summary>
        public void TocarMusica(AudioClip clip, float fadeDuracao = 1.5f, bool loop = true)
        {
            if (canalMusica == null) return;

            if (_corFadeMusica != null) StopCoroutine(_corFadeMusica);
            _corFadeMusica = StartCoroutine(FadeMusica(clip, fadeDuracao, loop));
        }

        /// <summary>Para a música com fade out.</summary>
        public void PararMusica(float fadeDuracao = 1f)
        {
            if (canalMusica == null || !canalMusica.isPlaying) return;
            if (_corFadeMusica != null) StopCoroutine(_corFadeMusica);
            _corFadeMusica = StartCoroutine(FadeOut(canalMusica, fadeDuracao));
        }

        private IEnumerator FadeMusica(AudioClip novoClip, float duracao, bool loop)
        {
            // Fade out do clip atual
            if (canalMusica.isPlaying)
            {
                yield return FadeOut(canalMusica, duracao * 0.5f);
                canalMusica.Stop();
            }

            canalMusica.clip = novoClip;
            canalMusica.loop = loop;
            canalMusica.volume = 0f;
            canalMusica.Play();

            // Fade in do novo clip
            float t = 0f;
            float alvo = volumeMusica * volumeGlobal;
            while (t < duracao * 0.5f)
            {
                t += Time.unscaledDeltaTime;
                canalMusica.volume = Mathf.Lerp(0f, alvo, t / (duracao * 0.5f));
                yield return null;
            }
            canalMusica.volume = alvo;
        }

        private IEnumerator FadeOut(AudioSource source, float duracao)
        {
            float inicio = source.volume;
            float t = 0f;
            while (t < duracao)
            {
                t += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(inicio, 0f, t / duracao);
                yield return null;
            }
            source.volume = 0f;
        }

        // ─── API pública — Narração ───────────────────────────────────────────────

        /// <summary>
        /// Reproduz um clip de narração/voz. Interrompe a narração anterior.
        /// </summary>
        public void TocarNarracao(AudioClip clip, float delaySegundos = 0f)
        {
            if (canalNarracao == null || clip == null) return;

            if (_corFadeNarracao != null) StopCoroutine(_corFadeNarracao);
            _corFadeNarracao = StartCoroutine(IniciarNarracao(clip, delaySegundos));
        }

        /// <summary>Interrompe a narração atual com fade rápido.</summary>
        public void PararNarracao()
        {
            if (canalNarracao == null) return;
            if (_corFadeNarracao != null) StopCoroutine(_corFadeNarracao);
            StartCoroutine(FadeOut(canalNarracao, 0.2f));
        }

        public bool NarracaoAtiva => canalNarracao != null && canalNarracao.isPlaying;

        private IEnumerator IniciarNarracao(AudioClip clip, float delay)
        {
            if (canalNarracao.isPlaying)
                yield return FadeOut(canalNarracao, 0.15f);

            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            canalNarracao.clip   = clip;
            canalNarracao.volume = volumeNarracao * volumeGlobal;
            canalNarracao.loop   = false;
            canalNarracao.Play();
        }

        // ─── Atalhos semânticos para os cenários ──────────────────────────────────

        // Feedback geral
        public void TocarSucesso()          => Tocar(SomID.Sucesso);
        public void TocarErro()             => Tocar(SomID.Erro);
        public void TocarDica()             => Tocar(SomID.Dica);
        public void TocarTimeout()          => Tocar(SomID.Timeout);
        public void TocarConquista()        => Tocar(SomID.Conquista);
        public void TocarCenarioConcluido() => Tocar(SomID.CenarioConcluido);
        public void TocarPontuacao(bool positivo) =>
            Tocar(positivo ? SomID.Pontuacao : SomID.PontuacaoNegativa);

        // NR-10 / EPI
        public void TocarEPIIdentificado()  => Tocar(SomID.EPI_Identificado);
        public void TocarEPIVerificado()    => Tocar(SomID.EPI_Verificado);
        public void TocarEPIEquipado()      => Tocar(SomID.EPI_Equipado);
        public void TocarEPIInvalido()      => Tocar(SomID.EPI_Invalido);

        // Instalação Elétrica
        public void TocarDisjuntorDesligar()  => Tocar(SomID.Instalacao_DisjuntorDesligar);
        public void TocarDisjuntorLigar()     => Tocar(SomID.Instalacao_DisjuntorLigar);
        public void TocarVerificacaoTensao()  => Tocar(SomID.Instalacao_VerificacaoTensao);
        public void TocarCaboConectado()      => Tocar(SomID.Instalacao_CaboConectado);
        public void TocarCaboErro()           => Tocar(SomID.Instalacao_CaboErro);

        // Resistores
        public void TocarLeituraCerta()       => Tocar(SomID.Resistores_LeituraCerta);
        public void TocarLeituraErrada()      => Tocar(SomID.Resistores_LeituraErrada);
        public void TocarMedicao()            => Tocar(SomID.Resistores_Medicao);
        public void TocarCircuitoMontado()    => Tocar(SomID.Resistores_CircuitoMontado);
        public void TocarCircuitoErro()       => Tocar(SomID.Resistores_CircuitoErro);
        public void TocarConexao()            => Tocar(SomID.Instalacao_CaboConectado);

        // UI
        public void TocarBotaoClick()  => Tocar(SomID.BotaoClick);
        public void TocarBotaoHover()  => Tocar(SomID.BotaoHover);
        public void TocarPainelAbrir() => Tocar(SomID.PainelAbrir);
        public void TocarPainelFechar() => Tocar(SomID.PainelFechar);

        // ─── Volume ───────────────────────────────────────────────────────────────

        private void AplicarVolumes()
        {
            if (canalMusica   != null) canalMusica.volume   = volumeMusica   * volumeGlobal;
            if (canalNarracao != null) canalNarracao.volume = volumeNarracao * volumeGlobal;
            // SFX: aplicado individualmente no momento do Play
        }

        private void CarregarPrefs()
        {
            volumeGlobal   = PlayerPrefs.GetFloat(PrefGlobal,   volumeGlobal);
            volumeSFX      = PlayerPrefs.GetFloat(PrefSFX,      volumeSFX);
            volumeMusica   = PlayerPrefs.GetFloat(PrefMusica,   volumeMusica);
            volumeNarracao = PlayerPrefs.GetFloat(PrefNarracao, volumeNarracao);
        }

        private void SalvarPrefs()
        {
            PlayerPrefs.SetFloat(PrefGlobal,   volumeGlobal);
            PlayerPrefs.SetFloat(PrefSFX,      volumeSFX);
            PlayerPrefs.SetFloat(PrefMusica,   volumeMusica);
            PlayerPrefs.SetFloat(PrefNarracao, volumeNarracao);
            PlayerPrefs.Save();
        }

        // ─── Pool de SFX ──────────────────────────────────────────────────────────

        private AudioSource ProximoSourceDoPool()
        {
            // Tenta encontrar um source livre; se todos ocupados, roda em round-robin
            for (int i = 0; i < _poolSFX.Length; i++)
            {
                int idx = (_poolIndex + i) % _poolSFX.Length;
                if (!_poolSFX[idx].isPlaying)
                {
                    _poolIndex = (idx + 1) % _poolSFX.Length;
                    return _poolSFX[idx];
                }
            }
            // Pool cheio: sobrescreve o mais antigo
            AudioSource sobrescrito = _poolSFX[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _poolSFX.Length;
            return sobrescrito;
        }

        private void ConfigurarSource(AudioSource source, EntradaSom entrada, Vector3? posicao3D)
        {
            source.transform.SetParent(transform);
            source.clip         = entrada.clip;
            source.volume       = entrada.volume * volumeSFX * volumeGlobal;
            source.pitch        = entrada.pitch + Random.Range(-entrada.variacao, entrada.variacao);
            source.loop         = entrada.loop;
            source.spatialBlend = posicao3D.HasValue ? 1f : 0f;  // 0=2D, 1=3D
            source.minDistance  = 1f;
            source.maxDistance  = 20f;

            if (posicao3D.HasValue)
                source.transform.position = posicao3D.Value;
        }

        private IEnumerator LiberarAoTerminar(AudioSource source, Transform pai)
        {
            yield return new WaitWhile(() => source.isPlaying);
            source.transform.SetParent(transform);
            source.transform.localPosition = Vector3.zero;
        }

        // ─── Debug (Editor) ───────────────────────────────────────────────────────

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void PrintStatus()
        {
            int ativos = 0;
            foreach (AudioSource s in _poolSFX)
                if (s.isPlaying) ativos++;

            Debug.Log(
                $"[AudioManager] Pool: {ativos}/{_poolSFX.Length} ativos | " +
                $"Música: {(canalMusica != null && canalMusica.isPlaying ? canalMusica.clip?.name : "parada")} | " +
                $"Narração: {(NarracaoAtiva ? canalNarracao.clip?.name : "inativa")} | " +
                $"Vol: G={volumeGlobal:F2} SFX={volumeSFX:F2} Mus={volumeMusica:F2}"
            );
        }
    }
}
