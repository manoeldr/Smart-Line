namespace SmartLine.Core.Interfaces;

public interface ILicencaService
{
    Task<LicencaStatusDto> ObterStatusAsync();
    Task<bool> AtivarAsync(string chave);
    /// <summary>MAC preferido para gerar a chave (cabo antes de Wi-Fi), o que a tela de ativação mostra.</summary>
    string ObterMacAddress();

    /// <summary>
    /// MACs de todas as placas físicas do computador, ligadas ou não. A licença vale se a chave
    /// for de qualquer uma delas: tirar o cabo e ficar no Wi-Fi não pede ativação de novo.
    /// </summary>
    IReadOnlyList<string> ObterMacsFisicos();

    string GerarChaveEsperada(string macAddress);

    /// <summary>
    /// Senha do perfil Desenvolvedor para um computador: derivada do segredo da licença e do MAC
    /// (como a chave), no mesmo formato de 6 grupos. Não fica no banco: é o único jeito de entrar
    /// como Desenvolvedor, e um Administrador não tem como trocá-la.
    /// </summary>
    string GerarSenhaDesenvolvedor(string macAddress);

    /// <summary>A senha informada é a do Desenvolvedor para alguma placa física deste computador?</summary>
    bool SenhaDesenvolvedorValida(string senha);

    /// <summary>
    /// Código de recuperação de senha (05/11): o suporte gera para um computador (MAC), um login e
    /// um dia; o usuário digita em "Esqueci minha senha" e define a senha nova. Derivado do segredo
    /// da licença, no mesmo formato da chave — nada passa pela rede nem fica no banco.
    /// </summary>
    string GerarCodigoRecuperacao(string macAddress, string login, DateOnly dia);

    /// <summary>
    /// O código vale para este login numa placa física deste computador, hoje ou ontem (folga
    /// para a virada da meia-noite entre gerar e digitar)?
    /// </summary>
    bool CodigoRecuperacaoValido(string login, string codigo);
}

public record LicencaStatusDto(bool Ativa, string MacAddress);