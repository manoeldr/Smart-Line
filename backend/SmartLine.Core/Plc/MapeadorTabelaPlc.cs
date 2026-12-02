using SmartLine.Core.Entities.Global;

namespace SmartLine.Core.Plc;

/// <summary>Converte a tabela de PLC entre a forma gravada e o modelo puro.</summary>
public static class MapeadorTabelaPlc
{
    /// <summary>Modelo puro a partir do cadastro (com Dados e Status carregados).</summary>
    /// <exception cref="ArgumentException">O cadastro guardado não forma uma tabela válida.</exception>
    public static TabelaPlc ParaModelo(TabelaPlcCadastro cadastro) => new(
        cadastro.Nome,
        cadastro.LeituraStatus,
        cadastro.Dados
            .OrderBy(d => d.Dado)
            .Select(d => new PontoPlc(d.Dado, d.Tipo, d.Endereco, d.Bit)),
        cadastro.Status
            .OrderBy(s => s.Ordem)
            .Select(s => new StatusPlc(s.Valor, s.Texto, s.ContaComo)));

    /// <summary>Linhas de dados para gravar.</summary>
    public static List<TabelaPlcDado> Dados(TabelaPlc tabela, Guid tabelaPlcId) =>
        tabela.Pontos
            .Select(p => new TabelaPlcDado
            {
                Id = Guid.NewGuid(),
                TabelaPlcId = tabelaPlcId,
                Dado = p.Dado,
                Tipo = p.Tipo,
                Endereco = p.Byte,
                Bit = p.Bit
            })
            .ToList();

    /// <summary>Linhas de status para gravar, com a ordem da tabela.</summary>
    public static List<TabelaPlcStatus> Status(TabelaPlc tabela, Guid tabelaPlcId) =>
        tabela.Status
            .Select((s, indice) => new TabelaPlcStatus
            {
                Id = Guid.NewGuid(),
                TabelaPlcId = tabelaPlcId,
                Ordem = indice,
                Valor = s.Valor,
                Texto = s.Texto,
                ContaComo = s.ContaComo
            })
            .ToList();
}
