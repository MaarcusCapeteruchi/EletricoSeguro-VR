using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// Efeito de hover/seleção para os cards VR do MainMenu.
    ///
    /// Responsabilidades:
    ///   - Hover (OnPointerEnter): escala 1.0 → 1.08, ativa emission do material, exibe borda brilhante
    ///   - Exit (OnPointerExit): retorna ao normal com lerp suave (0.15 s)
    ///   - Click (OnPointerClick): press de escala (0.95 por 0.1 s), exibe "Carregando...", carrega cena
    ///
    /// Integração com ScenarioCardUI:
    ///   Se ScenarioCardUI estiver no mesmo GameObject, defina escalaHover = 1.0 nele
    ///   para evitar conflito de animação. VRButtonHover assume controle total de escala.
    ///
    /// Integração com SceneLoader:
    ///   Usa SceneLoader.CarregarCena() quando disponível; fallback para SceneManager.LoadScene().
    ///   Se cenaDestino estiver vazio, o click NÃO navega — use quando ScenarioCardUI já cuida disso.
    ///
    /// Nota de performance (Cardboard):
    ///   Emission controlada via material.SetColor — nenhum post-processing envolvido.
    ///   Animações via Coroutine com Time.unscaledDeltaTime.
    /// </summary>
    [AddComponentMenu("EletricoSeguro/UI/VR Button Hover")]
    public class VRButtonHover : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        // ─── Cena de destino ──────────────────────────────────────────────────────

        [Header("Navegação")]
        [Tooltip("Nome exato da cena a carregar. Deixe vazio se a navegação for feita por ScenarioCardUI.")]
        [SerializeField] private string cenaDestino;

        [Tooltip("Tipo de transição do SceneLoader (Fade, FadeBranco, Instantaneo).")]
        [SerializeField] private TipoTransicao tipoTransicao = TipoTransicao.Fade;

        // ─── Escala ───────────────────────────────────────────────────────────────

        [Header("Escala")]
        [Tooltip("Fator de escala no hover (1.0 = tamanho normal).")]
        [SerializeField] private float escalaHover  = 1.08f;

        [Tooltip("Duração do lerp de hover/exit em segundos.")]
        [SerializeField] private float duracaoHover = 0.15f;

        [Tooltip("Fator de escala ao confirmar (press).")]
        [SerializeField] private float escalaPress  = 0.95f;

        [Tooltip("Duração da animação de press em segundos.")]
        [SerializeField] private float duracaoPress = 0.10f;

        // ─── Emission ─────────────────────────────────────────────────────────────

        [Header("Emission (Renderer 3D)")]
        [Tooltip("Renderer cujo material será trocado no hover (null = ignorado).")]
        [SerializeField] private Renderer targetRenderer;

        [Tooltip("Material padrão (idle). Pode ser o mesmo material do card em repouso.")]
        [SerializeField] private Material materialIdle;

        [Tooltip("Material com emission ativa (HoverGlow_Blue / Orange / Green).")]
        [SerializeField] private Material materialHover;

        // ─── Borda brilhante (UI Image) ───────────────────────────────────────────

        [Header("Borda Brilhante (UI Image)")]
        [Tooltip("Image de borda/outline do card. Alfa 0 = oculta; 1 = visível no hover.")]
        [SerializeField] private Image imgBorda;

        [Tooltip("Cor da borda no hover — deve combinar com a cor do card.")]
        [SerializeField] private Color corBordaHover = Color.white;

        // ─── Feedback de loading ──────────────────────────────────────────────────

        [Header("Feedback de Loading")]
        [Tooltip("Texto central que exibe 'Carregando...' ao confirmar. " +
                 "Normalmente um TMP_Text desativado no centro do Canvas.")]
        [SerializeField] private TMP_Text txtCarregando;

        [Tooltip("Mensagem exibida no txtCarregando.")]
        [SerializeField] private string mensagemCarregando = "Carregando...";

        // ─── Estado interno ───────────────────────────────────────────────────────

        private Vector3   _escalaOriginal;
        private Coroutine _corEscala;
        private Coroutine _corBorda;
        private bool      _confirmado;    // evita double-click
        private Color     _corBordaOff;   // borda com alfa 0 para interpolação

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Awake()
        {
            _escalaOriginal = transform.localScale;

            if (imgBorda != null)
            {
                _corBordaOff = new Color(corBordaHover.r, corBordaHover.g, corBordaHover.b, 0f);
                imgBorda.color = _corBordaOff;
            }
        }

        // ─── IPointerEnterHandler ─────────────────────────────────────────────────

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_confirmado) return;

            // Troca material para versão com emission
            if (targetRenderer != null && materialHover != null)
                targetRenderer.material = materialHover;

            // Escala hover
            AnimarEscala(_escalaOriginal * escalaHover, duracaoHover);

            // Borda brilhante
            AnimarBorda(corBordaHover, duracaoHover);

            AudioManager.Instance?.TocarBotaoHover();
        }

        // ─── IPointerExitHandler ──────────────────────────────────────────────────

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_confirmado) return;

            // Restaura material idle
            if (targetRenderer != null && materialIdle != null)
                targetRenderer.material = materialIdle;

            // Retorna à escala original
            AnimarEscala(_escalaOriginal, duracaoHover);

            // Oculta borda
            AnimarBorda(_corBordaOff, duracaoHover);
        }

        // ─── IPointerClickHandler ─────────────────────────────────────────────────

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_confirmado) return;
            if (string.IsNullOrEmpty(cenaDestino)) return;  // navegação delegada a ScenarioCardUI

            _confirmado = true;
            StartCoroutine(SequenciaConfirmacao());
        }

        // ─── Sequência de confirmação ─────────────────────────────────────────────

        private IEnumerator SequenciaConfirmacao()
        {
            // 1. Animação de press (encolhe e volta)
            PararAnimacoes();
            yield return LerpEscalaCoroutine(_escalaOriginal * escalaPress, duracaoPress);
            yield return LerpEscalaCoroutine(_escalaOriginal, duracaoPress);

            // 2. Exibe texto "Carregando..."
            if (txtCarregando != null)
            {
                txtCarregando.text = mensagemCarregando;
                txtCarregando.gameObject.SetActive(true);
            }

            // 3. Carrega a cena (SceneLoader cuida do fade e da tela de loading)
            if (SceneLoader.Instance != null)
                SceneLoader.Instance.CarregarCena(cenaDestino, tipoTransicao);
            else
                SceneManager.LoadScene(cenaDestino);
        }

        // ─── Animações ────────────────────────────────────────────────────────────

        private void AnimarEscala(Vector3 destino, float duracao)
        {
            if (_corEscala != null) StopCoroutine(_corEscala);
            _corEscala = StartCoroutine(LerpEscalaCoroutine(destino, duracao));
        }

        private void AnimarBorda(Color destino, float duracao)
        {
            if (imgBorda == null) return;
            if (_corBorda != null) StopCoroutine(_corBorda);
            _corBorda = StartCoroutine(LerpBordaCoroutine(destino, duracao));
        }

        private void PararAnimacoes()
        {
            if (_corEscala != null) { StopCoroutine(_corEscala); _corEscala = null; }
            if (_corBorda  != null) { StopCoroutine(_corBorda);  _corBorda  = null; }
        }

        private IEnumerator LerpEscalaCoroutine(Vector3 destino, float duracao)
        {
            Vector3 inicio = transform.localScale;
            float   t      = 0f;

            while (t < duracao)
            {
                t += Time.unscaledDeltaTime;
                float pct = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duracao));
                transform.localScale = Vector3.Lerp(inicio, destino, pct);
                yield return null;
            }

            transform.localScale = destino;
            _corEscala = null;
        }

        private IEnumerator LerpBordaCoroutine(Color destino, float duracao)
        {
            Color inicio = imgBorda.color;
            float t      = 0f;

            while (t < duracao)
            {
                t += Time.unscaledDeltaTime;
                float pct = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duracao));
                imgBorda.color = Color.Lerp(inicio, destino, pct);
                yield return null;
            }

            imgBorda.color = destino;
            _corBorda = null;
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (escalaHover <= 0f)   escalaHover   = 1.08f;
            if (escalaPress <= 0f)   escalaPress   = 0.95f;
            if (duracaoHover <= 0f)  duracaoHover  = 0.15f;
            if (duracaoPress <= 0f)  duracaoPress  = 0.10f;
        }
#endif
    }
}
