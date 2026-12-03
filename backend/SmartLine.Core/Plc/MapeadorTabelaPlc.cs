using SmartLine.Core.Entities.Global;

namespace SmartLine.Core.Plc;

/// <summary>Converte a tabela de PLC entre a forma gravada e o modelo puro.</summary>
public static class MapeadorTabelaPlc
{
    /// <summary>Modelo puro a partir do cadastro (com as Linhas carregadas).</summary>
    /// <exception cref="ArgumentException">O cadastro guardado não forma uma tabela válida.</exception>
    public static TabelaPlc ParaModelo(TabelaPlcCadastro cadastro) => new(
        cadastro.Nome,
        cadastro.NumeroDb,
        cadastro.Linhas
            .OrderBy(l => l.Ordem)
            .Select(l => new LinhaPlc(l.Texto, l.Obrigatorio, l.Tipo, l.Endereco, l.Bit, l.Uso, l.Valor)));

    /// <summary>Linhas para gravar, com a ordem da tabela.</summary>
    public static List<TabelaPlcLinha> Linhas(TabelaPlc tabela, Guid tabelaPlcId) =>
        tabela.Linhas
            .Select((l, indice) => new TabelaPlcLinha
            {
                Id = Guid.NewGuid(),
                TabelaPlcId = tabelaPlcId,
                Ordem = indice,
                Texto = l.Texto,
                Obrigatorio = l.Obrigatorio,
                Tipo = l.Tipo,
                Endereco = l.Byte,
                Bit = l.Bit,
                Uso = l.Uso,
                Valor = l.Valor
            })
            .ToList();
}
