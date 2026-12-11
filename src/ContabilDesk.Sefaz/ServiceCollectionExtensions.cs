using ContabilDesk.Core.Registry;
using ContabilDesk.Sefaz.Registry;
using Microsoft.Extensions.DependencyInjection;

namespace ContabilDesk.Sefaz;

public static class ServiceCollectionExtensions
{
    private const string ClientName = "cnpj-lookup";
    private const string BrasilApiAddress = "https://brasilapi.com.br/api/cnpj/v1/{0}";
    private const string MinhaReceitaAddress = "https://minhareceita.org/{0}";

    public static IServiceCollection AddCnpjLookup(this IServiceCollection services)
    {
        services.AddHttpClient(ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ContabilDesk");
        });

        services.AddSingleton<ICnpjLookup>(provider =>
        {
            var factory = provider.GetRequiredService<IHttpClientFactory>();

            return new FallbackCnpjLookup(
            [
                new HttpCnpjLookup(factory.CreateClient(ClientName), BrasilApiAddress, "BrasilAPI"),
                new HttpCnpjLookup(factory.CreateClient(ClientName), MinhaReceitaAddress, "Minha Receita")
            ]);
        });

        return services;
    }
}
