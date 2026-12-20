namespace PizzaAgent.Integration.Tests;

[Collection(ApiTests.Name)]
public sealed class SeedTests(ApiFixture api)
{
    [Fact]
    public async Task The_seed_can_be_loaded_again_without_duplicates()
    {
        const string Counts = """
            select concat_ws(',',
              (select count(*) from products where id::text like 'a0000000-%'),
              (select count(*) from product_options where id::text like '7c1e2f10-%'),
              (select count(*) from combo_items where combo_product_id::text like 'a0000000-%'),
              (select count(*) from restaurants))
            """;
        Assert.Equal("14,20,6,4", await api.ScalarAsync<string>(Counts));

        await api.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "seed.sql")));

        Assert.Equal("14,20,6,4", await api.ScalarAsync<string>(Counts));
    }
}
