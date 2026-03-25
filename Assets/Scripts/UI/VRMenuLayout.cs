using UnityEngine;

namespace EletricoSeguro.UI
{
    /// <summary>
    /// Posiciona os cards do menu principal em arco suave ao redor do usuário.
    ///
    /// Configuração padrão:
    ///   - 3 cards em arco com raio 3 m, ângulos -30°, 0°, +30°
    ///   - Altura eye level (Y = 0 relativo ao pai)
    ///   - Cada card rotacionado para encarar o centro (onde o usuário está)
    ///
    /// Uso:
    ///   1. Adicione ao GameObject pai que contém os 3 cards como filhos.
    ///   2. Arraste cada card Transform para o array Cards no Inspector.
    ///   3. O layout é aplicado no Start() e pode ser reaplicado via Context Menu.
    ///
    /// Nota: o arco é calculado no espaço LOCAL do GameObject pai.
    ///   Para posicionar em relação à câmera, certifique-se de que o pai
    ///   esteja alinhado à câmera VR (PosicionarCanvasVR do MainMenuUI faz isso).
    /// </summary>
    [AddComponentMenu("EletricoSeguro/UI/VR Menu Layout")]
    public class VRMenuLayout : MonoBehaviour
    {
        // ─── Referências ──────────────────────────────────────────────────────────

        [Header("Cards (ordem: esquerda → centro → direita)")]
        [Tooltip("Transforms dos cards a posicionar. Tamanho 3 para o layout padrão.")]
        [SerializeField] private Transform[] cards = new Transform[3];

        // ─── Parâmetros do arco ───────────────────────────────────────────────────

        [Header("Arco")]
        [Tooltip("Distância do centro até cada card (metros).")]
        [SerializeField] private float raio = 3f;

        [Tooltip("Ângulo total do arco em graus. " +
                 "Com 3 cards, os ângulos serão -metade, 0, +metade.")]
        [SerializeField] private float anguloTotal = 60f;

        [Tooltip("Posição Y de cada card (eye level = 0).")]
        [SerializeField] private float alturaY = 0f;

        [Tooltip("Se verdadeiro, cada card será girado para encarar o centro (0,Y,0).")]
        [SerializeField] private bool encararCentro = true;

        // ─── Unity Lifecycle ──────────────────────────────────────────────────────

        private void Start()
        {
            AplicarLayout();
        }

        // ─── Layout ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Calcula e aplica as posições e rotações dos cards em arco.
        /// Pode ser chamado no Editor via Context Menu para preview.
        /// </summary>
        [ContextMenu("Aplicar Layout em Arco")]
        public void AplicarLayout()
        {
            if (cards == null || cards.Length == 0)
            {
                Debug.LogWarning("[VRMenuLayout] Nenhum card atribuído.", this);
                return;
            }

            int n = cards.Length;

            for (int i = 0; i < n; i++)
            {
                if (cards[i] == null) continue;

                float angulo = CalcularAngulo(i, n);
                float anguloRad = angulo * Mathf.Deg2Rad;

                // Posição no arco: Z aponta para frente (onde o usuário olha)
                Vector3 posicao = new Vector3(
                    Mathf.Sin(anguloRad) * raio,
                    alturaY,
                    Mathf.Cos(anguloRad) * raio
                );

                cards[i].localPosition = posicao;

                if (encararCentro)
                {
                    // Card olha de volta para o centro (origem local = posição do usuário)
                    Vector3 direcaoParaCentro = -posicao.normalized;
                    direcaoParaCentro.y = 0f;

                    if (direcaoParaCentro.sqrMagnitude > 0.001f)
                        cards[i].localRotation = Quaternion.LookRotation(direcaoParaCentro, Vector3.up);
                }
            }
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Retorna o ângulo do card de índice i, distribuído uniformemente no anguloTotal.
        /// Com n=3: índice 0 → -30°, 1 → 0°, 2 → +30°.
        /// </summary>
        private float CalcularAngulo(int indice, int total)
        {
            if (total == 1) return 0f;

            // Normaliza de 0 a 1 e mapeia para [-metade, +metade]
            float t = (float)indice / (total - 1);   // 0.0, 0.5, 1.0
            return Mathf.Lerp(-anguloTotal * 0.5f, anguloTotal * 0.5f, t);
        }

        // ─── Validação no Editor ──────────────────────────────────────────────────

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (raio <= 0f)        raio        = 3f;
            if (anguloTotal <= 0f) anguloTotal = 60f;
        }

        /// <summary>Mostra o arco como gizmo no Scene View para facilitar o ajuste.</summary>
        private void OnDrawGizmosSelected()
        {
            if (cards == null) return;

            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);

            int n = cards.Length;
            for (int i = 0; i < n; i++)
            {
                float angulo    = CalcularAngulo(i, n) * Mathf.Deg2Rad;
                Vector3 posLocal = new Vector3(
                    Mathf.Sin(angulo) * raio,
                    alturaY,
                    Mathf.Cos(angulo) * raio
                );
                Vector3 posWorld = transform.TransformPoint(posLocal);
                Gizmos.DrawWireSphere(posWorld, 0.12f);
                Gizmos.DrawLine(transform.position, posWorld);
            }
        }
#endif
    }
}
