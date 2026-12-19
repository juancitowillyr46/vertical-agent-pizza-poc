using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PizzaAgent.Api.Infrastructure.Database;

internal static class ColumnDefaults
{
    public static void HasGeneratedId(this PropertyBuilder<Guid> id) => id.HasDefaultValueSql("gen_random_uuid()");

    public static void DefaultsToNow(this PropertyBuilder<DateTime> date) => date.HasDefaultValueSql("now()");
}
