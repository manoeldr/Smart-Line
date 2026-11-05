using System.Security.Cryptography;
using System.Text;

// Ferramenta de linha de comando para gerar chaves de licença do SmartLine.
// Uso: dotnet run -- <MAC_ADDRESS> [login]
// O MAC address é o que aparece na tela de ativação do sistema no computador do cliente.
// Com o login, imprime também o código de recuperação de senha de hoje para aquele usuário
// (o mesmo que a aba Desenvolvedor → Licença gera): ele digita em "Esqueci minha senha".

// IMPORTANTE: esse segredo precisa ser IDÊNTICO ao usado em LicencaService.cs no backend.
const string Segredo = "SmartLine-Licenca-Sanmartin-2026-9f3a7c1e";

if (args.Length == 0)
{
    Console.WriteLine("Uso: dotnet run -- <MAC_ADDRESS> [login]");
    Console.WriteLine("Exemplo: dotnet run -- 0011223344AA");
    Console.WriteLine("Exemplo: dotnet run -- 0011223344AA joao.silva   (código de recuperação de senha de hoje)");
    return;
}

var macAddress = args[0];
var chave = GerarChave(macAddress);

Console.WriteLine();
Console.WriteLine($"MAC address: {macAddress}");
Console.WriteLine($"Chave de licença: {chave}");
Console.WriteLine($"Senha do Desenvolvedor: {GerarSenhaDesenvolvedor(macAddress)}");
if (args.Length > 1)
{
    var hoje = DateOnly.FromDateTime(DateTime.Now);
    Console.WriteLine($"Código de recuperação de senha para \"{args[1].Trim()}\" ({hoje:dd/MM/yyyy}, vale hoje e amanhã até a virada): {GerarCodigoRecuperacao(macAddress, args[1], hoje)}");
}
Console.WriteLine();

// Código de recuperação de senha (ver LicencaService.GerarCodigoRecuperacao): MAC + login + dia.
static string GerarCodigoRecuperacao(string macAddress, string login, DateOnly dia)
{
    var macNormalizado = macAddress.ToUpperInvariant().Replace(":", "").Replace("-", "");
    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Segredo));
    var hex = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"recuperacao|{macNormalizado}|{login.Trim().ToLowerInvariant()}|{dia:yyyy-MM-dd}")));
    return string.Join("-", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 4, 4)));
}

// Senha do perfil Desenvolvedor naquele computador (não fica no banco; ver LicencaService.GerarSenhaDesenvolvedor).
static string GerarSenhaDesenvolvedor(string macAddress)
{
    var macNormalizado = macAddress.ToUpperInvariant().Replace(":", "").Replace("-", "");
    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Segredo));
    var hex = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes("desenvolvedor|" + macNormalizado)));
    return string.Join("-", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 4, 4)));
}

static string GerarChave(string macAddress)
{
    var macNormalizado = macAddress.ToUpperInvariant().Replace(":", "").Replace("-", "");

    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Segredo));
    var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(macNormalizado));
    var hex = Convert.ToHexString(hash);
    var truncado = hex.Substring(0, 24);

    var grupos = Enumerable.Range(0, 6).Select(i => truncado.Substring(i * 4, 4));
    return string.Join("-", grupos);
}