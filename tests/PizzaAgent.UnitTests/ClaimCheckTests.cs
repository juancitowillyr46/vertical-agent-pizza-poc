using PizzaAgent.Api.Agent;

namespace PizzaAgent.UnitTests;

public sealed class ClaimCheckTests
{
    [Theory]
    [InlineData("Perfecto, ya he confirmado tu pedido.")]
    [InlineData("Tu pedido ha sido cancelado.")]
    [InlineData("Perfecto, agregué una pizza de piña.")]
    [InlineData("Entendido, Carlos. He actualizado tu pedido.")]
    [InlineData("Perfecto, Carlos. Ya hemos confirmado tu pedido.")]
    public void Detects_actions_that_did_not_happen(string reply) =>
        Assert.True(ClaimCheck.IsFalse(reply, somethingChanged: false, cancelled: false, confirmed: false));

    [Theory]
    [InlineData("¿Quieres que agregue una cola?")]
    [InlineData("¿Lo confirmas?")]
    [InlineData("Tu pedido aún no está confirmado.")]
    [InlineData("No tenemos pizza hawaiana. ¿Quieres una Margherita?")]
    public void Allows_offers_and_questions(string reply) =>
        Assert.False(ClaimCheck.IsFalse(reply, somethingChanged: false, cancelled: false, confirmed: false));

    [Theory]
    [InlineData("El costo total será de $53.000.", true)]
    [InlineData("Son 53000 pesos.", true)]
    [InlineData("El total es $52.000.", false)]
    [InlineData("La Cola de 400 ml cuesta $5,000.", false)]
    [InlineData("Te llamo al 3001234567 o al 300 123 4567.", false)]
    public void Detects_amounts_the_code_did_not_give(string reply, bool invented) =>
        Assert.Equal(invented, ClaimCheck.InventsAmount(reply, "Cola (gaseosa): 400 ml 5000. Total con domicilio: $52.000."));

    [Theory]
    [InlineData("Sí, confirmo", true)]
    [InlineData("Dale, confírmalo", true)]
    [InlineData("sí, por favor. Gracias", true)]
    [InlineData("Sí, pero que sean dos colas", false)]
    [InlineData("No, no lo confirmo", false)]
    [InlineData("¿Está confirmado?", false)]
    [InlineData("gracias", false)]
    [InlineData("Todavía no", false)]
    public void Recognizes_only_a_plain_yes(string message, bool isYes) => Assert.Equal(isYes, Spanish.IsPlainYes(message));

    [Theory]
    [InlineData("pepperoni", "peperoni", true)]
    [InlineData("margherita", "margarita", true)]
    [InlineData("cuatro", "cuanto", false)]
    public void Tolerates_typos_only_in_long_words(string a, string b, bool similar) => Assert.Equal(similar, Spanish.IsSimilar(a, b));

    [Fact]
    public void Allows_actions_that_did_happen()
    {
        Assert.False(ClaimCheck.IsFalse("Ya agregué tu pizza.", somethingChanged: true, cancelled: false, confirmed: false));
        Assert.False(ClaimCheck.IsFalse("Tu pedido ha sido cancelado.", somethingChanged: true, cancelled: true, confirmed: false));
        Assert.False(ClaimCheck.IsFalse("Tu pedido está confirmado.", somethingChanged: false, cancelled: false, confirmed: true));
    }
}
