namespace OrderService.IntegrationTests.Support;

internal static class Eventually
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    /// <summary>Espera por condição, nunca por tempo fixo. Falha se ela não ocorrer no prazo.</summary>
    public static async Task TrueAsync(Func<Task<bool>> condition, string expectation)
    {
        using var deadline = new CancellationTokenSource(Limit);
        while (!await condition())
        {
            Assert.False(deadline.IsCancellationRequested, $"Não ocorreu em {Limit.TotalSeconds} s: {expectation}");
            await Task.Delay(20);
        }
    }
}
