using PizzaAgent.Api.Agent;

namespace PizzaAgent.UnitTests;

public sealed class OrderDraftTests
{
    private static readonly Guid Pizza = Guid.NewGuid();
    private static readonly Guid Cola = Guid.NewGuid();

    [Fact]
    public void Setting_an_item_replaces_its_quantity_and_keeps_its_notes()
    {
        OrderDraft draft = new OrderDraft().WithItem(Pizza, 1, "sin cebolla").WithItem(Cola, 1, null).WithItem(Pizza, 3, null);

        Assert.Equal([new DraftItem(Pizza, 3, "sin cebolla"), new DraftItem(Cola, 1, null)], draft.Items);
    }

    [Fact]
    public void Zero_removes_only_that_item()
    {
        OrderDraft draft = new OrderDraft().WithItem(Pizza, 1, null).WithItem(Cola, 1, null).WithItem(Pizza, 0, null);

        Assert.Equal([new DraftItem(Cola, 1, null)], draft.Items);
    }

    [Fact]
    public void Reports_what_is_missing()
    {
        Assert.Equal(["productos", "ubicación", "nombre", "teléfono", "dirección"], new OrderDraft().Missing());
        var draft = new OrderDraft { Name = "Carlos", Phone = "3001234567", Address = "Calle 10", Location = new DraftLocation(4.81, -75.69) };
        Assert.Equal(["productos"], draft.Missing());
        Assert.Empty(draft.WithItem(Pizza, 1, null).Missing());
    }

    [Fact]
    public void Survives_being_stored_as_json()
    {
        var draft = new OrderDraft { Name = "José", Location = new DraftLocation(4.81, -75.69), ShownSummary = "Total" }.WithItem(Pizza, 2, "sin cebolla");

        var restored = OrderDraft.FromJson(draft.ToJson());

        Assert.Equal(draft.Items, restored.Items);
        Assert.Equal((draft.Name, draft.Location, draft.ShownSummary), (restored.Name, restored.Location, restored.ShownSummary));
        Assert.Empty(OrderDraft.FromJson("{}").Items);
    }

    [Fact]
    public void Emptying_the_order_keeps_the_customer()
    {
        var draft = new OrderDraft { Name = "Carlos", ShownSummary = "Total" }.WithItem(Pizza, 1, null).WithoutOrder();

        Assert.Empty(draft.Items);
        Assert.Equal(("Carlos", null), (draft.Name, draft.ShownSummary));
    }
}
