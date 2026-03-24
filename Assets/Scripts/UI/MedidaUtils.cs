namespace EletricoSeguro.UI
{
    /// <summary>
    /// Utilitários estáticos compartilhados para operação do multímetro.
    ///
    /// Usado por:
    ///   - MultimetroUI     — painel virtual de medição
    ///   - MultimetroInteraction — aparelho físico 3D no VR
    ///   - ProtoboardManager    — exibição de Rt calculado
    /// </summary>
    public static class MedidaUtils
    {
        // ─── Consultas de modo ────────────────────────────────────────────────────

        /// <summary>Retorna true se o modo corresponde a uma escala de Ohms.</summary>
        public static bool EhModoOhms(ModoMultimetro modo) => modo switch
        {
            ModoMultimetro.OhmsX1   or
            ModoMultimetro.OhmsX10  or
            ModoMultimetro.OhmsX100 or
            ModoMultimetro.OhmsX1K  or
            ModoMultimetro.OhmsX10K => true,
            _                       => false
        };

        /// <summary>
        /// Retorna o multiplicador numérico da escala.
        /// Ex.: OhmsX1K → 1000. Retorna 0 para modos não-Ohms.
        /// </summary>
        public static float FatorDaEscala(ModoMultimetro modo) => modo switch
        {
            ModoMultimetro.OhmsX1   => 1f,
            ModoMultimetro.OhmsX10  => 10f,
            ModoMultimetro.OhmsX100 => 100f,
            ModoMultimetro.OhmsX1K  => 1_000f,
            ModoMultimetro.OhmsX10K => 10_000f,
            _                       => 0f
        };

        /// <summary>Retorna o rótulo legível da escala para exibição no display.</summary>
        public static string NomeModo(ModoMultimetro modo) => modo switch
        {
            ModoMultimetro.Desligado => "OFF",
            ModoMultimetro.OhmsX1   => "Ω ×1",
            ModoMultimetro.OhmsX10  => "Ω ×10",
            ModoMultimetro.OhmsX100 => "Ω ×100",
            ModoMultimetro.OhmsX1K  => "Ω ×1k",
            ModoMultimetro.OhmsX10K => "Ω ×10k",
            ModoMultimetro.TensaoCC => "V ─",
            ModoMultimetro.TensaoCA => "V ~",
            ModoMultimetro.Corrente => "A",
            _                       => "?"
        };

        /// <summary>
        /// Sugere a escala de Ohms ideal para um dado valor de resistência.
        /// Usado em dicas pedagógicas de sobrecarga (OL) e escala inadequada.
        /// </summary>
        public static ModoMultimetro ModoIdealParaValor(float ohms)
        {
            if (ohms < 200f)     return ModoMultimetro.OhmsX1;
            if (ohms < 2_000f)   return ModoMultimetro.OhmsX10;
            if (ohms < 20_000f)  return ModoMultimetro.OhmsX100;
            if (ohms < 200_000f) return ModoMultimetro.OhmsX1K;
            return ModoMultimetro.OhmsX10K;
        }

        // ─── Formatação ───────────────────────────────────────────────────────────

        /// <summary>
        /// Formata um valor em Ohms para exibição textual com unidade automática
        /// (Ω / kΩ / MΩ). Remove zeros decimais não significativos.
        /// </summary>
        public static string FormatarOhms(float ohms)
        {
            if (ohms >= 1_000_000f) return $"{ohms / 1_000_000f:0.##} MΩ";
            if (ohms >= 1_000f)     return $"{ohms / 1_000f:0.##} kΩ";
            return $"{ohms:0.##} Ω";
        }

        /// <summary>
        /// Formata um valor em Ohms para o display LCD do multímetro.
        /// Retorna (textoNumérico, símboloUnidade) separados para preencher
        /// dois campos TMP_Text independentes.
        ///
        /// Precisão adaptativa:
        ///   ≥ 100 → 1 decimal | ≥ 10 → 2 decimais | &lt; 10 → 3 decimais
        /// </summary>
        public static (string display, string unidade) FormatarDisplay(
            float ohms, ModoMultimetro modo)
        {
            float fator = FatorDaEscala(modo);
            if (fator <= 0f) return ("----", "");

            float  leitura    = ohms / fator;
            string displayStr = leitura >= 100f ? $"{leitura:0.0}"
                              : leitura >= 10f  ? $"{leitura:0.00}"
                              :                   $"{leitura:0.000}";

            string unidade = modo switch
            {
                ModoMultimetro.OhmsX1K  or
                ModoMultimetro.OhmsX10K => "kΩ",
                _                       => "Ω"
            };

            return (displayStr, unidade);
        }
    }
}
