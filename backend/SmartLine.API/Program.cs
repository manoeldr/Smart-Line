using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SmartLine.API.Autorizacao;
using SmartLine.API.Middleware;
using SmartLine.Core.Interfaces;
using SmartLine.Core.Services;
using SmartLine.Infrastructure.Data;
using SmartLine.Infrastructure.Repositories;
using SmartLine.Iot.Broker;
using SmartLine.Iot.Coleta;
using System.Text;

// Procura o .env primeiro ao lado do executável (cenário empacotado/produção),
// e só então tenta o caminho relativo de desenvolvimento (dois níveis acima, `dotnet run`).
// Se nenhum existir, segue sem erro — as variáveis podem vir de outro lugar (ex: variáveis de ambiente do SO).
var envAoLadoDoExe = Path.Combine(AppContext.BaseDirectory, ".env");
var envDesenvolvimento = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".env");

if (File.Exists(envAoLadoDoExe))
    Env.Load(envAoLadoDoExe);
else if (File.Exists(envDesenvolvimento))
    Env.Load(envDesenvolvimento);

var builder = WebApplication.CreateBuilder(args);

// Banco de dados — SQLite, arquivo local ao lado do executável.
// Pode ser sobrescrito via DATABASE_URL (ex: "Data Source=/caminho/customizado.db"),
// mas por padrão usa um arquivo "smartline.db" na pasta da aplicação.
var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
                       ?? $"Data Source={Path.Combine(AppContext.BaseDirectory, "smartline.db")}";
builder.Services.AddDbContext<SmartLineDbContext>(options =>
    options.UseSqlite(connectionString));

// Serviços
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IClienteService, ClienteService>();
builder.Services.AddScoped<ISessaoService, SessaoService>();
builder.Services.AddScoped<IMaquinaService, MaquinaService>();
builder.Services.AddScoped<IParadaRegistroService, ParadaRegistroService>();
builder.Services.AddScoped<IProducaoService, ProducaoService>();
builder.Services.AddScoped<ILeituraExtraService, LeituraExtraService>();
builder.Services.AddScoped<ILinhaMaquinaService, LinhaMaquinaService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IPainelService, PainelService>();
builder.Services.AddScoped<IUsuariosPadraoService, UsuariosPadraoService>();
builder.Services.AddScoped<ITabelasPlcService, TabelasPlcService>();
builder.Services.AddScoped<IAcompanhamentoPlcService, AcompanhamentoPlcService>();
builder.Services.AddScoped<IGravadorColetaPlc, SmartLine.Infrastructure.Coleta.GravadorColetaPlc>();
builder.Services.AddScoped<IInstalacoesRegistradasService, InstalacoesRegistradasService>();
builder.Services.AddScoped<IGuardaDeMedicao, GuardaDeMedicao>();
// Atualização: um só para o backend inteiro, porque guarda em cache o que o GitHub respondeu.
builder.Services.AddSingleton(SmartLine.Infrastructure.Atualizacao.OpcoesAtualizacao.DoAmbiente());
builder.Services.AddSingleton<IAtualizacaoService, SmartLine.Infrastructure.Atualizacao.AtualizacaoService>();
builder.Services.AddScoped<ISessaoDetalheService, SessaoDetalheService>();
builder.Services.AddScoped<IExportImportService, ExportImportService>();
builder.Services.AddSingleton<IModeloRelatorioService, ModeloRelatorioService>();
builder.Services.AddSingleton<IRelatorioPdfService, SmartLine.Infrastructure.Relatorios.RelatorioPdfService>();
builder.Services.AddScoped<ILicencaService, LicencaService>();
builder.Services.AddScoped<IOeeService, OeeService>();
builder.Services.AddScoped<IParadaService, ParadaService>();
builder.Services.AddScoped<IConfiguracaoService, ConfiguracaoService>();
builder.Services.AddScoped<IRegrasPadraoService, RegrasPadraoService>();
builder.Services.AddScoped<IAcompanhamentoService, AcompanhamentoService>();
builder.Services.AddScoped<IRegistradorColeta, SmartLine.Infrastructure.Coleta.RegistradorColeta>();
builder.Services.AddScoped<IRetomadaColetaService, SmartLine.Infrastructure.Coleta.RetomadaColetaService>();
builder.Services.AddScoped<ILocalizadorColetaIot, SmartLine.Infrastructure.Coleta.LocalizadorColetaIot>();
builder.Services.AddScoped<IClassificacaoParadaService, ClassificacaoParadaService>();
builder.Services.AddScoped<IRegrasClassificacaoService, RegrasClassificacaoService>();
builder.Services.AddScoped<IEntradasWiseService, EntradasWiseService>();
builder.Services.AddScoped<IWiseService, WiseService>();

// Integrações com aplicações externas (a primeira é o sistema de visão): chaves de API, cadastro
// dos equipamentos e recebimento das leituras. Fica fora do SmartLine.Iot, que é só do WISE.
builder.Services.AddScoped<IChavesApiService, ChavesApiService>();
builder.Services.AddScoped<IEquipamentosVisaoService, EquipamentosVisaoService>();
builder.Services.AddScoped<ILeiturasVisaoService, LeiturasVisaoService>();
builder.Services.AddScoped<SmartLine.Integracoes.Visao.ReceptorLeiturasVisao>();
// O sentido inverso: o SmartLine chama o sistema de visão para zerar os contadores e buscar a imagem.
builder.Services.AddSingleton<SmartLine.Integracoes.Visao.IClienteSistemaVisao>(_ => new SmartLine.Integracoes.Visao.ClienteSistemaVisao());
// Área do Desenvolvedor: sistema de visão simulado dentro do backend. As leituras dele entram
// pelo mesmo recebimento que atende o sistema real.
builder.Services.AddSingleton(sp =>
{
    var simulador = new SmartLine.Integracoes.Simulacao.SimuladorVisao(sp.GetRequiredService<TimeProvider>());
    var log = sp.GetRequiredService<ILogger<SmartLine.Integracoes.Simulacao.SimuladorVisao>>();
    simulador.Mensagem += texto => log.LogInformation("{Texto}", texto);
    var escopos = sp.GetRequiredService<IServiceScopeFactory>();
    simulador.Entregar = async (lote, ct) =>
    {
        using var escopo = escopos.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<SmartLine.Integracoes.Visao.ReceptorLeiturasVisao>().ReceberAsync(lote, ct);
    };
    return simulador;
});

// Coleta automática: relógio injetável (testes usam FakeTimeProvider) e parâmetros globais.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new SmartLine.Core.Coleta.OpcoesColetaIot());

// Semi Automático: broker MQTT embutido — o WISE publica direto neste PC (porta 1883).
// Configurável por MQTT_HABILITADO, MQTT_PORTA e MQTT_LOG_BRUTO (ver OpcoesBrokerMqtt).
// Singleton registrado também como hosted service, para outras partes poderem consultar
// se ele está de pé (tela de dispositivos, passo 5).
builder.Services.AddSingleton(OpcoesBrokerMqtt.DoAmbiente());
builder.Services.AddSingleton<CaixaDeEntradaMqtt>();
builder.Services.AddSingleton<BrokerMqttService>();
builder.Services.AddSingleton<SmartLine.Iot.Rede.ITestePing, SmartLine.Iot.Rede.TestePing>();
// Zera os contadores do WISE (pela interface HTTP dele) ao iniciar cada medição.
builder.Services.AddSingleton(SmartLine.Iot.Rede.OpcoesHttpWise.LerDoAmbiente());
builder.Services.AddSingleton<SmartLine.Iot.Rede.ZeradorContadoresWise>();
// Sinal Wi-Fi de cada WISE cadastrado (GET /wlan_value), lido a cada minuto para a tela de Dispositivos IoT.
builder.Services.AddSingleton<SmartLine.Iot.Rede.ILeitorSinalWise, SmartLine.Iot.Rede.LeitorSinalWise>();
builder.Services.AddSingleton<SmartLine.Iot.Rede.MonitorSinalWise>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SmartLine.Iot.Rede.MonitorSinalWise>());
// WISE simulado dentro do backend é zerado direto, sem HTTP; o real vai pela rede.
builder.Services.AddSingleton<SmartLine.Iot.Rede.IZeradorContadoresWise>(sp => new SmartLine.Iot.Rede.ZeradorComSimulador(
    sp.GetRequiredService<SmartLine.Iot.Simulacao.SimuladorWise>(),
    sp.GetRequiredService<SmartLine.Iot.Rede.ZeradorContadoresWise>()));

// Área do Desenvolvedor: as últimas linhas do log ficam em memória para a tela, e o
// simulador de WISE pode ser ligado por dentro do sistema (publica no broker acima).
var logEmMemoria = new SmartLine.Iot.Diagnostico.LogEmMemoria();
builder.Logging.AddProvider(logEmMemoria);
builder.Services.AddSingleton(logEmMemoria);
builder.Services.AddSingleton(sp =>
{
    var simulador = new SmartLine.Iot.Simulacao.SimuladorWise();
    var log = sp.GetRequiredService<ILogger<SmartLine.Iot.Simulacao.SimuladorWise>>();
    simulador.Mensagem += texto => log.LogInformation("{Texto}", texto);
    simulador.Publicacao += texto => log.LogDebug("{Texto}", texto);
    // WISE simulados que estão na mesma medição são a mesma máquina (param e voltam juntos) e o
    // ritmo dos que contam produção segue a velocidade nominal da medição, até a sobrevelocidade.
    var escopos = sp.GetRequiredService<IServiceScopeFactory>();
    simulador.MedicoesDosWise = async ct =>
    {
        using var escopo = escopos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<SmartLine.Infrastructure.Data.SmartLineDbContext>();
        var wises = await db.AcompanhamentoWises.AsNoTracking()
            .Where(w => w.EmUso)
            .Select(w => new { w.AcompanhamentoId, w.EnderecoIp, w.Numero })
            .ToListAsync(ct);
        if (wises.Count == 0) return [];
        var ids = wises.Select(w => w.AcompanhamentoId).Distinct().ToList();
        // Velocidade: a da sessão em andamento da coleta (a informada ao iniciar)
        var velocidades = await db.Sessoes.AsNoTracking()
            .Where(s => s.AcompanhamentoId != null && ids.Contains(s.AcompanhamentoId.Value) && s.Fim == null)
            .Select(s => new { AcompanhamentoId = s.AcompanhamentoId!.Value, s.VelocidadeNominal, s.SobreVelocidade })
            .ToListAsync(ct);
        // Quem conta produção: o WISE que tem o S2 marcado na medição
        var contam = await db.AcompanhamentoCanais.AsNoTracking()
            .Where(c => ids.Contains(c.AcompanhamentoId) && c.Canal == SmartLine.Core.Iot.CanalWise.S2)
            .Select(c => new { c.AcompanhamentoId, c.NumeroWise })
            .ToListAsync(ct);
        return wises.GroupBy(w => w.AcompanhamentoId)
            .Select(g =>
            {
                var v = velocidades.FirstOrDefault(x => x.AcompanhamentoId == g.Key);
                var numerosQueContam = contam.Where(c => c.AcompanhamentoId == g.Key).Select(c => c.NumeroWise).ToHashSet();
                return new SmartLine.Iot.Simulacao.MedicaoSimulada(
                    g.Select(w => w.EnderecoIp).ToList(),
                    g.Where(w => numerosQueContam.Contains(w.Numero)).Select(w => w.EnderecoIp).ToList(),
                    (double)(v?.VelocidadeNominal ?? 0),
                    (double)(v?.SobreVelocidade ?? 0));
            })
            .ToList();
    };
    return simulador;
});
builder.Services.AddHostedService(sp => sp.GetRequiredService<BrokerMqttService>());

// Motor da coleta: consome o que o broker recebeu e grava paradas, comunicação e produção.
// Registrado depois do broker (sobe depois dele). Singleton para a tela ao vivo (passo 5)
// consultar o estado de cada máquina.
builder.Services.AddSingleton<ColetaIotService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ColetaIotService>());

// Modo Automático: o coletor do PLC. Um laço de leitura por medição em andamento; sem
// nenhuma medição automática aberta ele sobe e fica só conferindo o banco.
// Simulador de PLC (Desenvolvedor): um só, em memória, lido pelas medições marcadas como simuladas
builder.Services.AddSingleton<SmartLine.Plc.Simulacao.PlcSimulado>();
builder.Services.AddSingleton<SmartLine.Core.Plc.IFabricaFontePlc, SmartLine.Plc.Coleta.FabricaFontePlc>();
builder.Services.AddScoped<IRetomadaColetaPlcService, SmartLine.Infrastructure.Coleta.RetomadaColetaPlcService>();
builder.Services.AddSingleton(new SmartLine.Plc.Coleta.OpcoesColetaPlc());
builder.Services.AddSingleton<SmartLine.Plc.Coleta.ColetaPlcService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SmartLine.Plc.Coleta.ColetaPlcService>());

// JWT
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET")
                ?? throw new InvalidOperationException("JWT_SECRET não configurada.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = false,
            ValidateAudience = false,
        };
    });
builder.Services.AddAuthorization(Politicas.Registrar);

// Controllers
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()
        );
    });

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Aplica migrations pendentes automaticamente ao iniciar — essencial para instalações novas
// (o cliente nunca vai rodar `dotnet ef` manualmente; o app precisa se preparar sozinho).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SmartLineDbContext>();
    db.Database.Migrate();

    // Regras padrão do Semi Automático para toda máquina do catálogo que ainda não tiver
    // (instalação nova, máquinas vindas de importação). Idempotente: não mexe no que existe.
    var regrasPadrao = scope.ServiceProvider.GetRequiredService<IRegrasPadraoService>();
    await regrasPadrao.GarantirParaTodasAsync();

    // Tabela de PLC que acompanha o sistema (Modo Automático), só quando não há nenhuma:
    // depois de criada ela é do usuário, que pode editar, copiar ou excluir.
    await scope.ServiceProvider.GetRequiredService<ITabelasPlcService>().GarantirPadraoAsync();

    // Os usuários que toda instalação precisa ter: o Administrador do primeiro login e o
    // Desenvolvedor do suporte. Instalação nova (o banco do pacote nasce vazio) já abre com os
    // dois; nada é mexido no que já existe.
    var usuariosPadrao = scope.ServiceProvider.GetRequiredService<IUsuariosPadraoService>();
    var usuarios = await usuariosPadrao.GarantirAsync();

    if (usuarios.AdministradorCriado)
    {
        app.Logger.LogWarning(
            "Administrador inicial criado: login {Login}, senha {Senha}. Troque a senha em Configurações → Usuários.",
            AdministradorInicial.Login, AdministradorInicial.Senha);
    }
    if (usuarios.AdministradorComSenhaPadrao)
    {
        app.Logger.LogWarning(
            "O Administrador deste computador ainda está com a senha inicial ({Senha}). Troque em Configurações → Usuários.",
            AdministradorInicial.Senha);
    }
    if (usuarios.SemAdministrador)
    {
        app.Logger.LogWarning(
            "Não há nenhum Administrador e o login \"{Login}\" já está em uso por outro usuário: entre como Desenvolvedor e crie um Administrador.",
            AdministradorInicial.Login);
    }

    if (app.Environment.IsDevelopment())
    {
        // Em desenvolvimento, a senha do Desenvolvedor desta máquina vai para o log (console e aba Logs).
        var licenca = scope.ServiceProvider.GetRequiredService<ILicencaService>();
        app.Logger.LogInformation("Senha do Desenvolvedor neste computador (MAC {Mac}): {Senha}",
            licenca.ObterMacAddress(), licenca.GerarSenhaDesenvolvedor(licenca.ObterMacAddress()));
    }

    // WISE simulados (IP 127.0.0.x) só existem enquanto o simulador da Área do Desenvolvedor
    // está ligado; um que tenha sobrado no cadastro (backend derrubado com ele ligado) sai aqui.
    // Um WISE real nunca tem endereço de loopback.
    var simuladosSobrando = await db.Wises.Where(w => w.EnderecoIp.StartsWith("127.")).ToListAsync();
    if (simuladosSobrando.Count > 0)
    {
        db.Wises.RemoveRange(simuladosSobrando);
        await db.SaveChangesAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Permite conexões de outros dispositivos na mesma rede (não só localhost) — necessário
// pra outros PCs/tablets acessarem esse backend como "servidor central". Em modo local
// (um PC sozinho), isso não muda nada visível, só amplia quem PODE se conectar.
app.Urls.Clear();
app.Urls.Add("http://0.0.0.0:5278");

app.UseMiddleware<LicencaMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Serve o frontend buildado (React) a partir de wwwroot, quando presente.
// Em desenvolvimento, o frontend roda separado via `npm run dev` (porta 5173) e não usa isso.
// Na versão empacotada (.exe), o frontend já vem buildado dentro de wwwroot, servido pelo mesmo processo.
// O index.html nunca fica em cache: depois de uma atualização, a tela precisa ser a nova na
// hora (os assets têm hash no nome e podem ficar guardados à vontade). Sem isso o WebView2
// reaproveitava o HTML antigo por horas e a versão nova parecia não ter mudado nada.
var arquivosEstaticos = new StaticFileOptions
{
    OnPrepareResponse = contexto =>
    {
        if (contexto.File.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase))
            contexto.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    }
};
app.UseDefaultFiles();
app.UseStaticFiles(arquivosEstaticos);
app.MapFallbackToFile("index.html", arquivosEstaticos);

app.Run();