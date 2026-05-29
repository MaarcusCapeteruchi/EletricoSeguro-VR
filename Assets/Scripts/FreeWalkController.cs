// ─────────────────────────────────────────────────────────────────────────────
// FreeWalkController.cs  —  EletricoSeguro VR
//
// Caminhada livre em primeira pessoa (Play mode no desktop), para EXPLORAR a sala
// — sem interação/mira. Ideal para a cena informativa de Resistores.
//
//   • ANDAR : W A S D     (Shift = correr)
//   • OLHAR : mover o MOUSE
//   • ESC   : liberar o mouse  |  clicar no Game: recapturar
//
// Usa o Input System novo (Keyboard.current / Mouse.current). Controla a Main Camera.
// Não adicione junto com os DemoRunners (que já controlam a câmera).
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.InputSystem;

namespace EletricoSeguro
{
    [AddComponentMenu("EletricoSeguro/Free Walk Controller")]
    public class FreeWalkController : MonoBehaviour
    {
        [Header("Movimento")]
        [SerializeField] private float velocidade   = 3f;
        [SerializeField] private float fatorCorrida = 2f;
        [Header("Olhar")]
        [SerializeField] private float sensibilidade = 0.08f;

        private Camera _cam;
        private float  _yaw, _pitch;
        private GUIStyle _hint;

        private void Start()
        {
            // Garante um único controlador/HUD ativo na cena (cede a vez aos DemoRunners).
            if (!DemoGuard.Manter(this)) { enabled = false; return; }

            _cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (_cam != null)
            {
                Vector3 e = _cam.transform.eulerAngles;
                _yaw = e.y; _pitch = e.x;
            }
            else
            {
                Debug.LogWarning("[FreeWalkController] Nenhuma câmera encontrada na cena.");
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        private void Update()
        {
            if (_cam == null) return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            // ESC libera; clicar recaptura o mouse.
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible   = true;
            }
            if (mouse != null && Cursor.lockState != CursorLockMode.Locked
                && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible   = false;
            }

            // Olhar
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = mouse.delta.ReadValue();
                _yaw  += d.x * sensibilidade;
                _pitch = Mathf.Clamp(_pitch - d.y * sensibilidade, -85f, 85f);
                _cam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            // Andar (no plano)
            if (kb != null)
            {
                float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                if (!Mathf.Approximately(h, 0f) || !Mathf.Approximately(v, 0f))
                {
                    Vector3 f = _cam.transform.forward; f.y = 0f; f.Normalize();
                    Vector3 r = _cam.transform.right;   r.y = 0f; r.Normalize();
                    float vel = velocidade * (kb.leftShiftKey.isPressed ? fatorCorrida : 1f);
                    _cam.transform.position += (f * v + r * h).normalized * vel * Time.deltaTime;
                }
            }
        }

        private void OnGUI()
        {
            if (_hint == null)
                _hint = new GUIStyle(GUI.skin.box) { fontSize = 14, normal = { textColor = Color.white } };
            GUI.Box(new Rect(16, Screen.height - 44, 560, 30),
                "WASD: andar   •   Shift: correr   •   Mouse: olhar   •   ESC: liberar o mouse", _hint);
        }
    }
}
