namespace SmartLine.Core.Plc;

/// <summary>Cria a fonte de leituras de uma medição: PLC de verdade ou simulador.</summary>
public interface IFabricaFontePlc
{
    /// <summary>Não conecta: a fonte só abre a conexão na primeira leitura.</summary>
    IFontePlc Criar(ConexaoPlc conexao, TabelaPlc tabela);
}
