using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CatalogService.Tests;

/// <summary>
/// Test de contrat : le document OpenAPI produit par le code doit être identique au
/// contrat versionné dans apis/openapi/. Un changement d'API fait échouer ce test tant
/// que le contrat n'est pas régénéré, et la PR montre alors le diff du contrat à relire.
///
/// Régénérer le contrat : UPDATE_OPENAPI_CONTRACT=1 dotnet test
/// </summary>
public class OpenApiContractTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string ContractFileName = "catalog-service.v1.json";

    [Fact]
    public async Task Generated_document_matches_the_versioned_contract()
    {
        var generated = Normalize(await factory.CreateClient().GetStringAsync("/openapi/v1.json"));
        var contractPath = Path.Combine(FindRepositoryRoot(), "apis", "openapi", ContractFileName);

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI_CONTRACT") == "1")
        {
            await File.WriteAllTextAsync(contractPath, generated);
            return;
        }

        Assert.True(File.Exists(contractPath), $"Contrat absent : {contractPath}. Le générer avec UPDATE_OPENAPI_CONTRACT=1 dotnet test.");
        var versioned = Normalize(await File.ReadAllTextAsync(contractPath));
        Assert.True(
            versioned == generated,
            $"L'API ne correspond plus à {ContractFileName}. Si le changement est voulu, régénérer le contrat " +
            "avec UPDATE_OPENAPI_CONTRACT=1 dotnet test et faire relire son diff dans la PR.");
    }

    // Même mise en forme des deux côtés, fin de ligne LF : la comparaison ne dépend ni du poste ni de Git.
    // Accents et symboles écrits tels quels, pour que le diff du contrat se relise dans une PR.
    private static readonly JsonSerializerOptions ContractFormat = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(ContractFormat).ReplaceLineEndings("\n") + "\n";

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "apis", "openapi")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Racine du dépôt introuvable (dossier apis/openapi).");
    }
}
