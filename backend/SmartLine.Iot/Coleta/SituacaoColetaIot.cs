using SmartLine.Core.Coleta;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Iot;

namespace SmartLine.Iot.Coleta;

/// <summary>
/// Foto do estado de uma máquina em coleta, tirada depois de cada mensagem
/// processada. Imutável: pode ser lida de qualquer thread (tela ao vivo, passo 5).
/// </summary>
/// <param name="ProducaoPendente">Apurada desde a última consolidação, ainda não gravada.</param>
/// <param name="Sensores">Último valor bruto de cada sensor de estado lido (por WISE e canal).</param>
/// <param name="SensoresEmFalha">Sensores que, pelas regras do seu WISE, estão do lado da falha agora.</param>
/// <param name="Contadores">Último valor bruto de cada contador lido (por WISE e canal).</param>
/// <param name="WisesCalados">WISE em uso que estão sem publicar há mais que o tempo limite (vazio = todos falam).</param>
public sealed record SituacaoColetaIot(
    Guid MaquinaLinhaId,
    Guid AcompanhamentoId,
    SituacaoMaquina Situacao,
    ClassificacaoParada? ClassificacaoAtual,
    DateTime? InicioParadaUtc,
    DateTime? UltimaAmostraUtc,
    ProducaoPendente ProducaoPendente,
    IReadOnlyDictionary<EntradaWise, bool> Sensores,
    IReadOnlySet<EntradaWise> SensoresEmFalha,
    IReadOnlyDictionary<EntradaWise, uint> Contadores,
    IReadOnlySet<int>? WisesCalados = null);

/// <summary>Um IP que publicou no broker desde que o backend subiu (em medição ou livre).</summary>
/// <param name="ClientId">Identificação MQTT configurada no WISE (ajuda a saber qual é).</param>
/// <param name="Topico">Tópico da última mensagem (no WISE real, traz o MAC).</param>
/// <param name="Mensagens">Quantas mensagens chegaram desse IP desde que o backend subiu.</param>
public sealed record WiseVisto(string EnderecoIp, string ClientId, string Topico, DateTime UltimaMensagemUtc, long Mensagens);
