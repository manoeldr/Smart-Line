using SmartLine.Core.Plc;

namespace SmartLine.Plc.Simulacao;

/// <summary>
/// PLCs de mentira dentro do SmartLine, para validar o Modo Automático sem máquina: cada PLC
/// simulado tem um nome (faz as vezes do IP) e guarda DBs em memória, como blocos de bytes. A
/// medição lê esses bytes pela mesma tabela, pelos mesmos endereços e pela mesma conversão da
/// leitura real. Só não passa pela rede S7.
/// </summary>
/// <remarks>
/// <para>
/// Quem controla é a Área do Desenvolvedor: monta um DB num PLC a partir de uma tabela de PLC,
/// escolhe a situação da máquina, o ritmo de produção e os outros valores, e liga ou desliga
/// cada PLC. Vários PLCs ao mesmo tempo = várias máquinas medindo juntas, cada uma com o seu.
/// </para>
/// <para>
/// <b>O contador sobe sozinho</b> enquanto a situação escolhida é de "rodando", no ritmo
/// informado. Não há tarefa em segundo plano: o tempo é posto em dia a cada leitura.
/// </para>
/// <para>
/// <b>Modo automático</b> (por DB): a máquina simulada alterna sozinha entre rodando e parada,
/// sorteando a causa entre os sinais de parada da tabela — como o simulador de WISE.
/// </para>
/// <para>
/// O estado vive só em memória. Backend reiniciado = simulador vazio, e a medição que o usava
/// fica sem comunicação até o DB ser montado de novo (como um PLC que foi desligado).
/// </para>
/// <para>Thread-safe: o coletor lê de uma thread e a tela muda os valores de outra.</para>
/// </remarks>
public sealed class PlcSimulado
{
    /// <summary>Nome do PLC quando a medição simulada não diz qual.</summary>
    public const string NomePadrao = "simulador";

    public const int TamanhoMaximoNome = 40;

    private readonly TimeProvider _tempo;
    private readonly Random _sorteio;
    private readonly object _trava = new();

    // Os DBs de todos os PLCs, na ordem em que foram montados. O PLC existe enquanto tiver algum DB.
    private readonly List<DbSimulado> _dbs = [];

    // PLCs desligados, pelo nome (sem diferenciar maiúsculas).
    private readonly HashSet<string> _desligados = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="sorteio">Para os testes repetirem a mesma sequência do modo automático.</param>
    public PlcSimulado(TimeProvider tempo, Random? sorteio = null)
    {
        _tempo = tempo;
        _sorteio = sorteio ?? new Random();
    }

    /// <summary>
    /// Liga ou desliga um PLC simulado. Desligado, toda leitura dele falha — como cabo solto ou
    /// CPU em STOP — e o tempo não conta para os DBs dele.
    /// </summary>
    /// <exception cref="ArgumentException">O simulador não tem este PLC.</exception>
    public void DefinirLigado(string plc, bool ligado)
    {
        lock (_trava)
        {
            // Antes de mudar: o que foi produzido até aqui conta com a situação antiga.
            PorEmDia();
            var nome = NomeExistente(plc);
            if (ligado) _desligados.Remove(nome);
            else _desligados.Add(nome);
        }
    }

    /// <summary>
    /// Monta (ou remonta, zerado) o DB da tabela neste PLC, no número de DB dela: todos os
    /// bytes em zero, nenhuma situação escolhida e ritmo zero. O PLC passa a existir com o
    /// primeiro DB.
    /// </summary>
    /// <exception cref="ArgumentException">Nome do PLC vazio ou longo demais.</exception>
    public void Montar(string plc, TabelaPlc tabela)
    {
        var nome = (plc ?? "").Trim();
        if (nome.Length == 0)
            throw new ArgumentException("Informe o nome do PLC simulado.", nameof(plc));
        if (nome.Length > TamanhoMaximoNome)
            throw new ArgumentException($"O nome do PLC simulado passa de {TamanhoMaximoNome} caracteres.", nameof(plc));

        lock (_trava)
        {
            // Mesmo PLC escrito com outra caixa continua sendo o mesmo: vale o nome que já existe.
            nome = _dbs.FirstOrDefault(d => Mesmo(d.Plc, nome))?.Plc ?? nome;
            var novo = new DbSimulado(nome, tabela, _tempo.GetUtcNow().UtcDateTime);

            var indice = _dbs.FindIndex(d => Mesmo(d.Plc, nome) && d.NumeroDb == tabela.NumeroDb);
            if (indice >= 0) _dbs[indice] = novo;
            else _dbs.Add(novo);
        }
    }

    /// <returns>Falso se o DB não existia. Removido o último DB, o PLC deixa de existir.</returns>
    public bool Remover(string plc, int numeroDb)
    {
        lock (_trava)
        {
            var removidos = _dbs.RemoveAll(d => Mesmo(d.Plc, plc) && d.NumeroDb == numeroDb);
            if (!_dbs.Any(d => Mesmo(d.Plc, plc)))
                _desligados.Remove((plc ?? "").Trim());
            return removidos > 0;
        }
    }

    /// <summary>
    /// Põe a máquina simulada numa situação: liga o sinal da linha com este texto e desliga os
    /// outros sinais. Texto nulo = nenhum sinal ligado (PLC recém-ligado). Vale também para
    /// sinal ainda sem "usar como" (ex.: Ociosa): a medição não o reconhece e mantém a situação anterior.
    /// </summary>
    /// <exception cref="ArgumentException">DB não montado, ou o texto não é de um sinal da tabela.</exception>
    public void DefinirSituacao(string plc, int numeroDb, string? texto)
    {
        lock (_trava)
        {
            PorEmDia();
            var db = Db(plc, numeroDb);

            LinhaPlc? escolhida = null;
            if (!string.IsNullOrWhiteSpace(texto))
            {
                escolhida = db.Tabela.Linhas.FirstOrDefault(l => EhSinal(l) && Mesmo(l.Texto, texto))
                    ?? throw new ArgumentException($"\"{texto.Trim()}\" não é um sinal de situação da tabela \"{db.Tabela.Nome}\".", nameof(texto));
            }

            Aplicar(db, escolhida);

            // No automático, a escolha à mão vale até a próxima troca, que é sorteada de novo a partir de agora.
            if (db.Automatico is not null)
                Agendar(db, _tempo.GetUtcNow().UtcDateTime);
        }
    }

    /// <summary>
    /// Liga ou desliga o modo automático do DB: a máquina simulada passa a alternar sozinha
    /// entre rodando e parada. Nulo desliga (a situação fica como está).
    /// </summary>
    /// <exception cref="ArgumentException">DB não montado, tempos inválidos ou tabela sem sinal de parada.</exception>
    public void DefinirAutomatico(string plc, int numeroDb, AutomaticoSimulado? opcoes)
    {
        lock (_trava)
        {
            PorEmDia();
            var db = Db(plc, numeroDb);

            if (opcoes is null)
            {
                db.Automatico = null;
                db.ProximaTrocaUtc = null;
                return;
            }

            if (!(opcoes.RodandoMedioMin > 0))
                throw new ArgumentException("O tempo médio rodando precisa ser maior que zero.", nameof(opcoes));
            if (!(opcoes.ParadaMinimaMin > 0) || !(opcoes.ParadaMaximaMin >= opcoes.ParadaMinimaMin))
                throw new ArgumentException("A parada mínima precisa ser maior que zero e a máxima não pode ser menor que a mínima.", nameof(opcoes));
            if (!db.Tabela.Linhas.Any(l => l.TipoParada is not null))
                throw new ArgumentException($"A tabela \"{db.Tabela.Nome}\" não tem sinal de parada para sortear.", nameof(numeroDb));

            db.Automatico = opcoes;
            // Começa rodando, a não ser que já esteja numa parada escolhida à mão.
            if (db.Situacao?.TipoParada is null)
                Aplicar(db, db.RodandoPreferido);
            Agendar(db, _tempo.GetUtcNow().UtcDateTime);
        }
    }

    /// <summary>Ritmo do contador de produção enquanto a situação é de "rodando", em unidades do PLC por hora.</summary>
    /// <exception cref="ArgumentException">DB não montado ou ritmo negativo.</exception>
    public void DefinirRitmo(string plc, int numeroDb, double unidadesPorHora)
    {
        if (double.IsNaN(unidadesPorHora) || unidadesPorHora < 0)
            throw new ArgumentException("O ritmo não pode ser negativo.", nameof(unidadesPorHora));

        lock (_trava)
        {
            PorEmDia();
            Db(plc, numeroDb).RitmoPorHora = unidadesPorHora;
        }
    }

    /// <summary>Escreve o valor de um dado da tabela (contador, velocidade, código de falha, campo extra).</summary>
    /// <exception cref="ArgumentException">
    /// DB não montado, texto que não é de uma linha da tabela, linha de situação (use
    /// <see cref="DefinirSituacao"/>) ou valor que não cabe no tipo.
    /// </exception>
    public void DefinirValor(string plc, int numeroDb, string texto, double valor)
    {
        lock (_trava)
        {
            PorEmDia();
            var db = Db(plc, numeroDb);
            var linha = db.Tabela.Linhas.FirstOrDefault(l => Mesmo(l.Texto, texto))
                ?? throw new ArgumentException($"\"{texto}\" não é uma linha da tabela \"{db.Tabela.Nome}\".", nameof(texto));
            if (EhSinal(linha))
                throw new ArgumentException($"\"{linha.Texto}\" é um sinal de situação: escolha a situação em vez de digitar o valor.", nameof(texto));

            CodificadorPlc.Escrever(db.Bytes, 0, linha, valor);
        }
    }

    /// <summary>O que a leitura S7 devolveria: um trecho de um DB deste PLC.</summary>
    /// <exception cref="PlcIndisponivelException">PLC que o simulador não tem ou desligado, DB não montado ou trecho além do fim do DB.</exception>
    public byte[] Ler(string plc, int numeroDb, int inicio, int tamanho)
    {
        lock (_trava)
        {
            var origem = $"simulador {plc} DB{numeroDb}";
            if (!_dbs.Any(d => Mesmo(d.Plc, plc)))
                throw new PlcIndisponivelException(origem, $"O simulador não tem o PLC \"{plc}\". Monte um DB nele em Desenvolvedor → Simulador de PLC.");
            if (_desligados.Contains((plc ?? "").Trim()))
                throw new PlcIndisponivelException(origem, $"O PLC simulado \"{plc}\" está desligado.");
            if (_dbs.FirstOrDefault(d => Mesmo(d.Plc, plc) && d.NumeroDb == numeroDb) is not { } db)
                throw new PlcIndisponivelException(origem, $"O PLC simulado \"{plc}\" não tem o DB {numeroDb}. Monte-o em Desenvolvedor → Simulador de PLC.");
            if (inicio < 0 || tamanho < 0 || inicio + tamanho > db.Bytes.Length)
            {
                throw new PlcIndisponivelException(
                    origem,
                    $"O DB {numeroDb} do PLC simulado \"{plc}\" tem {db.Bytes.Length} bytes; a leitura pediu {tamanho} a partir do byte {inicio}. " +
                    "A tabela da medição é diferente da que montou o DB?");
            }

            PorEmDia();
            return db.Bytes.AsSpan(inicio, tamanho).ToArray();
        }
    }

    /// <summary>Retrato do simulador para a tela: cada PLC, com o valor atual de cada linha de cada DB.</summary>
    public EstadoPlcSimulado Estado()
    {
        lock (_trava)
        {
            PorEmDia();
            var agora = _tempo.GetUtcNow().UtcDateTime;
            var plcs = _dbs
                .GroupBy(d => d.Plc, StringComparer.OrdinalIgnoreCase)
                .Select(grupo => new EstadoClpSimulado(
                    grupo.First().Plc,
                    !_desligados.Contains(grupo.Key),
                    grupo.OrderBy(d => d.NumeroDb).Select(db =>
                    {
                        var amostra = DecodificadorPlc.Decodificar(db.Tabela, db.Bytes, 0, agora);
                        return new EstadoDbSimulado(
                            db.NumeroDb,
                            db.Tabela.Nome,
                            db.Situacao?.Texto,
                            db.RitmoPorHora,
                            db.Tabela.Linhas.Select((l, i) => new LinhaDbSimulado(l, amostra.Valores[i])).ToList(),
                            db.Automatico,
                            db.ProximaTrocaUtc);
                    }).ToList()))
                .ToList();
            return new EstadoPlcSimulado(plcs);
        }
    }

    /// <summary>
    /// Põe cada DB em dia com o relógio: as trocas de situação do modo automático que venceram,
    /// na ordem, e o que a máquina simulada produziu em cada trecho em que estava rodando.
    /// Com o PLC desligado, o tempo não conta: nem produção, nem trocas.
    /// </summary>
    private void PorEmDia()
    {
        var agora = _tempo.GetUtcNow().UtcDateTime;
        foreach (var db in _dbs)
        {
            var de = db.AtualizadoEmUtc;
            db.AtualizadoEmUtc = agora;
            if (agora <= de)
                continue;

            if (_desligados.Contains(db.Plc))
            {
                // A próxima troca anda junto com o relógio parado: religar não dispara trocas atrasadas.
                db.ProximaTrocaUtc += agora - de;
                continue;
            }

            while (db.Automatico is not null && db.ProximaTrocaUtc is { } troca && troca <= agora)
            {
                Produzir(db, de, troca);
                de = troca;
                Trocar(db, troca);
            }

            Produzir(db, de, agora);
        }
    }

    /// <summary>
    /// Soma ao contador o que foi produzido no trecho, se a situação era de rodando. A fração
    /// que não completa uma unidade fica guardada.
    /// </summary>
    private static void Produzir(DbSimulado db, DateTime de, DateTime ate)
    {
        if (ate <= de || db.RitmoPorHora <= 0 || db.Situacao?.Uso != UsoPlc.Rodando)
            return;
        if (db.Tabela.Linha(UsoPlc.Producao) is not { } contador)
            return;

        // Em segundos e dividindo por último: 120/h por 5 min dá 10 exato, sem sobra de ponto flutuante.
        db.Fracao += db.RitmoPorHora * (ate - de).TotalSeconds / 3600;
        var inteiras = Math.Floor(db.Fracao + 1e-9);
        if (inteiras < 1)
            return;
        db.Fracao = Math.Max(0, db.Fracao - inteiras);

        var indice = db.Tabela.Linhas.ToList().IndexOf(contador);
        var atual = DecodificadorPlc.Decodificar(db.Tabela, db.Bytes, 0, ate).Valores[indice];
        try
        {
            CodificadorPlc.Escrever(db.Bytes, 0, contador, atual + inteiras);
        }
        catch (ArgumentException)
        {
            // Passou do máximo do tipo: volta a zero, como o contador de um PLC que estourou.
            CodificadorPlc.Escrever(db.Bytes, 0, contador, 0);
        }
    }

    /// <summary>Escreve a situação no DB: todos os sinais desligados e, se houver, o escolhido ligado.</summary>
    private static void Aplicar(DbSimulado db, LinhaPlc? escolhida)
    {
        // Primeiro tudo desligado: bits em 0 e as variáveis de estado em 0.
        foreach (var linha in db.Tabela.Linhas.Where(EhSinal))
            CodificadorPlc.Escrever(db.Bytes, 0, linha, 0);

        if (escolhida is not null)
            CodificadorPlc.Escrever(db.Bytes, 0, escolhida, escolhida.Tipo == TipoDadoPlc.Bool ? 1 : escolhida.Valor!.Value);

        db.Situacao = escolhida;
        if (escolhida?.Uso == UsoPlc.Rodando)
            db.RodandoPreferido = escolhida; // é para este sinal que o automático volta depois de uma parada
    }

    /// <summary>Modo automático: rodando vira uma parada sorteada; parada (ou nada) volta a rodar.</summary>
    private void Trocar(DbSimulado db, DateTime instanteUtc)
    {
        if (db.Situacao?.Uso == UsoPlc.Rodando)
        {
            var paradas = db.Tabela.Linhas.Where(l => l.TipoParada is not null).ToList();
            if (paradas.Count > 0)
                Aplicar(db, paradas[_sorteio.Next(paradas.Count)]);
        }
        else
        {
            Aplicar(db, db.RodandoPreferido);
        }

        Agendar(db, instanteUtc);
    }

    /// <summary>
    /// Sorteia quando é a próxima troca do modo automático: rodando dura de metade a uma vez e
    /// meia o tempo médio; parada, entre a mínima e a máxima.
    /// </summary>
    private void Agendar(DbSimulado db, DateTime aPartirDeUtc)
    {
        if (db.Automatico is not { } auto)
            return;

        var minutos = db.Situacao?.Uso == UsoPlc.Rodando
            ? auto.RodandoMedioMin * (0.5 + _sorteio.NextDouble())
            : auto.ParadaMinimaMin + _sorteio.NextDouble() * (auto.ParadaMaximaMin - auto.ParadaMinimaMin);
        db.ProximaTrocaUtc = aPartirDeUtc + TimeSpan.FromMinutes(minutos);
    }

    private DbSimulado Db(string plc, int numeroDb) =>
        _dbs.FirstOrDefault(d => Mesmo(d.Plc, plc) && d.NumeroDb == numeroDb)
        ?? throw new ArgumentException($"O PLC simulado \"{plc}\" não tem o DB {numeroDb}.", nameof(numeroDb));

    /// <summary>O nome do PLC como foi montado.</summary>
    private string NomeExistente(string plc) =>
        _dbs.FirstOrDefault(d => Mesmo(d.Plc, plc))?.Plc
        ?? throw new ArgumentException($"O simulador não tem o PLC \"{plc}\".", nameof(plc));

    /// <summary>
    /// Sinal que se liga e desliga pela situação: as linhas de rodando e de parada e as que
    /// ainda estão "a definir" mas têm cara de sinal (Bool, ou número com valor).
    /// </summary>
    public static bool EhSinal(LinhaPlc linha) =>
        linha.EhSituacao || (linha.Uso is null && (linha.Tipo == TipoDadoPlc.Bool || linha.Valor is not null));

    private static bool Mesmo(string a, string? b) => string.Equals(a, (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    private sealed class DbSimulado(string plc, TabelaPlc tabela, DateTime agoraUtc)
    {
        /// <summary>Nome do PLC a que este DB pertence.</summary>
        public string Plc { get; } = plc;

        public TabelaPlc Tabela { get; } = tabela;
        public int NumeroDb => Tabela.NumeroDb;

        /// <summary>O DB inteiro, do byte 0 até o fim do dado mais distante da tabela.</summary>
        public byte[] Bytes { get; } = new byte[tabela.BytesNecessarios];

        public LinhaPlc? Situacao { get; set; }

        /// <summary>O sinal de rodando para o qual o automático volta: o último escolhido ou, sem escolha, o último da tabela.</summary>
        public LinhaPlc? RodandoPreferido { get; set; } = tabela.Linhas.LastOrDefault(l => l.Uso == UsoPlc.Rodando);

        public AutomaticoSimulado? Automatico { get; set; }
        public DateTime? ProximaTrocaUtc { get; set; }
        public double RitmoPorHora { get; set; }
        public double Fracao { get; set; }
        public DateTime AtualizadoEmUtc { get; set; } = agoraUtc;
    }
}

/// <summary>Todos os PLCs simulados, na ordem em que foram criados.</summary>
public sealed record EstadoPlcSimulado(IReadOnlyList<EstadoClpSimulado> Plcs);

/// <summary>Um PLC simulado.</summary>
/// <param name="Nome">Faz as vezes do IP: é por ele que a medição simulada escolhe o PLC.</param>
/// <param name="Ligado">Falso = as leituras deste PLC falham.</param>
public sealed record EstadoClpSimulado(string Nome, bool Ligado, IReadOnlyList<EstadoDbSimulado> Dbs);

/// <param name="Situacao">Texto do sinal de situação escolhido; nulo = nenhum ligado.</param>
/// <param name="RitmoPorHora">Unidades do PLC por hora enquanto rodando.</param>
/// <param name="Automatico">Nulo = modo automático desligado.</param>
/// <param name="ProximaTrocaUtc">No automático: quando a situação muda sozinha de novo.</param>
public sealed record EstadoDbSimulado(
    int NumeroDb,
    string NomeTabela,
    string? Situacao,
    double RitmoPorHora,
    IReadOnlyList<LinhaDbSimulado> Linhas,
    AutomaticoSimulado? Automatico = null,
    DateTime? ProximaTrocaUtc = null);

/// <summary>Modo automático de um DB simulado: a máquina alterna sozinha entre rodando e parada.</summary>
/// <param name="RodandoMedioMin">Tempo médio rodando, em minutos (cada vez dura de metade a uma vez e meia isto).</param>
/// <param name="ParadaMinimaMin">Menor duração de uma parada, em minutos.</param>
/// <param name="ParadaMaximaMin">Maior duração de uma parada, em minutos.</param>
public sealed record AutomaticoSimulado(double RodandoMedioMin, double ParadaMinimaMin, double ParadaMaximaMin);

/// <param name="Valor">O que está no endereço agora (Bool: 0 ou 1).</param>
public sealed record LinhaDbSimulado(LinhaPlc Linha, double Valor);
