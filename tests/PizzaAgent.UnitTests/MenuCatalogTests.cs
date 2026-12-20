using PizzaAgent.Api.Agent;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Features.Menu.GetMenu;
using PizzaAgent.Api.Infrastructure.Database;

namespace PizzaAgent.UnitTests;

public sealed class MenuCatalogTests
{
    private static readonly MenuCatalog Menu = new(
    [
        Item("BBQ Chicken Pizza", "Medium", "Large"),
        Item("Four Cheese Pizza", "Medium", "Large"),
        Item("Margherita Pizza", "Medium", "Large"),
        Item("Pepperoni Pizza", "Medium", "Large"),
        Item("Cola", "400 ml", "1.5 L"),
        Item("Water", "600 ml"),
        Item("Extra Cheese", "Standard"),
        Item("Family Combo", "Standard"),
        Item("Pepperoni Combo", "Standard"),
    ]);

    [Theory]
    [InlineData("Pepperoni Pizza", "Large", "una pepperoni grande", "Pepperoni Pizza - Large")]
    [InlineData("pizza de pepperoni", "grande", "una peperoni grande", "Pepperoni Pizza - Large")]
    [InlineData("Pepperoni Large", null, "una pepperoni grande", "Pepperoni Pizza - Large")]
    [InlineData("pizzas margaritas", "medianas", "dos margaritas medianas", "Margherita Pizza - Medium")]
    [InlineData("cuatro quesos", "mediana", "una cuatro quesos", "Four Cheese Pizza - Medium")]
    [InlineData("pollo", "Large", "la de pollo, grande", "BBQ Chicken Pizza - Large")]
    [InlineData("Cola", "1.5 litros", "una cola", "Cola - 1.5 L")]
    [InlineData("gaseosa", "litro y medio", "una gaseosa", "Cola - 1.5 L")]
    [InlineData("Cola", "400", "una cola de 400", "Cola - 400 ml")]
    [InlineData("agua", null, "un agua", "Water - 600 ml")]
    [InlineData("combos familiares", "Large", "dos combos familiares", "Family Combo - Standard")]
    public void Finds_what_the_customer_asked_for(string product, string? size, string conversation, string expected)
    {
        Result<MenuMatch> found = Menu.Find(product, size, new OrderDraft(), conversation);

        Assert.True(found.IsSuccess, found.IsSuccess ? "" : found.Error.Detail);
        Assert.Equal(expected, found.Value.Name);
    }

    [Theory]
    [InlineData("pizza hawaiana", "Large", "una hawaiana", "product_not_found")]
    [InlineData("pizza", null, "quiero una pizza", "product_not_found")]
    [InlineData("Pepperoni Pizza", "Large", "quiero una pizza hawaiana grande", "product_not_requested")]
    [InlineData("Family Combo", null, "quiero un combo", "product_not_requested")]
    [InlineData("queso", null, "con queso", "product_ambiguous")]
    [InlineData("combo", null, "un combo", "product_ambiguous")]
    [InlineData("Pepperoni Pizza", null, "una pepperoni", "size_required")]
    [InlineData("Pepperoni Pizza", "familiar", "una pepperoni familiar", "size_required")]
    public void Rejects_what_is_unknown_or_unclear(string product, string? size, string conversation, string code) =>
        Assert.Equal(code, Menu.Find(product, size, new OrderDraft(), conversation).Error.Code);

    [Fact]
    public void Without_size_it_means_the_one_already_ordered()
    {
        Guid cola = Menu.Find("Cola", "400 ml", new OrderDraft(), "una cola").Value.OptionId;

        Result<MenuMatch> found = Menu.Find("Cola", null, new OrderDraft().WithItem(cola, 1, null), "mejor dos");

        Assert.Equal(cola, found.Value.OptionId);
    }

    private static MenuItemResponse Item(string name, params string[] sizes) =>
        new(Guid.NewGuid(), name, "any", ProductKind.Item, [.. sizes.Select(size => new MenuOptionResponse(Guid.NewGuid(), size, 1000, true))], null);
}
