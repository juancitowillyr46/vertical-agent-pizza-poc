namespace PizzaAgent.Integration.Tests;

/// <summary>Ids of <c>database/seed/seed.sql</c> and locations with a known coverage.</summary>
internal static class SeedData
{
    public const string PepperoniLarge = "7c1e2f10-0000-0000-0000-000000000001";
    public const string Cola400 = "7c1e2f10-0000-0000-0000-000000000009";
    public const string SoldOut = "7c1e2f10-0000-0000-0000-000000000011";
    public const string PepperoniCombo = "7c1e2f10-0000-0000-0000-000000000019";
    public const string Centro = "c2a1e9d0-0000-0000-0000-000000000001";
    public const string Unknown = "00000000-0000-0000-0000-0000000000ff";

    public static readonly object Pereira = new { latitude = 4.81, longitude = -75.69 };
    public static readonly object Manizales = new { latitude = 5.0703, longitude = -75.5138 };
    public static readonly object Bogota = new { latitude = 4.711, longitude = -74.072 };
}
