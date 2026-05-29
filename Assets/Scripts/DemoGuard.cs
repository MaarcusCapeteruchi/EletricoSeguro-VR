// ─────────────────────────────────────────────────────────────────────────────
// DemoGuard.cs  —  EletricoSeguro VR
//
// Garante que apenas UM controlador de demo (com HUD) fique ativo por cena,
// eliminando HUDs sobrepostos — não importa quantos/quais controladores sobrem.
//
// Prioridade (maior vence):
//   3 = *DemoRunner de cenário (NR10/Instalacao/Resistores)
//   2 = MainMenuDemoRunner
//   1 = FreeWalkController
// Empate de prioridade → fica o de menor InstanceID (determinístico).
// ─────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace EletricoSeguro
{
    public static class DemoGuard
    {
        private static int Prioridade(string typeName)
        {
            if (typeName == "FreeWalkController")  return 1;
            if (typeName == "MainMenuDemoRunner")  return 2;
            if (typeName.EndsWith("DemoRunner"))   return 3;
            return 0; // não é controlador
        }

        /// <summary>
        /// Retorna true se ESTE controlador deve permanecer ativo; false se deve se
        /// desativar (porque há outro de maior prioridade — ou empate com ID menor).
        /// </summary>
        public static bool Manter(MonoBehaviour self)
        {
            int meuPrio = Prioridade(self.GetType().Name);
            int meuId   = self.GetInstanceID();

            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (mb == null || mb == self) continue;
                int p = Prioridade(mb.GetType().Name);
                if (p == 0) continue;

                if (p > meuPrio || (p == meuPrio && mb.GetInstanceID() < meuId))
                {
                    Debug.Log($"[DemoGuard] '{self.GetType().Name}' desativado (outro controlador tem prioridade).");
                    return false;
                }
            }
            return true;
        }
    }
}
