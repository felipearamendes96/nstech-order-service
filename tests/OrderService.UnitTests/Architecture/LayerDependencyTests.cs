using System.Reflection;

namespace OrderService.UnitTests.Architecture;

public class LayerDependencyTests
{
    [Fact]
    public void Dominio_nao_depende_de_outra_camada_nem_de_pacote()
    {
        Assert.Empty(ReferencesOutsideTheRuntime("OrderService.Domain"));
    }

    [Fact]
    public void Aplicacao_depende_so_do_dominio()
    {
        var unexpected = ReferencesOutsideTheRuntime("OrderService.Application")
            .Where(name => name != "OrderService.Domain");

        Assert.Empty(unexpected);
    }

    [Fact]
    public void Infraestrutura_nao_depende_da_api()
    {
        var references = ReferencesOutsideTheRuntime("OrderService.Infrastructure");

        Assert.DoesNotContain("OrderService.Api", references);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    private static string[] ReferencesOutsideTheRuntime(string assemblyName) =>
        Assembly.Load(assemblyName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name != "System" && !name.StartsWith("System.", StringComparison.Ordinal))
            .ToArray();
}
