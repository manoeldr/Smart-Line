using SmartLine.Core.Plc;

namespace SmartLine.Plc.Simulacao;

/// <summary>
/// Um PLC de mentira dentro do SmartLine, para validar o Modo Automático sem máquina: guarda
/// DBs em memória, como blocos de bytes, e a medição lê esses bytes pela mesma tabela, pelos
/// mesmos endereços e pela mesma conversão da leitura real. Só não passa pela rede S7.
/// </summary>
/// <remarks>
/// <para>
/// Quem controla é a Área do Desenvolvedor: monta um DB a partir de uma tabela de PLC, escolhe
/// a situação da máquina, o ritmo de produção e os outros valores, e liga ou desliga o "PLC".
/// </para>
/// <para>
/// <b>O contador sobe sozinho</b> enquanto a situação escolhida é de "rodando", no ritmo
/// informado. Não há tarefa em segundo plano: o tempo é posto em dia a cada leitura.
/// </para>
/// <para>
/// O estado vive só em memória. Backend reiniciado = simulador vazio, e a medição que o usava
/// fica sem comunicação até o DB ser montado de novo (como um PLC que foi desligado).
/// </para>
/// <para>Thread-safe: o coletor lê de uma thread e a tela muda os valores de outra.</para>
/// </remarks>
public sealed class PlcSimulado
{
    private const string Origem = "simulador";

    private readonly TimeProvider _tempo;
    private readonly object _trava = new();
    private readonly Dictionary<int, DbSimulado> _dbs = [];
    private bool _ligado = true;

    public PlcSimulado(TimeProvider tempo)
    {
        _tempo = tempo;
    }

    /// <summary>Desligado, toda leitura falha — como cabo solto ou CPU em STOP.</summary>
    public bool Ligado
    {
        get { lock (_trava) return _ligado; }
        set
        {
            lock (_trava)
            {
                // Enquanto desligado o tempo não conta: religar não despeja a produção do intervalo.
                PorEmDia();
                _ligado = value;
            }
        }
    }

    /// <summary>
    /// Monta (ou remonta, zerado) o DB da tabela, no número de DB dela: todos os bytes em zero,
    /// nenhuma situação escolhida e ritmo zero.
    /// </summary>
    public void Montar(TabelaPlc tabela)
    {
        lock (_trava)
            _dbs[tabela.NumeroDb] = new DbSimulado(tabela, _tempo.GetUtcNow().UtcDateTime);
    }

    /// <returns>Falso se o DB não existia.</returns>
    public bool Remover(int numeroDb)
    {
        lock (_trava)
            return _dbs.Remove(numeroDb);
    }

    /// <summary>
    /// Põe a máquina simulada numa situação: liga o sinal da linha com este texto e desliga os
    /// outros sinais. Texto nulo = nenhum sinal ligado (PLC recém-ligado). Vale também para
    /// sinal ainda sem "usar como" (ex.: Ociosa): a medição não o reconhece e mantém a situação anterior.
    /// </summary>
    /// <exception cref="ArgumentException">DB não montado, ou o texto não é de um sinal da tabela.</exception>
    public void DefinirSituacao(int numeroDb, string? texto)
    {
        lock (_trava)
        {
            PorEmDia();
            var db = Db(numeroDb);

            LinhaPlc? escolhida = null;
            if (!string.IsNullOrWhiteSpace(texto))
            {
                escolhida = db.Tabela.Linhas.FirstOrDefault(l => EhSinal(l) && Mesmo(l.Texto, texto))
                    ?? throw new ArgumentException($"\"{texto.Trim()}\" não é um sinal de situação da tabela \"{db.Tabela.Nome}\".", nameof(texto));
            }

            // Primeiro tudo desligado: bits em 0 e as variáveis de estado em 0.
            foreach (var linha in db.Tabela.Linhas.Where(EhSinal))
                CodificadorPlc.Escrever(db.Bytes, 0, linha, 0);

            if (escolhida is not null)
                CodificadorPlc.Escrever(db.Bytes, 0, escolhida, escolhida.Tipo == TipoDadoPlc.Bool ? 1 : escolhida.Valor!.Value);

            db.Situacao = escolhida;
        }
    }

    /// <summary>Ritmo do contador de produção enquanto a situação é de "rodando", em unidades do PLC por hora.</summary>
    /// <exception cref="ArgumentException">DB não montado ou ritmo negativo.</exception>
    public void DefinirRitmo(int numeroDb, double unidadesPorHora)
    {
        if (double.IsNaN(unidadesPorHora) || unidadesPorHora < 0)
            throw new ArgumentException("O ritmo não pode ser negativo.", nameof(unidadesPorHora));

        lock (_trava)
        {
            PorEmDia();
            Db(numeroDb).RitmoPorHora = unidadesPorHora;
        }
    }

    /// <summary>Escreve o valor de um dado da tabela (contador, velocidade, código de falha, campo extra).</summary>
    /// <exception cref="ArgumentException">
    /// DB não montado, texto que não é de uma linha da tabela, linha de situação (use
    /// <see cref="DefinirSituacao"/>) ou valor que não cabe no tipo.
    /// </exception>
    public void DefinirValor(int numeroDb, string texto, double valor)
    {
        lock (_trava)
        {
            PorEmDia();
            var db = Db(numeroDb);
            var linha = db.Tabela.Linhas.FirstOrDefault(l => Mesmo(l.Texto, texto))
                ?? throw new ArgumentException($"\"{texto}\" não é uma linha da tabela \"{db.Tabela.Nome}\".", nameof(texto));
            if (EhSinal(linha))
                throw new ArgumentException($"\"{linha.Texto}\" é um sinal de situação: escolha a situação em vez de digitar o valor.", nameof(texto));

            CodificadorPlc.Escrever(db.Bytes, 0, linha, valor);
        }
    }

    /// <summary>O que a leitura S7 devolveria: um trecho do DB.</summary>
    /// <exception cref="PlcIndisponivelException">Simulador desligado, DB não montado ou trecho além do fim do DB.</exception>
    public byte[] Ler(int numeroDb, int inicio, int tamanho)
    {
        lock (_trava)
        {
            if (!_ligado)
                throw new PlcIndisponivelException(Origem, "O simulador de PLC está desligado.");
            if (!_dbs.TryGetValue(numeroDb, out var db))
                throw new PlcIndisponivelException(Origem, $"O simulador de PLC não tem o DB {numeroDb}. Monte-o em Desenvolvedor → Simulador de PLC.");
            if (inicio < 0 || tamanho < 0 || inicio + tamanho > db.Bytes.Length)
            {
                throw new PlcIndisponivelException(
                    Origem,
                    $"O DB {numeroDb} do simulador tem {db.Bytes.Length} bytes; a leitura pediu {tamanho} a partir do byte {inicio}. " +
                    "A tabela da medição é diferente da que montou o DB?");
            }

            PorEmDia();
            return db.Bytes.AsSpan(inicio, tamanho).ToArray();
        }
    }

    /// <summary>Retrato do simulador para a tela, com o valor atual de cada linha de cada DB.</summary>
    public EstadoPlcSimulado Estado()
    {
        lock (_trava)
        {
            PorEmDia();
            var agora = _tempo.GetUtcNow().UtcDateTime;
            var dbs = _dbs
                .OrderBy(par => par.Key)
                .Select(par =>
                {
                    var db = par.Value;
                    var amostra = DecodificadorPlc.Decodificar(db.Tabela, db.Bytes, 0, agora);
                    return new EstadoDbSimulado(
                        par.Key,
                        db.Tabela.Nome,
                        db.Situacao?.Texto,
                        db.RitmoPorHora,
                        db.Tabela.Linhas.Select((l, i) => new LinhaDbSimulado(l, amostra.Valores[i])).ToList());
                })
                .ToList();
            return new EstadoPlcSimulado(_ligado, dbs);
        }
    }

    /// <summary>
    /// Põe em dia o contador de cada DB: o que a máquina simulada produziu desde a última vez,
    /// se estava rodando e ligada. A fração que não completa uma unidade fica guardada.
    /// </summary>
    private void PorEmDia()
    {
        var agora = _tempo.GetUtcNow().UtcDateTime;
        foreach (var db in _dbs.Values)
        {
            var decorrido = agora - db.AtualizadoEmUtc;
            db.AtualizadoEmUtc = agora;

            if (!_ligado || decorrido <= TimeSpan.Zero || db.RitmoPorHora <= 0 || db.Situacao?.Uso != UsoPlc.Rodando)
                continue;
            if (db.Tabela.Linha(UsoPlc.Producao) is not { } contador)
                continue;

            // Em segundos e dividindo por último: 120/h por 5 min dá 10 exato, sem sobra de ponto flutuante.
            db.Fracao += db.RitmoPorHora * decorrido.TotalSeconds / 3600;
            var inteiras = Math.Floor(db.Fracao + 1e-9);
            if (inteiras < 1)
                continue;
            db.Fracao = Math.Max(0, db.Fracao - inteiras);

            var indice = db.Tabela.Linhas.ToList().IndexOf(contador);
            var atual = DecodificadorPlc.Decodificar(db.Tabela, db.Bytes, 0, agora).Valores[indice];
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
    }

    private DbSimulado Db(int numeroDb) =>
        _dbs.TryGetValue(numeroDb, out var db)
            ? db
            : throw new ArgumentException($"O simulador de PLC não tem o DB {numeroDb}.", nameof(numeroDb));

    /// <summary>
    /// Sinal que se liga e desliga pela situação: as linhas de rodando e de parada e as que
    /// ainda estão "a definir" mas têm cara de sinal (Bool, ou número com valor).
    /// </summary>
    public static bool EhSinal(LinhaPlc linha) =>
        linha.EhSituacao || (linha.Uso is null && (linha.Tipo == TipoDadoPlc.Bool || linha.Valor is not null));

    private static bool Mesmo(string a, string? b) => string.Equals(a, (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    private sealed class DbSimulado(TabelaPlc tabela, DateTime agoraUtc)
    {
        public TabelaPlc Tabela { get; } = tabela;

        /// <summary>O DB inteiro, do byte 0 até o fim do dado mais distante da tabela.</summary>
        public byte[] Bytes { get; } = new byte[tabela.BytesNecessarios];

        public LinhaPlc? Situacao { get; set; }
        public double RitmoPorHora { get; set; }
        public double Fracao { get; set; }
        public DateTime AtualizadoEmUtc { get; set; } = agoraUtc;
    }
}

/// <param name="Ligado">Falso = as leituras falham.</param>
public sealed record EstadoPlcSimulado(bool Ligado, IReadOnlyList<EstadoDbSimulado> Dbs);

/// <param name="Situacao">Texto do sinal de situação escolhido; nulo = nenhum ligado.</param>
/// <param name="RitmoPorHora">Unidades do PLC por hora enquanto rodando.</param>
public sealed record EstadoDbSimulado(
    int NumeroDb,
    string NomeTabela,
    string? Situacao,
    double RitmoPorHora,
    IReadOnlyList<LinhaDbSimulado> Linhas);

/// <param name="Valor">O que está no endereço agora (Bool: 0 ou 1).</param>
public sealed record LinhaDbSimulado(LinhaPlc Linha, double Valor);
