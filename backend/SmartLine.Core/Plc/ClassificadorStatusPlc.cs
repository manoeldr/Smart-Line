namespace SmartLine.Core.Plc;

/// <summary>
/// Diz qual linha da tabela corresponde ao valor de status lido do PLC.
/// Puro: não sabe o que cada status significa; quem define é a tabela (ADR 0012).
/// </summary>
public static class ClassificadorStatusPlc
{
    /// <summary>
    /// Linha da tabela para o valor lido, ou nulo quando o valor não está na tabela
    /// (inclusive 0 na leitura por bit: PLC recém-ligado, nenhuma condição ativa).
    /// Nulo não é parada nem produção: quem chama mantém a situação anterior.
    /// </summary>
    public static StatusPlc? Classificar(TabelaPlc tabela, long valor)
    {
        foreach (var status in tabela.Status)
        {
            var bate = tabela.LeituraStatus == LeituraStatusPlc.PorBit
                ? (valor & status.Valor) != 0
                : valor == status.Valor;

            if (bate)
                return status;
        }

        return null;
    }
}
